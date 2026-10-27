// ◆ Cooperation: a browser contained by B1 is retired wholly and its losses are reported once each, across the three
//   real contributing owners (BrowserSessions, Controls_OwnedProcesses, Observes_HostMachine). One real pinned Chrome
//   per case, launched by B1 into the scope's OwnedJob, with real exit observation. Native-slot runs only, and only
//   once B1's containment mechanism has landed: before it, B1 refuses OwnedJob as Unsupported and no case can
//   establish a session. Rehomed from the prepared, never-run Pair afe9626 (Root's root-main-incident decision).
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Xunit;

namespace Mega.Tests.CooperationGuarantees
{
    // [Constraint] each case holds its own exact handle to the B1 root before the retirement boundary, so the real host
    //   observer establishes the exit after B1 releases its pin. Retirement accepts either outcome of B1's kill racing
    //   the provider's own connection cut; the control loss is provoked deterministically only through B1's
    //   Intervene, before any retirement; no death is scripted.
    public sealed class ContainedBrowserRetirementAndLossCooperationTest
    {
        private static readonly TimeSpan Budget = ContainedBrowserParticipants.Budget;
        private static readonly FrameBounds Bounds = new FrameBounds(10000000, 800, 600, TimeSpan.FromMilliseconds(200));

        // [Constraint] a page whose input logs each change to the console, so a typed effect yields a console fact
        //   inside its own operation's span.
        private static string FormPage()
        {
            const string html = "<input id='name' oninput=\"console.log('mega-coop-typed')\">";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        private static bool Same(ProcessRef expected, ProcessRef actual)
        {
            return actual != null && expected.Pid == actual.Pid && expected.StartTime == actual.StartTime;
        }

        // [Constraint] establishes one session and holds its B1 root before anything else happens to it.
        private static SessionAnswer Established(ContainedBrowserParticipants participants, out ProcessRef root)
        {
            SessionAnswer answer = participants.Browser.Sessions.EstablishSession(new EstablishSessionRequest(participants.Binding, participants.Scope, FormPage(), participants.Attempt("establish"), participants.Cut(Budget)), CancellationToken.None);
            Assert.Equal(SessionStatus.Established, answer.Status);
            root = Assert.Single(answer.Members);
            participants.HoldRoot(root);
            return answer;
        }

        private static BrowserBoundaryReading Boundary(ContainedBrowserParticipants participants)
        {
            BrowserBoundaryReading reading = participants.Browser.Sessions.ReadBoundary(new ReadBoundaryRequest(participants.Binding, 0, participants.Cut(Budget)), CancellationToken.None);
            Assert.Equal(BoundaryReadingStatus.Read, reading.Status);
            return reading;
        }

        // [Constraint] the healthy cooperation: session, effect, read and frame over B1's contained root; EndSession
        //   ends it; RetireBrowser answers Retired only once B1 retired the whole scope (Root's contained-retirement
        //   conjunction), so the real host observer's first reading after that answer already finds the root exited,
        //   with no wait; the exit is reported once, with Execution scope. B1's kill and the provider's own cut race
        //   by design: a ControlDisconnected may appear, at most once, with Execution scope, named by no operation's
        //   EndedByLoss. No PageClosed is invented.
        [Fact]
        public void ContainedBrowser_RetiresWholly_AndReportsTheRootExitOnce_AfterARealSession()
        {
            using (var participants = new ContainedBrowserParticipants())
            {
                var sink = new RecordingFrameSink();
                Assert.Equal(FrameControlStatus.Started, participants.Browser.Frames.StartFrames(new StartFramesRequest(participants.Binding, Bounds, participants.Cut(Budget)), sink, CancellationToken.None).Status);
                ProcessRef root;
                SessionAnswer established = Established(participants, out root);
                Assert.Equal(CaptureAttachment.Attached, established.Capture);
                EffectFacts typed = participants.Browser.Effects.Perform(new PerformRequest(established.Session, CommandIntent.EnterText, "#name", "alice", ImmutableArray<string>.Empty, participants.Attempt("type-1"), TimeSpan.FromMilliseconds(100), participants.Cut(Budget), BrowserReadSelection.None), CancellationToken.None);
                Assert.Equal(EffectStatus.Concluded, typed.Status);
                Assert.Equal(ObjectiveResultKind.Succeeded, typed.Conclusion);
                Assert.Contains(typed.Diagnostics, entry => entry.Kind == "console.log" && entry.Message == "mega-coop-typed");
                EffectFacts read = participants.Browser.Effects.Perform(new PerformRequest(established.Session, CommandIntent.VerifyProperty, "#name", null, ImmutableArray.Create("alice"), null, TimeSpan.FromMilliseconds(100), participants.Cut(Budget), new BrowserReadSelection(BrowserReadKind.ControlValue, null, null, ImmutableArray<string>.Empty)), CancellationToken.None);
                Assert.Equal(EffectStatus.Concluded, read.Status);
                Assert.Equal(ObjectiveResultKind.Succeeded, read.Conclusion);
                FrameOffer frame = sink.AwaitFrame(established.Session);
                Assert.Equal(0xFF, frame.Jpeg[0]);
                Assert.Equal(0xD8, frame.Jpeg[1]);
                SessionEndAnswer ended = participants.Browser.Sessions.EndSession(new EndSessionRequest(established.Session, "#sign-out", participants.Attempt("end-1"), participants.Cut(Budget)), CancellationToken.None);
                Assert.Equal(SessionEndStatus.Ended, ended.Status);
                BrowserRetireAnswer retired = participants.RetireUntilSettled();
                Assert.Equal(BrowserRetireStatus.Retired, retired.Status);
                Assert.Empty(retired.StillOwned);
                Assert.Equal(0, retired.PageUsesActing);
                Assert.Equal(0, retired.OutstandingOperations);
                Assert.True(participants.ExitedAtFirstReading(root), "the root was not yet observed exited when RetireBrowser answered Retired");
                BrowserBoundaryReading boundary = Boundary(participants);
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
        public void ContainedBrowser_ReportsControlLossAndMemberExitAsDistinctKinds_WhenB1KillsTheRootBeforeRetirement()
        {
            using (var participants = new ContainedBrowserParticipants())
            {
                ProcessRef root;
                SessionAnswer established = Established(participants, out root);
                InterveneResult killed = participants.Owned.Control.Intervene(new InterveneRequest(root, InterventionKind.Kill, participants.Cut(Budget)), CancellationToken.None);
                Assert.Equal(InterventionStatus.Observed, killed.Status);
                DateTime deadline = DateTime.UtcNow + ContainedBrowserParticipants.Watchdog;
                BrowserBoundaryReading boundary = Boundary(participants);
                while (!boundary.Losses.Any(loss => loss.Kind == BrowserLossKind.ControlDisconnected) || !boundary.Losses.Any(loss => loss.Kind == BrowserLossKind.MemberExited))
                {
                    Assert.True(DateTime.UtcNow < deadline, "the control loss and the member exit were not both reported");
                    Thread.Sleep(50);
                    boundary = Boundary(participants);
                }
                BrowserLoss disconnect = Assert.Single(boundary.Losses, loss => loss.Kind == BrowserLossKind.ControlDisconnected);
                BrowserLoss exit = Assert.Single(boundary.Losses, loss => loss.Kind == BrowserLossKind.MemberExited);
                Assert.NotEqual(disconnect.Sequence, exit.Sequence);
                Assert.True(Same(root, exit.Participant));
                Assert.Equal(ClosureScope.None, disconnect.ClosureScope);
                Assert.Equal(ClosureScope.None, exit.ClosureScope);
                EffectFacts after = participants.Browser.Effects.Perform(new PerformRequest(established.Session, CommandIntent.EnterText, "#name", "bob", ImmutableArray<string>.Empty, participants.Attempt("type-2"), TimeSpan.FromMilliseconds(100), participants.Cut(Budget), BrowserReadSelection.None), CancellationToken.None);
                Assert.Equal(EffectStatus.CompletionUnknown, after.Status);
                Assert.Equal(disconnect.Sequence, after.EndedByLoss);
            }
        }

        // [Constraint] F2(b) settled across the owners: a RetireBrowser whose caller had already lapsed answers
        //   Expired, yet the B1 cleanup request it made still stops the browser: the root's exit is observed for real
        //   with no further call, and a later re-drive answers Retired.
        [Fact]
        public void ContainedBrowser_IsStoppedByB1_WhenTheRetiringCallerHadAlreadyLapsed()
        {
            using (var participants = new ContainedBrowserParticipants())
            {
                ProcessRef root;
                Established(participants, out root);
                BrowserRetireAnswer lapsed = participants.Browser.Sessions.RetireBrowser(new RetireBrowserRequest(participants.Binding, participants.Scope, participants.Cut(TimeSpan.Zero)), CancellationToken.None);
                Assert.Equal(BrowserRetireStatus.Expired, lapsed.Status);
                Assert.True(participants.ObservedExit(root));
                Assert.Equal(BrowserRetireStatus.Retired, participants.RetireUntilSettled().Status);
            }
        }
    }
}
