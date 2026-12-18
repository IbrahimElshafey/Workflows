using System.Threading.Channels;

namespace ResumableFunctions.Timers
{
    /// <summary>
    /// Coalesces timer commit notifications within one host.
    /// </summary>
    public sealed class TimerScheduleWakeup
    {
        private readonly Channel<bool> _notifications = Channel.CreateBounded<bool>(
            new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

        public void Notify() => _notifications.Writer.TryWrite(true);

        internal async Task WaitAsync(TimeSpan delay, CancellationToken stoppingToken)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            timeout.CancelAfter(delay);
            try
            {
                await _notifications.Reader.ReadAsync(timeout.Token);
            }
            catch (OperationCanceledException) when (!stoppingToken.IsCancellationRequested)
            {
                // The next timer or fallback check is due.
            }
        }
    }
}
