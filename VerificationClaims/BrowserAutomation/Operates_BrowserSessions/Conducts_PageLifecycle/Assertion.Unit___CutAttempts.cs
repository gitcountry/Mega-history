// ◆ Unit cases for the CutAttempts State, the record behind the ChromeProvider's held connection-cut attempts;
//   scripted attempt outcomes, no browser. A Unit result, never Pair proof.
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    public sealed class CutAttemptsUnitTest
    {
        // [Constraint] a disposal that throws once and then succeeds: the throw is kept as a fact, the next request
        //   starts a fresh attempt with no new work, the record stays Faulted (the provider unfinished) while that
        //   attempt acts, and only its return clears it; then nothing more starts.
        [Fact]
        public void CutAttempts_RetriesAnAttemptThatThrew_AndStaysFaultedUntilOneReturns()
        {
            var cut = new CutAttempts();
            Assert.True(cut.TryBegin(true));
            cut.Ended("io");
            Assert.True(cut.Faulted);
            Assert.Equal(1, cut.Faults);
            Assert.Equal("io", cut.LastFault);
            Assert.True(cut.TryBegin(false));
            Assert.True(cut.Faulted);
            cut.Ended(null);
            Assert.False(cut.Faulted);
            Assert.Equal(1, cut.Faults);
            Assert.Equal("io", cut.LastFault);
            Assert.False(cut.TryBegin(false));
        }

        // [Constraint] one attempt at a time, fresh work included; with no attempt yet and no work, none starts.
        [Fact]
        public void CutAttempts_AdmitsOneAttemptAtATime_AndNoneWithoutWork()
        {
            var cut = new CutAttempts();
            Assert.False(cut.TryBegin(false));
            Assert.True(cut.TryBegin(true));
            Assert.False(cut.TryBegin(true));
            Assert.False(cut.Faulted);
            cut.Ended(null);
            Assert.False(cut.TryBegin(false));
            Assert.True(cut.TryBegin(true));
            Assert.Equal(0, cut.Faults);
            Assert.Null(cut.LastFault);
        }
    }
}
