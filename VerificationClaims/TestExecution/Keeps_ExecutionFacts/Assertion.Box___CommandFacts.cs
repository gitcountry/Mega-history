//◆ Proves durable command, issuance and first-terminal convergence through the public Box API only.
//◆ Best-known arts: idempotency testing; causal failure controls; product-aware value arrangement.
//◇ Minimal sufficiency: one owned course per case; frozen-field mutation loops replace a test per field.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecution.Keeps_ExecutionFacts
{
    public sealed class CommandFactsTest
    {
        //◆ Vary each frozen field, including Activated; only operation cut and current readings are excluded.
        [Fact]
        public void Activate_ConvergesForExactFrozenSnapshotAndConflictsForChangedMeaning()
        {
            using (var arrangement = new BoxArrangement("activate"))
            {
                ExecutionFactsOffer offer = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, offer.Control.Open(arrangement.Binding,
                    RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None).Status);

                ActivationSnapshot baseline = arrangement.Snapshot();
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Commands.Activate(baseline, arrangement.Cut(), CancellationToken.None).Status);

                ActivationSnapshot retry = arrangement.Snapshot();
                Assert.NotSame(baseline, retry);
                Assert.Equal(FactWriteStatus.Existing,
                    offer.Commands.Activate(retry, arrangement.Cut(), CancellationToken.None).Status);

                var mutations = new List<KeyValuePair<string, ActivationSnapshot>>
                {
                    new KeyValuePair<string, ActivationSnapshot>("InvocationId",
                        arrangement.Snapshot(invocationId: "invocation-2")),
                    new KeyValuePair<string, ActivationSnapshot>("ExternalReferences.Run",
                        arrangement.Snapshot(run: "run-2")),
                    new KeyValuePair<string, ActivationSnapshot>("ExternalReferences.Test",
                        arrangement.Snapshot(test: "SuiteBox.PageB")),
                    new KeyValuePair<string, ActivationSnapshot>("ExternalReferences.Attempt",
                        arrangement.Snapshot(attempt: "attempt-2")),
                    new KeyValuePair<string, ActivationSnapshot>("Settings.ExecutionDuration",
                        arrangement.Snapshot(executionDuration: TimeSpan.FromMinutes(21))),
                    new KeyValuePair<string, ActivationSnapshot>("Settings.DurationOverridden",
                        arrangement.Snapshot(durationOverridden: true)),
                    new KeyValuePair<string, ActivationSnapshot>("Settings.SoftFailureMaximum",
                        arrangement.Snapshot(softFailureMaximum: 4)),
                    new KeyValuePair<string, ActivationSnapshot>("Settings.SoftFailureOverridden",
                        arrangement.Snapshot(softFailureOverridden: false)),
                    new KeyValuePair<string, ActivationSnapshot>("Policy.Kind",
                        arrangement.Snapshot(policyKind: FrozenPolicyKind.NoConfiguredCoverage)),
                    new KeyValuePair<string, ActivationSnapshot>("Policy.Digest",
                        arrangement.Snapshot(policyDigest: "policy-digest-2")),
                    new KeyValuePair<string, ActivationSnapshot>("Policy.Terms",
                        arrangement.Snapshot(terms: arrangement.DefaultTerms(frameHeight: 721))),
                    new KeyValuePair<string, ActivationSnapshot>("Policy.InvalidReason",
                        arrangement.Snapshot(invalidReason: InvalidSettingsReason.Malformed)),
                    new KeyValuePair<string, ActivationSnapshot>("Deadline.ArmedMonotonicTick",
                        arrangement.Snapshot(armedTick: 880000001L)),
                    new KeyValuePair<string, ActivationSnapshot>("Deadline.ClockDomain",
                        arrangement.Snapshot(clockDomain: "clock-domain-2")),
                    new KeyValuePair<string, ActivationSnapshot>("Deadline.Duration",
                        arrangement.Snapshot(deadlineDuration: TimeSpan.FromMinutes(21))),
                    new KeyValuePair<string, ActivationSnapshot>("Host.Pid",
                        arrangement.Snapshot(hostPid: 4121)),
                    new KeyValuePair<string, ActivationSnapshot>("Host.StartTime",
                        arrangement.Snapshot(hostStart: arrangement.Moment(2))),
                    new KeyValuePair<string, ActivationSnapshot>("Host.Role",
                        arrangement.Snapshot(hostRole: "other-host")),
                    new KeyValuePair<string, ActivationSnapshot>("Runner.Pid",
                        arrangement.Snapshot(runnerPid: 916)),
                    new KeyValuePair<string, ActivationSnapshot>("Runner.StartTime",
                        arrangement.Snapshot(runnerStart: arrangement.Moment(4))),
                    new KeyValuePair<string, ActivationSnapshot>("Runner.Role",
                        arrangement.Snapshot(runnerRole: "other-runner")),
                    new KeyValuePair<string, ActivationSnapshot>("Activated",
                        arrangement.Snapshot(activated: arrangement.Observed(99999999L))),
                    new KeyValuePair<string, ActivationSnapshot>("Revision",
                        arrangement.Snapshot(revision: 2L)),
                    new KeyValuePair<string, ActivationSnapshot>("MeaningDigest",
                        arrangement.Snapshot(meaningDigest: "meaning-A-changed")),
                };
                foreach (KeyValuePair<string, ActivationSnapshot> mutation in mutations)
                {
                    FactWriteAnswer answer = offer.Commands.Activate(mutation.Value, arrangement.Cut(),
                        CancellationToken.None);
                    Assert.True(FactWriteStatus.Conflict == answer.Status,
                        mutation.Key + " expected Conflict but was " + answer.Status);
                }
            }
        }

        //◆ Include selector kind, key, order and null/empty distinctions; expected bytes are independently authored.
        [Fact]
        public void Admit_ConvergesForExactRequestAndConflictsForChangedTypedMeaning()
        {
            using (var arrangement = new BoxArrangement("admit"))
            {
                ExecutionFactsOffer offer = arrangement.Offer();
                offer.Control.Open(arrangement.Binding, RecordOpenPurpose.Live, arrangement.Cut(),
                    CancellationToken.None);
                offer.Commands.Activate(arrangement.Snapshot(), arrangement.Cut(), CancellationToken.None);

                CommandAdmission baseline = arrangement.Admission("adm-1", 1L);
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Commands.Admit(baseline, arrangement.Cut(), CancellationToken.None).Write.Status);

                CommandAdmission retry = arrangement.Admission("adm-1", 1L);
                Assert.NotSame(baseline, retry);
                Assert.Equal(FactWriteStatus.Existing,
                    offer.Commands.Admit(retry, arrangement.Cut(), CancellationToken.None).Write.Status);

                var mutations = new List<KeyValuePair<string, CommandAdmission>>
                {
                    new KeyValuePair<string, CommandAdmission>("Reference.Sequence",
                        arrangement.Admission("adm-1", 2L)),
                    new KeyValuePair<string, CommandAdmission>("Meaning.AuthoredId",
                        arrangement.Admission("adm-1", 1L, authoredId: "authored-2")),
                    new KeyValuePair<string, CommandAdmission>("Meaning.Row",
                        arrangement.Admission("adm-1", 1L, row: 15)),
                    new KeyValuePair<string, CommandAdmission>("Meaning.Intent",
                        arrangement.Admission("adm-1", 1L, intent: CommandIntent.SelectOption)),
                    new KeyValuePair<string, CommandAdmission>("Meaning.OriginalCommand",
                        arrangement.Admission("adm-1", 1L, originalCommand: "select option")),
                    new KeyValuePair<string, CommandAdmission>("Meaning.OriginalTarget",
                        arrangement.Admission("adm-1", 1L, originalTarget: "#other")),
                    new KeyValuePair<string, CommandAdmission>("Meaning.Group",
                        arrangement.Admission("adm-1", 1L, group: "group-B")),
                    new KeyValuePair<string, CommandAdmission>("Meaning.SessionId",
                        arrangement.Admission("adm-1", 1L, sessionId: "session-2")),
                    new KeyValuePair<string, CommandAdmission>("Meaning.ProtectedInputDigest",
                        arrangement.Admission("adm-1", 1L, protectedInputDigest: "input-digest-10")),
                    new KeyValuePair<string, CommandAdmission>("Meaning.WaitIntent",
                        arrangement.Admission("adm-1", 1L, waitIntent: WaitIntent.Verification)),
                    new KeyValuePair<string, CommandAdmission>("Meaning.Page",
                        arrangement.Admission("adm-1", 1L, page: "OtherPage")),
                    new KeyValuePair<string, CommandAdmission>("Meaning.OriginalFields.Value",
                        arrangement.Admission("adm-1", 1L,
                            originalFields: ImmutableArray.Create("field-one", null, "changed"))),
                    new KeyValuePair<string, CommandAdmission>("Meaning.OriginalFields.Order",
                        arrangement.Admission("adm-1", 1L,
                            originalFields: ImmutableArray.Create("", null, "field-one"))),
                    new KeyValuePair<string, CommandAdmission>("Meaning.OriginalFields.MissingVersusEmpty",
                        arrangement.Admission("adm-1", 1L, originalFields: default(ImmutableArray<string>))),
                    new KeyValuePair<string, CommandAdmission>("Meaning.CollectionRowKey.NullVersusValue",
                        arrangement.Admission("adm-1", 1L, collectionRowKey: "Row1")),
                    new KeyValuePair<string, CommandAdmission>("Meaning.EffectiveTimeout",
                        arrangement.Admission("adm-1", 1L, effectiveTimeout: TimeSpan.FromSeconds(31))),
                    new KeyValuePair<string, CommandAdmission>("Meaning.TimeoutSource",
                        arrangement.Admission("adm-1", 1L, timeoutSource: "ambient")),
                    new KeyValuePair<string, CommandAdmission>("Meaning.ReadSelection.Kind",
                        arrangement.Admission("adm-1", 1L,
                            readSelection: new BrowserReadSelection(BrowserReadKind.TextContent, "Id", "row-3",
                                ImmutableArray.Create("Id", "Name")))),
                    new KeyValuePair<string, CommandAdmission>("Meaning.ReadSelection.KeyColumn",
                        arrangement.Admission("adm-1", 1L,
                            readSelection: new BrowserReadSelection(BrowserReadKind.TableRow, "OtherKey", "row-3",
                                ImmutableArray.Create("Id", "Name")))),
                    new KeyValuePair<string, CommandAdmission>("Meaning.ReadSelection.RowKey",
                        arrangement.Admission("adm-1", 1L,
                            readSelection: new BrowserReadSelection(BrowserReadKind.TableRow, "Id", "row-4",
                                ImmutableArray.Create("Id", "Name")))),
                    new KeyValuePair<string, CommandAdmission>("Meaning.ReadSelection.Columns.Order",
                        arrangement.Admission("adm-1", 1L,
                            readSelection: new BrowserReadSelection(BrowserReadKind.TableRow, "Id", "row-3",
                                ImmutableArray.Create("Name", "Id")))),
                    new KeyValuePair<string, CommandAdmission>("Meaning.ReadSelection.NullVersusValue",
                        arrangement.Admission("adm-1", 1L, noReadSelection: true)),
                    new KeyValuePair<string, CommandAdmission>("Classification",
                        arrangement.Admission("adm-1", 1L,
                            classification: EffectiveClassification.ContinuationPermitted)),
                    new KeyValuePair<string, CommandAdmission>("Started",
                        arrangement.Admission("adm-1", 1L, started: arrangement.Observed(88888888L))),
                    new KeyValuePair<string, CommandAdmission>("Revision",
                        arrangement.Admission("adm-1", 1L, revision: 5L)),
                };
                foreach (KeyValuePair<string, CommandAdmission> mutation in mutations)
                {
                    CommandWriteAnswer answer = offer.Commands.Admit(mutation.Value, arrangement.Cut(),
                        CancellationToken.None);
                    Assert.True(FactWriteStatus.Conflict == answer.Write.Status,
                        mutation.Key + " expected Conflict but was " + answer.Write.Status);
                }

                //◆ A different admission identity is an independent command, never a conflict of the baseline row.
                CommandAdmission separate = arrangement.Admission("adm-2", 1L);
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Commands.Admit(separate, arrangement.Cut(), CancellationToken.None).Write.Status);
            }
        }

        //◆ Creation through the public Box factory, one real pure-Outcome Failed proposal persisted by the real
        //◆  Record in one frame, then a bounded public read and an observed close/reopen on a fresh course over
        //◆  the same root -- the one join a field-by-field Activate/Admit proof cannot establish by itself.
        [Fact]
        public void Create_PersistsARealOutcomeProposedFailureAndReopensThroughAFreshCourse()
        {
            using (var arrangement = new BoxArrangement("first-course"))
            {
                ExecutionFactsOffer first = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, first.Control.Open(arrangement.Binding,
                    RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, first.Commands.Activate(arrangement.Snapshot(),
                    arrangement.Cut(), CancellationToken.None).Status);

                CommandAdmission admission = arrangement.Admission("adm-1", 1L);
                CommandWriteAnswer admitted = first.Commands.Admit(admission, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, admitted.Write.Status);
                Assert.Equal(CommandStage.Admitted, admitted.Command.Stage);

                //◆ The real pure rule, not a hand-authored terminal, decides this admitted Blocking command's own
                //◆  failure is immediately terminal.
                var pending = new OutcomeCommand(admission.Reference, admission.Meaning.Intent,
                    admission.Classification, CommandStage.Completed, ObjectiveResultKind.Failed,
                    UncertaintyKind.None, null, arrangement.Observed(52345670L));
                var facts = new OutcomeFacts(new CommandOutcomeSummary(0, false, 0), null, null, null,
                    admission.Reference.Sequence, 4);
                ExecutionDecision decision = first.Outcome.Propose(facts, pending, null);
                Assert.Equal(ContinuationKind.Stop, decision.Continuation);
                Assert.Equal(TerminalOutcome.Failed, decision.Terminal.Outcome);
                Assert.Equal(BasisKind.Command, decision.Terminal.Basis.Kind);
                Assert.Equal("adm-1", decision.Terminal.Basis.FactId);

                CommandWriteAnswer completed = first.Commands.RecordResult(admission.Reference, null,
                    arrangement.LocallyFailed("rejected before dispatch"), decision.Continuation, 0,
                    decision.Terminal, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, completed.Write.Status);
                Assert.Equal(CommandStage.Completed, completed.Command.Stage);
                Assert.Equal(TerminalOutcome.Failed, completed.Terminal.Outcome);
                Assert.Equal("adm-1", completed.Terminal.Basis.FactId);

                //◆ Every opened stream must close; an unopened Evidence stream is vacuously closed.
                RecordCloseAnswer closed = first.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);

                //◆ A fresh course from the same public factory over the same root recovers the accepted activation
                //◆  and the latched terminal without reopening the first course's own handles.
                ExecutionFactsOffer second = arrangement.Offer();
                RecordOpenAnswer reopened = second.Control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, reopened.Status);
                Assert.Equal("meaning-A", reopened.Activation.MeaningDigest);
                Assert.Equal(3L, reopened.Commands.LastSequence);

                SourceRead sources = second.Read.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(3L, sources.Commands.LastSequence);

                ICommandFactReader reader;
                Assert.Equal(RecordReadStatus.Read, second.Read.OpenCommands(arrangement.Root, sources.Commands,
                    out reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(20, arrangement.MaximumRowBytes * 4, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Equal(3, page.Facts.Length);
                Assert.Equal(CommandFactKind.Activation, page.Facts[0].Kind);
                Assert.Equal(CommandFactKind.Admission, page.Facts[1].Kind);
                Assert.Equal(CommandFactKind.Result, page.Facts[2].Kind);
                Assert.Equal(ObjectiveResultKind.Failed, page.Facts[2].Command.Result.Kind);
                Assert.Equal(TerminalOutcome.Failed, page.Facts[2].Terminal.Outcome);

                Assert.Equal(ReaderCloseStatus.Retired, reader.Close(arrangement.Cut(), CancellationToken.None)
                    .Status);
                RecordCloseAnswer retired = second.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed && retired.EvidenceClosed);
            }
        }

        //◆ A completion with no proposed terminal, independently built, for cases that commit no course terminal.
        private static ObjectiveResult Succeeded(ObservationTime observed)
        {
            var observations = new CommandObservations(null, ImmutableArray<CommandDetail>.Empty,
                ImmutableArray<ResultDiagnostic>.Empty, DiagnosticsCollection.NotApplicable,
                ImmutableArray<ResultPoll>.Empty, null, observed, true, true, TimeSpan.FromMilliseconds(5), observed);
            return new ObjectiveResult(ObjectiveResultKind.Succeeded, observations);
        }

        //◆ A minimal independently built observation set for an uncertain fact, naming its own session or none.
        private static CommandObservations Observations(ObservationTime observed, ObservedSession session)
        {
            return new CommandObservations(null, ImmutableArray<CommandDetail>.Empty,
                ImmutableArray<ResultDiagnostic>.Empty, DiagnosticsCollection.NotApplicable,
                ImmutableArray<ResultPoll>.Empty, session, null, false, false, null, observed);
        }

        //◆ A minimal real Evidence reading, used only to obtain a genuine accepted Evidence prefix for Handoff.
        private static ResourceSample MinimalSample(BoxArrangement arrangement, string tickId)
        {
            var zeroCpu = new Measured<double>(Disposition.Observed, 1.0);
            var zeroSpan = new Measured<TimeSpan>(Disposition.Observed, TimeSpan.Zero);
            var zeroLong = new Measured<long>(Disposition.Observed, 0L);
            return new ResourceSample(tickId, zeroCpu, zeroSpan, zeroSpan, zeroLong, zeroLong, zeroLong,
                ImmutableArray<ProcessResources>.Empty, arrangement.Observed(600000L));
        }

        //◆ Every accepted Commands fact of one execution, read through the public bounded reader, with the real
        //◆  reader's own close answer observed -- the same durability proof `CaptureFactsTest.ReadEvidence` uses.
        private static ImmutableArray<RecordedCommand> ReadCommands(BoxArrangement arrangement,
            ExecutionFactsOffer offer, ExecutionBinding binding)
        {
            SourceRead sources = offer.Read.ReadSources(arrangement.Root, binding, arrangement.Cut(),
                CancellationToken.None);
            Assert.Equal(RecordReadStatus.Read, sources.Status);
            ICommandFactReader reader;
            Assert.Equal(RecordReadStatus.Read, offer.Read.OpenCommands(arrangement.Root, sources.Commands,
                out reader, arrangement.Cut(), CancellationToken.None));
            CommandPage page = reader.ReadNext(50, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                CancellationToken.None);
            Assert.Equal(RecordReadStatus.Read, page.Status);
            Assert.Equal(ReaderCloseStatus.Retired, reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            return page.Facts;
        }

        //◆ Lose the reply after landing; reopening/retrying cannot yield a second FreshIssued dispatch permission.
        [Fact]
        public void Issue_PermitsDispatchOnlyForFreshIssuedNeverExistingOrUncertain()
        {
            using (var arrangement = new BoxArrangement("issue"))
            {
                ExecutionFactsOffer first = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, first.Control.Open(arrangement.Binding,
                    RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None).Status);
                first.Commands.Activate(arrangement.Snapshot(), arrangement.Cut(), CancellationToken.None);

                CommandAdmission admission = arrangement.Admission("adm-1", 1L);
                first.Commands.Admit(admission, arrangement.Cut(), CancellationToken.None);
                var operation = new OperationBinding(arrangement.Binding, admission.Meaning.Intent,
                    admission.Meaning.SessionId, admission.Meaning.OriginalTarget,
                    admission.Meaning.ProtectedInputDigest);

                IssueAnswer fresh = first.Commands.Issue(admission.Reference, operation, "attempt-1",
                    EffectReason.First, "first dispatch", arrangement.Cut(), CancellationToken.None);
                Assert.Equal(IssueStatus.FreshIssued, fresh.Status);
                Assert.Equal(FactWriteStatus.Committed, fresh.Write.Status);
                Assert.Equal("attempt-1", fresh.Issuance.AttemptId);

                //◆ Exact retry of the same attempt converges on the accepted issuance, never a second permission.
                IssueAnswer retried = first.Commands.Issue(admission.Reference, operation, "attempt-1",
                    EffectReason.First, "first dispatch", arrangement.Cut(), CancellationToken.None);
                Assert.Equal(IssueStatus.ExistingIssuance, retried.Status);
                Assert.Equal(FactWriteStatus.Existing, retried.Write.Status);
                Assert.Equal("attempt-1", retried.Issuance.AttemptId);

                //◆ A changed attempt id for the same documented operation still receives the original issuance.
                IssueAnswer changedAttempt = first.Commands.Issue(admission.Reference, operation, "attempt-2",
                    EffectReason.First, "retry after lost reply", arrangement.Cut(), CancellationToken.None);
                Assert.Equal(IssueStatus.ExistingIssuance, changedAttempt.Status);
                Assert.Equal("attempt-1", changedAttempt.Issuance.AttemptId);

                //◆ A fresh course recovered over the same root through replay still answers from the same issuance.
                Assert.True(first.Control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);
                ExecutionFactsOffer second = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, second.Control.Open(arrangement.Binding,
                    RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None).Status);
                IssueAnswer reopened = second.Commands.Issue(admission.Reference, operation, "attempt-3",
                    EffectReason.First, "retry after reopen", arrangement.Cut(), CancellationToken.None);
                Assert.Equal(IssueStatus.ExistingIssuance, reopened.Status);
                Assert.Equal("attempt-1", reopened.Issuance.AttemptId);

                //◆ Once a result lands, Issue answers from that accepted result and still never re-permits dispatch.
                second.Commands.RecordResult(admission.Reference, "attempt-1",
                    arrangement.LocallyFailed("rejected before dispatch"), ContinuationKind.Stop, 0, null,
                    arrangement.Cut(), CancellationToken.None);
                IssueAnswer afterResult = second.Commands.Issue(admission.Reference, operation, "attempt-4",
                    EffectReason.First, "retry after result", arrangement.Cut(), CancellationToken.None);
                Assert.Equal(IssueStatus.ExistingResult, afterResult.Status);
                Assert.Equal(ObjectiveResultKind.Failed, afterResult.ExistingResult.Kind);

                //◆ A never-issued command left as a retained unknown denies a fresh effect too: it may in fact have
                //◆  completed, so nothing new is authorized for it either.
                CommandAdmission unstarted = arrangement.Admission("adm-2", 2L);
                second.Commands.Admit(unstarted, arrangement.Cut(), CancellationToken.None);
                CommandObservations observations = Observations(arrangement.Observed(91111111L), null);
                second.Commands.RecordUncertainty(unstarted.Reference, null, UncertaintyKind.ProviderLost,
                    observations, ContinuationKind.Continue, 0, null, arrangement.Cut(), CancellationToken.None);
                var unstartedOperation = new OperationBinding(arrangement.Binding, unstarted.Meaning.Intent,
                    unstarted.Meaning.SessionId, unstarted.Meaning.OriginalTarget,
                    unstarted.Meaning.ProtectedInputDigest);
                IssueAnswer uncertain = second.Commands.Issue(unstarted.Reference, unstartedOperation, "attempt-5",
                    EffectReason.First, "retry after unknown", arrangement.Cut(), CancellationToken.None);
                Assert.Equal(IssueStatus.Uncertain, uncertain.Status);
                Assert.Null(uncertain.Issuance);

                //◆ Close and reopen once more: the accepted issuance is read back from disk through a fresh
                //◆  course, never merely echoed by the in-memory course that answered FreshIssued.
                Assert.True(second.Control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);
                ExecutionFactsOffer third = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, third.Control.Open(arrangement.Binding,
                    RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None).Status);
                RecordedCommand issuedRow = ReadCommands(arrangement, third, arrangement.Binding)
                    .Single(f => f.Kind == CommandFactKind.Issuance
                        && f.Command.Admission.Reference.AdmissionId == "adm-1");
                Assert.Equal("attempt-1", issuedRow.Command.Issuance.AttemptId);
                Assert.Equal(CommandStage.Issued, issuedRow.Command.Stage);
                Assert.True(third.Control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);
            }
        }

        //◆ Crash before/after durable acknowledgment; no accepted terminal exists without its supporting fact.
        [Fact]
        public void RecordResult_CommitsTheFactAndFirstTerminalAtomically()
        {
            using (var arrangement = new BoxArrangement("result-atomic"))
            {
                ExecutionFactsOffer offer = arrangement.Offer();
                offer.Control.Open(arrangement.Binding, RecordOpenPurpose.Live, arrangement.Cut(),
                    CancellationToken.None);
                offer.Commands.Activate(arrangement.Snapshot(), arrangement.Cut(), CancellationToken.None);

                //◆ A completion that proposes no terminal commits its own fact alone; nothing is latched for it.
                CommandAdmission benign = arrangement.Admission("adm-1", 1L,
                    classification: EffectiveClassification.ContinuationPermitted);
                CommandWriteAnswer admitted = offer.Commands.Admit(benign, arrangement.Cut(), CancellationToken.None);
                Assert.Null(admitted.Terminal);
                CommandWriteAnswer benignCompleted = offer.Commands.RecordResult(benign.Reference, null,
                    Succeeded(arrangement.Observed(71111111L)), ContinuationKind.Continue, 0, null,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, benignCompleted.Write.Status);
                Assert.Equal(CommandStage.Completed, benignCompleted.Command.Stage);
                Assert.Null(benignCompleted.Terminal);

                //◆ The real pure rule decides this admitted Blocking command's own failure is immediately terminal,
                //◆  and the one call that commits the completed fact is the same call that latches its terminal: no
                //◆  reader can observe the fact without its terminal, or the terminal without its fact.
                CommandAdmission blocking = arrangement.Admission("adm-2", 2L);
                offer.Commands.Admit(blocking, arrangement.Cut(), CancellationToken.None);
                ExecutionDecision decision = offer.Outcome.Propose(
                    new OutcomeFacts(new CommandOutcomeSummary(0, false, 0), null, null, null,
                        blocking.Reference.Sequence, 4),
                    new OutcomeCommand(blocking.Reference, blocking.Meaning.Intent, blocking.Classification,
                        CommandStage.Completed, ObjectiveResultKind.Failed, UncertaintyKind.None, null,
                        arrangement.Observed(71222222L)),
                    null);
                Assert.Equal(ContinuationKind.Stop, decision.Continuation);
                CommandWriteAnswer completed = offer.Commands.RecordResult(blocking.Reference, null,
                    arrangement.LocallyFailed("blocked before dispatch"), decision.Continuation, 0,
                    decision.Terminal, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, completed.Write.Status);
                Assert.Equal(CommandStage.Completed, completed.Command.Stage);
                Assert.NotNull(completed.Terminal);
                Assert.Equal(TerminalOutcome.Failed, completed.Terminal.Outcome);
                Assert.Equal("adm-2", completed.Terminal.Basis.FactId);

                //◆ The latch is immediately visible to every later operation; no second write establishes it.
                CommandWriteAnswer laterAdmit = offer.Commands.Admit(arrangement.Admission("adm-3", 3L),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal("adm-2", laterAdmit.Terminal.Basis.FactId);

                //◆ Close and reopen: the completed fact and its latched terminal are read back from disk, never
                //◆  merely the in-memory answer the writing course already held.
                Assert.True(offer.Control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);
                ExecutionFactsOffer reopened = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, reopened.Control.Open(arrangement.Binding,
                    RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None).Status);
                RecordedCommand resultRow = ReadCommands(arrangement, reopened, arrangement.Binding)
                    .Single(f => f.Kind == CommandFactKind.Result
                        && f.Command.Admission.Reference.AdmissionId == "adm-2");
                Assert.Equal(ObjectiveResultKind.Failed, resultRow.Command.Result.Kind);
                Assert.NotNull(resultRow.Terminal);
                Assert.Equal(TerminalOutcome.Failed, resultRow.Terminal.Outcome);
                Assert.Equal("adm-2", resultRow.Terminal.Basis.FactId);
                Assert.True(reopened.Control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);
            }
        }

        //◆ Differentiate provider loss, transport loss, generic unavailable and an unstarted operation.
        [Fact]
        public void RecordUncertainty_PreservesActualLossAndNeverFabricatesCompletion()
        {
            using (var arrangement = new BoxArrangement("uncertainty"))
            {
                ExecutionFactsOffer offer = arrangement.Offer();
                offer.Control.Open(arrangement.Binding, RecordOpenPurpose.Live, arrangement.Cut(),
                    CancellationToken.None);
                offer.Commands.Activate(arrangement.Snapshot(), arrangement.Cut(), CancellationToken.None);

                var cases = new List<KeyValuePair<UncertaintyKind, string>>
                {
                    new KeyValuePair<UncertaintyKind, string>(UncertaintyKind.ProviderLost, "adm-provider"),
                    new KeyValuePair<UncertaintyKind, string>(UncertaintyKind.DeliveryUnconfirmed, "adm-delivery"),
                    new KeyValuePair<UncertaintyKind, string>(UncertaintyKind.CompletionUnobserved, "adm-complete"),
                };
                long sequence = 1L;
                foreach (KeyValuePair<UncertaintyKind, string> loss in cases)
                {
                    CommandAdmission admission = arrangement.Admission(loss.Value, sequence++);
                    offer.Commands.Admit(admission, arrangement.Cut(), CancellationToken.None);
                    var operation = new OperationBinding(arrangement.Binding, admission.Meaning.Intent,
                        admission.Meaning.SessionId, admission.Meaning.OriginalTarget,
                        admission.Meaning.ProtectedInputDigest);
                    IssueAnswer issued = offer.Commands.Issue(admission.Reference, operation,
                        "attempt-" + loss.Value, EffectReason.First, "dispatch", arrangement.Cut(),
                        CancellationToken.None);
                    Assert.Equal(IssueStatus.FreshIssued, issued.Status);

                    CommandObservations observations = Observations(arrangement.Observed(80000000L + sequence),
                        new ObservedSession("session-" + loss.Value, 1));
                    CommandWriteAnswer answer = offer.Commands.RecordUncertainty(admission.Reference,
                        "attempt-" + loss.Value, loss.Key, observations, ContinuationKind.Continue, 0, null,
                        arrangement.Cut(), CancellationToken.None);
                    Assert.Equal(FactWriteStatus.Committed, answer.Write.Status);
                    Assert.Equal(CommandStage.Uncertain, answer.Command.Stage);
                    Assert.Equal(loss.Key, answer.Command.Uncertainty);
                    Assert.Same(observations, answer.Command.Observations);
                    Assert.Null(answer.Command.Result);
                }

                //◆ An admitted command nobody ever dispatched can still have its unknown recorded truthfully: it may
                //◆  have completed through no observed attempt, so no completion is fabricated for it either.
                CommandAdmission unstarted = arrangement.Admission("adm-unstarted", sequence);
                offer.Commands.Admit(unstarted, arrangement.Cut(), CancellationToken.None);
                CommandObservations unstartedObservations = Observations(arrangement.Observed(89999999L), null);
                CommandWriteAnswer unstartedAnswer = offer.Commands.RecordUncertainty(unstarted.Reference, null,
                    UncertaintyKind.CompletionUnobserved, unstartedObservations, ContinuationKind.Continue, 0, null,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, unstartedAnswer.Write.Status);
                Assert.Null(unstartedAnswer.Command.Issuance);
                Assert.Null(unstartedAnswer.Command.Result);
                Assert.Equal(UncertaintyKind.CompletionUnobserved, unstartedAnswer.Command.Uncertainty);

                //◆ Close and reopen: every recorded unknown is read back from disk with its own kind and session
                //◆  intact -- an in-memory Assert.Same on the returned object alone cannot prove serialization.
                Assert.True(offer.Control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);
                ExecutionFactsOffer reopened = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, reopened.Control.Open(arrangement.Binding,
                    RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None).Status);
                ImmutableArray<RecordedCommand> replayed = ReadCommands(arrangement, reopened, arrangement.Binding);
                foreach (KeyValuePair<UncertaintyKind, string> loss in cases)
                {
                    RecordedCommand row = replayed.Single(f => f.Kind == CommandFactKind.Uncertainty
                        && f.Command.Admission.Reference.AdmissionId == loss.Value);
                    Assert.Equal(loss.Key, row.Command.Uncertainty);
                    Assert.Equal("session-" + loss.Value, row.Command.Observations.Session.SessionId);
                    Assert.Null(row.Command.Result);
                }
                RecordedCommand unstartedRow = replayed.Single(f => f.Kind == CommandFactKind.Uncertainty
                    && f.Command.Admission.Reference.AdmissionId == "adm-unstarted");
                Assert.Null(unstartedRow.Command.Issuance);
                Assert.Null(unstartedRow.Command.Result);
                Assert.Equal(UncertaintyKind.CompletionUnobserved, unstartedRow.Command.Uncertainty);
                Assert.True(reopened.Control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);
            }
        }

        //◆ Later evidence/status cannot replace the first accepted automation terminal.
        [Fact]
        public void RecordResult_KeepsFirstTerminalAcrossRetriesConflictsAndLaterFacts()
        {
            using (var arrangement = new BoxArrangement("keep-first"))
            {
                ExecutionFactsOffer offer = arrangement.Offer();
                offer.Control.Open(arrangement.Binding, RecordOpenPurpose.Live, arrangement.Cut(),
                    CancellationToken.None);
                offer.Commands.Activate(arrangement.Snapshot(), arrangement.Cut(), CancellationToken.None);

                CommandAdmission first = arrangement.Admission("adm-1", 1L);
                offer.Commands.Admit(first, arrangement.Cut(), CancellationToken.None);
                ExecutionDecision firstDecision = offer.Outcome.Propose(
                    new OutcomeFacts(new CommandOutcomeSummary(0, false, 0), null, null, null,
                        first.Reference.Sequence, 4),
                    new OutcomeCommand(first.Reference, first.Meaning.Intent, first.Classification,
                        CommandStage.Completed, ObjectiveResultKind.Failed, UncertaintyKind.None, null,
                        arrangement.Observed(61111111L)),
                    null);
                ObjectiveResult firstResult = arrangement.LocallyFailed("first command failed");
                CommandWriteAnswer firstCompleted = offer.Commands.RecordResult(first.Reference, null, firstResult,
                    firstDecision.Continuation, 0, firstDecision.Terminal, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, firstCompleted.Write.Status);
                Assert.Equal("adm-1", firstCompleted.Terminal.Basis.FactId);

                //◆ An exact retry of the settled result converges and still names the original terminal.
                CommandWriteAnswer retried = offer.Commands.RecordResult(first.Reference, null, firstResult,
                    firstDecision.Continuation, 0, firstDecision.Terminal, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, retried.Write.Status);
                Assert.Equal("adm-1", retried.Terminal.Basis.FactId);

                //◆ A changed result under the same admission conflicts and still never displaces the terminal.
                ObjectiveResult changedResult = arrangement.LocallyFailed("a different reported failure");
                CommandWriteAnswer conflicted = offer.Commands.RecordResult(first.Reference, null, changedResult,
                    firstDecision.Continuation, 0, firstDecision.Terminal, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, conflicted.Write.Status);
                Assert.Equal("adm-1", conflicted.Terminal.Basis.FactId);

                //◆ A later command whose own completion would independently elect its OWN terminal still cannot
                //◆  replace the one already latched: first-writer-wins across the whole course, not per command.
                CommandAdmission second = arrangement.Admission("adm-2", 2L);
                offer.Commands.Admit(second, arrangement.Cut(), CancellationToken.None);
                ExecutionDecision secondDecision = offer.Outcome.Propose(
                    new OutcomeFacts(new CommandOutcomeSummary(0, false, 0), null, null, null,
                        second.Reference.Sequence, 4),
                    new OutcomeCommand(second.Reference, second.Meaning.Intent, second.Classification,
                        CommandStage.Completed, ObjectiveResultKind.Failed, UncertaintyKind.None, null,
                        arrangement.Observed(61222222L)),
                    null);
                Assert.Equal("adm-2", secondDecision.Terminal.Basis.FactId);
                CommandWriteAnswer secondCompleted = offer.Commands.RecordResult(second.Reference, null,
                    arrangement.LocallyFailed("second command failed"), secondDecision.Continuation, 0,
                    secondDecision.Terminal, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, secondCompleted.Write.Status);
                Assert.Equal("adm-1", secondCompleted.Terminal.Basis.FactId);

                //◆ Close and reopen: each fact's own row still names the terminal IT proposed (adm-2's row names
                //◆  "adm-2"), while the course's actually accepted terminal, rebuilt by replay on a fresh course,
                //◆  stays the first one -- two different persisted quantities, neither a live-answer echo.
                Assert.True(offer.Control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);
                ExecutionFactsOffer reopened = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, reopened.Control.Open(arrangement.Binding,
                    RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None).Status);
                ImmutableArray<RecordedCommand> replayed = ReadCommands(arrangement, reopened, arrangement.Binding);
                RecordedCommand firstRow = replayed.Single(f => f.Kind == CommandFactKind.Result
                    && f.Command.Admission.Reference.AdmissionId == "adm-1");
                Assert.Equal("adm-1", firstRow.Terminal.Basis.FactId);
                RecordedCommand secondRow = replayed.Single(f => f.Kind == CommandFactKind.Result
                    && f.Command.Admission.Reference.AdmissionId == "adm-2");
                Assert.Equal("adm-2", secondRow.Terminal.Basis.FactId);

                CommandWriteAnswer afterReopenAdmit = reopened.Commands.Admit(arrangement.Admission("adm-3", 3L),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal("adm-1", afterReopenAdmit.Terminal.Basis.FactId);
                Assert.True(reopened.Control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);
            }
        }

        //◆ Prove healthy exact retries and changed-value refusals after terminal and after closure.
        [Fact]
        public void CloseRecording_RefusesNewCommandsButConvergesEstablishedRetries()
        {
            using (var arrangement = new BoxArrangement("close-recording"))
            {
                ExecutionFactsOffer offer = arrangement.Offer();
                offer.Control.Open(arrangement.Binding, RecordOpenPurpose.Live, arrangement.Cut(),
                    CancellationToken.None);
                offer.Commands.Activate(arrangement.Snapshot(), arrangement.Cut(), CancellationToken.None);

                CommandAdmission admission = arrangement.Admission("adm-1", 1L);
                offer.Commands.Admit(admission, arrangement.Cut(), CancellationToken.None);
                ExecutionDecision decision = offer.Outcome.Propose(
                    new OutcomeFacts(new CommandOutcomeSummary(0, false, 0), null, null, null,
                        admission.Reference.Sequence, 4),
                    new OutcomeCommand(admission.Reference, admission.Meaning.Intent, admission.Classification,
                        CommandStage.Completed, ObjectiveResultKind.Failed, UncertaintyKind.None, null,
                        arrangement.Observed(51111111L)),
                    null);
                CommandWriteAnswer completed = offer.Commands.RecordResult(admission.Reference, null,
                    arrangement.LocallyFailed("closed before dispatch"), decision.Continuation, 0,
                    decision.Terminal, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, completed.Write.Status);

                var closure = new RecordingClosure("closure-1", completed.Terminal.Basis,
                    arrangement.Observed(51222222L));
                FactWriteAnswer closed = offer.Commands.CloseRecording(closure, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, closed.Status);

                //◆ Exact retry still converges after closure.
                FactWriteAnswer retried = offer.Commands.CloseRecording(closure, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, retried.Status);

                //◆ A changed closure under the same identity conflicts rather than silently sealing a second meaning.
                var changed = new RecordingClosure("closure-1", completed.Terminal.Basis,
                    arrangement.Observed(51333333L));
                FactWriteAnswer conflicted = offer.Commands.CloseRecording(changed, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, conflicted.Status);

                //◆ An exact retry of an already accepted live fact still converges: closure forbids only NEW keys.
                CommandWriteAnswer existingRetry = offer.Commands.Admit(arrangement.Admission("adm-1", 1L),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, existingRetry.Write.Status);

                //◆ A brand-new command is refused once the recording is closed.
                CommandWriteAnswer refusedNew = offer.Commands.Admit(arrangement.Admission("adm-2", 2L),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, refusedNew.Write.Status);
                Assert.Equal(RecordFault.Closed, refusedNew.Write.Fault);

                //◆ Close and reopen: the accepted closure and its named terminal basis are read back from disk.
                Assert.True(offer.Control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);
                ExecutionFactsOffer reopened = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, reopened.Control.Open(arrangement.Binding,
                    RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None).Status);
                RecordedCommand closureRow = ReadCommands(arrangement, reopened, arrangement.Binding)
                    .Single(f => f.Kind == CommandFactKind.RecordingClosed
                        && f.RecordingClosed.Identity == "closure-1");
                Assert.Equal(completed.Terminal.Basis.Kind, closureRow.RecordingClosed.Terminal.Kind);
                Assert.Equal(completed.Terminal.Basis.FactId, closureRow.RecordingClosed.Terminal.FactId);
                Assert.True(reopened.Control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);
            }
        }

        //◆ A changed source prefix/binding conflicts; no writer release is inferred from a proposed handoff.
        [Fact]
        public void BindHandoff_UsesExactAcceptedPrefixesWithoutCircularDigest()
        {
            using (var arrangement = new BoxArrangement("handoff"))
            {
                ExecutionFactsOffer offer = arrangement.Offer();
                offer.Control.Open(arrangement.Binding, RecordOpenPurpose.Live, arrangement.Cut(),
                    CancellationToken.None);
                offer.Commands.Activate(arrangement.Snapshot(), arrangement.Cut(), CancellationToken.None);

                CommandAdmission admission = arrangement.Admission("adm-1", 1L);
                offer.Commands.Admit(admission, arrangement.Cut(), CancellationToken.None);
                ExecutionDecision decision = offer.Outcome.Propose(
                    new OutcomeFacts(new CommandOutcomeSummary(0, false, 0), null, null, null,
                        admission.Reference.Sequence, 4),
                    new OutcomeCommand(admission.Reference, admission.Meaning.Intent, admission.Classification,
                        CommandStage.Completed, ObjectiveResultKind.Failed, UncertaintyKind.None, null,
                        arrangement.Observed(81111111L)),
                    null);
                CommandWriteAnswer completed = offer.Commands.RecordResult(admission.Reference, null,
                    arrangement.LocallyFailed("handed off before dispatch"), decision.Continuation, 0,
                    decision.Terminal, arrangement.Cut(), CancellationToken.None);
                TerminalBasis basis = completed.Terminal.Basis;
                var host = new ParticipantIdentity(4120, arrangement.Moment(1), "runtime-host");

                //◆ A real accepted Evidence prefix, established through the public Capture surface, never fabricated.
                FactWriteAnswer sampled = offer.Capture.RecordSample(MinimalSample(arrangement, "tick-1"),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, sampled.Status);
                RecordPrefix accepted = sampled.Prefix;
                Assert.NotNull(accepted);

                //◆ A changed binding/digest/extent is refused for naming a foreign source, BEFORE any handoff is
                //◆  accepted under this identity: the check is against the real accepted Evidence, never an
                //◆  empty slot that would pass anything.
                var wrongPrefix = new RecordPrefix(accepted.Binding, accepted.Stream, accepted.SourceId,
                    accepted.End + 1, accepted.LastSequence, "digest-wrong");
                var wrongHandoff = new HandoffFact("handoff-1", basis, ObservedEffect.None,
                    TerminalDeliveryStanding.Delivered, null, wrongPrefix, RecordFault.None, host,
                    arrangement.Observed(81222222L));
                FactWriteAnswer refused = offer.Commands.BindHandoff(wrongHandoff, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, refused.Status);
                Assert.Equal(RecordFault.ForeignBinding, refused.Fault);

                //◆ The correct accepted prefix is bound, and an exact retry converges on it.
                var handoff = new HandoffFact("handoff-1", basis, ObservedEffect.None,
                    TerminalDeliveryStanding.Delivered, null, accepted, RecordFault.None, host,
                    arrangement.Observed(81333333L));
                FactWriteAnswer bound = offer.Commands.BindHandoff(handoff, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, bound.Status);
                FactWriteAnswer retried = offer.Commands.BindHandoff(handoff, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, retried.Status);

                //◆ Accepting the handoff implies no writer release: this course is still the live writer afterward.
                CommandWriteAnswer stillWriting = offer.Commands.Admit(arrangement.Admission("adm-2", 2L),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, stillWriting.Write.Status);

                //◆ Close and reopen: the accepted handoff's exact Evidence prefix is read back from disk.
                Assert.True(offer.Control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);
                ExecutionFactsOffer reopened = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, reopened.Control.Open(arrangement.Binding,
                    RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None).Status);
                RecordedCommand handoffRow = ReadCommands(arrangement, reopened, arrangement.Binding)
                    .Single(f => f.Kind == CommandFactKind.Handoff && f.Handoff.Identity == "handoff-1");
                Assert.Equal(accepted.SourceId, handoffRow.Handoff.Evidence.SourceId);
                Assert.Equal(accepted.End, handoffRow.Handoff.Evidence.End);
                Assert.Equal(accepted.ChainDigest, handoffRow.Handoff.Evidence.ChainDigest);
                Assert.True(reopened.Control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);
            }
        }

    }
}
