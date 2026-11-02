//◆ Own exact UI sessions for one execution.
//◆ Best-known arts: identity-bound operations; resource ownership.
//◇ Minimal sufficiency: one active session and one issuance port replace grants and provider replay.
using System.Threading;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    public interface IBrowserSessions
    {
        //◆ EstablishSession [REQ-023, REQ-030, REQ-004, REQ-036]: For the admitted establish line:
        //◆  validates its bounded inputs once, before any effect (its collections are immutable values, so no copy is
        //◆  taken), registers itself as the execution's outstanding operation, builds the OperationBinding from that
        //◆  snapshot (ValueDigest of the values in canonical order) and asks IEffectAuthorization.Issue; only
        //◆  FreshIssued lets it continue, and it rechecks cancellation and the original cut, elapsed first, immediately
        //◆  before the provider mutation; otherwise it answers NotStarted with the issuance status and performs
        //◆  nothing; never retries silently; then open one UI session on a blank page, attach frame capture, then
        //◆  navigate to the authored start location, all within this one operation, so capture covers the login; a
        //◆  capture failure is degradation, not session failure; refuse a second active session. A loss that makes its
        //◆  outcome unknown is published to ReadBoundary before it answers, and EndedByLoss names it when it ended one
        //◆  of this establishment's own provider calls (Open, by the provider's own Closed answer, or Navigate).
        //◆  Return its actually collected diagnostics and attachment standing; late page attachment is partial,
        //◆  independently of establishment success. HTTP window markers qualify their own receipt coverage.
        //◆  An incomplete provider answer with no attachment observation remains unanswered; never fill it with a
        //◆  never-attached claim. Returned snapshots certify no later native tail, which remains this box's work.
        SessionAnswer EstablishSession(EstablishSessionRequest request, CancellationToken cancellation);

        //◆ EndSession [REQ-023, REQ-036]: For the admitted authored EndSession line, obtain fresh issuance
        //◆  exactly as EstablishSession does, then end one exact session once its page uses have ended; ending it ends
        //◆  neither another session nor the execution. A loss that makes its outcome unknown is published to
        //◆  ReadBoundary before it answers, and EndedByLoss names it when it ended one of this end's own provider
        //◆  calls. Return the obtained diagnostics/final omission snapshot and actual collection; preceding HTTP
        //◆  idle facts are carried with their own session/window context, never attributed as this end's effects.
        SessionEndAnswer EndSession(EndSessionRequest request, CancellationToken cancellation);

        //◆ ReadBoundary [REQ-015, REQ-019, REQ-040]: Return each control-connection loss, page closure or
        //◆  member exit once, in first-observed order after the caller's sequence, with the time this box received it
        //◆  and the source time only when observed; never infer a cause or claim a loss it did not observe (an
        //◆  operation's own answer, never this reading, names the loss that ended its call). Every observed exit,
        //◆  closure and disconnect is reported with the exact session (id and occurrence) whose member, page or
        //◆  connection it concerns, those of a session whose authored EndSession answered Ended included: none is
        //◆  dropped, and this box decides no expectation or outcome. Observations are retained in order and stay
        //◆  readable and drainable after RetireBrowser, which clears nothing; a reading answers Read from that retained
        //◆  order even after retirement.
        BrowserBoundaryReading ReadBoundary(ReadBoundaryRequest request, CancellationToken cancellation);

        //◆ ReadSessionDiagnostics: Return each console and page-error callback this box received once, in
        //◆  first-observed order after the caller's sequence, with the receipt time of the observer that took it and
        //◆  the exact session (id and occurrence) whose page produced it. These are asynchronous observations of the
        //◆  browser, not answers of any authored command: no command owns them, none is reassigned to the nearest
        //◆  command, and no cause is inferred. The caller's sequence is its acknowledgement that everything at or
        //◆  below it is durable, and only that releases retention and its byte budget, so an event read but not yet
        //◆  persisted is never dropped; a new command alone never releases anything.
        //◆ This read cannot be replaced by a command answer: the callback may arrive while no command acts,
        //◆  across two commands, or after the last one. An empty Events never establishes that nothing happened;
        //◆  the reading's Collection, CallbacksActing and drop counts say what it covers, an exhausted budget is a
        //◆  disclosed omission, and an unobtained clock reading stays an absent time rather than an invented one.
        //◆  Retention outlives RetireBrowser, which clears nothing, so a reading after retirement is still a
        //◆  reading. Its order is its own and is never merged with the boundary-loss order.
        SessionDiagnosticsReading ReadSessionDiagnostics(ReadSessionDiagnosticsRequest request, CancellationToken cancellation);

        //◆ RetireBrowser [REQ-023, REQ-014]: Without an authored permission (ending cleanup, not an
        //◆  authored effect), first close page and operation registration/provider-start admission. Drive bounded
        //◆  provider/page and owned-Chrome cleanup alongside the pending operation/cancellation/setup/disposal joins
        //◆  when cleanup enables their progress; no memory gate is held across calls. Answer Owed until every use/tail
        //◆  is established stopped/joined, including an operation tail with zero PageUsesActing and empty StillOwned.
        //◆  Only Status Retired establishes the whole browser retirement. It may be called before the execution's
        //◆  terminal is durable, again, or concurrently (the execution lifecycle requests it from its end or deadline
        //◆  point without any slot and re-drives it later): the first call closes admission and requests every stop,
        //◆  the cleanup it starts progresses without a further call, and each call answers current standing. The
        //◆  closure and the stop requests are made first, whatever the cut or token (a lapsed or withdrawn caller never
        //◆  skips or cancels owned cleanup); the cut bounds only how long this call waits to observe joins.
        //◆  Every admitted setup context stays retained for root retirement, even if this request/observation failed.
        //◆  Retired additionally requires every owned profile attempt settled and the cleanup activity actually
        //◆  joined. Per-leaf Retained is passive disclosed residue, never absence and never a running disk tail;
        //◆  Pending cannot accompany Retired. Already-joined Retired is reported even to a lapsed caller; otherwise
        //◆  the answer is elapsed-first Expired/Cancelled/Owed. Per-leaf facts are operational, not durable history.
        BrowserRetireAnswer RetireBrowser(RetireBrowserRequest request, CancellationToken cancellation);
    }
}
