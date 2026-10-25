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
    // [Constraint] Protocol: result mapping at the line boundary, the only place browser facts become record facts:
    //   EffectFacts.Details stay the result's details; each EffectFacts.Polls entry becomes one ResultPoll with the
    //   same index, satisfied value and observation time (false stays false, never Absent); each
    //   EffectFacts.Diagnostics entry becomes one ResultDiagnostic with the same kind, bounded message, omitted bytes
    //   and observation time, and EffectFacts.DiagnosticsCollection becomes the result's DiagnosticsCollection
    //   unchanged (a session line: NotCollected; a local setting: NotApplicable). SessionAnswer.Started (an establish
    //   line) or EffectFacts.Started becomes the result's EffectStarted, unchanged, never replaced by arrival,
    //   admission or answer time. An establish-session line admits with an empty session id (no session exists before
    //   creation). A SessionAnswer's non-null SessionRef, whatever its status, maps to the result's Session (id and
    //   occurrence): a known association, not success. Only Established makes it current; Failed, Refused or Unknown
    //   leave no current session and a null reference claims none. An end-session result instead takes its Session from
    //   the exact EndSessionRequest, whatever the answer; SessionEndAnswer supplies no new identity. Only Ended clears
    //   that current session. An unknown outcome never records success, and its kind follows the answer's own
    //   EndedByLoss, never a loss merely read: an issued line (state-changing or session) records uncertainty
    //   ProviderLost when EndedByLoss names a loss, else CompletionUnobserved (DeliveryUnconfirmed when the effect's
    //   delivery itself is unconfirmed); a read-only verification (VerifyProperty, VerifyCollection or a verification
    //   wait) whose answer positively names a loss records Completed Unobservable, keeping its returned details,
    //   polls, comparison cells and diagnostics. A Neutral standalone wait whose condition or budget never concluded
    //   records Uncertain(ProviderLost) with a null attempt and no issuance, never a completed neutral result it did
    //   not reach. A read-only line unknown without a positive EndedByLoss records no result: generic unknown stays
    //   unknown. A local setting is no provider operation and never records ProviderLost. The full CommandReference as
    //   its admission answered it and that EndedByLoss are kept as the one attribution pair (AttributedCommand). Each
    //   process the answer reports in Members is recorded once as a Participant lifecycle fact (exact PID and start
    //   time) before the result. Nothing
    //   is added, merged or truncated further, so the browser's bounds and omissions are kept exactly; no browser type
    //   reaches the record. RecordCommandResult then commits them with the result; the timeline and the sealed
    //   execution facts show the same facts. Diagnostics never feed classification or outcome rules.
    internal sealed class AuthoredLineProtocol : ILineExecution
    {
        internal AuthoredLineProtocol(IExecutionHistoryRecord history, IBrowserSessions sessions, IBrowserEffects effects, ICaptureControl capture, TimeProvider time) { throw new NotImplementedException(); }
        public LineAnswer Run(LineContext context, Mega.TestExecution.Controls_LiveExecution.AuthoredLine line, CancellationToken cancellation) { throw new NotImplementedException(); }
        public OwedLineFacts SettleOwed(Mega.SharedPrimitives.Calculates_MonotonicCuts.MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public CommandReference AttributedCommand(long lossSequence) { throw new NotImplementedException(); }
    }
}
