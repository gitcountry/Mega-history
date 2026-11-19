//◆ Scope: Checks public browser and real process retirement after queued SDK driver loss, then a fresh browser.
using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.CooperationGuarantees
{
    [Collection("Mega real Chrome provider")]
    public sealed class QueuedDriverRetirementCooperationTest
    {
        private readonly ITestOutputHelper _output;

        public QueuedDriverRetirementCooperationTest(ITestOutputHelper output) { _output = output; }

        private static SessionRef Establish(ContainedBrowserParticipants participants)
        {
            SessionAnswer answer = participants.Browser.Sessions.EstablishSession(new EstablishSessionRequest(
                participants.Binding, participants.Scope, "data:text/html,<p id=ready>ready</p>",
                participants.Attempt("establish"), participants.Cut(TimeSpan.FromSeconds(60))), CancellationToken.None);
            Assert.Equal(SessionStatus.Established, answer.Status);
            return answer.Session;
        }

        [Fact]
        //◆ Scope:
        //◆   Covers:     Joined public retirement and a fresh usable browser after the exact driver's loss.
        //◆   Excludes:   A guarantee that every run reaches the same internal SDK queue interleaving.
        public void BrowserRetirement_JoinsRealOwners_AndAllowsTheNextBrowserAfterAQueuedSendLosesItsDriver()
        {
            using (var driver = new RegisteredDriverHold())
            {
                new ContainedBrowserParticipants(driver).Run(participants =>
                {
                    SessionRef session = Establish(participants);
                    driver.Suspend();
                    EffectFacts held = participants.Browser.Effects.Perform(new PerformRequest(session,
                        CommandIntent.Navigate, "data:text/html," + new string('m', 1024 * 1024), null,
                        ImmutableArray<string>.Empty, participants.Attempt("held-navigation"), TimeSpan.Zero,
                        participants.Cut(TimeSpan.FromSeconds(3)), BrowserReadSelection.None), CancellationToken.None);
                    Assert.True(held.BudgetExpired, "the arranged SDK call did not reach its own cut");
                    Assert.False(held.CompletionObserved);
                    Assert.NotNull(held.Issued);
                    Assert.False(driver.Exited);
                    Stopwatch elapsed = Stopwatch.StartNew();
                    var request = new RetireBrowserRequest(participants.Binding, participants.Scope,
                        participants.Cut(TimeSpan.FromSeconds(15)));
                    BrowserRetireAnswer answer;
                    do
                    {
                        answer = participants.Browser.Sessions.RetireBrowser(request, CancellationToken.None);
                        if (answer.Status == BrowserRetireStatus.Retired) break;
                        Thread.Sleep(25);
                    } while (elapsed.Elapsed < TimeSpan.FromSeconds(15));
                    _output.WriteLine("retirement answered " + answer.Status + " in " + elapsed.Elapsed.TotalSeconds
                        + " seconds; exact driver exited=" + driver.Exited);
                    Assert.True(driver.Exited, "the real process owner never ended the exact driver");
                    Assert.Equal(BrowserRetireStatus.Retired, answer.Status);
                    Assert.Empty(answer.StillOwned);
                    Assert.Equal(0, answer.OutstandingOperations);
                    Assert.Equal(0, answer.PageUsesActing);
                });
            }
            new ContainedBrowserParticipants().Run(participants =>
            {
                SessionRef session = Establish(participants);
                EffectFacts read = participants.Browser.Effects.Perform(new PerformRequest(session,
                    CommandIntent.VerifyProperty, "#ready", null, ImmutableArray.Create("ready"), null,
                    TimeSpan.FromMilliseconds(100), participants.Cut(TimeSpan.FromSeconds(30)),
                    new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty)),
                    CancellationToken.None);
                Assert.Equal(EffectStatus.Concluded, read.Status);
                Assert.Equal(ObjectiveResultKind.Succeeded, read.Conclusion);
            });
        }
    }
}
