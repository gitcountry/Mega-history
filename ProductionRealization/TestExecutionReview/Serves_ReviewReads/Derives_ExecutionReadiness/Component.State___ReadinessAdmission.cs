// ◆ This unit's nonblocking concurrent-call reservation; no writer lock or retained caller values.
using System.Threading;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness
{
    internal sealed class ReadinessAdmission
    {
        private readonly int _maximum;
        private int _active;
        internal ReadinessAdmission(int maximum) { _maximum = maximum; }
        internal bool TryEnter()
        {
            int active = Interlocked.CompareExchange(ref _active, 0, 0);
            return active >= 0 && active < _maximum &&
                Interlocked.CompareExchange(ref _active, active + 1, active) == active;
        }
        internal void Leave() { Interlocked.Decrement(ref _active); }
    }
}
