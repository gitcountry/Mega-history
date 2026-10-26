// ◆ Pair: the BrowserSessions box over the real B1 box (Controls_OwnedProcesses), the edge Conducts_PageLifecycle
//   receives as IOwnedProcessControl. One real pinned Chrome per case, launched by B1 into the scope's OwnedJob, with
//   real exit observation. Native-slot runs only, and only once B1's containment mechanism has landed: before it,
//   B1 refuses OwnedJob as Unsupported and no case can establish a session.
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions
{
    // [Constraint] cases follow the review's Pair corrections (foreman-review-a7f9bb2.md, -132e19c.md §7): a member
    //   exit comes from the real host observation; retirement accepts either outcome of B1's kill racing the
    //   provider's own connection cut; the control loss is provoked deterministically only through B1's Intervene,
    //   before any retirement.
    public sealed class ControlsOwnedProcessesPairTest
    {
        private static readonly TimeSpan Budget = BrowserSessionsWithOwnedProcesses.Budget;
        private static readonly FrameBounds Bounds = new FrameBounds(10000000, 800, 600, TimeSpan.FromMilliseconds(200));

        // [Constraint] a page whose input logs each change to the console, so a typed effect yields a console fact
        //   inside its own operation's span.
        private static string FormPage()
        {
            const string html = "<input id='name' oninput=\"console.log('mega-pair-typed')\">";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        private static bool Same(ProcessRef expected, ProcessRef actual)
        {
            return actual != null && expected.Pid == actual.Pid && expected.StartTime == actual.StartTime;
        }

        private static SessionAnswer Established(BrowserSessionsWithOwnedProcesses pair)
        {
            SessionAnswer answer = pair.Browser.Sessions.EstablishSession(new EstablishSessionRequest(pair.Binding, pair.Scope, FormPage(), pair.Attempt("establish"), pair.Cut(Budget)), CancellationToken.None);
            Assert.Equal(SessionStatus.Established, answer.Status);
            return answer;
        }

        private static BrowserBoundaryReading Boundary(BrowserSessionsWithOwnedProcesses pair)
        {
            BrowserBoundaryReading reading = pair.Browser.Sessions.ReadBoundary(new ReadBoundaryRequest(pair.Binding, 0, pair.Cut(Budget)), CancellationToken.None);
            Assert.Equal(BoundaryReadingStatus.Read, reading.Status);
            return reading;
        }

        // [Constraint] the healthy join: B1 launches the root into the scope's OwnedJob and the session, effect, read
        //   and frame all work over it; EndSession ends it; RetireBrowser then answers Retired once B1 observed the
        //   whole Job ended and released (containment course (a)), and the root's exit is reported once, from the
        //   real observation, with Execution scope. B1's kill and the provider's own cut race by design: a
        //   ControlDisconnected may appear, at most once, with Execution scope, named by no operation's EndedByLoss.
        //   No PageClosed is invented.
        [Fact]
        public void BrowserSessions_RetiresTheWholeContainedBrowser_AndReportsTheRootExitOnce_AfterARealSession()
        {
            using (var pair = new BrowserSessionsWithOwnedProcesses())
            {
                var sink = new RecordingFrameSink();
                Assert.Equal(FrameControlStatus.Started, pair.Browser.Frames.StartFrames(new StartFramesRequest(pair.Binding, Bounds, pair.Cut(Budget)), sink, CancellationToken.None).Status);
                SessionAnswer established = Established(pair);
                Assert.Equal(CaptureAttachment.Attached, established.Capture);
                ProcessRef root = Assert.Single(established.Members);
                EffectFacts typed = pair.Browser.Effects.Perform(new PerformRequest(established.Session, CommandIntent.EnterText, "#name", "alice", ImmutableArray<string>.Empty, pair.Attempt("type-1"), TimeSpan.FromMilliseconds(100), pair.Cut(Budget)), CancellationToken.None);
                Assert.Equal(EffectStatus.Concluded, typed.Status);
                Assert.Equal(ObjectiveResultKind.Succeeded, typed.Conclusion);
                Assert.Contains(typed.Diagnostics, entry => entry.Kind == "console.log" && entry.Message == "mega-pair-typed");
                EffectFacts read = pair.Browser.Effects.Perform(new PerformRequest(established.Session, CommandIntent.VerifyProperty, "#name", null, ImmutableArray.Create("alice"), null, TimeSpan.FromMilliseconds(100), pair.Cut(Budget)), CancellationToken.None);
                Assert.Equal(EffectStatus.Concluded, read.Status);
                Assert.Equal(ObjectiveResultKind.Succeeded, read.Conclusion);
                FrameOffer frame = sink.AwaitFrame(established.Session);
                Assert.Equal(0xFF, frame.Jpeg[0]);
                Assert.Equal(0xD8, frame.Jpeg[1]);
                SessionEndAnswer ended = pair.Browser.Sessions.EndSession(new EndSessionRequest(established.Session, "#sign-out", pair.Attempt("end-1"), pair.Cut(Budget)), CancellationToken.None);
                Assert.Equal(SessionEndStatus.Ended, ended.Status);
                BrowserRetireAnswer retired = pair.RetireUntilSettled();
                Assert.Equal(BrowserRetireStatus.Retired, retired.Status);
                Assert.Empty(retired.StillOwned);
                Assert.Equal(0, retired.PageUsesActing);
                Assert.Equal(0, retired.OutstandingOperations);
                Assert.True(pair.ObservedExit(root));
                BrowserBoundaryReading boundary = Boundary(pair);
                BrowserLoss exit = Assert.Single(boundary.Losses, loss => loss.Kind == BrowserLossKind.MemberExited);
                Assert.True(Same(root, exit.Participant));
                Assert.Equal(established.Session.SessionId, exit.Session.SessionId);
                Assert.Equal(ClosureScope.Execution, exit.ClosureScope);
                Assert.NotNull(exit.ClosureBegan);
                BrowserLoss[] disconnects = boundary.Losses.Where(loss => loss.Kind == BrowserLossKind.ControlDisconnected).ToArray();
                Assert.True(disconnects.Length <= 1);
                foreach (BrowserLoss disconnect in disconnects) Assert.Equal(ClosureScope.Execution, disconnect.ClosureScope);
                Assert.DoesNotContain(boundary.Losses, loss => loss.Kind == BrowserLossKind.PageClosed);
                Assert.Equal(0, established.EndedByLoss);
                Assert.Equal(0, typed.EndedByLoss);
                Assert.Equal(0, read.EndedByLoss);
                Assert.Equal(0, ended.EndedByLoss);
            }
        }

        // [Constraint] the control loss provoked deterministically, before any retirement: B1's Intervene kills the
        //   exact root and observes its exit. The connection's loss and the member's exit are reported as two distinct
        //   kinds, neither with a closure scope, and the next effect ends by the connection's loss: CompletionUnknown,
        //   its EndedByLoss naming the ControlDisconnected, never the MemberExited.
        [Fact]
        public void BrowserSessions_ReportsControlLossAndMemberExitAsDistinctKinds_WhenB1KillsTheRootBeforeRetirement()
        {
            using (var pair = new BrowserSessionsWithOwnedProcesses())
            {
                SessionAnswer established = Established(pair);
                ProcessRef root = Assert.Single(established.Members);
                InterveneResult killed = pair.Owned.Control.Intervene(new InterveneRequest(root, InterventionKind.Kill, pair.Cut(Budget)), CancellationToken.None);
                Assert.Equal(InterventionStatus.Observed, killed.Status);
                DateTime deadline = DateTime.UtcNow + BrowserSessionsWithOwnedProcesses.Watchdog;
                BrowserBoundaryReading boundary = Boundary(pair);
                while (!boundary.Losses.Any(loss => loss.Kind == BrowserLossKind.ControlDisconnected) || !boundary.Losses.Any(loss => loss.Kind == BrowserLossKind.MemberExited))
                {
                    Assert.True(DateTime.UtcNow < deadline, "the control loss and the member exit were not both reported");
                    Thread.Sleep(50);
                    boundary = Boundary(pair);
                }
                BrowserLoss disconnect = Assert.Single(boundary.Losses, loss => loss.Kind == BrowserLossKind.ControlDisconnected);
                BrowserLoss exit = Assert.Single(boundary.Losses, loss => loss.Kind == BrowserLossKind.MemberExited);
                Assert.NotEqual(disconnect.Sequence, exit.Sequence);
                Assert.True(Same(root, exit.Participant));
                Assert.Equal(ClosureScope.None, disconnect.ClosureScope);
                Assert.Equal(ClosureScope.None, exit.ClosureScope);
                EffectFacts after = pair.Browser.Effects.Perform(new PerformRequest(established.Session, CommandIntent.EnterText, "#name", "bob", ImmutableArray<string>.Empty, pair.Attempt("type-2"), TimeSpan.FromMilliseconds(100), pair.Cut(Budget)), CancellationToken.None);
                Assert.Equal(EffectStatus.CompletionUnknown, after.Status);
                Assert.Equal(disconnect.Sequence, after.EndedByLoss);
            }
        }

        // [Constraint] F2(b) settled at the join: a RetireBrowser whose caller had already lapsed answers Expired, yet
        //   B1's cleanup request it made still stops the browser: the root's exit is observed with no further call, and
        //   a later re-drive answers Retired.
        [Fact]
        public void BrowserSessions_HasB1StopTheBrowser_WhenTheRetiringCallerHadAlreadyLapsed()
        {
            using (var pair = new BrowserSessionsWithOwnedProcesses())
            {
                SessionAnswer established = Established(pair);
                ProcessRef root = Assert.Single(established.Members);
                BrowserRetireAnswer lapsed = pair.Browser.Sessions.RetireBrowser(new RetireBrowserRequest(pair.Binding, pair.Scope, pair.Cut(TimeSpan.Zero)), CancellationToken.None);
                Assert.Equal(BrowserRetireStatus.Expired, lapsed.Status);
                Assert.True(pair.ObservedExit(root));
                Assert.Equal(BrowserRetireStatus.Retired, pair.RetireUntilSettled().Status);
            }
        }
    }
}
