// ◆ Real writer and record stores retain exact requested selections for deliberate zero-observation result inputs.
//   This is store cooperation, not a live browser expiry. The unique retained root permits a separately bound public read.
using System;
using System.Linq;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.CooperationGuarantees
{
    public sealed class ReadSelectionRecordCooperationTest
    {
        private static MonotonicCut Cut() { return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30)); }

        private static ObservationTime Observed(long sequence)
        {
            DateTimeOffset utc = DateTimeOffset.UtcNow;
            return new ObservationTime("read-selection-tool-input", false, 0, sequence, Disposition.Observed, utc, utc, TimeShape.Point, TimeSpan.FromTicks(1));
        }

        // [Constraint] Retain exactly one case-owned diagnostic root per invocation, including failed setup/results;
        //   no live resource depends on retention. The run owner removes it after inspection. Authority must release.
        [Fact]
        public void Records_KeepActualSelections_WithIdenticalRawFieldsAndZeroObservationResults()
        {
            string path = Path.Combine(Path.GetTempPath(), "cr-record-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            var root = new StorageRoot(Path.Combine(path, "data"));
            Directory.CreateDirectory(root.Identity);
            SingleExecutionWriterOffer writer = SingleExecutionWriterBox.Create(new SingleExecutionWriterOptions(root, TimeProvider.System));
            ExecutionRecordOffer record = ExecutionRecordBox.Create(new ExecutionRecordOptions(root, TimeProvider.System), writer.WriteTail);
            const string invocation = "read-selection-zero-observation";
            ExecutionBinding binding = record.Activation.BindInvocation(invocation);
            File.WriteAllLines(Path.Combine(path, "record-binding.txt"), new[] { root.Identity, binding.ExecutionId, binding.ActivationId });
            Console.WriteLine("core-read-record-root: " + path);
            AcquireResult acquired = writer.Authority.Acquire(new AcquireRequest(binding, "cooperation-owner", GrantPurpose.Live, Cut()), CancellationToken.None);
            Assert.Equal(AcquireStatus.Acquired, acquired.Status);
            Exception failure = null;
            ReleaseResult released = null;
            try
            {
                var activation = new ActivateRequest(acquired.Grant, invocation, new ExternalReferences("read-selection", "zero-observation", "attempt"),
                    new LifecycleSettings(TimeSpan.FromMinutes(20), false, 4, false), new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, null, null, InvalidSettingsReason.None),
                    new DeadlineCoordinates(0, "read-selection-tool-input", TimeSpan.FromMinutes(20)), Observed(1), Cut());
                Assert.Equal(ActivateStatus.Accepted, record.Activation.Activate(activation, CancellationToken.None).Status);
                var choices = new[] {
                    new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty),
                    new BrowserReadSelection(BrowserReadKind.Visibility, null, null, ImmutableArray<string>.Empty),
                    new BrowserReadSelection(BrowserReadKind.TableRow, "Lookup", "", ImmutableArray.Create("Second", "First")), BrowserReadSelection.None };
                for (int i = 0; i < choices.Length; i++)
                {
                    BrowserReadSelection read = choices[i];
                    CommandIntent intent = read.Kind == BrowserReadKind.TableRow ? CommandIntent.VerifyCollection : read.Kind == BrowserReadKind.None ? CommandIntent.ResetOperationTimeout : CommandIntent.WaitCondition;
                    WaitIntent wait = intent == CommandIntent.WaitCondition ? WaitIntent.Verification : WaitIntent.NotAWait;
                    ImmutableArray<string> payload = read.Kind == BrowserReadKind.TextContent
                        ? ImmutableArray.Create("browser-read/v1", "1", null, null, "0", "same qualifier", "1", "expected")
                        : read.Kind == BrowserReadKind.Visibility ? ImmutableArray.Create("browser-read/v1", "3", null, null, "0", "same qualifier", "0")
                        : read.Kind == BrowserReadKind.TableRow ? ImmutableArray.Create("browser-read/v1", "4", "Lookup", "", "2", "Second", "First", "same qualifier", "2", "2", "1")
                        : ImmutableArray.Create("");
                    var meaning = new ProtectedCommandMeaning("line-" + i.ToString(CultureInfo.InvariantCulture), i + 1, intent,
                        "same command", "#same-target", "g", "s", ValueDigest.Of(payload), wait,
                        "p", ImmutableArray.Create("same", "raw", "fields"), "", TimeSpan.FromSeconds(1), "default", read);
                    AdmitResult admitted = record.History.AdmitCommand(new AdmitRequest(acquired.Grant, meaning, Observed(2), Cut()), CancellationToken.None);
                    Assert.Equal(AdmitStatus.Accepted, admitted.Status);
                    var observations = new CommandObservations("expired-before-observation", ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty,
                        DiagnosticsCollection.NotCollected, ImmutableArray<ResultPoll>.Empty, null, null, false, false, TimeSpan.FromSeconds(1), Observed(10000002));
                    ObjectiveResultKind outcome = intent == CommandIntent.WaitCondition ? ObjectiveResultKind.WaitExpired : read.Kind == BrowserReadKind.None ? ObjectiveResultKind.Succeeded : ObjectiveResultKind.Failed;
                    ResultAnswer result = record.History.RecordCommandResult(new ResultRequest(acquired.Grant, admitted.Admission.Reference, null,
                        new ObjectiveResult(outcome, observations), Cut()), CancellationToken.None);
                    Assert.Equal(ResultStatus.Accepted, result.Status);
                }
                ReadExecutionResult found = record.Read.ReadExecution(new ReadExecutionRequest(binding, 0, "", Cut()), CancellationToken.None);
                Assert.Equal(ReadExecutionStatus.Found, found.Status);
                Assert.Equal(choices.Length, found.Snapshot.Commands.Length);
                for (int i = 0; i < choices.Length; i++)
                {
                    CommandFact fact = found.Snapshot.Commands[i];
                    Assert.Equal(choices[i].Kind, fact.Admission.Meaning.ReadSelection.Kind);
                    Assert.Equal(choices[i].KeyColumn, fact.Admission.Meaning.ReadSelection.KeyColumn);
                    Assert.Equal(choices[i].RowKey, fact.Admission.Meaning.ReadSelection.RowKey);
                    Assert.Equal(choices[i].Columns.ToArray(), fact.Admission.Meaning.ReadSelection.Columns.ToArray());
                    Assert.Equal(new[] { "same", "raw", "fields" }, fact.Admission.Meaning.OriginalFields);
                    Assert.Empty(fact.Result.Observations.Details);
                    Assert.Empty(fact.Result.Observations.Polls);
                    Assert.False(fact.Result.Observations.CompletionObserved);
                }
                Assert.NotEqual(found.Snapshot.Commands[0].Admission.Meaning.ProtectedInputDigest, found.Snapshot.Commands[1].Admission.Meaning.ProtectedInputDigest);
            }
            catch (Exception primary) { failure = primary; }
            finally
            {
                try { released = writer.Authority.Release(new ReleaseRequest(acquired.Grant, Cut()), CancellationToken.None); }
                catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("record fixture and authority release failed", failure, cleanup); }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
            Assert.Equal(AuthorityReleaseStatus.Released, released.Status);
            Assert.Equal(0, released.Acting);
        }
    }
}
