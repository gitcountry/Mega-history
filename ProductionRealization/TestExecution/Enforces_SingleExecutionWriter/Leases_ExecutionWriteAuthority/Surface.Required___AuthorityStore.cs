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
        //   (closed now, or none held), established from its own memory or a confirmed close, never by probing the
        //   file system and never as a claim about other holders. Closing an owned handle is cleanup: it runs whatever
        //   the cut. ReleaseUnknown when closing failed (the failed handle stays owned and Release alone cannot confirm
        //   its release; a later take that re-opens the lock file replaces it, and a Release after that can) or when
        //   this store's own native operation on the same lock file is still in flight; Expired or Unavailable when the
        //   cut lapsed or the caller cancelled. It never waits for another execution's native call. The same
        //   end-of-call precedence applies: Expired or Unavailable never says whether the handle was released, even
        //   when the close ran; a later Release then answers Released from memory.
        ExclusionOutcome ReleaseExclusion(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation);
        // [Constraint] A momentary exclusive open and close of the lock file, holding nothing afterwards: Held when
        //   another handle has it, Released when it is free. Free is established only from a specific "not found" of
        //   the lock file or execution directory beneath a root positively found to exist; a missing or unmapped root,
        //   denied access or any other failed or indeterminate query is Unavailable. Expired or Unavailable when the
        //   cut lapsed or the caller cancelled (end-of-call precedence). A concurrent acquirer may see Busy for that
        //   instant and retries within its own cut.
        ExclusionOutcome ProbeExclusion(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation);
        // [Constraint] The execution's durable epoch and fence, read without a claim and without waiting behind this
        //   store's other calls: Found (a whole valid record); Absent only from a specific "not found" beneath a root
        //   positively found to exist; Corrupt when a record exists but is not whole and valid; Unavailable for a
        //   missing or unmapped root, denied access, a sharing conflict or any other failed query, or when the caller
        //   withdrew; Expired when the cut lapsed (end-of-call precedence). A read never sees part of a replacement.
        EpochRead ReadEpoch(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation);
        // [Constraint] Only while this store holds the execution's exclusion and only as an advance (epoch above
        //   expectedEpoch, a one-line fence of at most 256 characters); otherwise Unavailable with nothing touched.
        //   Committed: the durable record read as expectedEpoch (0 for none) and was replaced whole by this epoch and
        //   fence, durably. Conflict: it read otherwise (a Corrupt record included) and is never replaced. Unknown: the
        //   replacement became, or may have become, visible but its durability was not established. Unavailable or
        //   Expired: nothing durable changed (end-of-call precedence, Conflict included). Once a replacement is visible
        //   the answer is Committed or Unknown, never Expired, so a durable advance is never reported as not done; only
        //   Committed grants anything. A concurrent Release of the execution answers ReleaseUnknown while the write
        //   runs.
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
