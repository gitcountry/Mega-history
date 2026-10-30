// ◆ Real writer and record stores retain exact requested selections for deliberate zero-observation result inputs. This
//   is store cooperation, not a live browser expiry. The unique retained root permits a separately bound public read.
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
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.CooperationGuarantees
{
    public sealed class ReadSelectionRecordCooperationTest
    {
        private static MonotonicCut Cut() { return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30)); }

        [Fact]
        public void RecordCase_RecoversTheRealInstalledGrantAfterItsLostReply_WithoutLosingTheOriginalFailure()
        {
            var clock = new InstalledTenureLapseClock();
            var owner = new ReadSelectionRecordCase(clock);
            var primary = new InvalidOperationException("author-selected assertion after actual elapsed-first lost reply");
            Exception failure = null;
            try
            {
                owner.Prepare();
                clock.Installed = () =>
                {
                    ReadAuthorityResult known = owner.Writer.Read.ReadAuthority(new ReadAuthorityRequest(owner.Binding, null,
                        new MonotonicCut(clock.Stamp, TimeSpan.FromSeconds(30))), CancellationToken.None);
                    return known.Status == AuthorityReadStatus.Found && known.Standing == AuthorityStanding.Valid && known.Epoch == 1;
                };
                clock.Arm();
                AcquireResult reply = owner.Acquire();
                Assert.Equal(AcquireStatus.Expired, reply.Status);
                Assert.Null(reply.Grant);
                Assert.Equal(1, clock.Lapses);
                throw primary;
            }
            catch (Exception found) { failure = found; }
            finally
            {
                clock.Disarm();
                failure = ReadSelectionRecordCase.Combine(failure, owner.Cleanup(TimeSpan.FromSeconds(30)));
            }
            Assert.Same(primary, failure);
            Assert.Equal(AcquireStatus.Existing, owner.Reconciled.Status);
            Assert.Equal(1, owner.Grant.Epoch);
            Assert.True(owner.Released);
            Assert.Equal(AuthorityReleaseStatus.Released, Assert.Single(owner.Releases).Status);
            TenureAnswer tenure = owner.Writer.Read.ReadTenure(new ReadTenureRequest(owner.Binding, owner.Grant.Epoch, owner.Cut(TimeSpan.FromSeconds(30))), CancellationToken.None);
            Assert.Equal(TenureStanding.Ended, tenure.Standing);
            Assert.True(File.Exists(Path.Combine(owner.Path, "cleanup-1.txt")));
        }

        [Fact]
        public void RecordCase_KeepsAPrimaryAndAnAdverseReleaseStatus_WhileAFreshCleanupActuallyEndsItsTenure()
        {
            var owner = new ReadSelectionRecordCase(TimeProvider.System);
            var primary = new InvalidOperationException("author-selected primary assertion before release");
            Exception failure = null;
            Exception adverse = null;
            try
            {
                owner.Prepare();
                Assert.Equal(AcquireStatus.Acquired, owner.Acquire().Status);
                throw primary;
            }
            catch (Exception found) { failure = found; }
            finally
            {
                adverse = owner.Cleanup(TimeSpan.Zero);
                failure = ReadSelectionRecordCase.Combine(failure, adverse);
                failure = ReadSelectionRecordCase.Combine(failure, owner.Cleanup(TimeSpan.FromSeconds(30)));
            }
            AggregateException combined = Assert.IsType<AggregateException>(failure);
            Assert.Contains(primary, combined.InnerExceptions);
            Assert.Contains(adverse, combined.InnerExceptions);
            Assert.Equal(owner.Path, adverse.Data["ReadSelectionRetainedRoot"]);
            Assert.Equal(2, owner.Releases.Count);
            Assert.Equal(AuthorityReleaseStatus.Expired, owner.Releases[0].Status);
            Assert.Equal(AuthorityReleaseStatus.Released, owner.Releases[1].Status);
            Assert.True(owner.Released);
            TenureAnswer tenure = owner.Writer.Read.ReadTenure(new ReadTenureRequest(owner.Binding, owner.Grant.Epoch, owner.Cut(TimeSpan.FromSeconds(30))), CancellationToken.None);
            Assert.Equal(TenureStanding.Ended, tenure.Standing);
            Assert.True(File.Exists(Path.Combine(owner.Path, "cleanup-1.txt")));
            Assert.True(File.Exists(Path.Combine(owner.Path, "cleanup-2.txt")));
        }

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
            var owner = new ReadSelectionRecordCase(TimeProvider.System);
            EvidenceBytesOffer qualification = null;
            Exception failure = null;
            try
            {
                owner.Prepare();
                Console.WriteLine("core-read-record-root: " + owner.Path);
                AcquireResult acquired = owner.Acquire();
                Assert.Equal(AcquireStatus.Acquired, acquired.Status);
                ExecutionRecordOffer record = owner.Record;
                ExecutionBinding binding = owner.Binding;
                var activation = new ActivateRequest(owner.Grant, ReadSelectionRecordCase.Invocation, new ExternalReferences("read-selection", "zero-observation", "attempt"),
                    new LifecycleSettings(TimeSpan.FromMinutes(20), false, 4, false), new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, null, null, InvalidSettingsReason.None),
                    new DeadlineCoordinates(0, "read-selection-tool-input", TimeSpan.FromMinutes(20)), Observed(1), Cut());
                Assert.Equal(ActivateStatus.Accepted, record.Activation.Activate(activation, CancellationToken.None).Status);
                // [Constraint] Public progressive Rows requires both real history and real inventory. This deliberately
                //   empty corpus registers and retires its own zero-output producer; it offers no observation or
                //   candidate.
                qualification = EvidenceBytesBox.Create(new EvidenceBytesOptions(owner.Path, TimeProvider.System));
                EvidenceInventoryOffer inventory = EvidenceInventoryBox.Create(new EvidenceInventoryOptions(binding.Root, TimeProvider.System, owner.InventoryReadLimits),
                    record.Read, owner.Writer.WriteTail, qualification.Qualification);
                var producer = new ProducerRef(binding.ExecutionId, "zero-observation-corpus", EvidenceSourceKind.LifecycleObservations, 1);
                Assert.Equal(ProducerStatus.Registered, inventory.Intake.RegisterProducer(new RegisterProducerRequest(owner.Grant, producer, Cut()), CancellationToken.None).Status);
                Assert.Equal(ProducerStatus.Retired, inventory.Intake.RetireProducer(new RetireProducerRequest(owner.Grant, producer, ImmutableArray<EvidenceGap>.Empty, Cut()), CancellationToken.None).Status);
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
                    AdmitResult admitted = record.History.AdmitCommand(new AdmitRequest(owner.Grant, meaning, Observed(2), Cut()), CancellationToken.None);
                    Assert.Equal(AdmitStatus.Accepted, admitted.Status);
                    var observations = new CommandObservations("expired-before-observation", ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty,
                        DiagnosticsCollection.NotCollected, ImmutableArray<ResultPoll>.Empty, null, null, false, false, TimeSpan.FromSeconds(1), Observed(10000002));
                    ObjectiveResultKind outcome = intent == CommandIntent.WaitCondition ? ObjectiveResultKind.WaitExpired : read.Kind == BrowserReadKind.None ? ObjectiveResultKind.Succeeded : ObjectiveResultKind.Failed;
                    ResultAnswer result = record.History.RecordCommandResult(new ResultRequest(owner.Grant, admitted.Admission.Reference, null,
                        new ObjectiveResult(outcome, observations), Cut()), CancellationToken.None);
                    Assert.Equal(ResultStatus.Accepted, result.Status);
                }
                int commandAt = 0;
                string firstDigest = null, secondDigest = null;
                ReadExecutionResult found = BoundedCooperationReads.History(record.Read,
                    new ReadExecutionRequest(binding, null, ExecutionReadSelection.ForCommands(), new ExecutionReadPageBudget(1, 65536),
                        new ExecutionReadWorkBudget(65536, 16), null, Cut()), page =>
                    {
                        Assert.NotNull(page.Commands);
                        Assert.False(page.Commands.Items.IsDefault);
                        foreach (CommandFact fact in page.Commands.Items)
                        {
                            int i = commandAt++;
                            Assert.True(i < choices.Length, "the closed read-selection corpus acquired an additional command");
                            Assert.Equal(choices[i].Kind, fact.Admission.Meaning.ReadSelection.Kind);
                            Assert.Equal(choices[i].KeyColumn, fact.Admission.Meaning.ReadSelection.KeyColumn);
                            Assert.Equal(choices[i].RowKey, fact.Admission.Meaning.ReadSelection.RowKey);
                            Assert.Equal(choices[i].Columns.ToArray(), fact.Admission.Meaning.ReadSelection.Columns.ToArray());
                            Assert.Equal(new[] { "same", "raw", "fields" }, fact.Admission.Meaning.OriginalFields);
                            Assert.Empty(fact.Result.Observations.Details);
                            Assert.Empty(fact.Result.Observations.Polls);
                            Assert.False(fact.Result.Observations.CompletionObserved);
                            if (i == 0) firstDigest = fact.Admission.Meaning.ProtectedInputDigest;
                            if (i == 1) secondDigest = fact.Admission.Meaning.ProtectedInputDigest;
                        }
                    });
                Assert.Equal(ReadExecutionStatus.Ready, found.Status);
                Assert.Equal(choices.Length, commandAt);
                Assert.NotEqual(firstDigest, secondDigest);
                EvidenceReadPage summary = null;
                EvidenceAnswer evidence = BoundedCooperationReads.Evidence(inventory.Read,
                    new ReadEvidenceRequest(binding, null, EvidenceReadSelection.ForSummary(), 0, new SourceReadPageBudget(1, 65536),
                        new SourceReadWorkBudget(65536), null, Cut()), page => summary = page);
                Assert.Equal(EvidenceReadStatus.Ready, evidence.Status);
                Assert.NotNull(summary);
                Assert.Equal(EvidenceStage.Open, summary.Summary.Stage);
                Assert.Equal<long?>(0, summary.Summary.Counts.Items);
                Assert.Equal<long?>(0, summary.Summary.Counts.Gaps);
                Assert.Equal<long?>(0, summary.Summary.Counts.Jobs);
                Assert.Null(summary.Summary.Handoff);
                Assert.Null(summary.Summary.SealedManifestDigest);
                ProducerSummary retired = null;
                int producers = 0;
                EvidenceAnswer producerRead = BoundedCooperationReads.Evidence(inventory.Read,
                    new ReadEvidenceRequest(binding, new InventoryReadExpectation(summary.Pin, 0), EvidenceReadSelection.ForProducers(), 0,
                        new SourceReadPageBudget(1, 65536), new SourceReadWorkBudget(65536), null, Cut()), page =>
                        {
                            Assert.False(page.Producers.IsDefault);
                            foreach (ProducerSummary producerSummary in page.Producers)
                            { Assert.Equal(0, producers++); retired = producerSummary; }
                        });
                Assert.Equal(EvidenceReadStatus.Ready, producerRead.Status);
                Assert.Equal(1, producers);
                Assert.NotNull(retired);
                Assert.Equal("zero-observation-corpus", retired.Producer.ProducerId);
                Assert.Equal(ProducerStanding.Retired, retired.Standing);
                Assert.Equal(GrantPurpose.Live, retired.RetiredBy);
            }
            catch (Exception primary) { primary.Data["ReadSelectionRetainedRoot"] = owner.Path; failure = primary; }
            finally
            {
                try
                {
                    if (qualification != null)
                    {
                        QualificationRetirement retired = qualification.Retirement.Retire(Cut(), CancellationToken.None);
                        if (retired != QualificationRetirement.Retired)
                        {
                            var adverse = new InvalidOperationException("qualification cleanup not confirmed: " + retired);
                            adverse.Data["ReadSelectionRetainedRoot"] = owner.Path;
                            failure = ReadSelectionRecordCase.Combine(failure, adverse);
                        }
                        File.WriteAllText(Path.Combine(owner.Path, "qualification-retirement.txt"), retired.ToString());
                    }
                }
                catch (Exception cleanup) { cleanup.Data["ReadSelectionRetainedRoot"] = owner.Path; failure = ReadSelectionRecordCase.Combine(failure, cleanup); }
                finally { failure = ReadSelectionRecordCase.Combine(failure, owner.Cleanup(TimeSpan.FromSeconds(30))); }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
            Assert.True(owner.Released);
        }
    }
}
