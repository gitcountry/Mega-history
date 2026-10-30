// ◆ One authored line's admission, protection, provider call and durable facts.
using System;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;

namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    // [Constraint] take the start time on arrival, admit once and protect from that start; the browser obtains fresh
    //   issuance itself with this line's EffectAttempt. Record the result under its issued attempt and close
    //   protection on every exit once opened. Local settings and read-only verifications or waits complete without
    //   issuance. A refused admission opens no protection.
    // [Constraint] Owns: one authored line's protocol and the line settings (LineStanding). Does not: own the run's
    //   standing or ending.
    // [Constraint] Protocol: observation mapping at the line boundary, the only place browser facts become record
    //   facts, building one CommandObservations from the operation's answer whatever its outcome: EffectFacts.Details
    //   stay its details; each EffectFacts.Polls entry becomes one ResultPoll with the same index, satisfied value and
    //   observation time (false stays false, never Absent); each EffectFacts.Diagnostics entry becomes one
    //   ResultDiagnostic with the same kind, bounded message, omitted bytes and observation time, and
    //   EffectFacts.DiagnosticsCollection its DiagnosticsCollection unchanged (a session line: NotCollected; a local
    //   setting: NotApplicable). The answer's ProviderCode, Started (EffectStarted), CompletionObserved and closing
    //   observation (EffectFacts.Ended or the session answer's Observed, as Observed) are copied unchanged, never
    //   replaced by arrival, admission or a later read; EffectObserved is the answer's DeliveryObserved (EffectFacts,
    //   SessionAnswer or SessionEndAnswer). Elapsed: when the context's Arrival and Observed are both present,
    //   ObservedDuration.Between(Arrival, Observed) is asked and its Value kept only if its Disposition is Observed;
    //   otherwise (no closing observation, an unestablished domain) Elapsed is null, never a zero, and no other clock
    //   is read. The admission's Started is the context's Arrival. An establish-session line admits with an empty
    //   session id (no session exists before creation). A SessionAnswer's non-null SessionRef, whatever its
    //   status, maps to Session (id and occurrence): a known association, not success. Only Established makes it
    //   current; Failed, Refused or Unknown leave no current session and a null reference claims none. An end-session
    //   line instead takes its Session from the exact EndSessionRequest, whatever the answer; SessionEndAnswer supplies
    //   no new identity. Only Ended clears that current session.
    // [Constraint] Protocol: outcome mapping, in order, from the answer's own facts, never from a loss merely read:
    //   - a conclusion (EffectFacts.Conclusion; Established or Ended is Succeeded, a session Failed is Failed, and a
    //     session Expired, its own cut lapsing before provider work, is Failed) records Completed with that kind and
    //     the observations, even when a loss was also observed: under its issued attempt after FreshIssued; with a
    //     null attempt for a read-only line; and for a state-changing line without FreshIssued, Failed with a null
    //     attempt through the record's narrow pre-issuance route, where the committed stage decides. A
    //     Refused(Foreign) there is no issuance certificate. Its one read-back is IExecutionRead.ReadExecution of the
    //     exact binding, matching the full committed CommandReference and then the original attempt; that read grants
    //     no effect permission, and AuthorizeEffect is never called for it (its settlement of this process's own
    //     landed issuance would answer FreshIssued, a new permission). The line records under its original attempt
    //     only when that read shows this attempt issued; a Changing, unreadable, stale or foreign read, another
    //     attempt or a still-unsettled write keeps its real refusal or owed standing. When the line's own cut has
    //     ended, its frozen facts stay for SettleOwed under that later call's own cut: no effect budget restarts and
    //     no new attempt is made to keep them;
    //   - an unknown or withdrawn answer that returned a response (CompletionUnknown or Cancelled, a session Unknown or
    //     Cancelled) never records success. An issued line (state-changing or session) records uncertainty under its
    //     own attempt with the observations: ProviderLost when EndedByLoss names a loss, else CompletionUnobserved when
    //     its delivery was observed, else DeliveryUnconfirmed. An admitted read-only verification (VerifyProperty,
    //     VerifyCollection or a verification wait) whose answer names a loss records Completed Unobservable with them;
    //     a Neutral standalone wait naming a loss records Uncertain(ProviderLost) with a null attempt, no issuance and
    //     them, never a completed neutral result it did not reach. Any other admitted read-only unknown or withdrawn
    //     response records Uncertain(CompletionUnobserved) with a null attempt, no issuance and its returned
    //     observations, gaining no result, success, delivery or inferred loss; normal-end election of generic unknown
    //     work is unchanged. An unissued state-changing line's withdrawal records nothing: it gains no effect
    //     permission and no made-up result merely to keep a response. An absent response is never empty-filled;
    //   - a refusal, a non-fresh issuance (NotStarted) or an invocation the record never admitted creates nothing; a
    //     refused or never admitted line is never created in the record.
    //   A local setting is no provider operation: it completes with NotApplicable diagnostics and never records
    //   uncertainty. The full CommandReference as its admission answered it and that EndedByLoss are kept as the one
    //   attribution pair (AttributedCommand). Each process the answer reports in Members is recorded once as a
    //   Participant lifecycle fact (exact PID and start time) before the result. Nothing is added, merged or
    //   truncated further, so the browser's bounds and omissions are kept exactly; no browser type reaches the
    //   record. The timeline and the sealed execution facts show the same facts. Observations never feed
    //   classification or outcome rules.
    internal sealed class AuthoredLineProtocol : ILineExecution
    {
        internal AuthoredLineProtocol(IExecutionHistoryRecord history, IExecutionRead read, IBrowserSessions sessions, IBrowserEffects effects, ICaptureControl capture, TimeProvider time) { throw new NotImplementedException(); }
        public LineAnswer Run(LineContext context, Mega.TestExecution.Controls_LiveExecution.AuthoredLine line, CancellationToken cancellation) { throw new NotImplementedException(); }
        public OwedLineFacts SettleOwed(Mega.SharedPrimitives.Calculates_MonotonicCuts.MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public CommandReference AttributedCommand(long lossSequence) { throw new NotImplementedException(); }
    }
}
