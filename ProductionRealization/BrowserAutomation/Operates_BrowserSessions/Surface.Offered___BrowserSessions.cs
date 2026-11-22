//◆ Scope: Own exact UI sessions for one execution.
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
        //◆ BoundInference:
        //◆   From:       Observed non-FreshIssued and a closing check that establishes a live cut and token.
        //◆   Warrants:   NotStarted with the nonfresh issuance standing and no provider work. A missing issuance
        //◆               observation, invalid request, expiry or withdrawal cannot establish this branch.
        //◆ BoundInference:
        //◆   From:       Capture failure
        //◆   Warrants:   Capture degradation independent of session success.
        //◆ Duty:
        //◆   Actor:      Browser
        //◆   Do:         Publish a loss making the outcome unknown to ReadBoundary before answering. Set EndedByLoss
        //◆               only for the loss that ended this Open or Navigate, using Open’s own Closed answer where
        //◆               applicable.
        //◆ BoundInference:
        //◆   From:       Returned diagnostics and attachment standing
        //◆   Warrants:   Late attachment is partial. HTTP markers qualify receipt coverage. With no attachment
        //◆               observation the standing remains unanswered.
        //◆   LeavesOpen: Whether attachment ever stood or any later native tail joined.
        SessionAnswer EstablishSession(EstablishSessionRequest request, CancellationToken cancellation);

        //◆ EndSession [REQ-023, REQ-036]
        //◆ Duty:
        //◆   Actor:      Browser
        //◆   Do:         Obtain fresh issuance as for EstablishSession, then end the one exact session after its page
        //◆               uses end. Publish a loss making the outcome unknown to ReadBoundary before answering. Set
        //◆               EndedByLoss only for the loss that ended this call’s own provider work.
        //◆ BoundInference:
        //◆   From:       Returned diagnostics and final omission snapshot
        //◆   Warrants:   Report actual collection. Earlier idle HTTP facts retain their own session and window, with no
        //◆               attribution to this end. This operation terminates only the exact session, leaving other
        //◆               sessions and execution termination outside its authority.
        SessionEndAnswer EndSession(EndSessionRequest request, CancellationToken cancellation);

        //◆ ReadBoundary [REQ-015, REQ-019, REQ-040]
        //◆ Duty:
        //◆   Actor:      Browser
        //◆   Do:         Retain distinct observed control disconnects, page closures and member exits in first-observed
        //◆               order. Return entries after the caller’s sequence, including for sessions whose EndSession
        //◆               answered Ended and after RetireBrowser. Include exact session id and occurrence, receipt time
        //◆               and source time only if observed.
        //◆ BoundInference:
        //◆   From:       Boundary observation
        //◆   Warrants:   The box observed that event. It supplies no cause, expectedness or outcome. Only the affected
        //◆               operation’s answer names the loss that ended its provider work.
        BrowserBoundaryReading ReadBoundary(ReadBoundaryRequest request, CancellationToken cancellation);

        //◆ Duty:
        //◆   Actor:      Caller
        //◆   Do:         Acknowledge the highest sequence through which every retained event is durable. Reading
        //◆               alone acknowledges nothing.
        //◆ Duty:
        //◆   Actor:      Browser
        //◆   Do:         Return retained console/page-error callbacks and the first browser policy-denial notification
        //◆               after that cursor in provider order, with exact session id and occurrence, and source receipt
        //◆               time when available. A denied authored GET has its own row instead of a notification. Keep
        //◆               unacknowledged retained events readable, including after retirement. A command boundary does
        //◆               not release retention.
        //◆ BoundInference:
        //◆   From:       Session diagnostics
        //◆   Warrants:   Asynchronous session observations, independent of command attribution, cause and boundary-loss
        //◆               order. Collection, active callbacks and drop counts qualify coverage. An unread clock supplies
        //◆               no time.
        //◆   LeavesOpen: Events outside the established coverage, including when the returned list is empty.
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
        //◆ BoundInference:
        //◆   From:       Retired
        //◆   Warrants:   All uses and tails stopped or joined, the activity joined and every profile attempt settled.
        //◆               Already joined is Retired even for a lapsed caller. Pending cannot qualify. Retained discloses
        //◆               passive residue and proves neither absence nor a durable profile record.
        //◆ BoundInference:
        //◆   From:       Not yet joined
        //◆   Warrants:   Elapsed-first Expired, Cancelled or Owed. An operation tail may remain with zero page uses and
        //◆               empty StillOwned. Only ReleaseEligibilityEndsWait may end the wait Owed at ReleaseEligible,
        //◆               which a later ending call repeats without joining again.
        BrowserRetireAnswer RetireBrowser(RetireBrowserRequest request, CancellationToken cancellation);
    }
}
