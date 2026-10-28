// ◆ Cases for LineStanding: the timeout and its winning source for later lines, never inherited across executions,
//   and the exact current session.
using System;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    public sealed class LineStandingUnitTest
    {
        [Fact]
        public void Timeout_StartsAtTheTenSecondDefault()
        {
            var standing = new LineStanding();
            string source;

            TimeSpan timeout = standing.Timeout("exec-1", out source);

            Assert.Equal(TimeSpan.FromSeconds(10), timeout);
            Assert.Equal("default", source);
        }

        // [Constraint] A set governs later reads with source "set"; a reset restores 10 s with source "reset".
        [Fact]
        public void SetAndReset_GovernLaterReads_WithTheirWinningSource()
        {
            var standing = new LineStanding();
            string afterSet, afterReset;

            standing.SetTimeout("exec-1", TimeSpan.FromMilliseconds(2500));
            TimeSpan set = standing.Timeout("exec-1", out afterSet);
            standing.ResetTimeout("exec-1");
            TimeSpan reset = standing.Timeout("exec-1", out afterReset);

            Assert.Equal(TimeSpan.FromMilliseconds(2500), set);
            Assert.Equal("set", afterSet);
            Assert.Equal(TimeSpan.FromSeconds(10), reset);
            Assert.Equal("reset", afterReset);
        }

        // [Constraint] A setting outside 100 ms to 90 s is never applied: the call is refused and the setting and its
        //   source stay as they were; both inclusive ends apply.
        [Fact]
        public void SetTimeout_OutsideTheRange_IsRefusedAndChangesNothing()
        {
            var standing = new LineStanding();
            standing.SetTimeout("exec-1", TimeSpan.FromMilliseconds(100));
            string source;

            Assert.Throws<ArgumentException>(() => standing.SetTimeout("exec-1", TimeSpan.FromMilliseconds(99)));
            Assert.Throws<ArgumentException>(() => standing.SetTimeout("exec-1", TimeSpan.FromMilliseconds(90001)));

            Assert.Equal(TimeSpan.FromMilliseconds(100), standing.Timeout("exec-1", out source));
            Assert.Equal("set", source);
            standing.SetTimeout("exec-1", TimeSpan.FromSeconds(90));
            Assert.Equal(TimeSpan.FromSeconds(90), standing.Timeout("exec-1", out source));
        }

        // [Constraint] Executions never inherit settings or sessions; the same execution id in other ASCII case is the
        //   same execution.
        [Fact]
        public void AnotherExecution_StartsFromTheDefaults_WhileTheSameIdInOtherCaseKeepsItsStanding()
        {
            var standing = new LineStanding();
            standing.SetTimeout("exec-1", TimeSpan.FromSeconds(3));
            standing.SessionEstablished("exec-1", new SessionRef("exec-1", "s-1", 1));
            string sameSource, otherSource;
            SessionRef sameSession, otherSession;

            TimeSpan same = standing.Timeout("EXEC-1", out sameSource);
            bool sameHasSession = standing.TryCurrentSession("EXEC-1", out sameSession);
            TimeSpan other = standing.Timeout("exec-2", out otherSource);
            bool otherHasSession = standing.TryCurrentSession("exec-2", out otherSession);

            Assert.Equal(TimeSpan.FromSeconds(3), same);
            Assert.Equal("set", sameSource);
            Assert.True(sameHasSession);
            Assert.Equal(TimeSpan.FromSeconds(10), other);
            Assert.Equal("default", otherSource);
            Assert.False(otherHasSession);
            Assert.Null(otherSession);
        }

        // [Constraint] The twin: only ASCII letters fold. Ids differing in a non-ASCII letter's case are different
        //   keys, so the second starts from the defaults (a culture or Unicode case fold would merge them).
        [Fact]
        public void ExecutionKey_FoldsOnlyAsciiLetters()
        {
            var standing = new LineStanding();
            standing.SetTimeout("exec-\u00e9", TimeSpan.FromSeconds(3));
            string source;

            TimeSpan other = standing.Timeout("exec-\u00c9", out source);

            Assert.Equal(TimeSpan.FromSeconds(10), other);
            Assert.Equal("default", source);
        }

        // [Constraint] The fold covers the whole ASCII range 'A' to 'Z', both ends included: an id spelled with them
        //   in upper case is the same execution.
        [Fact]
        public void ExecutionKey_FoldsEveryAsciiLetter_AThroughZ()
        {
            var standing = new LineStanding();
            standing.SetTimeout("run-az", TimeSpan.FromSeconds(3));
            string source;

            TimeSpan same = standing.Timeout("RUN-AZ", out source);

            Assert.Equal(TimeSpan.FromSeconds(3), same);
            Assert.Equal("set", source);
        }

        // [Constraint] Only the end of exactly the current session (same id and occurrence) clears it; twins: the same
        //   id with another occurrence, and another id with the same occurrence, leave it.
        [Fact]
        public void SessionEnded_ClearsOnlyExactlyTheCurrentSession()
        {
            var standing = new LineStanding();
            var first = new SessionRef("exec-1", "s-1", 1);
            standing.SessionEstablished("exec-1", first);
            SessionRef current;

            standing.SessionEnded("exec-1", new SessionRef("exec-1", "s-1", 2));
            bool afterOther = standing.TryCurrentSession("exec-1", out current);
            standing.SessionEnded("exec-1", new SessionRef("exec-1", "s-2", 1));
            bool afterOtherId = standing.TryCurrentSession("exec-1", out current);
            standing.SessionEnded("exec-1", new SessionRef("exec-1", "s-1", 1));
            bool afterExact = standing.TryCurrentSession("exec-1", out current);

            Assert.True(afterOther);
            Assert.True(afterOtherId);
            Assert.False(afterExact);
            Assert.Null(current);
        }
    }
}
