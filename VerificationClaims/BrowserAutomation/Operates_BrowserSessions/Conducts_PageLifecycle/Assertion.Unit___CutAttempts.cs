//◆ Scope:        Tests held connection-cut attempt state with scripted outcomes.
//◆ Best-known arts: state-transition testing; explicit scope limits.
//◇ Minimal sufficiency: No browser or Pair behavior is inferred from the state cases.
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    public sealed class CutAttemptsUnitTest
    {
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
