//◆ Scope:        Own exact UI sessions for one execution.
//◆ Best-known arts: identity-bound operations; resource ownership.
//◇ Minimal sufficiency: one active session and one issuance port replace grants and provider replay.
using System.Threading;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    public interface IBrowserSessions
    {
        //◆ EstablishSession [REQ-023, REQ-030, REQ-004, REQ-036]
        //◆ Duty:
        //◆   Actor:      Browser
        //◆   Do:         Validate bounded immutable inputs once, register the operation and request issuance for their
        //◆               canonical digest. On FreshIssued recheck the original cut, elapsed first, and withdrawal
        //◆               before each mutation. Open one blank page, attach capture, then navigate within the same
        //◆               operation so capture covers login. Refuse a second active session. No silent replay.
        //◆ Meaning:
        //◆   From:       An observed issuance answer other than FreshIssued, with the cut and token still open.
        //◆   Warrants:   NotStarted with that issuance standing and no provider work.
        //◆   Excludes:   A missing issuance observation, an invalid request, expiry or withdrawal.
        //◆ Meaning:
        //◆   From:       Capture failure
        //◆   Warrants:   Capture degradation independent of session success.
        //◆ Duty:
        //◆   Actor:      Browser
        //◆   Do:         Publish a loss making the outcome unknown to ReadBoundary before answering. Set EndedByLoss
        //◆               only for the loss that ended this Open or Navigate, using Open’s own Closed answer where
        //◆               applicable.
        //◆ Meaning:
        //◆   From:       Returned diagnostics and attachment standing
        //◆   Warrants:   Late attachment is partial. HTTP markers qualify their own receipt coverage. With no
        //◆               attachment observation the standing remains unanswered.
        //◆   Excludes:   A never-attached fact or proof of any later native tail.
        SessionAnswer EstablishSession(EstablishSessionRequest request, CancellationToken cancellation);

        //◆ EndSession [REQ-023, REQ-036]
        //◆ Duty:
        //◆   Actor:      Browser
        //◆   Do:         Obtain fresh issuance as for EstablishSession, then end the one exact session after its page
        //◆               uses end. Publish a loss making the outcome unknown to ReadBoundary before answering. Set
        //◆               EndedByLoss only for the loss that ended this call’s own provider work.
        //◆ Meaning:
        //◆   From:       Returned diagnostics and final omission snapshot
        //◆   Warrants:   Report actual collection. Preceding idle HTTP facts keep their own session and window.
        //◆   Excludes:   Termination of another session or the execution, or attribution of idle facts to this end.
        SessionEndAnswer EndSession(EndSessionRequest request, CancellationToken cancellation);

        //◆ ReadBoundary [REQ-015, REQ-019, REQ-040]
        //◆ Duty:
        //◆   Actor:      Browser
        //◆   Do:         Retain distinct observed control disconnects, page closures and member exits in first-observed
        //◆               order. Return entries after the caller’s sequence, including for sessions whose EndSession
        //◆               answered Ended and after RetireBrowser. Include exact session id and occurrence, receipt time
        //◆               and source time only if observed.
        //◆ Meaning:
        //◆   From:       Boundary observation
        //◆   Warrants:   The box observed that event.
        //◆   Excludes:   Cause, expectedness, outcome, or which loss ended an operation. The affected operation’s own
        //◆               answer names that loss.
        BrowserBoundaryReading ReadBoundary(ReadBoundaryRequest request, CancellationToken cancellation);

        //◆ Duty:
        //◆   Actor:      Caller
        //◆   Do:         Acknowledge the highest sequence through which every retained event is durable. Reading
        //◆               alone acknowledges nothing.
        //◆ Duty:
        //◆   Actor:      Browser
        //◆   Do:         Return retained console and page-error callbacks after that cursor in the provider’s recorded
        //◆               order, with exact session id and occurrence and receipt time when available. Keep
        //◆               unacknowledged retained events readable, including after retirement. A command boundary does
        //◆               not release retention.
        //◆ Meaning:
        //◆   From:       Session diagnostics
        //◆   Warrants:   Asynchronous session observations. Collection, active callbacks and disclosed drop counts
        //◆               qualify coverage.
        //◆   Excludes:   Command attribution, inferred cause, or complete absence from an empty Events. The cursor is
        //◆               independent of the boundary-loss order. An unread clock supplies no time.
        SessionDiagnosticsReading ReadSessionDiagnostics(ReadSessionDiagnosticsRequest request, CancellationToken cancellation);

        //◆ RetireBrowser [REQ-023, REQ-014]
        //◆ Duty:
        //◆   Actor:      Browser
        //◆   Do:         Close page, registration and provider-start admission first and request every owned stop
        //◆               without authored issuance, even if the caller has lapsed or withdrawn. Progress independently.
        //◆               Drive provider/page and owned-process cleanup alongside pending operation, cancellation, setup
        //◆               and disposal joins when needed for their progress. Hold no memory gate across calls.
        //◆ Invariant:
        //◆   Holds:      Every admitted setup context stays retained for root retirement, including failed
        //◆               observations.
        //◆   While:      Calls may precede the durable terminal, repeat or overlap. The supplied cut bounds only
        //◆               observation of joins.
        //◆ Meaning:
        //◆   From:       Retired
        //◆   Warrants:   All uses and tails are stopped or joined, the cleanup activity joined and every owned profile
        //◆               attempt settled. Already joined is Retired even for a lapsed caller.
        //◆   Excludes:   A Pending profile, absence of a Retained leaf, or a durable profile record. Retained is
        //◆               passive disclosed residue.
        //◆ Meaning:
        //◆   From:       Not yet joined
        //◆   Warrants:   Elapsed-first Expired, Cancelled or Owed. An operation tail may remain with zero page uses and
        //◆               empty StillOwned.
        BrowserRetireAnswer RetireBrowser(RetireBrowserRequest request, CancellationToken cancellation);
    }
}
