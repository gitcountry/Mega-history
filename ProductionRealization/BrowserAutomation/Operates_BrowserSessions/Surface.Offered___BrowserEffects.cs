// ◆ Supported operations performed once, reported as objective facts.
using System.Threading;

namespace Mega.BrowserAutomation.Operates_BrowserSessions
{
    public interface IBrowserEffects
    {
        // [Constraint] PerformOperation [REQ-036, REQ-021, REQ-022]: Perform one supported operation once, within its
        //   single budget (the request's original Cut), against the exact session, reporting its objective facts; never
        //   decide continuation or outcome. Every operation, read-only verification and wait included, validates its
        //   bounded inputs once, registers itself as the execution's outstanding operation and rechecks cancellation
        //   and the original cut, elapsed first, before provider work. A state-changing operation builds its
        //   OperationBinding from that snapshot and asks IEffectAuthorization.AuthorizeEffect; only FreshIssued permits
        //   the provider mutation, after another elapsed-first cancellation and original-cut check; otherwise it
        //   performs nothing and answers by EffectStatus precedence (its own lapse Concluded Failed, a withdrawal
        //   Cancelled, else NotStarted with the issuance status). It never repeats a state-changing effect silently. A
        //   read-only verification or wait has a null Attempt, asks for no issuance and reports null Issuance and
        //   Issued. Each decision point (registration, pre-dispatch, each poll decision, provider return) reads the
        //   original cut elapsed first, and the answer's one closing reading (EffectFacts.Ended) decides it: the
        //   operation's own lapse concludes it there, with zero samples allowed and none fabricated. Verification
        //   observes and compares until early satisfaction or one soft failure at the original budget's expiry; a
        //   standalone wait records condition-met or expired without electing the execution outcome. A loss that makes
        //   the operation's completion unknown (a control disconnect or member exit) is published to ReadBoundary
        //   before this operation answers, so it is never received after that answer.
        EffectFacts Perform(PerformRequest request, CancellationToken cancellation);

        // [Constraint] InterveneOperation [REQ-021]: By the validated exact current-host execution binding, close
        //   future operation/provider-start admission, even before registration has published, for state-changing and
        //   read-only work; an absent issuance proves no start fact. A start admitted before closure may race a
        //   preempted caller before its physical provider call: preserve Unknown until actually observed. The closure
        //   and a bounded best-effort cancellation/stop request are made first, whatever the cut or token (a lapsed or
        //   withdrawn caller never skips them); it then returns with the observation in hand, never waiting for a
        //   provider callback or join, also while an operation's provider call is still acting. Late FreshIssued never
        //   reopens admission. Report observed, failed or unknown from actual provider/integration facts, never from
        //   queueing cancellation alone. No storage read or write. Its owned cancellation tail remains due through
        //   RetireBrowser.
        BrowserInterveneAnswer Intervene(BrowserInterveneRequest request, CancellationToken cancellation);
    }
}
