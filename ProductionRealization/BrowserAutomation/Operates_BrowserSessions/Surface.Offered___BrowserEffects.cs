//◆ Scope: Perform browser operations and report their observations.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    public interface IBrowserEffects
    {
        //◆ Perform [REQ-036, REQ-021, REQ-022]
        //◆ Duty:
        //◆   Actor:      Browser
        //◆   Do:         Validate bounded immutable inputs once and register the operation. Bind the exact session. For
        //◆               a mutation, issue its OperationBinding and dispatch only on FreshIssued. Recheck the original
        //◆               cut, elapsed first, and withdrawal at registration, each dispatch, poll decision and provider
        //◆               return. Verification and waits ask for no issuance and leave Issued null.
        //◆ Invariant:    The answer’s closing reading decides EffectFacts.Ended. Publish any control disconnect or
        //◆               member exit leaving completion unknown to ReadBoundary before answering. No silent mutation
        //◆               replay or fabricated samples.
        //◆ Duty:
        //◆   Actor:      Browser
        //◆   Do:         If no work was admitted, own lapse concludes Failed or WaitExpired for a standalone wait.
        //◆               Otherwise withdrawal is Cancelled, else NotStarted with the issuance standing. Verification
        //◆               can satisfy early or record one soft failure on expiry. A standalone wait reports satisfaction
        //◆               or expiry.
        //◆ Scope:
        //◆   Covers:     Objective operation facts.
        //◆   Excludes:   Execution outcome or continuation decision.
        EffectFacts Perform(PerformRequest request, CancellationToken cancellation);

        //◆ Duty:
        //◆   Actor:      Browser
        //◆   Do:         Ask the exact live page for one viewport image under the caller's cut. Keep late SDK work
        //◆               in browser custody and return no late image. This observation issues no authored effect.
        VerificationImageAnswer CaptureVerificationImage(SessionRef session, MonotonicCut cut,
            CancellationToken cancellation);

        //◆ Intervene [REQ-021]
        //◆ Precondition: The request names the exact current-host execution binding.
        //◆ Duty:
        //◆   Actor:      Browser
        //◆   Do:         Close future registration and provider-start admission, including reads and unpublished
        //◆               registrations. Request a bounded best-effort stop before answering, even after lapse or
        //◆               withdrawal. Return without waiting for provider callback or join. No storage I/O.
        //◆ Invariant:    Intervention standing comes from actual provider or integration observations. Queued
        //◆               cancellation is no stop fact. An admitted start stays Unknown until observed.
        //◆ BoundInference:
        //◆   From:       ClosedBeforeAdmission
        //◆   Warrants:   Closure preceded provider-use admission. There was no admitted provider use to stop.
        //◆ Invariant:    Late FreshIssued never reopens admission. The cancellation tail remains owed through
        //◆               RetireBrowser.
        BrowserInterveneAnswer Intervene(BrowserInterveneRequest request, CancellationToken cancellation);
    }
}
