// ◆ The browser facts a line's result copies field for field, and what each supported intent asks of the browser; no
//   browser type reaches the record.
using System.Collections.Immutable;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    // [Constraint] Computation: the copying part of AuthoredLineProtocol's result mapping. Nothing is added, merged,
    //   reordered or truncated, so the browser's bounds and omissions stay exact; a missing (default) collection stays
    //   missing and is never turned into an observed empty one, and a missing entry stays missing.
    internal static class LineFacts
    {
        // [Constraint] each poll becomes one ResultPoll with the same index, satisfied value and observation time, in
        //   the order received; false stays false (an observed unsatisfied condition), never Absent.
        internal static ImmutableArray<ResultPoll> Polls(ImmutableArray<PollRecord> polls)
        {
            if (polls.IsDefault) return default(ImmutableArray<ResultPoll>);
            var copied = new ResultPoll[polls.Length];
            for (int at = 0; at < polls.Length; at++)
            {
                PollRecord poll = polls[at];
                copied[at] = poll == null ? null : new ResultPoll(poll.Index, poll.Satisfied, poll.Observed);
            }
            return ImmutableArray.Create(copied);
        }

        // [Constraint] each diagnostic becomes one ResultDiagnostic with the same kind, bounded message, omitted bytes
        //   and observation time, in the order received.
        internal static ImmutableArray<ResultDiagnostic> Diagnostics(ImmutableArray<DiagnosticEntry> diagnostics)
        {
            if (diagnostics.IsDefault) return default(ImmutableArray<ResultDiagnostic>);
            var copied = new ResultDiagnostic[diagnostics.Length];
            for (int at = 0; at < diagnostics.Length; at++)
            {
                DiagnosticEntry entry = diagnostics[at];
                copied[at] = entry == null ? null : new ResultDiagnostic(entry.Kind, entry.Message, entry.OmittedBytes, entry.Observed);
            }
            return ImmutableArray.Create(copied);
        }

        // [Constraint] the browser's session reference as the record's neutral session: the same id and occurrence. A
        //   null reference claims no session, so none is invented.
        internal static ObservedSession Session(SessionRef session)
        {
            return session == null ? null : new ObservedSession(session.SessionId, session.Occurrence);
        }

        // [Constraint] a timeout set or reset needs no browser and no issuance (the record completes it with a null
        //   attempt).
        internal static bool IsLocalSetting(CommandIntent intent)
        {
            return intent == CommandIntent.SetOperationTimeout || intent == CommandIntent.ResetOperationTimeout;
        }

        // [Constraint] a state-changing operation Perform carries with an EffectAttempt, so the browser asks for fresh
        //   issuance itself; session lines go through IBrowserSessions instead.
        internal static bool IsEffect(CommandIntent intent)
        {
            switch (intent)
            {
                case CommandIntent.Navigate:
                case CommandIntent.ConfigureViewport:
                case CommandIntent.ActivateTarget:
                case CommandIntent.EnterText:
                case CommandIntent.SelectOption:
                    return true;
                default:
                    return false;
            }
        }

        // [Constraint] a read-only verification or wait: Perform with a null attempt, no issuance asked.
        internal static bool IsObservation(CommandIntent intent)
        {
            return intent == CommandIntent.VerifyProperty || intent == CommandIntent.VerifyCollection || intent == CommandIntent.WaitCondition;
        }
    }
}
