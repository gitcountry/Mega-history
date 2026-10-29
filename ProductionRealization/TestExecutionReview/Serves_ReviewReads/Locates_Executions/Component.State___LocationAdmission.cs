// ◆ This unit's nonblocking concurrent-call reservations; no shared writer or reader gate.
using System.Threading;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Locates_Executions
{
    internal sealed class LocationAdmission
    {
        private readonly int _maximum;
        private int _active;
        internal LocationAdmission(int maximum) { _maximum = maximum; }
        internal bool TryEnter()
        {
            int active = Interlocked.CompareExchange(ref _active, 0, 0);
            return active >= 0 && active < _maximum &&
                Interlocked.CompareExchange(ref _active, active + 1, active) == active;
        }
        internal void Leave() { Interlocked.Decrement(ref _active); }
    }
}
