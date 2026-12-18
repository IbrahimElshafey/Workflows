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
    public class InboxPollerWorker : BackgroundService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly TimeSpan _pollInterval = TimeSpan.FromMilliseconds(500);

        public InboxPollerWorker(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await PollInboxAsync(stoppingToken);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[INBOX POLLER ERROR]: {ex}");
                }

                await Task.Delay(_pollInterval, stoppingToken);
            }
        }

        private async Task PollInboxAsync(CancellationToken stoppingToken)
        {
            await using var scope = _serviceProvider.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ResumableFunctionsDbContext>();
            var ids = await CommandDelivery<CommandResultEntity>.Ready(db)
                .OrderBy(x => x.ReceivedAt).Take(20).Select(x => x.Id).ToListAsync(stoppingToken);
            foreach (var id in ids)
            {
                var delivery = new CommandDelivery<CommandResultEntity>(_serviceProvider, id);
                await delivery.RunAsync(async (services, row, token) =>
                {
                    var orchestrator = services.GetRequiredService<ResumableFunctions.Orchestrator.Orchestrator>();
                    await orchestrator.ProcessCommandResultAsync(new CommandResultDto
                    {
                        CommandWaitId = row.CommandWaitId,
                        Result = row.IsSuccess
                            ? JsonConvert.DeserializeObject<object>(row.ResultJson)!
                            : new InvalidOperationException(JsonConvert.DeserializeObject<string>(row.ResultJson)),
                        ClientSentTime = row.ReceivedAt,
                        OrchestratorReceiveTime = DateTime.UtcNow
                    });
                    return null;
                }, stoppingToken);
            }
        }
    }
}
