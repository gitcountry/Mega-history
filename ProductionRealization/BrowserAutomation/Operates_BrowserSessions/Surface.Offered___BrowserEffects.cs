// ◆ Supported operations performed once, reported as objective facts.
using System.Threading;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    public interface IBrowserEffects
    {
        // [Constraint] PerformOperation [REQ-036, REQ-021, REQ-022]: Perform one supported operation within its single
        //   budget (the request's original Cut), once, against the exact session, reporting its conclusion, start,
        //   delivery and completion observations, unknown and failure facts and polls; never decide continuation or
        //   outcome. Every operation, including read-only verification and wait, validates its bounded inputs once
        //   (ExpectedValues included; its collections are immutable values, so no copy is taken), registers itself as
        //   the execution's outstanding operation and rechecks cancellation and the original cut, elapsed first, before
        //   provider work. A state-changing operation builds the OperationBinding from that snapshot (ValueDigest of
        //   the values in canonical order) and asks IEffectAuthorization.AuthorizeEffect; only FreshIssued permits the
        //   provider mutation, after another elapsed-first cancellation and original-cut check; otherwise it performs
        //   nothing and answers by EffectStatus precedence (its own lapse Concluded Failed, a withdrawal Cancelled,
        //   else NotStarted with the issuance status). It never repeats a state-changing effect silently. A read-only
        //   verification or wait has a null Attempt, asks for no issuance, and reports DeliveryObserved false with null
        //   Issuance and Issued. Each decision point (registration, pre-dispatch, each poll decision, provider return)
        //   reads the original cut elapsed first, and the answer's one closing reading decides it (EffectFacts.Ended):
        //   the operation's own lapse concludes it there, with zero samples allowed and none fabricated.
        //   Verification observes and compares until early satisfaction or one soft failure at the original budget's
        //   expiry; a standalone wait records condition-met or expired without electing the execution outcome. A loss
        //   that makes the operation's completion unknown (a control disconnect or member exit) is published to
        //   ReadBoundary before this operation answers, so it is never received after that answer. EndedByLoss names
        //   the published loss that ended one of its own provider calls (its control connection lost or its page
        //   closed, from that call's own provider answer), never a loss merely observed while it was outstanding.
        EffectFacts Perform(PerformRequest request, CancellationToken cancellation);

        // [Constraint] InterveneOperation [REQ-021]: By the validated exact current-host execution binding, close
        //   future operation/provider-start admission, including when registration has not published. This covers
        //   state-changing and read-only work; an absent issuance proves no start fact. A start admitted before closure
        //   may race a preempted caller before its physical provider call: preserve Unknown until actually observed.
        //   Request bounded best-effort cancellation/stop without waiting for provider cancellation callbacks; late
        //   FreshIssued never reopens admission. Report observed, failed or unknown from actual provider/integration
        //   facts, never from queueing cancellation alone. No storage read or write. Its owned cancellation tail
        //   remains due through RetireBrowser. The closure and the stop request are made first, whatever the cut or
        //   token (a lapsed or withdrawn caller never skips them); it then returns with the observation in hand,
        //   never waiting for a provider callback or join, also while an operation's provider call is still acting.
        BrowserInterveneAnswer Intervene(BrowserInterveneRequest request, CancellationToken cancellation);
    }
}
