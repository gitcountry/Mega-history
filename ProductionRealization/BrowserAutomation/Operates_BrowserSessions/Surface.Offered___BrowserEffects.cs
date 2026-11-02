//◆ Perform browser operations and report observations without deciding automation outcome.
//◆ Best-known arts: at-most-once per issued attempt; command/query distinction.
//◇ Minimal sufficiency: one issuance port prevents unproved replay without browser-owned execution policy.
using System.Threading;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    public interface IBrowserEffects
    {
        //◆ Perform [REQ-036, REQ-021, REQ-022]: perform one supported operation once, against the exact
        //◆ session, within the request's original Cut; report objective facts only; never decide continuation or
        //◆ outcome; never repeat a state-changing effect silently.
        //◆ Protocol before provider work: validate the bounded inputs once; register as the execution's outstanding
        //◆ operation and check cancellation and the original cut, elapsed first; for a state-changing operation, ask
        //◆ IEffectAuthorization.Issue with its OperationBinding, where only FreshIssued permits the
        //◆ provider call, after one more elapsed-first cancellation and cut check. A read-only verification or wait
        //◆ asks for no issuance; its Issued is null.
        //◆ Each decision point (registration, pre-dispatch, each poll decision, provider return) reads the original
        //◆ cut elapsed first, and the answer's one closing reading decides it (EffectFacts.Ended).
        //◆ A loss leaving completion unknown (control disconnect or member exit) is published to ReadBoundary before
        //◆ this answers.
        //◆ Outcomes:
        //◆ - nothing performed (not FreshIssued, or a lapse or withdrawal before provider work), by EffectStatus
        //◆   precedence: own lapse Concluded (Failed; WaitExpired for a standalone wait), else withdrawal
        //◆   Cancelled, else NotStarted with the issuance status;
        //◆ - verification: satisfied early, or one soft failure when the cut lapses; standalone wait: met or
        //◆   expired, electing no execution outcome;
        //◆ - samples are never fabricated.
        EffectFacts Perform(PerformRequest request, CancellationToken cancellation);

        //◆ Intervene [REQ-021]: for the validated exact current-host execution binding, close admission of
        //◆ every future operation and provider start (a late FreshIssued never reopens it), read-only included and even
        //◆ before a registration is published, and request a bounded best-effort stop. No storage read or write.
        //◆ Protocol: the closure and the stop request come first, even for a lapsed or withdrawn caller; then it
        //◆ answers with the observation in hand, never waiting for a provider callback or join.
        //◆ Outcomes: ClosedBeforeAdmission, Failed or Unknown from actual provider or integration facts, never from
        //◆ queued cancellation alone; ClosedBeforeAdmission prevented a dispatch and never says a running provider
        //◆ stopped. A start admitted before closure stays Unknown until observed; an absent issuance proves no start.
        //◆ Lifetime: its owned cancellation tail remains due through RetireBrowser.
        BrowserInterveneAnswer Intervene(BrowserInterveneRequest request, CancellationToken cancellation);
    }
}
