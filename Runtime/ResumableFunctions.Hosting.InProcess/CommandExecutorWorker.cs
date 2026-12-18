using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Newtonsoft.Json;
using ResumableFunctions.Abstraction.DTOs;
using ResumableFunctions.Storage.EntityFrameworkCore;

namespace ResumableFunctions.Hosting.InProcess
{
    public class CommandExecutorWorker : BackgroundService
    {
        private readonly BackgroundWorkerChannel _channel;
        private readonly IServiceProvider _serviceProvider;
        private readonly TimeSpan _sweepInterval = TimeSpan.FromSeconds(1);


        public CommandExecutorWorker(BackgroundWorkerChannel channel, IServiceProvider serviceProvider)
        {
            _channel = channel ?? throw new ArgumentNullException(nameof(channel));
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Start both the channel consumption loop and the database polling sweeping loop
            var channelTask = ConsumeChannelAsync(stoppingToken);
            var pollTask = SweepPeriodicallyAsync(stoppingToken);

            await Task.WhenAll(channelTask, pollTask);
        }

        private async Task ConsumeChannelAsync(CancellationToken stoppingToken)
        {
            var reader = _channel.CommandReader;
            while (await reader.WaitToReadAsync(stoppingToken))
            {
                while (reader.TryRead(out var notification))
                {
                    try
                    {
                        await ProcessNotificationAsync(notification, stoppingToken);
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                    {
                        break;
                    }
                    catch (ObjectDisposedException)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[COMMAND EXECUTOR CHANNEL ERROR]: {ex}");
                    }
                }
            }
        }

        private async Task SweepPeriodicallyAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await SweepOutboxAsync(stoppingToken);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[COMMAND EXECUTOR SWEEPER ERROR]: {ex}");
                }

                await Task.Delay(_sweepInterval, stoppingToken);
            }
        }

        private async Task ProcessNotificationAsync(CommandDispatchNotification notification, CancellationToken token)
        {
            await using var scope = _serviceProvider.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ResumableFunctionsDbContext>();
            var id = await CommandDelivery<OutboxMessageEntity>.Ready(db)
                .Where(x => x.CommandWaitId == notification.CommandWaitId)
                .Select(x => (int?)x.Id).SingleOrDefaultAsync(token);
            if (id.HasValue) await DispatchAsync(id.Value, token);
        }

        private async Task SweepOutboxAsync(CancellationToken token)
        {
            await using var scope = _serviceProvider.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ResumableFunctionsDbContext>();
            var ids = await CommandDelivery<OutboxMessageEntity>.Ready(db)
                .OrderBy(x => x.CreatedAt).Take(20).Select(x => x.Id).ToListAsync(token);
            foreach (var id in ids) await DispatchAsync(id, token);
        }

        private Task DispatchAsync(int id, CancellationToken token)
        {
            var delivery = new CommandDelivery<OutboxMessageEntity>(_serviceProvider, id);
            return delivery.RunAsync(async (services, row, ct) =>
            {
                var message = JsonConvert.DeserializeObject<CommandDispatchNotification>(row.Payload);
                if (message == null || message.CommandWaitId != row.CommandWaitId ||
                    string.IsNullOrWhiteSpace(message.HandlerKey))
                    throw new InvalidOperationException("Invalid command outbox payload.");
                var db = services.GetRequiredService<ResumableFunctionsDbContext>();
                // A callback may have committed before the dispatcher acknowledged delivery.
                if (await db.CommandResults.AnyAsync(x => x.CommandWaitId == row.CommandWaitId && x.Status == 1, ct))
                    return null;

                delivery.MaxAttempts = message.MaxAttempts;
                if (message.HasFailureAction) delivery.FailureWaitId = row.CommandWaitId;
                delivery.Backoff = message.RetryBackoff ?? TimeSpan.FromSeconds(1);
                message.DispatchedAt = DateTime.UtcNow;
                return await CommandInvoker.InvokeAsync(services, message, row.WorkflowInstanceId, ct);
            }, token);
        }
    }
}
