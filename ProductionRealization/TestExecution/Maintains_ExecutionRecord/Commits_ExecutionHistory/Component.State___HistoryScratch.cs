// ◆ Finite nonwaiting transient-memory reservations; independent instances isolate read and writer admission.
namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    internal sealed class HistoryScratch
    {
        private readonly object _sync = new object();
        private readonly long _limit;
        private long _used;
        internal HistoryScratch(long limit) { _limit = limit; }
        internal bool TryTake(long bytes)
        {
            lock (_sync)
            {
                if (bytes <= 0 || bytes > _limit - _used) return false;
                _used += bytes;
                return true;
            }
        }
        internal void GiveBack(long bytes) { lock (_sync) { _used -= bytes; } }
    }
}
