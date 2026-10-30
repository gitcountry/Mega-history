// ◆ Bounded selections from one immutable validated history prefix; no read grants effect authority.
using System.Threading;

namespace Mega.TestExecution.Maintains_ExecutionRecord
{
    public interface IExecutionRead
    {
        // [Constraint] ReadExecution [REQ-007, REQ-019, REQ-022, REQ-042, REQ-008]: Ready/SelectionAbsent require
        //   validation of the entire captured committed prefix, including after an early match. Return full selected
        //   facts satisfying expectation/selection; Scanning returns progress only, never usable facts or authority.
        //   Missing keys that prevent a unique answer or truthful absence yield SelectionUnknown. Expected missing
        //   prefix/terminal is Unavailable(ExpectedRecordMissing); other established absence is ExecutionAbsent.
        //   A qualified exact genesis pin establishes absence only as of that requested empty prefix, never that
        //   the current execution was never accepted; it neither substitutes a newer activation nor grants effects.
        //   Corrupt/IncompatibleFormat stay refusals; a present prefix disagreeing with an asserted exact digest is
        //   Refused(DigestMismatch). Changing applies only while this process's write acts; afterward read settled
        //   old/new bytes or their actual failure. Never wait on the writer gate, repair, mutate or grant effects.
        //   Each call honors its original Cut/cancellation; quantum completion never relabels expiry as success.
        // [Constraint] Lifetime: finite owner admission is independent of writer state/gate; pressure is
        //   Unavailable(ReaderCapacity), never Refused, and no reader-held lock delays writers. Reclaim completed or
        //   nonresumable state; only an issued continuation retains progress within its original admitted lifetime.
        //   Data-only expired entries are removed before new admission; no expiry activity is required. Accounted
        //   derived bytes may await the next sweep/eviction; Release/completion reclaims the owner's state.
        //   Release/eviction/lease expiry/restart yields StaleContinuation, never absence/corruption; a new read is
        //   usable but promises no discarded progress. A known cursor with mismatched request fields is
        //   Refused(Invalid).
        ReadExecutionResult ReadExecution(ReadExecutionRequest request, CancellationToken cancellation);

        // [Constraint] ReleaseRead [REQ-007]: Idempotently reclaim this owner's cursor state in memory, including
        //   already stale, foreign or unknown tokens. No native retirement, storage mutation or write permission.
        void ReleaseRead(ExecutionReadCursor cursor);
    }
}
