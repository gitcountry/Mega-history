//◆ Scope: Checks the real retirement activity and process owner after the SDK driver dies with queued calls.
using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    [Collection(RealChromeProviderCases.Name)]
    public sealed class BrowserRetirementDriverLossUnitTest
    {
        private readonly ITestOutputHelper _output;

        public BrowserRetirementDriverLossUnitTest(ITestOutputHelper output) { _output = output; }

        [Fact]
        public void BrowserRetirement_JoinsRealOwners_AndAllowsTheNextBrowserAfterAQueuedSendLosesItsDriver()
        {
            using (var world = new NativeProviderRetirement())
            {
                IProviderPage page = world.Open();
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                    "data:text/html,<p id=ready>ready</p>", null, world.Cut(TimeSpan.FromSeconds(30)), CancellationToken.None).Status);
                world.SuspendDriver();
                ProviderOperationOutcome held = page.Execute(CommandIntent.Navigate,
                    "data:text/html," + new string('m', 1024 * 1024), null,
                    world.Cut(TimeSpan.FromSeconds(3)), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Expired, held.Status);
                Assert.False(world.DriverExited);
                Stopwatch elapsed = Stopwatch.StartNew();
                BrowserRetireAnswer answer = world.Cleanup.Retire(world.Cut(TimeSpan.FromSeconds(15)), CancellationToken.None);
                _output.WriteLine("retirement answered " + answer.Status + " in " + elapsed.Elapsed.TotalSeconds
                    + " seconds; exact driver exited=" + world.DriverExited + "; " + world.Provider.ReadRetirementDiagnosis());
                Assert.True(world.DriverExited, "the real process owner never established the arranged driver's end");
                Assert.Equal(BrowserRetireStatus.Retired, answer.Status);
                Assert.Empty(answer.StillOwned);
                Assert.Equal(0, answer.OutstandingOperations);
                Assert.Equal(0, answer.PageUsesActing);
            }
            using (var successor = new NativeProviderRetirement())
            {
                IProviderPage next = successor.Open();
                Assert.Equal(ProviderOperationStatus.Completed, next.Execute(CommandIntent.Navigate,
                    "data:text/html,<p id=next>next</p>", null, successor.Cut(TimeSpan.FromSeconds(30)), CancellationToken.None).Status);
                ProviderObservation read = next.Observe(new BrowserReadSelection(BrowserReadKind.TextContent, null,
                    null, ImmutableArray<string>.Empty), "#next", successor.Cut(TimeSpan.FromSeconds(30)), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, read.Status);
                Assert.Equal("next", Assert.Single(Assert.Single(read.Details).Cells).ProtectedObserved);
            }
        }
    }
}
