// ◆ Closed inputs for the line protocol's cases: typed lines, the line context and browser answers.
using System;
using System.Collections.Immutable;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    internal static class LineInputs
    {
        internal const string ExecutionId = "exec-1";
        internal const string Domain = "mega-clock-test";
        internal const long ArrivalTick = 1000;
        internal static readonly ExecutionBinding Binding = new ExecutionBinding(new StorageRoot("root-1"), ExecutionId, "act-1");
        internal static readonly WriterGrant Grant = new WriterGrant(Binding, "holder-1", 3, "fence-1", GrantPurpose.Live);
        internal static readonly OwnedScope Scope = new OwnedScope("scope-1", OwnedScopeKind.Execution);

        // [Constraint] a persisted observation of the test clock domain at a receipt tick, with no source time.
        internal static ObservationTime At(long receiptTick)
        {
            return new ObservationTime(Domain, false, 0, receiptTick, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
        }

        internal static ObservationTime Unestablished(long receiptTick)
        {
            return new ObservationTime("", false, 0, receiptTick, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
        }

        internal static LineContext Context(long arrivalTimestamp)
        {
            return Context(arrivalTimestamp, At(ArrivalTick));
        }

        internal static LineContext Context(long arrivalTimestamp, ObservationTime arrival)
        {
            return new LineContext(Binding, Grant, Scope, new LifecycleSettings(TimeSpan.FromMinutes(20), false, 4, false), arrivalTimestamp, arrival);
        }

        internal static AuthoredLine Line(string authoredId, CommandIntent intent, string target, string value)
        {
            return new AuthoredLine(authoredId, 7, "authored " + authoredId, intent, WaitIntent.NotAWait, null, target, value, ImmutableArray<string>.Empty, "group-a", "page-a", ImmutableArray.Create("|cell 1|", "cell  2 "), "row-k", intent == CommandIntent.VerifyCollection ? new BrowserReadSelection(BrowserReadKind.TableRow, "Key", "row-k", ImmutableArray.Create("Column")) : intent == CommandIntent.WaitCondition ? new BrowserReadSelection(BrowserReadKind.Visibility, null, null, ImmutableArray<string>.Empty) : intent == CommandIntent.VerifyProperty ? new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty) : BrowserReadSelection.None);
        }

        internal static AuthoredLine Verify(string authoredId, CommandIntent intent, string expected)
        {
            return new AuthoredLine(authoredId, 8, "check " + authoredId, intent, WaitIntent.NotAWait, null, "#target", "", ImmutableArray.Create(expected), "group-a", "page-a", ImmutableArray.Create("check", expected), "", intent == CommandIntent.VerifyCollection ? new BrowserReadSelection(BrowserReadKind.TableRow, "Key", "", ImmutableArray.Create("Column")) : intent == CommandIntent.WaitCondition ? new BrowserReadSelection(BrowserReadKind.Visibility, null, null, ImmutableArray<string>.Empty) : intent == CommandIntent.VerifyProperty ? new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty) : BrowserReadSelection.None);
        }

        internal static AuthoredLine Wait(string authoredId, WaitIntent wait)
        {
            return new AuthoredLine(authoredId, 9, "wait " + authoredId, CommandIntent.WaitCondition, wait, null, "#ready", "visible", ImmutableArray<string>.Empty, "group-a", "page-a", ImmutableArray.Create("wait"), "", new BrowserReadSelection(BrowserReadKind.Visibility, null, null, ImmutableArray<string>.Empty));
        }

        internal static AuthoredLine SetTimeout(string authoredId, TimeSpan setting)
        {
            return new AuthoredLine(authoredId, 3, "set timeout", CommandIntent.SetOperationTimeout, WaitIntent.NotAWait, setting, "", "", ImmutableArray<string>.Empty, "", "", ImmutableArray.Create("set timeout"), "", BrowserReadSelection.None);
        }

        internal static AuthoredLine ResetTimeout(string authoredId)
        {
            return new AuthoredLine(authoredId, 4, "reset timeout", CommandIntent.ResetOperationTimeout, WaitIntent.NotAWait, null, "", "", ImmutableArray<string>.Empty, "", "", ImmutableArray.Create("reset timeout"), "", BrowserReadSelection.None);
        }

        internal static ImmutableArray<CommandDetail> Details()
        {
            return ImmutableArray.Create(new CommandDetail("d-1", null, "lookup", Disposition.Observed, At(1500), ImmutableArray.Create(new ComparisonCell(2, "name", "exp-digest", Disposition.Observed, "obs-digest", "equals", false))));
        }

        // [Constraint] a full EffectFacts with every observation field distinct, so a mapping that drops, reorders
        //   or substitutes one is visible.
        internal static EffectFacts Effect(EffectStatus status, ObjectiveResultKind? conclusion, IssueStatus? issuance, long endedByLoss, bool delivered, ObservationTime ended)
        {
            var diagnostics = ImmutableArray.Create(new DiagnosticEntry("console", "bounded message", 17, At(1400)));
            var polls = ImmutableArray.Create(new PollRecord(0, false, At(1200)), new PollRecord(1, true, At(1300)));
            EffectIssuance issued = issuance == IssueStatus.FreshIssued ? new EffectIssuance("issued-attempt", EffectReason.First, null, 9) : null;
            return new EffectFacts(status, conclusion, delivered, true, "provider-7", Details(), diagnostics, DiagnosticsCollection.Interrupted, polls, At(1100), ended, BrowserRefusal.None, issuance, issued, endedByLoss);
        }

        internal static SessionRef Session(int occurrence)
        {
            return new SessionRef(ExecutionId, "session-" + occurrence, occurrence);
        }

        internal static ProcessRef Member(int pid, int minute)
        {
            return new ProcessRef(pid, new DateTimeOffset(2026, 10, 25, 12, minute, 0, TimeSpan.Zero), Scope);
        }

        internal static SessionAnswer Established(SessionRef session, ImmutableArray<ProcessRef> members, SessionStatus status, IssueStatus? issuance, long endedByLoss, bool delivered)
        {
            return new SessionAnswer(status, session, members, CaptureAttachment.Attached, "open-code", At(1100), delivered, true, At(4000), BrowserRefusal.None, issuance, null, endedByLoss);
        }

        internal static SessionEndAnswer Ended(SessionEndStatus status, IssueStatus? issuance)
        {
            return new SessionEndAnswer(status, "close-code", At(1100), true, true, At(2000), BrowserRefusal.None, issuance, null, 0);
        }
    }
}
