// ◆ Real HTTP server-error observations through public live control, durable history, seal/publication and a
//   copied/reloaded foundation. Native-slot only; worker dispatch is composed in this test process, not launched.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Xunit;

namespace Mega.Tests.CooperationGuarantees
{
    public sealed class HttpDiagnosticsCooperationTest
    {
        [Fact]
        public void ActualServerErrors_SurviveLiveControlAndCopiedPublication_WhileConsoleSpoofsStayConsole()
        {
            var p = new HttpDiagnosticParticipants();
            Exception failure = null;
            try
            {
                p.Progress("prepare: begin");
                p.Prepare();
                p.Progress("prepare: returned");
                Assert.Equal(RunActivationStatus.Activated, p.Activate().Status);
                Assert.Equal(PublicationReadStatus.Absent, BoundedCooperationReads.Publication(p.Publication.Read,
                    new ReadPublicationRequest(p.Binding, p.PublicationWork, null, p.Cut())).Status);
                p.Progress("activation: returned; initial public publication read Absent");
                Assert.Equal(LineStatus.Passed, p.Line("timeout", 1, CommandIntent.SetOperationTimeout, "", ImmutableArray<string>.Empty, BrowserReadSelection.None, TimeSpan.FromSeconds(60)).Status);
                p.Progress("line: timeout returned Passed");
                Assert.Equal(LineStatus.Passed, p.Line("login", 2, CommandIntent.EstablishSession, p.Origin + "/login", ImmutableArray<string>.Empty, BrowserReadSelection.None).Status);
                p.Progress("line: login returned Passed");
                Assert.Equal(LineStatus.Passed, p.Line("action", 3, CommandIntent.ActivateTarget, "#act", ImmutableArray<string>.Empty, BrowserReadSelection.None).Status);
                p.Progress("line: action returned Passed");
                var read = new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty);
                Assert.Equal(LineStatus.Passed, p.Line("wait-ready", 4, CommandIntent.WaitCondition, "#ready", ImmutableArray.Create("ready"), read).Status);
                p.Progress("line: wait-ready returned Passed");
                Assert.Equal(LineStatus.Passed, p.Line("logout", 5, CommandIntent.EndSession, "Logout", ImmutableArray<string>.Empty, BrowserReadSelection.None).Status);
                p.Progress("line: logout returned Passed");
                // [Constraint] Keep only this case's diagnostic observations while streaming the five command rows at
                //   one pin. Missing observations/arrays retain their existing meaning; no whole-history mirror is
                //   constructed.
                var original = new List<ResultDiagnostic>();
                int commandCount = 0;
                ReadExecutionResult persisted = BoundedCooperationReads.History(p.Record.Read,
                    new ReadExecutionRequest(p.Binding, null, ExecutionReadSelection.ForCommands(),
                        new ExecutionReadPageBudget(1, 4L * 1024 * 1024), new ExecutionReadWorkBudget(4L * 1024 * 1024, 16), null, p.Cut()), page =>
                    {
                        Assert.NotNull(page.Commands);
                        Assert.False(page.Commands.Items.IsDefault);
                        commandCount += page.Commands.Items.Length;
                        Assert.True(commandCount <= 5, "HTTP case acquired an unsubmitted command");
                        original.AddRange(Diagnostics(page.Commands.Items));
                    });
                Assert.Equal(ReadExecutionStatus.Ready, persisted.Status);
                Assert.Equal(5, commandCount);
                AssertFacts(original, p.Origin);
                p.Progress("history: Ready; initial diagnostic oracles passed");
                // [Constraint] HTTP metadata elects nothing.
                Assert.Equal(TerminalOutcome.Succeeded, p.EndAndRelease().Outcome);
                Assert.Contains(p.Kick.Kicked, binding => binding.ExecutionId == p.Binding.ExecutionId);
                p.Progress("end-and-release: Succeeded; returned and live retired");
                // [Constraint] Public dispatch is the later-writer caller; Recovery is never invoked directly by the
                //   test.
                p.Progress("dispatch: begin; separate test watchdog60s (not a product deadline)");
                DispatchSummary dispatched;
                using (var watchdog = new CancellationTokenSource(TimeSpan.FromSeconds(60)))
                    dispatched = p.Obligations.Dispatch.RunDispatch(new RunDispatchRequest(p.Storage, TimeSpan.Zero, TimeSpan.FromMilliseconds(100), TimeSpan.FromSeconds(30), p.Binding), watchdog.Token);
                p.Progress("dispatch: returned " + dispatched.Exit + "; last sweep pending=" + (dispatched.LastSweepPending.HasValue ? dispatched.LastSweepPending.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "unknown"));
                Assert.Equal(DispatchExit.Idle, dispatched.Exit);
                Assert.Equal<long?>(0L, dispatched.LastSweepPending);
                FoundationAnswer published = BoundedCooperationReads.Foundation(p.Publication.Read,
                    new ReadPublicationRequest(p.Binding, p.PublicationWork, null, p.Cut()));
                Assert.Equal(PublicationReadStatus.Found, published.Status);
                Assert.NotNull(published.Header);
                Assert.NotNull(published.Header.Source);
                p.Progress("publication: Found");
                string copy = p.CopyPublication();
                var reopened = SealedReviewBundlesBox.Create(p.PublicationOptions(copy), p.Inventory.Read, p.Writer.WriteTail);
                FoundationAnswer reloaded = BoundedCooperationReads.Foundation(reopened.Read,
                    new ReadPublicationRequest(p.Binding, p.PublicationWork, null, p.Cut()));
                Assert.Equal(PublicationReadStatus.Found, reloaded.Status);
                Assert.NotNull(reloaded.Header);
                Assert.NotNull(reloaded.Header.Source);
                Assert.Equal(published.Header.Source.ManifestDigest, reloaded.Header.Source.ManifestDigest);
                Assert.Equal(published.Header.Counts.Timeline, reloaded.Header.Counts.Timeline);
                Assert.True(reloaded.Header.Counts.Timeline.HasValue);
                var copied = new List<ResultDiagnostic>();
                long timelineCount = 0;
                PublicationPageAnswer copiedRows = BoundedCooperationReads.PublicationTimeline(reopened.Read,
                    new ReadPublicationPageRequest(p.Binding, reloaded.Header.Publication, PublishedReviewList.Timeline,
                        0, p.PublicationPage, p.PublicationWork, null, p.Cut()), page =>
                    {
                        timelineCount = checked(timelineCount + page.Timeline.Length);
                        Assert.True(timelineCount <= reloaded.Header.Counts.Timeline.Value);
                        foreach (TimelineEntry entry in page.Timeline)
                            if (entry != null && entry.Command != null)
                                copied.AddRange(Diagnostics(ImmutableArray.Create(entry.Command)));
                    });
                Assert.Equal(PublicationPageStatus.Page, copiedRows.Status);
                Assert.Equal(reloaded.Header.Counts.Timeline.Value, timelineCount);
                AssertFacts(copied, p.Origin);
                Assert.Equal(original.Count, copied.Count);
                for (int at = 0; at < original.Count; at++)
                {
                    Assert.Equal(original[at].Kind, copied[at].Kind); Assert.Equal(original[at].Message, copied[at].Message);
                    Assert.Equal(original[at].OmittedBytes, copied[at].OmittedBytes);
                    Assert.Equal(original[at].Observed == null, copied[at].Observed == null);
                    if (original[at].Observed != null)
                    {
                        Assert.Equal(original[at].Observed.ClockDomain, copied[at].Observed.ClockDomain);
                        Assert.Equal(original[at].Observed.ReceiptTick, copied[at].Observed.ReceiptTick);
                        Assert.Equal(original[at].Observed.Precision, copied[at].Observed.Precision);
                    }
                }
                p.Progress("copy-reload: Found; all original facts and observation metadata equal");
                File.WriteAllLines(Path.Combine(p.Root, "native-http-context.txt"), new[] { p.Storage.Identity, p.Binding.ExecutionId, p.Binding.ActivationId, copy, p.Origin });
                Console.WriteLine("native HTTP retained context=" + Path.Combine(p.Root, "native-http-context.txt"));
                // [Constraint] JSON export and strict endpoint queries belong to the separate CI adapter proof; final
                //   tail stays unknown. This test proves neither independent worker startup nor a Jenkins/product entry
                //   run.
            }
            catch (Exception found) { failure = found; p.Progress("primary failure before cleanup: " + found); }
            finally
            {
                Exception cleanup = p.Cleanup();
                p.Progress(cleanup == null ? "cleanup: completed without error" : "cleanup failure after primary: " + cleanup);
                failure = SessionLineParticipants.Combine(failure, cleanup);
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private static List<ResultDiagnostic> Diagnostics(ImmutableArray<CommandFact> commands)
        {
            var entries = new List<ResultDiagnostic>();
            foreach (CommandFact command in commands)
            {
                CommandObservations observations = command.Result == null ? command.Observations : command.Result.Observations;
                if (observations != null && !observations.Diagnostics.IsDefault) foreach (ResultDiagnostic entry in observations.Diagnostics) if (entry != null) entries.Add(entry);
            }
            return entries;
        }

        private static int Status(ResultDiagnostic entry) { using (JsonDocument value = JsonDocument.Parse(entry.Message)) return value.RootElement.GetProperty("status").GetInt32(); }
        private static string Endpoint(ResultDiagnostic entry) { using (JsonDocument value = JsonDocument.Parse(entry.Message)) return value.RootElement.GetProperty("endpoint").GetString(); }

        private static void AssertFacts(List<ResultDiagnostic> entries, string origin)
        {
            List<ResultDiagnostic> responses = entries.Where(entry => entry.Kind == "mega.http.response.v1").ToList();
            Assert.Equal(3, responses.Count);
            Assert.Equal(2, responses.Count(entry => Status(entry) == 500));
            Assert.Contains(responses, entry => Status(entry) == 500 && Endpoint(entry) == origin + "/login");
            Assert.Contains(responses, entry => Status(entry) == 500 && Endpoint(entry) == origin + "/action500");
            ResultDiagnostic longEndpoint = Assert.Single(responses.Where(entry => Status(entry) == 503));
            using (JsonDocument value = JsonDocument.Parse(longEndpoint.Message))
            {
                Assert.False(value.RootElement.GetProperty("endpointComplete").GetBoolean());
                Assert.True(value.RootElement.GetProperty("endpointOmittedBytes").GetInt32() > 0);
            }
            Assert.All(responses, entry => { Assert.Equal(0, entry.OmittedBytes); Assert.NotNull(entry.Observed); Assert.True(entry.Message.Length <= 2048); Assert.True(entry.Message.All(c => c < 128)); Assert.DoesNotContain("must-not-capture", entry.Message); });
            Assert.Contains(entries, entry => entry.Kind == "console.log" && entry.Message == "literal console 500");
            // [Constraint] The omitted tail crosses char-block surrogate boundaries; the existing UTF8 omission meaning
            //   stays exact without allocating that whole tail merely to count it.
            Assert.Contains(entries, entry => entry.Kind == "console.log" && entry.Message == new string('x', 2048) && entry.OmittedBytes == 8001);
            Assert.Contains(entries, entry => entry.Kind == "console.log" && entry.Message.Contains("version") && entry.Message.Contains("500"));
            ResultDiagnostic omitted = Assert.Single(entries.Where(entry => entry.Kind == "mega.diagnostics.omitted.v1"));
            using (JsonDocument value = JsonDocument.Parse(omitted.Message))
            {
                Assert.True(value.RootElement.GetProperty("dropped").GetInt64() > 0);
                Assert.Equal("utf16-code-unit-bytes", value.RootElement.GetProperty("byteUnit").GetString());
            }
            Assert.Contains(entries, entry => entry.Kind == "mega.http.collection.v1" && entry.Message.Contains("\"association\":\"idle\""));
            Assert.Contains(entries, entry =>
            {
                if (entry.Kind != "mega.http.collection.v1") return false;
                using (JsonDocument value = JsonDocument.Parse(entry.Message))
                    return value.RootElement.GetProperty("phase").GetString() == "end" && value.RootElement.GetProperty("excludedByStatus").GetInt64() > 0;
            });
        }
    }
}
