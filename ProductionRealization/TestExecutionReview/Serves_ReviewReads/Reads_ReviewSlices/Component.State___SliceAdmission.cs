// ◆ This unit's nonblocking concurrent-call reservation; returned immutable graphs belong to the caller.
using System.Threading;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    internal sealed class SliceAdmission
    {
        private readonly int _maximum;
        private int _active;
        internal SliceAdmission(int maximum) { _maximum = maximum; }
        internal bool TryEnter()
        {
            int active = Interlocked.CompareExchange(ref _active, 0, 0);
            return active >= 0 && active < _maximum &&
                Interlocked.CompareExchange(ref _active, active + 1, active) == active;
        }
        internal void Leave() { Interlocked.Decrement(ref _active); }
    }
}
