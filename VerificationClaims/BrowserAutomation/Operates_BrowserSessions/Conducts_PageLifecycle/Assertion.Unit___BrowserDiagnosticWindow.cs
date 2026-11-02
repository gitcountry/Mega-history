//◆ Tests finite HTTP diagnostic admission with controlled inputs.
//◆ Best-known arts: boundary-value testing; explicit scope limits.
//◇ Minimal sufficiency: No SDK, browser or HTTP-server claim is made.
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    public sealed class BrowserDiagnosticWindowUnitTest
    {
        [Fact]
        public void ConsoleWindow_UnprocessedReceiptDisclosesUnknownTotals_WhileHttpAndANewWindowProgress()
        {
            var window = new BrowserDiagnosticWindow();
            window.ConsoleUnprocessed();
            ConsoleWindowCounts unknown = window.ReadConsole();
            Assert.Equal(1, unknown.Received);
            Assert.Equal(1, unknown.Dropped);
            Assert.False(unknown.Exact);
            Assert.True(window.Admit(true, 500, false, 100));
            window.Reset();
            Assert.True(window.AdmitConsole(100));
            Assert.True(window.ReadConsole().Exact);
            Assert.False(unknown.Exact);
        }

        [Fact]
        public void ConsoleWindow_CountAndByteBoundsAccumulateAcrossReads_WithoutStarvingHttpOrNextWindow()
        {
            var window = new BrowserDiagnosticWindow(maximumConsoleEntries: 2, maximumConsoleBytes: 4196);
            Assert.True(window.AdmitConsole(50));
            ConsoleWindowCounts prior = window.ReadConsole();
            Assert.True(window.AdmitConsole(50));
            Assert.False(window.AdmitConsole(1));
            Assert.False(window.AdmitConsole(20));
            Assert.True(window.Admit(true, 500, false, 100));
            ConsoleWindowCounts final = window.ReadConsole();
            Assert.Equal(1, prior.Retained);
            Assert.Equal(4, final.Received);
            Assert.Equal(2, final.Retained);
            Assert.Equal(2, final.Dropped);
            Assert.Equal(21, final.DroppedBoundedBytes);
            Assert.Equal(100, final.RetainedBytes);
            Assert.True(final.Exact);
            var next = new BrowserDiagnosticWindow(maximumConsoleEntries: 1, maximumConsoleBytes: 4196);
            Assert.True(next.AdmitConsole(100));
            Assert.False(next.AdmitConsole(1));
            Assert.True(next.Admit(true, 503, false, 100));
        }

        [Fact]
        public void ConsoleWindow_ByteBoundProtectsTheReservedFinalMarker_BeforeItsCountLimit()
        {
            var window = new BrowserDiagnosticWindow(maximumConsoleBytes: 4196);
            Assert.True(window.AdmitConsole(99));
            Assert.False(window.AdmitConsole(2));
            Assert.True(window.AdmitConsole(1));
            Assert.Equal(2, window.ReadConsole().Retained);
            Assert.Equal(1, window.ReadConsole().Dropped);
        }

        [Fact]
        public void HttpWindow_ExcludesHealthyAndNonHttp_WithoutConsumingServerErrorCapacity()
        {
            var window = new BrowserDiagnosticWindow(2, 100, 20);
            for (int at = 0; at < 200; at++) Assert.False(window.Admit(true, 200, false, 50));
            Assert.False(window.Admit(false, 500, false, 50));
            Assert.False(window.Admit(true, 0, true, 0));
            Assert.True(window.Admit(true, 500, false, 30));
            Assert.True(window.Admit(true, 503, false, 30));
            Assert.False(window.Admit(true, 599, false, 1));
            HttpWindowCounts counts = window.Read();
            Assert.Equal(205, counts.Received);
            Assert.Equal(2, counts.Retained);
            Assert.Equal(1, counts.Dropped);
            Assert.Equal(1, counts.Malformed);
            Assert.Equal(1, counts.ExcludedNonHttp);
            Assert.Equal(200, counts.ExcludedByStatus);
            Assert.Equal(60, counts.RetainedBytes);
            Assert.True(counts.Exact);
            Assert.Equal(counts.Received, counts.Retained + counts.Dropped + counts.Malformed + counts.ExcludedNonHttp + counts.ExcludedByStatus);
        }

        [Fact]
        public void HttpWindow_ReservesMarkers_AndDrainsCannotReplenishItsByteBudget()
        {
            var window = new BrowserDiagnosticWindow(128, 100, 20);
            Assert.True(window.Admit(true, 500, false, 79));
            HttpWindowCounts before = window.Read();
            Assert.False(window.Admit(true, 500, false, 2));
            Assert.True(window.Admit(true, 502, false, 1));
            Assert.False(window.Admit(true, 500, false, 1));
            HttpWindowCounts after = window.Read();
            Assert.Equal(1, before.Retained);
            Assert.Equal(2, after.Retained);
            Assert.Equal(2, after.Dropped);
            Assert.Equal(80, after.RetainedBytes);
            Assert.True(after.Exact);
            window.Reset();
            Assert.True(window.Admit(true, 500, false, 80));
            //◆ already-returned snapshots remain unchanged.
            Assert.Equal(2, after.Dropped);
            Assert.Equal(0, window.Read().Dropped);
            var next = new BrowserDiagnosticWindow(128, 100, 20);
            Assert.True(next.Admit(true, 500, false, 80));
            Assert.Equal(1, next.Read().Retained);
        }
    }
}
