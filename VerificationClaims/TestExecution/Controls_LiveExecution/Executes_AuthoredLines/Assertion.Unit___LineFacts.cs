// ◆ Cases for LineFacts: browser polls, diagnostics and sessions copied field for field, and what each intent asks of
//   the browser. Pure; every expectation is written independently of the subject.
using System;
using System.Collections.Immutable;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    public sealed class LineFactsUnitTest
    {
        // [Constraint] Each poll keeps its index, satisfied value and observation time, in the order received (an
        //   unsatisfied poll stays false; indices are not renumbered).
        [Fact]
        public void Polls_KeepIndexSatisfiedAndTime_InTheOrderReceived()
        {
            ObservationTime first = Time(10), second = Time(30);
            var polls = ImmutableArray.Create(new PollRecord(2, false, first), new PollRecord(0, true, second));

            ImmutableArray<ResultPoll> copied = LineFacts.Polls(polls);

            Assert.Equal(2, copied.Length);
            Assert.Equal(2, copied[0].Index);
            Assert.False(copied[0].Satisfied);
            Assert.Same(first, copied[0].Observed);
            Assert.Equal(0, copied[1].Index);
            Assert.True(copied[1].Satisfied);
            Assert.Same(second, copied[1].Observed);
        }

        // [Constraint] Each diagnostic keeps its kind, its message exactly as the browser bounded it, its omitted bytes
        //   and its observation time, in the order received.
        [Fact]
        public void Diagnostics_KeepKindBoundedMessageOmissionsAndTime()
        {
            ObservationTime seen = Time(20);
            var diagnostics = ImmutableArray.Create(new DiagnosticEntry("console", " message as bounded\u2026 ", 4096, seen), new DiagnosticEntry("script", "", 0, Time(21)));

            ImmutableArray<ResultDiagnostic> copied = LineFacts.Diagnostics(diagnostics);

            Assert.Equal(2, copied.Length);
            Assert.Equal("console", copied[0].Kind);
            Assert.Equal(" message as bounded\u2026 ", copied[0].Message);
            Assert.Equal(4096, copied[0].OmittedBytes);
            Assert.Same(seen, copied[0].Observed);
            Assert.Equal("script", copied[1].Kind);
            Assert.Equal("", copied[1].Message);
            Assert.Equal(0, copied[1].OmittedBytes);
        }

        // [Constraint] A missing collection stays missing and an empty one stays empty: nothing claims an observed
        //   empty list that was never received. A missing entry stays missing in its place.
        [Fact]
        public void MissingCollectionsAndEntries_StayMissing_WhileEmptyStaysEmpty()
        {
            Assert.True(LineFacts.Polls(default(ImmutableArray<PollRecord>)).IsDefault);
            Assert.True(LineFacts.Diagnostics(default(ImmutableArray<DiagnosticEntry>)).IsDefault);
            Assert.True(LineFacts.Polls(ImmutableArray<PollRecord>.Empty).IsEmpty);
            Assert.True(LineFacts.Diagnostics(ImmutableArray<DiagnosticEntry>.Empty).IsEmpty);

            ImmutableArray<ResultPoll> polls = LineFacts.Polls(ImmutableArray.Create(new PollRecord(0, true, Time(1)), null));
            ImmutableArray<ResultDiagnostic> diagnostics = LineFacts.Diagnostics(ImmutableArray.Create((DiagnosticEntry)null));

            Assert.Equal(2, polls.Length);
            Assert.Null(polls[1]);
            Assert.Null(diagnostics[0]);
        }

        // [Constraint] The browser's session becomes the record's neutral session with the same id and occurrence; a
        //   null reference names no session.
        [Fact]
        public void Session_KeepsItsIdAndOccurrence_AndNullNamesNone()
        {
            ObservedSession session = LineFacts.Session(new SessionRef("exec-1", "s-7", 3));

            Assert.Equal("s-7", session.SessionId);
            Assert.Equal(3, session.Occurrence);
            Assert.Null(LineFacts.Session(null));
        }

        // [Constraint] Every supported intent is exactly one of: a local setting, a session line, a state-changing
        //   effect or a read-only observation.
        [Fact]
        public void EachIntent_AsksTheBrowserForExactlyOneKindOfWork()
        {
            CommandIntent[] local = { CommandIntent.SetOperationTimeout, CommandIntent.ResetOperationTimeout };
            CommandIntent[] effects = { CommandIntent.Navigate, CommandIntent.ConfigureViewport, CommandIntent.ActivateTarget, CommandIntent.EnterText, CommandIntent.SelectOption };
            CommandIntent[] observations = { CommandIntent.VerifyProperty, CommandIntent.VerifyCollection, CommandIntent.WaitCondition };
            CommandIntent[] sessions = { CommandIntent.EstablishSession, CommandIntent.EndSession };

            foreach (CommandIntent intent in local) Assert.True(LineFacts.IsLocalSetting(intent) && !LineFacts.IsEffect(intent) && !LineFacts.IsObservation(intent), intent + " is local");
            foreach (CommandIntent intent in effects) Assert.True(!LineFacts.IsLocalSetting(intent) && LineFacts.IsEffect(intent) && !LineFacts.IsObservation(intent), intent + " is an effect");
            foreach (CommandIntent intent in observations) Assert.True(!LineFacts.IsLocalSetting(intent) && !LineFacts.IsEffect(intent) && LineFacts.IsObservation(intent), intent + " is an observation");
            foreach (CommandIntent intent in sessions) Assert.True(!LineFacts.IsLocalSetting(intent) && !LineFacts.IsEffect(intent) && !LineFacts.IsObservation(intent), intent + " is a session line");
            Assert.Equal(local.Length + effects.Length + observations.Length + sessions.Length, Enum.GetValues(typeof(CommandIntent)).Length);
        }

        private static ObservationTime Time(long tick)
        {
            return new ObservationTime("mega-clock-test", false, 0, tick, Disposition.Unavailable, default(DateTimeOffset), default(DateTimeOffset), TimeShape.Point, TimeSpan.FromTicks(1));
        }
    }
}
