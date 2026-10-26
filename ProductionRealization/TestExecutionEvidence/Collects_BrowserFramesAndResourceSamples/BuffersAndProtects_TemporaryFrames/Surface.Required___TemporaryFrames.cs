// ◆ Execution-owned temporary frame storage under <temporary root>/<binding key>; every operation holds an
//   Enforces_SingleExecutionWriter write tail until its native call returns.
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    // [Constraint] Precondition: every call names the grant it acts under; the Adapter begins a write tail with it
    //   before the native call (NotAdmitted when Enforces_SingleExecutionWriter answers Stale or Closed) and disposes
    //   it only after the native call has returned. Unfinished: the caller's cut lapsed, or the caller withdrew, while
    //   the native call still acts; its tail stays registered until it returns.
    // [Constraint] Completion report: for a Write, Read or Delete answered Unfinished, once its native call returns and
    //   still under its tail, the store finishes it (a late Write deletes its own file) and reports the actual return
    //   once to the buffer's TemporaryFramePool (Completed: Done or AlreadyAbsent when the file's absence is
    //   established; for a Delete, Expired, Cancelled or NotAdmitted when it was never submitted; otherwise Failed),
    //   before disposing the tail; no later caller is needed. The later writer's view has no buffer and reports none.
    // [Constraint] Precondition: the directory is the grant binding's key (FrameIdentity.BindingKey: root identity,
    //   ExecutionId by its ASCII-case rule and ActivationId) under the configured root, and the same key keys acting
    //   calls; live, recovery and removal calls derive it from the grant they act under. No other path is ever
    //   touched: only that one directory segment is ever created (never the root), and an execution directory that
    //   is a reparse point is refused (Failed, or Unavailable for RemoveExecution); a directory swapped in between
    //   that check and the native call is a platform limit this does not exclude.
    // [Constraint] Expired and Cancelled from Write and Read: the cut lapsed or the caller withdrew before a native
    //   step, and this call's file does not exist (never created, or created and its deletion established); from
    //   Delete: the deletion was not submitted and the file is unchanged.
    //   A native call that returned is answered as established (Done, AlreadyAbsent, Failed), even when it returned
    //   after the cut. Failed: the call returned failure and may have left this frame's file in any state; only a
    //   later established deletion releases it. AlreadyAbsent is only a successful observation of absence beneath
    //   the reachable root.
    internal interface ITemporaryFrames
    {
        TemporaryOutcome Write(WriterGrant grant, string frameId, ImmutableArray<byte> jpeg, MonotonicCut cut, CancellationToken cancellation);
        TemporaryRead Read(WriterGrant grant, string frameId, MonotonicCut cut, CancellationToken cancellation);
        TemporaryOutcome Delete(WriterGrant grant, string frameId, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] Validates the grant first (NotAdmitted at once), waits within the cut until no other native
        //   call of this store acts for the execution, then deletes the directory's files and the directory, never
        //   recursing into a subdirectory: Removed, or AlreadyAbsent when the directory is absent beneath the
        //   reachable root; Incomplete with the entries left; Unavailable when the root is unreachable or the
        //   directory cannot be listed. Expired or Cancelled may follow deletions already completed. RemainingFiles
        //   counts only what this call's own completed listing or deletions observed. StillActing: this store's native
        //   calls for the execution that had not returned when it answered, itself included when Unfinished.
        DirectoryRemoval RemoveExecution(WriterGrant grant, MonotonicCut cut, CancellationToken cancellation);

        // [Constraint] Begins and at once disposes one write tail with no native work: Done when admitted, NotAdmitted
        //   otherwise. It validates the whole grant against the authority without acting under it.
        TemporaryOutcome HoldsTenure(WriterGrant grant);
    }

    internal enum TemporaryStatus { Done, AlreadyAbsent, Failed, Unfinished, NotAdmitted, Expired, Cancelled }

    internal sealed class TemporaryOutcome
    {
        internal TemporaryOutcome(TemporaryStatus status) { Status = status; }
        internal TemporaryStatus Status { get; }
    }

    internal sealed class TemporaryRead
    {
        internal TemporaryRead(TemporaryStatus status, byte[] bytes) { Status = status; Bytes = bytes; }
        internal TemporaryStatus Status { get; }
        internal byte[] Bytes { get; }
    }

    internal enum DirectoryRemovalStatus { Removed, AlreadyAbsent, Incomplete, Unfinished, NotAdmitted, Unavailable, Expired, Cancelled }

    internal sealed class DirectoryRemoval
    {
        internal DirectoryRemoval(DirectoryRemovalStatus status, int remainingFiles, int stillActing) { Status = status; RemainingFiles = remainingFiles; StillActing = stillActing; }
        internal DirectoryRemovalStatus Status { get; }
        internal int RemainingFiles { get; }
        internal int StillActing { get; }
    }
}
