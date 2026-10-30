//◆ Supported operations performed once, reported as objective facts.
using System.Threading;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    public interface IBrowserEffects
    {
        //◆ PerformOperation [REQ-036, REQ-021, REQ-022]: perform one supported operation once, against the exact
        //◆ session, within the request's original Cut; report objective facts only; never decide continuation or
        //◆ outcome; never repeat a state-changing effect silently.
        //◆ Protocol before provider work: validate the bounded inputs once; register as the execution's outstanding
        //◆ operation; for a state-changing operation, ask IEffectAuthorization.AuthorizeEffect with its
        //◆ OperationBinding, where only FreshIssued permits the provider call. A read-only verification or wait asks
        //◆ for no issuance; its Issued is null.
        //◆ Registration, each pre-dispatch admission (after FreshIssued; each poll included) and the closing reading
        //◆ after the provider return each read the original cut's elapsed time first, then cancellation
        //◆ (MonotonicCut.End): a lapse and a withdrawal found at one reading answer as the lapse. Each poll decision
        //◆ tests only the lapse, on its own reading; a withdrawal is read at the next admission, before any dispatch.
        //◆ A loss leaving completion unknown (control disconnect or member exit) is published to ReadBoundary before
        //◆ this answers.
        //◆ Outcomes:
        //◆ - nothing performed (not FreshIssued, or a lapse or withdrawal before provider work), by EffectStatus
        //◆ precedence: own lapse Concluded (Failed; WaitExpired for a standalone wait), else withdrawal Cancelled,
        //◆ else NotStarted with the issuance status;
        //◆ - verification: satisfied early, or one soft failure when the cut lapses; standalone wait: met or expired,
        //◆ electing no execution outcome;
        //◆ - samples are never fabricated.
        EffectFacts Perform(PerformRequest request, CancellationToken cancellation);

        //◆ InterveneOperation [REQ-021]: for the validated exact current-host execution binding, close admission of
        //◆ every future operation and provider start (a late FreshIssued never reopens it), read-only included and even
        //◆ before a registration is published, and request a bounded best-effort stop. No storage read or write.
        //◆ Protocol: the closure and the stop request come first, even for a lapsed or withdrawn caller; then it
        //◆ answers with the observation in hand, never waiting for a provider callback or join.
        //◆ Outcomes: observed, failed or unknown from actual provider or integration facts, never from queued
        //◆ cancellation alone. A start admitted before closure stays Unknown until observed; an absent issuance proves
        //◆ no start.
        //◆ Lifetime: its owned cancellation tail remains due through RetireBrowser.
        BrowserInterveneAnswer Intervene(BrowserInterveneRequest request, CancellationToken cancellation);
    }
}
