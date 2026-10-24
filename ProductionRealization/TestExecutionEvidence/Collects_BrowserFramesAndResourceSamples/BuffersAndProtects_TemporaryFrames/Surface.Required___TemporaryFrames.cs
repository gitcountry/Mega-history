// ◆ Execution-owned temporary frame storage under <temporary root>/<execution id>; every operation holds an
//   Enforces_SingleExecutionWriter write tail until its native call returns.
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    // [Constraint] Precondition: every call names the grant it acts under; the Adapter begins a write tail with it
    //   before the native call (NotAdmitted when Enforces_SingleExecutionWriter answers Stale or Closed) and disposes
    //   it only after the native call has returned. Unfinished: the caller's cut lapsed while the native call still
    //   acts; its tail stays registered.
    // [Constraint] Precondition: the directory is the grant's execution id under the configured root; no other path is
    //   ever touched.
    internal interface ITemporaryFrames
    {
        TemporaryOutcome Write(TemporaryTenure tenure, string frameId, ImmutableArray<byte> jpeg, MonotonicCut cut, CancellationToken cancellation);
        TemporaryRead Read(TemporaryTenure tenure, string frameId, MonotonicCut cut, CancellationToken cancellation);
        TemporaryOutcome Delete(TemporaryTenure tenure, string frameId, MonotonicCut cut, CancellationToken cancellation);
        DirectoryRemoval RemoveExecution(TemporaryTenure tenure, MonotonicCut cut, CancellationToken cancellation);
    }

    internal sealed class TemporaryTenure
    {
        internal TemporaryTenure(WriterGrant grant) { Grant = grant; }
        internal WriterGrant Grant { get; }
    }

    internal enum TemporaryStatus { Done, AlreadyAbsent, Failed, Unfinished, NotAdmitted, Expired }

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

    internal enum DirectoryRemovalStatus { Removed, AlreadyAbsent, Incomplete, Unfinished, NotAdmitted, Unavailable, Expired }

    internal sealed class DirectoryRemoval
    {
        internal DirectoryRemoval(DirectoryRemovalStatus status, int remainingFiles) { Status = status; RemainingFiles = remainingFiles; }
        internal DirectoryRemovalStatus Status { get; }
        internal int RemainingFiles { get; }
    }
}
