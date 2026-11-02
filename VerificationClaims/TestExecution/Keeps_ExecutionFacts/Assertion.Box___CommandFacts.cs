//◆ Proves durable command, issuance and first-terminal convergence through the public Box API only.
//◆ Best-known arts: idempotency testing; causal failure controls; product-aware value arrangement.
//◇ Minimal sufficiency: one owned course per case; frozen-field mutation loops replace a test per field.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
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

        //◆ Lose the reply after landing; reopening/retrying cannot yield a second FreshIssued dispatch permission.
        [Fact]
        public void Issue_PermitsDispatchOnlyForFreshIssuedNeverExistingOrUncertain()
        { throw new System.NotImplementedException(); }

        //◆ Crash before/after durable acknowledgment; no accepted terminal exists without its supporting fact.
        [Fact]
        public void RecordResult_CommitsTheFactAndFirstTerminalAtomically()
        { throw new System.NotImplementedException(); }

        //◆ Differentiate provider loss, transport loss, generic unavailable and an unstarted operation.
        [Fact]
        public void RecordUncertainty_PreservesActualLossAndNeverFabricatesCompletion()
        { throw new System.NotImplementedException(); }

        //◆ Later evidence/status cannot replace the first accepted automation terminal.
        [Fact]
        public void RecordResult_KeepsFirstTerminalAcrossRetriesConflictsAndLaterFacts()
        { throw new System.NotImplementedException(); }

        //◆ Prove healthy exact retries and changed-value refusals after terminal and after closure.
        [Fact]
        public void CloseRecording_RefusesNewCommandsButConvergesEstablishedRetries()
        { throw new System.NotImplementedException(); }

        //◆ A changed source prefix/binding conflicts; no writer release is inferred from a proposed handoff.
        [Fact]
        public void BindHandoff_UsesExactAcceptedPrefixesWithoutCircularDigest()
        { throw new System.NotImplementedException(); }

        //◆ Session diagnostics keep unknown activity; no unrelated command or terminal is invented.
        //◇ Renamed from RecordUnassignedDiagnostics: that Commands-side write entry point is removed by
        //◇ ROOT-SESSION-DIAGNOSTICS-BACKEND18.md in favor of IRecordCapture.RecordSessionDiagnostics on the
        //◇ Evidence stream. This Box case remains owed; only its name tracks the surviving member.
        [Fact]
        public void RecordSessionDiagnostics_PreservesUnknownActivityAndExactSessionWithoutCommandAttribution()
        { throw new System.NotImplementedException(); }

    }
}
