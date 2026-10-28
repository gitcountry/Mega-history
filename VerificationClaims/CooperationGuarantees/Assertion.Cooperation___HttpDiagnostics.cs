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
                p.Prepare();
                Assert.Equal(RunActivationStatus.Activated, p.Activate().Status);
                Assert.Equal(LineStatus.Passed, p.Line("timeout", 1, CommandIntent.SetOperationTimeout, "", ImmutableArray<string>.Empty, BrowserReadSelection.None, TimeSpan.FromSeconds(60)).Status);
                Assert.Equal(LineStatus.Passed, p.Line("login", 2, CommandIntent.EstablishSession, p.Origin + "/login", ImmutableArray<string>.Empty, BrowserReadSelection.None).Status);
                Assert.Equal(LineStatus.Passed, p.Line("action", 3, CommandIntent.ActivateTarget, "#act", ImmutableArray<string>.Empty, BrowserReadSelection.None).Status);
                var read = new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty);
                Assert.Equal(LineStatus.Passed, p.Line("wait-ready", 4, CommandIntent.WaitCondition, "#ready", ImmutableArray.Create("ready"), read).Status);
                Assert.Equal(LineStatus.Passed, p.Line("logout", 5, CommandIntent.EndSession, "Logout", ImmutableArray<string>.Empty, BrowserReadSelection.None).Status);
                ReadExecutionResult persisted = p.Record.Read.ReadExecution(new ReadExecutionRequest(p.Binding, 0, "", p.Cut()), CancellationToken.None);
                Assert.Equal(ReadExecutionStatus.Found, persisted.Status);
                List<ResultDiagnostic> original = Diagnostics(persisted.Snapshot.Commands);
                AssertFacts(original, p.Origin);
                Assert.Equal(TerminalOutcome.Succeeded, p.EndAndRelease().Outcome); // HTTP metadata elects nothing.
                Assert.Contains(p.Kick.Kicked, binding => binding.ExecutionId == p.Binding.ExecutionId);
                // Public dispatch is the later-writer caller; Recovery is never invoked directly by the test.
                DispatchSummary dispatched = p.Obligations.Dispatch.RunDispatch(new RunDispatchRequest(p.Storage, TimeSpan.Zero, TimeSpan.FromMilliseconds(100), TimeSpan.FromSeconds(30), p.Binding), CancellationToken.None);
                Assert.Equal(DispatchExit.Idle, dispatched.Exit);
                Assert.Equal(0, dispatched.StillPending);
                FoundationAnswer published = p.Publication.Read.ReadFoundation(new ReadPublicationRequest(p.Binding, p.Cut()), CancellationToken.None);
                Assert.Equal(PublicationReadStatus.Found, published.Status);
                string copy = p.CopyPublication();
                var reopened = SealedReviewBundlesBox.Create(new SealedReviewBundlesOptions(copy, TimeProvider.System), p.Inventory.Read, p.Writer.WriteTail);
                FoundationAnswer reloaded = reopened.Read.ReadFoundation(new ReadPublicationRequest(p.Binding, p.Cut()), CancellationToken.None);
                Assert.Equal(PublicationReadStatus.Found, reloaded.Status);
                Assert.Equal(published.Foundation.SourceManifestDigest, reloaded.Foundation.SourceManifestDigest);
                List<ResultDiagnostic> copied = Diagnostics(ImmutableArray.CreateRange(reloaded.Foundation.Timeline.Where(item => item != null && item.Command != null).Select(item => item.Command)));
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
                File.WriteAllLines(Path.Combine(p.Root, "native-http-context.txt"), new[] { p.Storage.Identity, p.Binding.ExecutionId, p.Binding.ActivationId, copy, p.Origin });
                Console.WriteLine("native HTTP retained context=" + Path.Combine(p.Root, "native-http-context.txt"));
                // JSON export and strict endpoint queries belong to the separate CI adapter proof; final tail stays
                //   unknown. This test proves neither independent worker startup nor a Jenkins/product entry run.
            }
            catch (Exception found) { failure = found; }
            finally { failure = SessionLineParticipants.Combine(failure, p.Cleanup()); }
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
            // The omitted tail crosses char-block surrogate boundaries; the existing UTF8 omission meaning stays
            //   exact without allocating that whole tail merely to count it.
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
