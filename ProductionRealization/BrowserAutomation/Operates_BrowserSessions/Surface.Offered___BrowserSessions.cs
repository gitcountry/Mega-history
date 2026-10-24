// ◆ Exact UI sessions of one execution; at most one active.
using System.Threading;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    public interface IBrowserSessions
    {
        // [Constraint] EstablishSession [REQ-023, REQ-030, REQ-004, REQ-036]: For the admitted establish line:
        //   validates its bounded inputs once, before any effect (its collections are immutable values, so no copy is
        //   taken), registers itself as the execution's outstanding operation, builds the OperationBinding from that
        //   snapshot (ValueDigest of the values in canonical order) and asks IEffectAuthorization.AuthorizeEffect; only
        //   FreshIssued lets it continue, and it rechecks cancellation and the original cut, elapsed first, immediately
        //   before the provider mutation; otherwise it answers NotStarted with the issuance status and performs
        //   nothing; never retries silently; then open one UI session on a blank page, attach frame capture, then
        //   navigate to the authored start location, all within this one operation, so capture covers the login; a
        //   capture failure is degradation, not session failure; refuse a second active session.
        SessionAnswer EstablishSession(EstablishSessionRequest request, CancellationToken cancellation);

        // [Constraint] EndSession [REQ-023, REQ-036]: For the admitted authored EndSession line, obtain fresh issuance
        //   exactly as EstablishSession does, then end one exact session once its page uses have ended; ending it ends
        //   neither another session nor the execution.
        SessionEndAnswer EndSession(EndSessionRequest request, CancellationToken cancellation);

        // [Constraint] ReadBoundary [REQ-015, REQ-019, REQ-040]: Return each control-connection loss or member exit
        //   once, in first-observed order after the caller's sequence, with the time this box received it and the
        //   source time only when observed; never infer a cause or claim a loss it did not observe.
        BrowserBoundaryReading ReadBoundary(ReadBoundaryRequest request, CancellationToken cancellation);

        // [Constraint] RetireBrowser [REQ-023, REQ-014]: Without an authored permission (ending cleanup, not an
        //   authored effect), first close page and operation registration/provider-start admission. Drive bounded
        //   provider/page and owned-Chrome cleanup alongside the pending operation/cancellation/setup/disposal joins
        //   when cleanup enables their progress; no memory gate is held across calls. Answer Owed until every use/tail
        //   is established stopped/joined, including an operation tail with zero PageUsesActing and empty StillOwned.
        //   Only Status Retired establishes the whole browser retirement.
        BrowserRetireAnswer RetireBrowser(RetireBrowserRequest request, CancellationToken cancellation);
    }
}
