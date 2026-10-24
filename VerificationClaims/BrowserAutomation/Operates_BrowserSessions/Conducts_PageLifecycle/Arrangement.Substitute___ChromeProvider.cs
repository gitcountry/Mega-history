// ◆ Owed substitute arrangement for ChromeProvider: nothing is built yet; nameof subjects are compile-bound intent, not
//   coverage.

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    // [Constraint] Owner-unit Substitute of the private IChromeProvider Port (owed; no behaviour yet).
    internal sealed class ChromeProviderSubstitute
    {
        internal static string Replaces { get { return nameof(global::Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle.IChromeProvider); } }
    }
}
