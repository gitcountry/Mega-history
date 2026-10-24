// ◆ The authority file and the lock file of one execution directory.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    internal interface IAuthorityStore
    {
        // [Constraint] Held only when this store holds the execution's lock-file handle; Busy when another handle holds
        //   the file (a native sharing conflict); Expired or Unavailable when the cut lapsed or the caller cancelled,
        //   also after a late native open, whose handle this store then closes (or keeps owned, for a later Release,
        //   when it cannot close it). Unavailable also means this store cannot establish the result because its own
        //   native operation on the same execution's lock file is still in flight; the caller never waits for it, and a
        //   later call after that operation completed answers normally. Another execution's lock file never waits on
        //   this one's native call. The call itself can still be held in its own non-cancellable native open (A32);
        //   nothing promises OS cancellation. Precedence: when the cut has lapsed, or the caller withdrew, by the end
        //   of the call, Expired (lapse first) or Unavailable is the answer whatever the native work established, a
        //   sharing conflict included. Neither says whether this store still holds the handle; a later Release settles
        //   that. The answer is classified after any late handle is closed and the call's memory is settled; keeping a
        //   fresh handle is a separate, earlier admission check, so a Held handle admitted just before the lapse can
        //   still answer Expired.
        ExclusionOutcome TakeExclusion(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation);
        // [Constraint] Released only when this store holds no handle for the execution's lock file after the call
        //   (closed now, or none held); ReleaseUnknown when closing failed (the handle stays owned for a retry) or when
        //   this store's own native operation on the same lock file is still in flight, so the release cannot be
        //   established yet; Expired or Unavailable when the cut lapsed or the caller cancelled. It never waits for
        //   another execution's native call. The same end-of-call precedence applies: Expired or Unavailable never says
        //   the handle was released (after a failed close it stays owned, and a later Release retries).
        ExclusionOutcome ReleaseExclusion(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation);
        // [Constraint] A momentary exclusive open and close of the lock file, holding nothing afterwards: Held when
        //   another handle has it, Released when it is free. A concurrent acquirer may see Busy for that instant and
        //   retries within its own cut.
        ExclusionOutcome ProbeExclusion(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation);
        EpochRead ReadEpoch(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation);
        EpochWrite WriteEpoch(ExecutionBinding binding, long epoch, string fence, long expectedEpoch, MonotonicCut cut, CancellationToken cancellation);
    }

    internal enum ExclusionStatus { Held, Busy, Released, ReleaseUnknown, Unavailable, Expired }

    internal sealed class ExclusionOutcome
    {
        internal ExclusionOutcome(ExclusionStatus status) { Status = status; }
        internal ExclusionStatus Status { get; }
    }

    internal enum EpochReadStatus { Found, Absent, Corrupt, Unavailable, Expired }

    internal sealed class EpochRead
    {
        internal EpochRead(EpochReadStatus status, long epoch, string fence) { Status = status; Epoch = epoch; Fence = fence; }
        internal EpochReadStatus Status { get; }
        internal long Epoch { get; }
        internal string Fence { get; }
    }

    internal enum EpochWriteStatus { Committed, Conflict, Unknown, Unavailable, Expired }

    internal sealed class EpochWrite
    {
        internal EpochWrite(EpochWriteStatus status) { Status = status; }
        internal EpochWriteStatus Status { get; }
    }
}
