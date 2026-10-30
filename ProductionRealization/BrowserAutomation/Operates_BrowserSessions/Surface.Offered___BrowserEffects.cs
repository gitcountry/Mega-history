//◆ Supported operations performed once, reported as objective facts.
using System.Threading;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    public interface IBrowserEffects
    {
        //! PerformOperation [REQ-036, REQ-021, REQ-022]: perform one supported operation once, against the exact
        //!  session, within the request's original Cut, and report objective facts only (EffectFacts); never decide
        //!  continuation or outcome, and never repeat a state-changing effect silently.
        //! Protocol, before any provider work: validate the bounded inputs once; register as the execution's
        //!  outstanding operation; check the cut and cancellation; for a state-changing operation, ask
        //!  IEffectAuthorization.AuthorizeEffect, and only FreshIssued permits the provider call, after one more cut
        //!  and cancellation check. Every poll decision and provider return reads the cut too.
        //! Protocol: a loss leaving completion unknown (control disconnect or member exit) is published to
        //!  ReadBoundary before this answers; EndedByLoss names only a loss that ended its own call.
        //! Outcomes:
        //!  - not FreshIssued, or a lapse or withdrawal found at either check: nothing is performed; by precedence,
        //!    own lapse Concluded Failed, withdrawal Cancelled, otherwise NotStarted with the issuance status;
        //!  - read-only verification or wait: null Attempt, Issuance and Issued (no issuance asked), DeliveryObserved
        //!    false;
        //!  - verification: satisfied early, or one soft failure when the cut lapses; a standalone wait: met or
        //!    expired, electing no execution outcome;
        //!  - the answer's one closing cut reading (Ended) decides a lapse; zero samples allowed, none fabricated.
        EffectFacts Perform(PerformRequest request, CancellationToken cancellation);

        //! InterveneOperation [REQ-021]: for the validated exact current-host execution binding, close admission of
        //!  every future operation and provider start (a late FreshIssued never reopens it), read-only included and
        //!  even before a registration is published, and request a bounded best-effort stop. No storage read or write.
        //! Protocol: the closure and the stop request come first, even for a lapsed or withdrawn caller; then it
        //!  answers with the observation in hand, never waiting for a provider callback or join.
        //! Outcomes: observed, failed or unknown from actual provider or integration facts, never from queued
        //!  cancellation alone. A start admitted before closure stays Unknown until observed; an absent issuance
        //!  proves no start.
        //! Lifetime: its owned cancellation tail remains due through RetireBrowser.
        BrowserInterveneAnswer Intervene(BrowserInterveneRequest request, CancellationToken cancellation);
    }
}
