//◆ Checks actual contained-browser retirement and separately observed control/member loss.
//◆ Best-known arts: real-owner integration; causal process intervention.
//◇ Minimal sufficiency: One owned root proves native retirement without a full runner course.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Xunit;

namespace Mega.Tests.CooperationGuarantees
{
    //◆ each case holds its own exact handle to the B1 root before the retirement boundary, so the real host
    //◆  observer establishes the exit after B1 releases its pin. Retirement accepts either outcome of B1's kill racing
    //◆  the provider's own connection cut; the control loss is provoked deterministically only through B1's
    //◆  Intervene, before any retirement; no death is scripted.
    [Collection("Mega real Chrome provider")]
    public sealed class ContainedBrowserRetirementAndLossCooperationTest
    {
        private static readonly TimeSpan Budget = ContainedBrowserParticipants.Budget;
        private static readonly FrameBounds Bounds = new FrameBounds(10000000, 800, 600, TimeSpan.FromMilliseconds(200), 60);

        //◇ a page whose input logs each change to the console, so a typed effect yields a console fact
        //◇  inside its own operation's span.
        private static string FormPage()
        {
            const string html = "<input id='name' oninput=\"console.log('mega-coop-typed')\">";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        private static bool Same(ProcessRef expected, ProcessRef actual)
        {
            return actual != null && expected.Pid == actual.Pid && expected.StartTime == actual.StartTime;
        }

        //◆ establishes one session and holds its B1 root before anything else happens to it.
        private static SessionAnswer Established(ContainedBrowserParticipants participants, out ProcessRef root)
        {
            SessionAnswer answer = participants.Browser.Sessions.EstablishSession(new EstablishSessionRequest(participants.Binding, participants.Scope, FormPage(), participants.Attempt("establish"), participants.Cut(Budget)), CancellationToken.None);
            Assert.True(answer.Status == SessionStatus.Established, EstablishmentFacts(answer));
            root = Assert.Single(answer.Members);
            participants.HoldRoot(root);
            return answer;
        }

        //◆ the receipt's own actual code and reason for a non-Established answer, so a failed establishment
        //◆  names its cause instead of only its status; cheap and test-side, reading fields this answer already
        //◆  carries (SessionAnswer.ProviderCode/Refusal/BudgetExpired), never a new provider disclosure.
        private static string EstablishmentFacts(SessionAnswer answer)
        {
            return answer == null ? "session establishment answer is unestablished" :
                "session establishment answered " + answer.Status
                + "; providerCode=" + (answer.ProviderCode ?? "none")
                + "; refusal=" + answer.Refusal
                + "; budgetExpired=" + answer.BudgetExpired;
        }

        private static BrowserBoundaryReading Boundary(ContainedBrowserParticipants participants)
        {
            BrowserBoundaryReading reading = participants.Browser.Sessions.ReadBoundary(new ReadBoundaryRequest(participants.Binding, 0, participants.Cut(Budget)), CancellationToken.None);
            Assert.Equal(BoundaryReadingStatus.Read, reading.Status);
            return reading;
        }

        //◆ the healthy cooperation: session, effect, read and frame over B1's contained root; EndSession ends it;
        //◆  RetireBrowser answers Retired only once B1 retired the whole scope, so the real host observer's first
        //◆  reading after that answer already finds the root exited, with no wait; the exit is reported once, with
        //◆  Execution scope. A ControlDisconnected may appear, at most once, with Execution scope, named by no
        //◆  operation's EndedByLoss. No PageClosed is invented.
        //◇ B1's kill and the provider's own cut race by design, so the case accepts a ControlDisconnected or none.
        [Fact]
        public void ContainedBrowser_RetiresWholly_AndReportsTheRootExitOnce_AfterARealSession()
        {
            new ContainedBrowserParticipants().Run(participants =>
            {
                var sink = new RecordingFrameSink();
                Assert.Equal(FrameControlStatus.Started, participants.Browser.Frames.StartFrames(new StartFramesRequest(participants.Binding, Bounds, participants.Cut(Budget)), sink, CancellationToken.None).Status);
                ProcessRef root;
                SessionAnswer established = Established(participants, out root);
                Assert.Equal(CaptureAttachment.Attached, established.Capture);
                EffectFacts typed = participants.Browser.Effects.Perform(new PerformRequest(established.Session, CommandIntent.EnterText, "#name", "alice", ImmutableArray<string>.Empty, participants.Attempt("type-1"), TimeSpan.FromMilliseconds(100), participants.Cut(Budget), BrowserReadSelection.None), CancellationToken.None);
                Assert.Equal(EffectStatus.Concluded, typed.Status);
                Assert.Equal(ObjectiveResultKind.Succeeded, typed.Conclusion);
                //◆ the typed line's own console output is an asynchronous session observation, read through the
                //◆  public execution-scoped order with its own receipt time, and is deliberately absent from this
                //◆  command's answer. The original assertion is kept whole, at that home.
                Assert.DoesNotContain(typed.Diagnostics, entry => entry.Kind == "console.log");
                SessionDiagnosticsReading logged = participants.Browser.Sessions.ReadSessionDiagnostics(
                    new ReadSessionDiagnosticsRequest(participants.Binding, 0, participants.Cut(Budget)), CancellationToken.None);
                Assert.Equal(SessionDiagnosticsReadingStatus.Read, logged.Status);
                Assert.Contains(logged.Events, each => each.Kind == "console.log" && each.Message == "mega-coop-typed"
                    && each.Observed != null && each.Session != null && each.Sequence > 0);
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
            });
        }

        //◆ the control loss provoked deterministically, before any retirement: B1's Intervene kills the
        //◆  exact root and observes its exit. The connection's loss and the member's exit are reported as two distinct
        //◆  kinds, neither with a closure scope, and the next effect ends by the connection's loss: CompletionUnknown,
        //◆  its EndedByLoss naming the ControlDisconnected, never the MemberExited.
        [Fact]
        public void ContainedBrowser_ReportsControlLossAndMemberExitAsDistinctKinds_WhenB1KillsTheRootBeforeRetirement()
        {
            new ContainedBrowserParticipants().Run(participants =>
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
            });
        }

        //◆ Across the owners, a RetireBrowser whose caller had already lapsed answers Expired, yet the B1
        //◆  cleanup request it made still stops the browser: the root's exit is observed for real with no further call.
        //◆  Its exact profile must also disappear autonomously beneath the reachable parent, preserving a sibling and
        //◆  evidence sentinel, before a later root reading or fixture teardown can help it.
        [Fact]
        public void ContainedBrowser_IsStoppedByB1_WhenTheRetiringCallerHadAlreadyLapsed()
        {
            new ContainedBrowserParticipants().Run(participants =>
            {
                ProcessRef root;
                Established(participants, out root);
                //◇ Snapshot the actual child from the arrangement's unique parent, without a private name
                //◇  pattern or locator port; establish absence before any subsequent browser retirement call.
                string profile = Assert.Single(Directory.GetDirectories(participants.Profiles));
                string sibling = Path.Combine(participants.Profiles, "sibling-sentinel");
                Directory.CreateDirectory(sibling);
                string siblingFile = Path.Combine(sibling, "past-profile.txt");
                File.WriteAllText(siblingFile, "past profile sentinel");
                string evidence = Path.Combine(participants.Profiles, "accepted-input-sentinel.txt");
                File.WriteAllText(evidence, "accepted input sentinel");
                BrowserRetireAnswer lapsed = participants.Browser.Sessions.RetireBrowser(new RetireBrowserRequest(participants.Binding, participants.Scope, participants.Cut(TimeSpan.Zero)), CancellationToken.None);
                Assert.Equal(BrowserRetireStatus.Expired, lapsed.Status);
                Assert.True(participants.ObservedExit(root));
                DateTime deadline = DateTime.UtcNow + ContainedBrowserParticipants.Watchdog;
                while (!ProfileAbsentBelowReachableParent(profile, participants.Profiles))
                {
                    Assert.True(DateTime.UtcNow < deadline, "the exact profile did not disappear without another retirement call");
                    Thread.Sleep(50);
                }
                Assert.Equal("past profile sentinel", File.ReadAllText(siblingFile));
                Assert.Equal("accepted input sentinel", File.ReadAllText(evidence));
                BrowserRetireAnswer joined = participants.Browser.Retirement.Retire(participants.Cut(Budget), CancellationToken.None);
                Assert.Equal(BrowserRetireStatus.Retired, joined.Status);
                BrowserProfileCleanup removed = Assert.Single(joined.Profiles);
                Assert.Equal(Path.GetFileName(profile), removed.LeafId);
                Assert.Equal(BrowserProfileCleanupStatus.Removed, removed.Status);
            });
        }

        private static bool ProfileAbsentBelowReachableParent(string profile, string parent)
        {
            try { File.GetAttributes(profile); return false; }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
            FileAttributes attributes = File.GetAttributes(parent);
            Assert.True((attributes & FileAttributes.Directory) != 0 && (attributes & FileAttributes.ReparsePoint) == 0);
            Directory.GetFileSystemEntries(parent);
            return true;
        }
    }
}
