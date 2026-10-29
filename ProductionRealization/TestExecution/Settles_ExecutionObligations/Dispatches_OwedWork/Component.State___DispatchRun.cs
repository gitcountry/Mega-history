// ◆ Per-call observed dispatch counts; no refusal history, pending membership or copied recovery ownership.
namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    internal sealed class DispatchRun
    {
        internal long? Reconciled { get; private set; }
        internal long? LastSweepPending { get; private set; }

        internal void Begin() { Reconciled = 0; LastSweepPending = null; }
        internal void BeginSweep() { LastSweepPending = null; }
        internal void FinishSweep(long? pending) { LastSweepPending = pending; }
        internal void RecordAttempt() { Reconciled = Advance(Reconciled); }

        internal static long? Advance(long? count)
        {
            return !count.HasValue || count.Value == long.MaxValue ? (long?)null : count.Value + 1;
        }
    }
}