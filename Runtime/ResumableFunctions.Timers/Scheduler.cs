using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using ResumableFunctions.Abstraction.DTOs;
using ResumableFunctions.Abstraction.Persistence;

namespace ResumableFunctions.Timers
{
    /// <summary>
    /// Dispatches persisted workflow timers using leases shared by all scheduler processes.
    /// </summary>
    public class Scheduler : BackgroundService
    {
        private static readonly TimeSpan CrossProcessCheckInterval = TimeSpan.FromSeconds(30);
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<Scheduler> _logger;
        private readonly TimerScheduleWakeup? _timerWakeup;
        private readonly TimerDispatchMode _mode;
        private readonly string _nodeId = $"{Environment.MachineName}_{Guid.NewGuid():N}";

        public string NodeId => _nodeId;

        public Scheduler(
            IServiceProvider serviceProvider,
            ILogger<Scheduler>? logger = null,
            TimerScheduleWakeup? timerWakeup = null,
            TimerDispatchMode mode = TimerDispatchMode.Direct)
        {
            _scopeFactory = serviceProvider.GetRequiredService<IServiceScopeFactory>();
            _logger = logger ?? NullLogger<Scheduler>.Instance;
            _timerWakeup = timerWakeup;
            _mode = mode;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var nextLegacyRecovery = DateTime.MinValue;

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var store = scope.ServiceProvider.GetRequiredService<IWorkflowStore>();

                    if (_mode != TimerDispatchMode.ConsumeRequests && DateTime.UtcNow >= nextLegacyRecovery)
                    {
                        await store.RecoverStaleTimersAsync(TimeSpan.FromMinutes(5), stoppingToken);
                        nextLegacyRecovery = DateTime.UtcNow.AddSeconds(30);
                    }

                    // Claim one timer at a time so a lease starts just before dispatch.
                    var timers = await store.ClaimDueTimersAsync(1, _nodeId, stoppingToken, _mode);
                    if (timers.Count == 0)
                    {
                        var nextDispatch = await store.GetNextTimerDispatchTimeAsync(stoppingToken, _mode);
                        var delay = CrossProcessCheckInterval;
                        if (nextDispatch.HasValue)
                        {
                            var untilDispatch = nextDispatch.Value - DateTime.UtcNow;
                            delay = untilDispatch <= TimeSpan.Zero ? TimeSpan.Zero :
                                untilDispatch < delay ? untilDispatch : delay;
                        }

                        if (delay > TimeSpan.Zero)
                        {
                            if (_timerWakeup != null)
                                await _timerWakeup.WaitAsync(delay, stoppingToken);
                            else
                                await Task.Delay(delay, stoppingToken);
                        }
                        continue;
                    }

                    if (_mode == TimerDispatchMode.Request)
                        continue;

                    var timer = timers[0];
                    // Older timers may have a GUID row ID and a non-GUID signal identifier.
                    if (!Guid.TryParse(timer.UniqueMatchId, out var signalId) &&
                        !Guid.TryParse(timer.Id, out signalId))
                    {
                        _logger.LogError("Timer {TimerId} has no valid signal GUID", timer.Id);
                        continue;
                    }

                    try
                    {
                        var dispatcher = scope.ServiceProvider.GetRequiredService<ITimerSignalDispatcher>();
                        await dispatcher.DispatchAsync(new SignalDto
                        {
                            Id = signalId,
                            SignalIdentifier = timer.UniqueMatchId
                        });
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Dispatch failed for timer {TimerId}. It can retry after its lease expires", timer.Id);
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Timer polling failed on node {NodeId}", _nodeId);
                    if (stoppingToken.IsCancellationRequested)
                        break;

                    await Task.Delay(1000, stoppingToken);
                }
            }
        }
    }
}
