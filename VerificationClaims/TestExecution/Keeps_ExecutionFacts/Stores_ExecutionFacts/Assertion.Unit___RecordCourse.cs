//◆ Scope: Check the Record course over real sources and controlled file-port failures.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts
{
    public sealed class RecordCourseTest
    {
        [Fact]
        public void ReadActivation_ReturnsTheFrozenFailureTailFromDurableBytes()
        {
            using (var arrangement = new RecordCourseArrangement("read-failure-tail"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                ActivationSnapshot activation = arrangement.Activation("meaning-tail", TimeSpan.FromMilliseconds(1500));
                Assert.Equal(FactWriteStatus.Committed, commands.Activate(activation, arrangement.Cut(),
                    CancellationToken.None).Status);

                ActivationRead stored = read.ReadActivation(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);

                Assert.Equal(RecordReadStatus.Read, stored.Status);
                Assert.Equal(1L, stored.Commands.LastSequence);
                Assert.Equal(activation.Policy.Digest, stored.Activation.Policy.Digest);
                Assert.Equal(TimeSpan.FromMilliseconds(1500), stored.Activation.Policy.Terms.Capture.FailureTail);
            }
        }

        //◆ Scope:        Round-trip a full admitted command through durable write, bounded read and confirmed close.
        [Fact]
        public void Course_RoundTripsActivationAdmissionIssuanceAndResultThroughABoundedAuthenticatedRead()
        {
            using (var arrangement = new RecordCourseArrangement("roundtrip"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordRead read);
                RecordOpenAnswer opened = control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, opened.Status);
                Assert.Equal(RecordFault.None, opened.Fault);
                Assert.Null(opened.Activation);
                Assert.Equal(0L, opened.Commands.LastSequence);
                Assert.Null(opened.Evidence);

                FactWriteAnswer activated = commands.Activate(arrangement.Activation("meaning-A"),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, activated.Status);

                CommandAdmission admission = arrangement.Admission("adm-1", 1L, "#user");
                CommandWriteAnswer admitted = commands.Admit(admission, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, admitted.Write.Status);
                Assert.Equal(CommandStage.Admitted, admitted.Command.Stage);
                Assert.Null(admitted.Terminal);

                IssueAnswer issued = commands.Issue(admission.Reference, arrangement.Operation("#user"), "attempt-1",
                    EffectReason.First, "first dispatch", arrangement.Cut(), CancellationToken.None);
                Assert.Equal(IssueStatus.FreshIssued, issued.Status);
                Assert.Equal("attempt-1", issued.Issuance.AttemptId);
                Assert.Equal(FactWriteStatus.Committed, issued.Write.Status);

                var proposal = new TerminalProposal(TerminalOutcome.Succeeded, 1L, arrangement.Observed(42345678L),
                    new TerminalBasis(BasisKind.Command, "adm-1"));
                CommandWriteAnswer completed = commands.RecordResult(admission.Reference, "attempt-1",
                    arrangement.Succeeded("provider-ok"), ContinuationKind.Continue, 0, proposal, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, completed.Write.Status);
                Assert.Equal(CommandStage.Completed, completed.Command.Stage);
                Assert.Equal(TerminalOutcome.Succeeded, completed.Terminal.Outcome);
                Assert.Equal("adm-1", completed.Terminal.Basis.FactId);

                FactWriteAnswer closed = commands.CloseRecording(new RecordingClosure("closure-1",
                    new TerminalBasis(BasisKind.Command, "adm-1"), arrangement.Observed(52345678L)),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, closed.Status);

                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(RecordFault.Missing, sources.Fault);
                Assert.Equal(5L, sources.Commands.LastSequence);
                Assert.Null(sources.Evidence);
                Assert.False(File.Exists(arrangement.EvidencePath));
                Assert.Null(sources.Finalized);
                Assert.Null(sources.FinalizedCommands);

                Assert.Equal(RecordReadStatus.Read, read.OpenCommands(arrangement.Root, sources.Commands,
                    out ICommandFactReader reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(20, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Equal(5, page.Facts.Length);
                Assert.Equal(6L, page.NextSequence);
                Assert.Equal(CommandFactKind.Activation, page.Facts[0].Kind);
                Assert.Equal("meaning-A", page.Facts[0].Activation.MeaningDigest);
                Assert.Equal("SuiteA.PageB", page.Facts[0].Activation.ExternalReferences.Test);
                Assert.Equal(3, page.Facts[0].Activation.Settings.SoftFailureMaximum);
                Assert.Equal(720, page.Facts[0].Activation.Policy.Terms.Capture.FrameHeight);
                Assert.Equal(TimeSpan.Zero, page.Facts[0].Activation.Policy.Terms.Capture.FailureTail);
                Assert.Equal(TriggerClass.BlockingFailure,
                    page.Facts[0].Activation.Policy.Terms.Obligations[1].TriggerClass);
                Assert.Equal(4120, page.Facts[0].Activation.Host.Pid);
                Assert.Equal(arrangement.Moment(11), page.Facts[0].Activation.Host.StartTime);
                Assert.Equal(CommandFactKind.Admission, page.Facts[1].Kind);
                Assert.Equal("#user", page.Facts[1].Command.Admission.Meaning.OriginalTarget);
                Assert.Equal(3, page.Facts[1].Command.Admission.Meaning.OriginalFields.Length);
                Assert.Null(page.Facts[1].Command.Admission.Meaning.OriginalFields[1]);
                Assert.Equal("", page.Facts[1].Command.Admission.Meaning.OriginalFields[2]);
                Assert.Equal("row-3", page.Facts[1].Command.Admission.Meaning.ReadSelection.RowKey);
                Assert.Equal(CommandFactKind.Issuance, page.Facts[2].Kind);
                Assert.Equal("attempt-1", page.Facts[2].Command.Issuance.AttemptId);
                Assert.Equal(EffectReason.First, page.Facts[2].Command.Issuance.Reason);
                Assert.Equal(CommandFactKind.Result, page.Facts[3].Kind);
                Assert.Equal(ObjectiveResultKind.Succeeded, page.Facts[3].Command.Result.Kind);
                Assert.Equal("provider-ok", page.Facts[3].Command.Result.Observations.ProviderCode);
                Assert.Equal("observed-name",
                    page.Facts[3].Command.Result.Observations.Details[0].Cells[0].ProtectedObserved);
                Assert.Equal(17, page.Facts[3].Command.Result.Observations.Diagnostics[0].OmittedBytes);
                Assert.Equal(2, page.Facts[3].Command.Result.Observations.Polls.Length);
                Assert.Equal(TimeSpan.FromMilliseconds(1234), page.Facts[3].Command.Result.Observations.Elapsed);
                Assert.Equal(TerminalOutcome.Succeeded, page.Facts[3].Terminal.Outcome);
                Assert.Equal(CommandFactKind.RecordingClosed, page.Facts[4].Kind);
                Assert.Equal("closure-1", page.Facts[4].RecordingClosed.Identity);

                CommandPage end = reader.ReadNext(20, arrangement.MaximumRowBytes, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.End, end.Status);
                Assert.Empty(end.Facts);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);

                RecordCloseAnswer retired = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed);
                Assert.True(retired.EvidenceClosed);
                Assert.Equal(RecordFault.None, retired.Fault);
            }
        }

        //◆ Scope:        Exercise single-writer exclusion using real courses and handles rather than a canned Busy
        //◆               response.
        [Fact]
        public void Open_IsBusyForARealCompetingCourseAndRecoversForAHealthySuccessorAfterRelease()
        {
            using (var arrangement = new RecordCourseArrangement("contender"))
            {
                arrangement.Course(out IRecordControl first, out IRecordCommands firstCommands,
                    out IRecordRead firstRead);
                Assert.Equal(RecordOpenStatus.Opened, first.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, firstCommands.Activate(arrangement.Activation("meaning-B"),
                    arrangement.Cut(), CancellationToken.None).Status);

                arrangement.Course(out IRecordControl second, out IRecordCommands secondCommands,
                    out IRecordRead secondRead);
                RecordOpenAnswer contended = second.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Busy, contended.Status);
                Assert.Equal(RecordFault.Busy, contended.Fault);
                Assert.Null(contended.Commands);

                RecordCloseAnswer released = first.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(released.CommandsClosed && released.EvidenceClosed);

                RecordOpenAnswer successor = second.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, successor.Status);
                Assert.Equal("meaning-B", successor.Activation.MeaningDigest);
                Assert.Equal(1L, successor.Commands.LastSequence);

                FactWriteAnswer reactivated = secondCommands.Activate(arrangement.Activation("meaning-B"),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, reactivated.Status);
                Assert.Equal(FactWriteStatus.Committed, secondCommands.Admit(arrangement.Admission("adm-9", 1L,
                    "#next"), arrangement.Cut(), CancellationToken.None).Write.Status);
            }
        }

        //◆ Invariant:    Use a distinct value-equal snapshot so convergence cannot depend on reference identity.
        [Fact]
        public void Activate_ConvergesForAValueEqualRetryAndConflictsForAChangedFrozenField()
        {
            using (var arrangement = new RecordCourseArrangement("converge"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordRead read);
                control.Open(arrangement.Binding, RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None);
                ActivationSnapshot first = arrangement.Activation("meaning-C");
                ActivationSnapshot retry = arrangement.Activation("meaning-C");
                Assert.NotSame(first, retry);
                Assert.Equal(FactWriteStatus.Committed,
                    commands.Activate(first, arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Existing,
                    commands.Activate(retry, arrangement.Cut(), CancellationToken.None).Status);
                FactWriteAnswer changed = commands.Activate(arrangement.Activation("meaning-C-changed"),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, changed.Status);

                CommandAdmission admission = arrangement.Admission("adm-2", 1L, "#user");
                Assert.Equal(FactWriteStatus.Committed,
                    commands.Admit(admission, arrangement.Cut(), CancellationToken.None).Write.Status);
                Assert.Equal(FactWriteStatus.Existing,
                    commands.Admit(arrangement.Admission("adm-2", 1L, "#user"), arrangement.Cut(),
                        CancellationToken.None).Write.Status);
                Assert.Equal(FactWriteStatus.Conflict,
                    commands.Admit(arrangement.Admission("adm-2", 1L, "#other"), arrangement.Cut(),
                        CancellationToken.None).Write.Status);

                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(2L, sources.Commands.LastSequence);
            }
        }

        [Fact]
        public void Issue_PermitsDispatchOnceAndAnswersExistingForEveryLaterRequest()
        {
            using (var arrangement = new RecordCourseArrangement("issue-once"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordRead read);
                control.Open(arrangement.Binding, RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None);
                commands.Activate(arrangement.Activation("meaning-D"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admission = arrangement.Admission("adm-3", 1L, "#user");
                commands.Admit(admission, arrangement.Cut(), CancellationToken.None);

                IssueAnswer fresh = commands.Issue(admission.Reference, arrangement.Operation("#user"), "attempt-1",
                    EffectReason.First, "first", arrangement.Cut(), CancellationToken.None);
                Assert.Equal(IssueStatus.FreshIssued, fresh.Status);

                IssueAnswer again = commands.Issue(admission.Reference, arrangement.Operation("#user"), "attempt-1",
                    EffectReason.First, "first", arrangement.Cut(), CancellationToken.None);
                Assert.Equal(IssueStatus.ExistingIssuance, again.Status);
                Assert.Equal("attempt-1", again.Issuance.AttemptId);

                IssueAnswer second = commands.Issue(admission.Reference, arrangement.Operation("#user"), "attempt-2",
                    EffectReason.ProvenIdempotent, "retry", arrangement.Cut(), CancellationToken.None);
                Assert.Equal(IssueStatus.ExistingIssuance, second.Status);
                Assert.Equal("attempt-1", second.Issuance.AttemptId);

                //◆ Invariant:    Issue validates the operation and execution before returning any accepted answer.
                IssueAnswer foreign = commands.Issue(admission.Reference, arrangement.Operation("#different"),
                    "attempt-1", EffectReason.First, "first", arrangement.Cut(), CancellationToken.None);
                Assert.Equal(IssueStatus.Refused, foreign.Status);
                Assert.Equal(RecordFault.ForeignBinding, foreign.Write.Fault);
                Assert.Null(foreign.Issuance);
                Assert.Null(foreign.ExistingResult);

                var foreignExecution = new CommandReference("exec-somewhere-else", "adm-3",
                    admission.Reference.Sequence);
                IssueAnswer elsewhere = commands.Issue(foreignExecution, arrangement.Operation("#user"), "attempt-1",
                    EffectReason.First, "first", arrangement.Cut(), CancellationToken.None);
                Assert.Equal(IssueStatus.Refused, elsewhere.Status);
                Assert.Equal(RecordFault.ForeignBinding, elsewhere.Write.Fault);
                Assert.Null(elsewhere.Issuance);

                var foreignSequence = new CommandReference(arrangement.ExecutionId, "adm-3",
                    admission.Reference.Sequence + 40L);
                IssueAnswer shifted = commands.Issue(foreignSequence, arrangement.Operation("#user"), "attempt-1",
                    EffectReason.First, "first", arrangement.Cut(), CancellationToken.None);
                Assert.Equal(IssueStatus.Refused, shifted.Status);
                Assert.Equal(RecordFault.ForeignBinding, shifted.Write.Fault);
                Assert.Null(shifted.Issuance);

                //◆ Invariant:    A lawful command reference cannot stand in for a foreign operation binding.
                ExecutionBinding own = arrangement.Binding;
                ExecutionBinding[] elsewhereBindings =
                {
                    new ExecutionBinding(new StorageRoot(own.Root.Identity + "-other"), own.ExecutionId, own.ActivationId),
                    new ExecutionBinding(own.Root, "exec-somewhere-else", own.ActivationId),
                    new ExecutionBinding(own.Root, own.ExecutionId, own.ActivationId + "-other"),
                };
                foreach (ExecutionBinding bound in elsewhereBindings)
                {
                    var operation = new OperationBinding(bound, CommandIntent.EnterText, "session-1", "#user",
                        "input-digest-9");
                    IssueAnswer misbound = commands.Issue(admission.Reference, operation, "attempt-1",
                        EffectReason.First, "first", arrangement.Cut(), CancellationToken.None);
                    Assert.Equal(IssueStatus.Refused, misbound.Status);
                    Assert.Equal(RecordFault.ForeignBinding, misbound.Write.Fault);
                    Assert.Null(misbound.Issuance);
                }

                //◆ Invariant:    RecordResult requires the exact command and its accepted issuance when present.
                CommandWriteAnswer foreignResult = commands.RecordResult(
                    new CommandReference("exec-somewhere-else", "adm-3", admission.Reference.Sequence), "attempt-1",
                    arrangement.Succeeded("provider-ok"), ContinuationKind.Continue, 0, null, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, foreignResult.Write.Status);
                Assert.Equal(RecordFault.ForeignBinding, foreignResult.Write.Fault);
                Assert.Null(foreignResult.Command);

                CommandWriteAnswer shiftedResult = commands.RecordResult(
                    new CommandReference(arrangement.ExecutionId, "adm-3", admission.Reference.Sequence + 40L),
                    "attempt-1", arrangement.Succeeded("provider-ok"), ContinuationKind.Continue, 0, null,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, shiftedResult.Write.Status);
                Assert.Equal(RecordFault.ForeignBinding, shiftedResult.Write.Fault);
                Assert.Null(shiftedResult.Command);

                commands.RecordResult(admission.Reference, "attempt-1", arrangement.Succeeded("provider-ok"),
                    ContinuationKind.Continue, 0, null, arrangement.Cut(), CancellationToken.None);
                IssueAnswer afterResult = commands.Issue(admission.Reference, arrangement.Operation("#user"),
                    "attempt-3", EffectReason.First, "late", arrangement.Cut(), CancellationToken.None);
                Assert.Equal(IssueStatus.ExistingResult, afterResult.Status);
                Assert.Equal(ObjectiveResultKind.Succeeded, afterResult.ExistingResult.Kind);
                Assert.Equal("attempt-1", afterResult.Issuance.AttemptId);

                IssueAnswer foreignAfterResult = commands.Issue(
                    new CommandReference("exec-somewhere-else", "adm-3", admission.Reference.Sequence),
                    arrangement.Operation("#user"), "attempt-1", EffectReason.First, "first", arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(IssueStatus.Refused, foreignAfterResult.Status);
                Assert.Equal(RecordFault.ForeignBinding, foreignAfterResult.Write.Fault);
                Assert.Null(foreignAfterResult.ExistingResult);
            }
        }

        [Fact]
        public void ReadNext_BoundsThePrefixAndContinuesFromTheExactBoundaryRow()
        {
            using (var arrangement = new RecordCourseArrangement("bounded-read"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordRead read);
                control.Open(arrangement.Binding, RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None);
                commands.Activate(arrangement.Activation("meaning-E"), arrangement.Cut(), CancellationToken.None);
                for (int i = 1; i <= 4; i++)
                    commands.Admit(arrangement.Admission("adm-" + i.ToString(), i, "#f" + i.ToString()),
                        arrangement.Cut(), CancellationToken.None);

                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(5L, sources.Commands.LastSequence);
                read.OpenCommands(arrangement.Root, sources.Commands, out ICommandFactReader reader, arrangement.Cut(),
                    CancellationToken.None);
                arrangement.Retain(reader);

                CommandPage firstPage = reader.ReadNext(2, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, firstPage.Status);
                Assert.Equal(2, firstPage.Facts.Length);
                Assert.Equal(1L, firstPage.Facts[0].Sequence);
                Assert.Equal(2L, firstPage.Facts[1].Sequence);
                Assert.Equal(3L, firstPage.NextSequence);

                CommandPage secondPage = reader.ReadNext(2, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(3L, secondPage.Facts[0].Sequence);
                Assert.Equal("adm-2", secondPage.Facts[0].Command.Admission.Reference.AdmissionId);
                Assert.Equal(4L, secondPage.Facts[1].Sequence);

                CommandPage rest = reader.ReadNext(10, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(1, rest.Facts.Length);
                Assert.Equal(5L, rest.Facts[0].Sequence);
                Assert.Equal(6L, rest.NextSequence);
                Assert.Equal(RecordReadStatus.End, reader.ReadNext(10, arrangement.MaximumRowBytes * 8,
                    arrangement.Cut(), CancellationToken.None).Status);
                reader.Close(arrangement.Cut(), CancellationToken.None);

                read.OpenCommands(arrangement.Root, sources.Commands, out ICommandFactReader tight, arrangement.Cut(),
                    CancellationToken.None);
                arrangement.Retain(tight);
                CommandPage refused = tight.ReadNext(10, 8L, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Refused, refused.Status);
                Assert.Equal(RecordFault.Capacity, refused.Fault);
                Assert.Empty(refused.Facts);
                tight.Close(arrangement.Cut(), CancellationToken.None);
            }
        }

        //◆ Scope:        Use byte-level framing mutations at independently computed frame boundaries.
        [Fact]
        public void Open_SeparatesATornUnacknowledgedTailFromCompleteCommittedDamage()
        {
            using (var arrangement = new RecordCourseArrangement("damage"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordRead read);
                control.Open(arrangement.Binding, RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None);
                commands.Activate(arrangement.Activation("meaning-F"), arrangement.Cut(), CancellationToken.None);
                commands.Admit(arrangement.Admission("adm-4", 1L, "#user"), arrangement.Cut(),
                    CancellationToken.None);
                control.Close(arrangement.Cut(), CancellationToken.None);

                byte[] healthy = File.ReadAllBytes(arrangement.CommandsPath);
                int[] starts = FrameStarts(healthy);
                Assert.Equal(3, starts.Length);

                int torn = starts[2] + 6;
                byte[] cut = new byte[torn];
                Array.Copy(healthy, cut, torn);
                File.WriteAllBytes(arrangement.CommandsPath, cut);
                arrangement.Course(out IRecordControl afterTear, out IRecordCommands tearCommands,
                    out IRecordRead tearRead);
                RecordOpenAnswer tornOpen = afterTear.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Refused, tornOpen.Status);
                Assert.Equal(RecordFault.IncompleteTail, tornOpen.Fault);
                Assert.Equal(torn, new FileInfo(arrangement.CommandsPath).Length);

                byte[] damaged = new byte[healthy.Length];
                Array.Copy(healthy, damaged, healthy.Length);
                int inside = starts[1] + 20;
                damaged[inside] = (byte)(damaged[inside] ^ 0x5A);
                File.WriteAllBytes(arrangement.CommandsPath, damaged);
                arrangement.Course(out IRecordControl afterDamage, out IRecordCommands damageCommands,
                    out IRecordRead damageRead);
                RecordOpenAnswer corruptOpen = afterDamage.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Refused, corruptOpen.Status);
                Assert.Equal(RecordFault.Corrupt, corruptOpen.Fault);
                Assert.Equal(healthy.Length, new FileInfo(arrangement.CommandsPath).Length);

                File.WriteAllBytes(arrangement.CommandsPath, healthy);
                arrangement.Course(out IRecordControl restored, out IRecordCommands restoredCommands,
                    out IRecordRead restoredRead);
                RecordOpenAnswer reopened = restored.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, reopened.Status);
                Assert.Equal("meaning-F", reopened.Activation.MeaningDigest);
            }
        }

        //◆ Invariant:    Keep an independently reached unavailable case so generic unavailability cannot stand in for
        //◆               all refusals.
        [Fact]
        public void Open_SeparatesARefusedSourceFromAnUnavailableOne()
        {
            using (var arrangement = new RecordCourseArrangement("open-status"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordRead read);
                control.Open(arrangement.Binding, RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None);
                commands.Activate(arrangement.Activation("meaning-L"), arrangement.Cut(), CancellationToken.None);
                RecordCloseAnswer released = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(released.CommandsClosed && released.EvidenceClosed);

                arrangement.Course(out IRecordControl foreign, out IRecordCommands foreignCommands,
                    out IRecordRead foreignRead);
                RecordOpenAnswer disagreeing = foreign.Open(arrangement.ForeignActivationBinding(),
                    RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Refused, disagreeing.Status);
                Assert.Equal(RecordFault.ForeignBinding, disagreeing.Fault);
                Assert.Null(disagreeing.Commands);
                Assert.Null(disagreeing.Activation);

                arrangement.Course(out IRecordControl blocked, out IRecordCommands blockedCommands,
                    out IRecordRead blockedRead);
                RecordOpenAnswer unreachable = blocked.Open(arrangement.BlockedFolderBinding("open"),
                    RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Unavailable, unreachable.Status);
                Assert.Equal(RecordFault.IoFailure, unreachable.Fault);
                Assert.Null(unreachable.Commands);

                arrangement.Course(out IRecordControl healthy, out IRecordCommands healthyCommands,
                    out IRecordRead healthyRead);
                RecordOpenAnswer reopened = healthy.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, reopened.Status);
                Assert.Equal("meaning-L", reopened.Activation.MeaningDigest);
            }
        }

        //◆ Invariant:    Construct a lapsed cut directly to establish elapsed-first behavior without waiting.
        [Fact]
        public void Write_RefusesANewSubmissionAfterTheOriginalCutWhileOwnedCloseStillCompletes()
        {
            using (var arrangement = new RecordCourseArrangement("elapsed"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordRead read);
                control.Open(arrangement.Binding, RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None);
                commands.Activate(arrangement.Activation("meaning-G"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admission = arrangement.Admission("adm-5", 1L, "#user");
                commands.Admit(admission, arrangement.Cut(), CancellationToken.None);
                commands.Issue(admission.Reference, arrangement.Operation("#user"), "attempt-1", EffectReason.First,
                    "first", arrangement.Cut(), CancellationToken.None);
                long before = new FileInfo(arrangement.CommandsPath).Length;

                CommandWriteAnswer late = commands.RecordResult(admission.Reference, "attempt-1",
                    arrangement.Succeeded("provider-ok"), ContinuationKind.Continue, 0, null, arrangement.Lapsed(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Expired, late.Write.Status);
                Assert.Null(late.Command);
                Assert.Equal(before, new FileInfo(arrangement.CommandsPath).Length);

                CommandWriteAnswer withdrawn;
                using (var withdraw = new CancellationTokenSource())
                {
                    withdraw.Cancel();
                    withdrawn = commands.RecordResult(admission.Reference, "attempt-1",
                        arrangement.Succeeded("provider-ok"), ContinuationKind.Continue, 0, null, arrangement.Cut(),
                        withdraw.Token);
                }
                Assert.Equal(FactWriteStatus.Cancelled, withdrawn.Write.Status);
                Assert.Equal(before, new FileInfo(arrangement.CommandsPath).Length);

                CommandWriteAnswer accepted = commands.RecordResult(admission.Reference, "attempt-1",
                    arrangement.Succeeded("provider-ok"), ContinuationKind.Continue, 0, null, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, accepted.Write.Status);

                RecordCloseAnswer retired = control.Close(arrangement.Lapsed(), CancellationToken.None);
                Assert.True(retired.CommandsClosed);
                Assert.True(retired.EvidenceClosed);
            }
        }

        //◆ Scope:
        //◆   Covers:     Inject a flush refusal at the controlled Record file port and count re-flush versus new
        //◆               append.
        //◆   Excludes:   An operating-system crash or native flush interruption.
        [Fact]
        public void Write_AnswersUncertainUntilAnExactRetryReflushesTheSubmittedPrefix()
        {
            using (var arrangement = new RecordCourseArrangement("uncertain-reflush"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl control, out IRecordCommands commands,
                    out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-H"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admission = arrangement.Admission("adm-6", 1L, "#user");
                int appendsBefore = ports.Appends;
                int flushesBefore = ports.Flushes;

                ports.FaultNextFlush();
                CommandWriteAnswer uncertain = commands.Admit(admission, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(0, ports.FlushFaultsOwed);
                Assert.Equal(FactWriteStatus.Uncertain, uncertain.Write.Status);
                Assert.Equal(RecordFault.IoFailure, uncertain.Write.Fault);
                Assert.Null(uncertain.Command);
                Assert.Equal(appendsBefore + 1, ports.Appends);
                Assert.Equal(flushesBefore + 1, ports.Flushes);

                CommandWriteAnswer converged = commands.Admit(arrangement.Admission("adm-6", 1L, "#user"),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, converged.Write.Status);
                Assert.Equal("#user", converged.Command.Admission.Meaning.OriginalTarget);
                Assert.Equal(appendsBefore + 1, ports.Appends);
                Assert.Equal(flushesBefore + 2, ports.Flushes);

                CommandWriteAnswer settled = commands.Admit(arrangement.Admission("adm-6", 1L, "#user"),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, settled.Write.Status);
                Assert.Equal(appendsBefore + 1, ports.Appends);
                Assert.Equal(flushesBefore + 2, ports.Flushes);

                CommandWriteAnswer conflicting = commands.Admit(arrangement.Admission("adm-6", 1L, "#other"),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, conflicting.Write.Status);
                Assert.Equal(appendsBefore + 1, ports.Appends);

                control.Close(arrangement.Cut(), CancellationToken.None);
                arrangement.Course(out IRecordControl reopened, out IRecordCommands reopenedCommands,
                    out IRecordRead reopenedRead);
                RecordOpenAnswer again = reopened.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, again.Status);
                Assert.Equal(2L, again.Commands.LastSequence);
                Assert.Equal(FactWriteStatus.Existing, reopenedCommands.Admit(arrangement.Admission("adm-6", 1L,
                    "#user"), arrangement.Cut(), CancellationToken.None).Write.Status);
            }
        }

        //◆ Scope:
        //◆   Covers:     Lifecycle-write answers with no latch, the write's own latch, an earlier latch against a
        //◆               different proposal, exact convergence and a conflicting payload.
        //◆   Excludes:   Uncertain flush, covered by the next case.
        [Fact]
        public void RecordLifecycle_AnswersTheFirstLatchedTerminalOnEveryAcceptedWrite()
        {
            using (var arrangement = new RecordCourseArrangement("lifecycle-latch-answer"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-LA"), arrangement.Cut(), CancellationToken.None);

                FactWriteAnswer none = commands.RecordLifecycle(arrangement.Lifecycle("life-LA0",
                    LifecycleFactKind.BoundaryObservation, null), null, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, none.Status);
                Assert.Null(none.Terminal);

                var interrupted = new TerminalProposal(TerminalOutcome.Interrupted, 0L,
                    arrangement.Observed(72345680L), new TerminalBasis(BasisKind.Lifecycle, "life-LA1"));
                FactWriteAnswer own = commands.RecordLifecycle(arrangement.Lifecycle("life-LA1",
                    LifecycleFactKind.RunnerLost, null), interrupted, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, own.Status);
                AssertLatchedLifecycle(own.Terminal);

                LifecycleFact ended = arrangement.Lifecycle("life-LA2", LifecycleFactKind.NormalEnd, null);
                var succeeded = new TerminalProposal(TerminalOutcome.Succeeded, 0L, arrangement.Observed(72345690L),
                    new TerminalBasis(BasisKind.Lifecycle, "life-LA2"));
                FactWriteAnswer later = commands.RecordLifecycle(ended, succeeded, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, later.Status);
                AssertLatchedLifecycle(later.Terminal);

                FactWriteAnswer converged = commands.RecordLifecycle(ended, succeeded, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, converged.Status);
                AssertLatchedLifecycle(converged.Terminal);

                FactWriteAnswer conflicting = commands.RecordLifecycle(ended, interrupted, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, conflicting.Status);
                Assert.Null(conflicting.Terminal);
            }
        }

        //◆ Scope:
        //◆   Covers:     Inject flush refusals at the controlled port around a terminal-bearing lifecycle write and
        //◆               its exact retries.
        //◆   Excludes:   An operating-system crash or native flush interruption.
        [Fact]
        public void RecordLifecycle_CarriesNoTerminalWhileUncertainAndTheLatchOnceItsRetryConverges()
        {
            using (var arrangement = new RecordCourseArrangement("lifecycle-latch-uncertain"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl control, out IRecordCommands commands,
                    out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-LU"), arrangement.Cut(), CancellationToken.None);
                LifecycleFact lost = arrangement.Lifecycle("life-LA1", LifecycleFactKind.RunnerLost, null);
                var interrupted = new TerminalProposal(TerminalOutcome.Interrupted, 0L,
                    arrangement.Observed(72345680L), new TerminalBasis(BasisKind.Lifecycle, "life-LA1"));
                int appendsBefore = ports.Appends;

                ports.FaultNextFlush();
                FactWriteAnswer unproved = commands.RecordLifecycle(lost, interrupted, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Uncertain, unproved.Status);
                Assert.Null(unproved.Terminal);
                Assert.Equal(appendsBefore + 1, ports.Appends);

                ports.FaultNextFlush();
                FactWriteAnswer stillUnproved = commands.RecordLifecycle(lost, interrupted, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Uncertain, stillUnproved.Status);
                Assert.Null(stillUnproved.Terminal);

                FactWriteAnswer converged = commands.RecordLifecycle(lost, interrupted, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, converged.Status);
                AssertLatchedLifecycle(converged.Terminal);
                Assert.Equal(appendsBefore + 1, ports.Appends);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compare literal values rather than the proposal object.
        //◇   Because:    The Record builds its own snapshot, so only its values can show which proposal latched.
        private static void AssertLatchedLifecycle(TerminalSnapshot terminal)
        {
            Assert.NotNull(terminal);
            Assert.Equal("life-LA1", terminal.Identity);
            Assert.Equal(TerminalOutcome.Interrupted, terminal.Outcome);
            Assert.Equal(BasisKind.Lifecycle, terminal.Basis.Kind);
            Assert.Equal("life-LA1", terminal.Basis.FactId);
            Assert.Equal(72345680L, terminal.Observed.SourceTick);
        }

        //◆ Scope:
        //◆   Covers:     Refuse flush for issuance and result at the controlled port. Check dispatch remains
        //◆               unauthorized until the original prefix is proved durable.
        //◆   Excludes:   A process crash.
        [Fact]
        public void Issue_SettlesTheUnprovedPrefixBeforeAnsweringExistingFromAnAcceptedRow()
        {
            using (var arrangement = new RecordCourseArrangement("issue-settle"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl control, out IRecordCommands commands,
                    out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-K"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admission = arrangement.Admission("adm-10", 1L, "#user");
                Assert.Equal(FactWriteStatus.Committed, commands.Admit(admission, arrangement.Cut(),
                    CancellationToken.None).Write.Status);
                int appends = ports.Appends;
                int flushes = ports.Flushes;

                ports.FaultNextFlush();
                IssueAnswer uncertain = commands.Issue(admission.Reference, arrangement.Operation("#user"),
                    "attempt-1", EffectReason.First, "first", arrangement.Cut(), CancellationToken.None);
                Assert.Equal(IssueStatus.Uncertain, uncertain.Status);
                Assert.Equal(FactWriteStatus.Uncertain, uncertain.Write.Status);
                Assert.Null(uncertain.Issuance);
                Assert.Equal(appends + 1, ports.Appends);
                Assert.Equal(flushes + 1, ports.Flushes);

                ports.FaultNextFlush();
                IssueAnswer stillUncertain = commands.Issue(admission.Reference, arrangement.Operation("#user"),
                    "attempt-1", EffectReason.First, "first", arrangement.Cut(), CancellationToken.None);
                Assert.Equal(IssueStatus.Uncertain, stillUncertain.Status);
                Assert.Equal(FactWriteStatus.Uncertain, stillUncertain.Write.Status);
                Assert.Null(stillUncertain.Issuance);
                Assert.Equal(appends + 1, ports.Appends);
                Assert.Equal(flushes + 2, ports.Flushes);

                IssueAnswer converged = commands.Issue(admission.Reference, arrangement.Operation("#user"),
                    "attempt-1", EffectReason.First, "first", arrangement.Cut(), CancellationToken.None);
                Assert.Equal(IssueStatus.ExistingIssuance, converged.Status);
                Assert.Equal(FactWriteStatus.Existing, converged.Write.Status);
                Assert.Equal("attempt-1", converged.Issuance.AttemptId);
                Assert.Equal(appends + 1, ports.Appends);
                Assert.Equal(flushes + 3, ports.Flushes);

                IssueAnswer again = commands.Issue(admission.Reference, arrangement.Operation("#user"), "attempt-2",
                    EffectReason.ProvenIdempotent, "retry", arrangement.Cut(), CancellationToken.None);
                Assert.Equal(IssueStatus.ExistingIssuance, again.Status);
                Assert.Equal("attempt-1", again.Issuance.AttemptId);
                Assert.Equal(appends + 1, ports.Appends);
                Assert.Equal(flushes + 3, ports.Flushes);

                ports.FaultNextFlush();
                CommandWriteAnswer uncertainResult = commands.RecordResult(admission.Reference, "attempt-1",
                    arrangement.Succeeded("provider-ok"), ContinuationKind.Continue, 0, null, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Uncertain, uncertainResult.Write.Status);
                Assert.Null(uncertainResult.Command);
                IssueAnswer afterUncertainResult = commands.Issue(admission.Reference, arrangement.Operation("#user"),
                    "attempt-1", EffectReason.First, "first", arrangement.Cut(), CancellationToken.None);
                Assert.Equal(IssueStatus.ExistingResult, afterUncertainResult.Status);
                Assert.Equal(FactWriteStatus.Existing, afterUncertainResult.Write.Status);
                Assert.Equal(appends + 2, ports.Appends);

                RecordCloseAnswer retired = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed && retired.EvidenceClosed);
            }
        }

        //◆ Scope:
        //◆   Covers:     Call Close reentrantly inside a submitted append to test held slot handling.
        //◆   Excludes:   A separately held OS thread or file operation.
        [Fact]
        public void Close_IsRefusedBusyWhileThisCoursesOwnCommandsOperationIsInFlight()
        {
            using (var arrangement = new RecordCourseArrangement("close-in-flight"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl control, out IRecordCommands commands,
                    out IRecordRead read);
                control.Open(arrangement.Binding, RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None);
                commands.Activate(arrangement.Activation("meaning-I"), arrangement.Cut(), CancellationToken.None);

                ports.CloseDuringNextAppend(control, RecordStream.Commands);
                CommandWriteAnswer admitted = commands.Admit(arrangement.Admission("adm-7", 1L, "#user"),
                    arrangement.Cut(), CancellationToken.None);
                RecordCloseAnswer refused = ports.CloseDuringAppendAnswer;
                Assert.NotNull(refused);
                Assert.False(refused.CommandsClosed);
                Assert.False(refused.EvidenceClosed);
                Assert.Equal(RecordFault.Busy, refused.Fault);
                Assert.Equal(FactWriteStatus.Committed, admitted.Write.Status);

                RecordCloseAnswer retired = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed);
                Assert.True(retired.EvidenceClosed);
                Assert.Equal(RecordFault.None, retired.Fault);
            }
        }

        //◆ Scope:        Use isolated physical copies to omit, damage or swap a stream without changing the origin.
        [Fact]
        public void ReadSources_KeepsValidCommandsAndSeparatesAbsentEvidenceFromDamagedEvidence()
        {
            using (var arrangement = new RecordCourseArrangement("evidence-tuple"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordRead read);
                control.Open(arrangement.Binding, RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None);
                commands.Activate(arrangement.Activation("meaning-J"), arrangement.Cut(), CancellationToken.None);
                commands.Admit(arrangement.Admission("adm-8", 1L, "#user"), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, capture.RecordSample(arrangement.Sample("tick-J", 41.5),
                    arrangement.Cut(), CancellationToken.None).Status);
                control.Close(arrangement.Cut(), CancellationToken.None);

                SourceRead whole = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, whole.Status);
                Assert.Equal(RecordFault.None, whole.Fault);
                Assert.NotNull(whole.Evidence);
                Assert.Equal(1L, whole.Evidence.LastSequence);

                StorageRoot commandsOnly = arrangement.CopiedRoot("commands-only", false);
                SourceRead absent = read.ReadSources(commandsOnly, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, absent.Status);
                Assert.Equal(RecordFault.Missing, absent.Fault);
                Assert.Null(absent.Evidence);
                Assert.NotNull(absent.Commands);
                Assert.Equal(whole.Commands.SourceId, absent.Commands.SourceId);
                Assert.Equal(whole.Commands.ChainDigest, absent.Commands.ChainDigest);
                Assert.Equal(whole.Commands.LastSequence, absent.Commands.LastSequence);

                StorageRoot torn = arrangement.CopiedRoot("evidence-torn", true);
                string tornEvidence = arrangement.CopiedEvidencePath(torn);
                byte[] evidenceBytes = File.ReadAllBytes(tornEvidence);
                byte[] shortened = new byte[evidenceBytes.Length - 9];
                Array.Copy(evidenceBytes, shortened, shortened.Length);
                File.WriteAllBytes(tornEvidence, shortened);
                SourceRead incomplete = read.ReadSources(torn, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Incomplete, incomplete.Status);
                Assert.Equal(RecordFault.IncompleteTail, incomplete.Fault);
                Assert.Null(incomplete.Evidence);
                Assert.NotNull(incomplete.Commands);
                Assert.Equal(whole.Commands.SourceId, incomplete.Commands.SourceId);

                StorageRoot corrupt = arrangement.CopiedRoot("evidence-corrupt", true);
                string corruptEvidence = arrangement.CopiedEvidencePath(corrupt);
                byte[] damaged = File.ReadAllBytes(corruptEvidence);
                damaged[20] = (byte)(damaged[20] ^ 0x3C);
                File.WriteAllBytes(corruptEvidence, damaged);
                SourceRead unavailable = read.ReadSources(corrupt, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Unavailable, unavailable.Status);
                Assert.Equal(RecordFault.Corrupt, unavailable.Fault);
                Assert.Null(unavailable.Evidence);
                Assert.NotNull(unavailable.Commands);
                Assert.Equal(whole.Commands.LastSequence, unavailable.Commands.LastSequence);

                //◆ Invariant:    An authentic Commands stream cannot stand in for Evidence at the same copied path.
                StorageRoot swapped = arrangement.CopiedRoot("evidence-swapped", true);
                File.Copy(Path.Combine(swapped.Identity, arrangement.ExecutionId, "commands.mrf"),
                    arrangement.CopiedEvidencePath(swapped), true);
                SourceRead foreignStream = read.ReadSources(swapped, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Unavailable, foreignStream.Status);
                Assert.Equal(RecordFault.ForeignBinding, foreignStream.Fault);
                Assert.Null(foreignStream.Evidence);
                Assert.NotNull(foreignStream.Commands);

                SourceRead origin = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, origin.Status);
                Assert.Equal(whole.Evidence.SourceId, origin.Evidence.SourceId);
                Assert.Equal(whole.Evidence.End, origin.Evidence.End);
            }
        }

        //◆ Scope:
        //◆   Covers:     Exercise Record's no-issuance result contract in its own unit.
        //◆   Excludes:   A Browser or authored Line join.
        [Fact]
        public void RecordResult_RecordsResultsWithAndWithoutAnEffectIssuanceAgainstTheirAdmission()
        {
            using (var arrangement = new RecordCourseArrangement("no-issuance"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-M"), arrangement.Cut(), CancellationToken.None);

                CommandWriteAnswer unadmitted = commands.RecordResult(
                    new CommandReference(arrangement.ExecutionId, "adm-never", 9L), null,
                    arrangement.LocallyFailed("never admitted"), ContinuationKind.Stop, 0, null, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, unadmitted.Write.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, unadmitted.Write.Fault);
                Assert.Null(unadmitted.Command);

                CommandAdmission local = arrangement.Admission("adm-20", 1L, "#timeout");
                Assert.Equal(FactWriteStatus.Committed, commands.Admit(local, arrangement.Cut(),
                    CancellationToken.None).Write.Status);
                var proposal = new TerminalProposal(TerminalOutcome.Failed, 1L, arrangement.Observed(62345670L),
                    new TerminalBasis(BasisKind.Command, "adm-20"));
                CommandWriteAnswer failed = commands.RecordResult(local.Reference, null,
                    arrangement.LocallyFailed("90001ms is outside the accepted range"), ContinuationKind.Stop, 1,
                    proposal, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, failed.Write.Status);
                Assert.Equal(CommandStage.Completed, failed.Command.Stage);
                Assert.Null(failed.Command.Issuance);
                Assert.Equal(ObjectiveResultKind.Failed, failed.Command.Result.Kind);
                Assert.Equal(ContinuationKind.Stop, failed.Command.Continuation);
                Assert.Equal(1, failed.Command.SoftFailureCount);
                Assert.Equal(TerminalOutcome.Failed, failed.Terminal.Outcome);
                Assert.Equal("adm-20", failed.Terminal.Basis.FactId);

                CommandWriteAnswer foreign = commands.RecordResult(
                    new CommandReference("exec-somewhere-else", "adm-20", 1L), null,
                    arrangement.LocallyFailed("90001ms is outside the accepted range"), ContinuationKind.Stop, 1,
                    null, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, foreign.Write.Status);
                Assert.Equal(RecordFault.ForeignBinding, foreign.Write.Fault);
                CommandWriteAnswer claimed = commands.RecordResult(local.Reference, "attempt-invented",
                    arrangement.LocallyFailed("90001ms is outside the accepted range"), ContinuationKind.Stop, 1,
                    null, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, claimed.Write.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, claimed.Write.Fault);

                Assert.Equal(FactWriteStatus.Existing, commands.RecordResult(local.Reference, null,
                    arrangement.LocallyFailed("90001ms is outside the accepted range"), ContinuationKind.Stop, 1,
                    proposal, arrangement.Cut(), CancellationToken.None).Write.Status);
                Assert.Equal(FactWriteStatus.Conflict, commands.RecordResult(local.Reference, null,
                    arrangement.LocallyFailed("a different reason"), ContinuationKind.Stop, 1, proposal,
                    arrangement.Cut(), CancellationToken.None).Write.Status);

                CommandAdmission dispatched = arrangement.Admission("adm-21", 2L, "#user");
                commands.Admit(dispatched, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(IssueStatus.FreshIssued, commands.Issue(dispatched.Reference,
                    arrangement.Operation("#user"), "attempt-7", EffectReason.First, "first", arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Refused, commands.RecordResult(dispatched.Reference, "attempt-other",
                    arrangement.Succeeded("provider-ok"), ContinuationKind.Continue, 0, null, arrangement.Cut(),
                    CancellationToken.None).Write.Status);
                Assert.Equal(FactWriteStatus.Refused, commands.RecordResult(dispatched.Reference, null,
                    arrangement.Succeeded("provider-ok"), ContinuationKind.Continue, 0, null, arrangement.Cut(),
                    CancellationToken.None).Write.Status);
                CommandWriteAnswer issuedResult = commands.RecordResult(dispatched.Reference, "attempt-7",
                    arrangement.Succeeded("provider-ok"), ContinuationKind.Continue, 0, null, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, issuedResult.Write.Status);
                Assert.Equal("attempt-7", issuedResult.Command.Issuance.AttemptId);

                CommandAdmission verify = arrangement.Admission("adm-22", 3L, "#table");
                commands.Admit(verify, arrangement.Cut(), CancellationToken.None);
                CommandWriteAnswer verified = commands.RecordResult(verify.Reference, null,
                    arrangement.ReadOnlySucceeded("provider-read"), ContinuationKind.Continue, 0, null,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, verified.Write.Status);
                Assert.Null(verified.Command.Issuance);
                Assert.Equal(3, verified.Command.Result.Observations.Polls.Length);
                Assert.True(verified.Command.Result.Observations.CompletionObserved);
                Assert.False(verified.Command.Result.Observations.EffectObserved);

                control.Close(arrangement.Cut(), CancellationToken.None);

                arrangement.Course(out IRecordControl reopened, out IRecordCommands reopenedCommands,
                    out IRecordRead reopenedRead);
                RecordOpenAnswer again = reopened.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, again.Status);
                Assert.Equal(8L, again.Commands.LastSequence);

                IssueAnswer late = reopenedCommands.Issue(local.Reference, arrangement.Operation("#timeout"),
                    "attempt-late", EffectReason.First, "late", arrangement.Cut(), CancellationToken.None);
                Assert.Equal(IssueStatus.ExistingResult, late.Status);
                Assert.Null(late.Issuance);
                Assert.Equal(ObjectiveResultKind.Failed, late.ExistingResult.Kind);

                SourceRead sources = reopenedRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(RecordReadStatus.Read, reopenedRead.OpenCommands(arrangement.Root, sources.Commands,
                    out ICommandFactReader reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(20, arrangement.MaximumRowBytes * 16, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Equal(8, page.Facts.Length);
                RecordedCommand storedFailure = page.Facts[2];
                Assert.Equal(CommandFactKind.Result, storedFailure.Kind);
                Assert.Equal(3L, storedFailure.Sequence);
                Assert.Null(storedFailure.Command.Issuance);
                Assert.Equal("90001ms is outside the accepted range",
                    storedFailure.Command.Result.Observations.Diagnostics[0].Message);
                Assert.Null(storedFailure.Command.Result.Observations.ProviderCode);
                Assert.Equal(TerminalOutcome.Failed, storedFailure.Terminal.Outcome);
                RecordedCommand storedRead = page.Facts[7];
                Assert.Equal(8L, storedRead.Sequence);
                Assert.Null(storedRead.Command.Issuance);
                Assert.Equal("provider-read", storedRead.Command.Result.Observations.ProviderCode);
                Assert.Equal(3, storedRead.Command.Result.Observations.Polls.Length);
                Assert.Equal("Owner", storedRead.Command.Result.Observations.Details[0].Cells[1].Column);
                Assert.Equal("attempt-7", page.Facts[5].Command.Issuance.AttemptId);
            }
        }

        [Fact]
        public void RecordUncertainty_RetainsTheUnknownBesideALaterObservedResult()
        {
            using (var arrangement = new RecordCourseArrangement("uncertainty"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-N"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission dispatched = arrangement.Admission("adm-30", 1L, "#user");
                commands.Admit(dispatched, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(IssueStatus.FreshIssued, commands.Issue(dispatched.Reference,
                    arrangement.Operation("#user"), "attempt-1", EffectReason.First, "first", arrangement.Cut(),
                    CancellationToken.None).Status);

                CommandWriteAnswer unknown = commands.RecordUncertainty(dispatched.Reference, "attempt-1",
                    UncertaintyKind.CompletionUnobserved, arrangement.LostObservations("provider-ok"),
                    ContinuationKind.Continue, 0, null, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, unknown.Write.Status);
                Assert.Equal(CommandStage.Uncertain, unknown.Command.Stage);
                Assert.Equal(UncertaintyKind.CompletionUnobserved, unknown.Command.Uncertainty);
                Assert.Equal("attempt-1", unknown.Command.Issuance.AttemptId);
                Assert.False(unknown.Command.Observations.CompletionObserved);
                Assert.Null(unknown.Command.Result);

                Assert.Equal(FactWriteStatus.Existing, commands.RecordUncertainty(dispatched.Reference, "attempt-1",
                    UncertaintyKind.CompletionUnobserved, arrangement.LostObservations("provider-ok"),
                    ContinuationKind.Continue, 0, null, arrangement.Cut(), CancellationToken.None).Write.Status);
                Assert.Equal(FactWriteStatus.Conflict, commands.RecordUncertainty(dispatched.Reference, "attempt-1",
                    UncertaintyKind.ProviderLost, arrangement.LostObservations("provider-ok"),
                    ContinuationKind.Continue, 0, null, arrangement.Cut(), CancellationToken.None).Write.Status);
                Assert.Equal(IssueStatus.ExistingIssuance, commands.Issue(dispatched.Reference,
                    arrangement.Operation("#user"), "attempt-2", EffectReason.ProvenIdempotent, "retry",
                    arrangement.Cut(), CancellationToken.None).Status);

                CommandWriteAnswer settled = commands.RecordResult(dispatched.Reference, "attempt-1",
                    arrangement.Succeeded("provider-ok"), ContinuationKind.Continue, 0, null, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, settled.Write.Status);
                Assert.Equal(CommandStage.Completed, settled.Command.Stage);

                Assert.Equal(FactWriteStatus.Existing, commands.RecordUncertainty(dispatched.Reference, "attempt-1",
                    UncertaintyKind.CompletionUnobserved, arrangement.LostObservations("provider-ok"),
                    ContinuationKind.Continue, 0, null, arrangement.Cut(), CancellationToken.None).Write.Status);

                CommandAdmission verify = arrangement.Admission("adm-31", 2L, "#table");
                commands.Admit(verify, arrangement.Cut(), CancellationToken.None);
                CommandWriteAnswer readOnlyLoss = commands.RecordUncertainty(verify.Reference, null,
                    UncertaintyKind.ProviderLost, arrangement.LostObservations("provider-read"),
                    ContinuationKind.Stop, 0, null, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, readOnlyLoss.Write.Status);
                Assert.Null(readOnlyLoss.Command.Issuance);
                IssueAnswer denied = commands.Issue(verify.Reference, arrangement.Operation("#table"), "attempt-9",
                    EffectReason.First, "late", arrangement.Cut(), CancellationToken.None);
                Assert.Equal(IssueStatus.Uncertain, denied.Status);
                Assert.Null(denied.Issuance);

                CommandAdmission done = arrangement.Admission("adm-32", 3L, "#done");
                commands.Admit(done, arrangement.Cut(), CancellationToken.None);
                commands.RecordResult(done.Reference, null, arrangement.Succeeded("provider-ok"),
                    ContinuationKind.Continue, 0, null, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, commands.RecordUncertainty(done.Reference, null,
                    UncertaintyKind.DeliveryUnconfirmed, arrangement.LostObservations("provider-ok"),
                    ContinuationKind.Stop, 0, null, arrangement.Cut(), CancellationToken.None).Write.Status);

                control.Close(arrangement.Cut(), CancellationToken.None);
                arrangement.Course(out IRecordControl reopened, out IRecordCommands reopenedCommands,
                    out IRecordRead reopenedRead);
                Assert.Equal(RecordOpenStatus.Opened, reopened.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                SourceRead sources = reopenedRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                reopenedRead.OpenCommands(arrangement.Root, sources.Commands, out ICommandFactReader reader,
                    arrangement.Cut(), CancellationToken.None);
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(30, arrangement.MaximumRowBytes * 16, arrangement.Cut(),
                    CancellationToken.None);
                RecordedCommand storedUnknown = page.Facts[3];
                Assert.Equal(CommandFactKind.Uncertainty, storedUnknown.Kind);
                Assert.Equal(UncertaintyKind.CompletionUnobserved, storedUnknown.Command.Uncertainty);
                Assert.Equal("no reply observed",
                    storedUnknown.Command.Observations.Diagnostics[0].Message);
                Assert.Equal(DiagnosticsCollection.Interrupted,
                    storedUnknown.Command.Observations.DiagnosticsCollection);
                Assert.Equal(CommandFactKind.Result, page.Facts[4].Kind);
                Assert.Equal(CommandStage.Completed, page.Facts[4].Command.Stage);
            }
        }

        //◆ Scope:        Observe origin release with an actual deny-writer file open rather than a release flag.
        [Fact]
        public void BindHandoff_BindsAcceptedEvidenceAndOnlyAnOriginProbeWitnessesRelease()
        {
            using (var arrangement = new RecordCourseArrangement("handoff"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordRead read);
                RecordOpenAnswer opened = control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, opened.Status);
                commands.Activate(arrangement.Activation("meaning-O"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admitted = arrangement.Admission("adm-30", 1L, "#user");
                commands.Admit(admitted, arrangement.Cut(), CancellationToken.None);

                Assert.Null(opened.Evidence);
                FactWriteAnswer sampled = capture.RecordSample(arrangement.Sample("tick-O", 37.25),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, sampled.Status);
                Assert.Equal(RecordStream.Evidence, sampled.Prefix.Stream);
                RecordPrefix evidence = sampled.Prefix;

                FactWriteAnswer lifecycle = commands.RecordLifecycle(
                    arrangement.Lifecycle("life-1", LifecycleFactKind.NormalEnd, admitted.Reference),
                    new TerminalProposal(TerminalOutcome.Succeeded, 1L, arrangement.Observed(72345671L),
                        new TerminalBasis(BasisKind.Lifecycle, "life-1")), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, lifecycle.Status);
                Assert.Equal(FactWriteStatus.Existing, commands.RecordLifecycle(
                    arrangement.Lifecycle("life-1", LifecycleFactKind.NormalEnd, admitted.Reference),
                    new TerminalProposal(TerminalOutcome.Succeeded, 1L, arrangement.Observed(72345671L),
                        new TerminalBasis(BasisKind.Lifecycle, "life-1")), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, commands.RecordLifecycle(
                    arrangement.Lifecycle("life-2", LifecycleFactKind.Cleanup,
                        new CommandReference(arrangement.ExecutionId, "adm-never", 8L)), null, arrangement.Cut(),
                    CancellationToken.None).Fault);

                FactWriteAnswer diagnosed = capture.RecordSessionDiagnostics(
                    arrangement.Unassigned("diag-1", "unowned console line"), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, diagnosed.Status);
                evidence = diagnosed.Prefix;
                Assert.Equal(FactWriteStatus.Existing, capture.RecordSessionDiagnostics(
                    arrangement.Unassigned("diag-1", "unowned console line"), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, capture.RecordSessionDiagnostics(
                    arrangement.Unassigned("diag-1", "a different line"), arrangement.Cut(),
                    CancellationToken.None).Status);

                //◆ BoundInference:
                //◆   From:       Refused with Invalid for a foreign, a respelled-root and the exact held extent.
                //◆   Warrants:   The live caller supplies no Evidence extent. Record selects the one it holds.
                long beforeSupplied = new FileInfo(arrangement.CommandsPath).Length;
                FactWriteAnswer foreign = commands.BindHandoff(
                    arrangement.Handoff("handoff-1", new RecordPrefix(arrangement.Binding, RecordStream.Evidence,
                        "not-this-source", 48L, 1L, evidence.ChainDigest), RecordFault.None),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, foreign.Status);
                Assert.Equal(RecordFault.Invalid, foreign.Fault);
                FactWriteAnswer shiftedRoot = commands.BindHandoff(arrangement.Handoff("handoff-1",
                    new RecordPrefix(new ExecutionBinding(new StorageRoot(arrangement.RootPath.ToUpperInvariant()),
                        arrangement.ExecutionId, arrangement.Binding.ActivationId), RecordStream.Evidence,
                        evidence.SourceId, evidence.End, evidence.LastSequence, evidence.ChainDigest),
                    RecordFault.None), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, shiftedRoot.Status);
                Assert.Equal(RecordFault.Invalid, shiftedRoot.Fault);
                Assert.Equal(RecordFault.Invalid, commands.BindHandoff(
                    arrangement.Handoff("handoff-1", evidence, RecordFault.None), arrangement.Cut(),
                    CancellationToken.None).Fault);
                Assert.Equal(beforeSupplied, new FileInfo(arrangement.CommandsPath).Length);
                FactWriteAnswer bound = commands.BindHandoff(
                    arrangement.Handoff("handoff-1", null, RecordFault.None), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, bound.Status);
                Assert.NotNull(bound.Prefix);
                Assert.Equal(RecordStream.Commands, bound.Prefix.Stream);
                Assert.Equal(4L, bound.Prefix.LastSequence);

                ReleaseRead held = read.ReadReleasedHandoff(arrangement.Binding, bound.Prefix, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(ReleaseReadStatus.Busy, held.Status);
                Assert.Equal(RecordFault.Busy, held.Fault);
                Assert.Null(held.Handoff);

                StorageRoot copied = arrangement.CopiedRoot("release", true);
                RecordCloseAnswer retired = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed && retired.EvidenceClosed);

                ReleaseRead released = read.ReadReleasedHandoff(arrangement.Binding, bound.Prefix,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(ReleaseReadStatus.WriterExcluded, released.Status);
                Assert.Equal(RecordFault.None, released.Fault);
                Assert.Equal("handoff-1", released.Handoff.Identity);
                Assert.Equal(TerminalDeliveryStanding.Delivered, released.Handoff.Delivery);
                Assert.Equal(2, released.Handoff.Capture.WindowIds.Length);
                Assert.Equal(evidence.SourceId, released.Handoff.Evidence.SourceId);
                Assert.Equal(2L, released.Handoff.Evidence.LastSequence);
                Assert.Equal(7731, released.Handoff.Host.Pid);

                var copiedBinding = new ExecutionBinding(copied, arrangement.ExecutionId,
                    arrangement.Binding.ActivationId);
                ReleaseRead fromCopy = read.ReadReleasedHandoff(copiedBinding, bound.Prefix, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(ReleaseReadStatus.Refused, fromCopy.Status);
                Assert.Equal(RecordFault.ForeignBinding, fromCopy.Fault);
                Assert.Null(fromCopy.Handoff);

                ReleaseRead shifted = read.ReadReleasedHandoff(arrangement.Binding,
                    new RecordPrefix(arrangement.Binding, RecordStream.Commands, bound.Prefix.SourceId,
                        bound.Prefix.End, bound.Prefix.LastSequence - 1L, bound.Prefix.ChainDigest),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(ReleaseReadStatus.Refused, shifted.Status);
                Assert.Equal(RecordFault.ForeignBinding, shifted.Fault);

                //◆ Scope:
                //◆   Covers:     A fresh Record instance that probes this departed producer and then opens for a
                //◆               distinct successor, while its own probe close stays unacknowledged.
                //◆   Excludes:   A held native close. The port forwards the physical close and withholds only its
                //◆               acknowledgement, so nothing here establishes a retained operating-system handle.
                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl successor,
                    out IRecordCommands successorCommands, out IRecordCapture successorCapture,
                    out IRecordWork successorWork, out IRecordRead successorRead);
                ExecutionBinding next = arrangement.SiblingBinding();
                string nextFolder = Path.Combine(arrangement.RootPath, next.ExecutionId);
                try
                {
                    ports.HoldNextCloseOwed();
                    ReleaseRead owed = successorRead.ReadReleasedHandoff(arrangement.Binding, bound.Prefix,
                        arrangement.Cut(), CancellationToken.None);
                    Assert.Equal(ReleaseReadStatus.WriterExcluded, owed.Status);
                    Assert.Equal(RecordFault.None, owed.Fault);
                    Assert.Equal("handoff-1", owed.Handoff.Identity);
                    Assert.Equal(evidence.SourceId, owed.Handoff.Evidence.SourceId);

                    //◆ BoundInference:
                    //◆   From:       Unavailable with Unestablished and no successor folder.
                    //◆   Warrants:   This instance's own unacknowledged probe close refuses its next acquisition
                    //◆               before any native open, so one Record cannot admit a successor while it still
                    //◆               owes custody from reading the predecessor.
                    RecordOpenAnswer refused = successor.Open(next, RecordOpenPurpose.Live, arrangement.Cut(),
                        CancellationToken.None);
                    Assert.Equal(RecordOpenStatus.Unavailable, refused.Status);
                    Assert.Equal(RecordFault.Unestablished, refused.Fault);
                    Assert.Null(refused.Commands);
                    Assert.False(Directory.Exists(nextFolder));
                }
                finally { ports.ReleaseHeldClose(); }

                Assert.Equal(RecordOpenStatus.Opened, successor.Open(next, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.True(File.Exists(Path.Combine(nextFolder, "commands.mrf")));
            }
        }

        //◆ Scope:
        //◆   Covers:     Healthy held Evidence beside a Commands-only fault on the combined history read, whose answer
        //◆               the live caller used to copy into the handoff.
        //◆   Excludes:   The caller. Its unit and the Pair check that it no longer asks for that read.
        [Fact]
        public void BindHandoff_SelectsTheHeldEvidencePrefixWhenOnlyACommandsHistoryReadFails()
        {
            using (var arrangement = new RecordCourseArrangement("handoff-history-fault"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl control, out IRecordCommands commands,
                    out IRecordCapture capture, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-HC"), arrangement.Cut(), CancellationToken.None);
                FactWriteAnswer sampled = capture.RecordSample(arrangement.Sample("tick-HC", 11.0),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, sampled.Status);

                //◆ BoundInference:
                //◆   From:       Unavailable with IoFailure and neither extent.
                //◆   Warrants:   The combined read stopped at Commands before it reached the healthy Evidence.
                ports.FaultNextOpenRead(RecordStream.Commands);
                SourceRead history = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Unavailable, history.Status);
                Assert.Equal(RecordFault.IoFailure, history.Fault);
                Assert.Null(history.Commands);
                Assert.Null(history.Evidence);

                int opens = ports.EvidenceOpens;
                int appends = ports.EvidenceAppends;
                int flushes = ports.EvidenceFlushes;
                ports.ForgetReads();
                FactWriteAnswer bound = commands.BindHandoff(arrangement.Handoff("handoff-HC", null,
                    RecordFault.None), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, bound.Status);
                Assert.Equal(opens, ports.EvidenceOpens);
                Assert.Equal(appends, ports.EvidenceAppends);
                Assert.Equal(flushes, ports.EvidenceFlushes);
                Assert.Empty(ports.EvidenceReads);
                Assert.True(control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                HandoffFact stored = ReleasedHandoff(arrangement, read, bound.Prefix);
                Assert.Equal(RecordFault.None, stored.EvidenceFault);
                AssertSameEvidence(sampled.Prefix, stored.Evidence);
                Assert.Equal("capture-1", stored.Capture.Identity);
            }
        }

        //◆ Scope:
        //◆   Covers:     A capture closure acknowledged on its own, then a later Evidence row whose flush is unproved
        //◆               at a known end.
        //◆   Excludes:   An unknown append end, checked by its own case.
        [Fact]
        public void BindHandoff_DisclosesUnestablishedAndKeepsTheFlushDebtWhenAKnownEvidenceEndIsUnproved()
        {
            using (var arrangement = new RecordCourseArrangement("handoff-unproved-flush"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl control, out IRecordCommands commands,
                    out IRecordCapture capture, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-HU"), arrangement.Cut(), CancellationToken.None);
                CaptureClosure closure = arrangement.Closure("capture-HU", ImmutableArray<string>.Empty,
                    ImmutableArray<string>.Empty, ImmutableArray<string>.Empty);
                Assert.Equal(FactWriteStatus.Committed, capture.CloseCapture(closure, arrangement.Cut(),
                    CancellationToken.None).Status);
                UnassignedDiagnostics late = arrangement.Unassigned("diag-HU", "after the capture closure");
                ports.FaultNextEvidenceFlush();
                Assert.Equal(FactWriteStatus.Uncertain, capture.RecordSessionDiagnostics(late, arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.False(capture.IsEvidenceEndUnestablished());

                int appends = ports.EvidenceAppends;
                int flushes = ports.EvidenceFlushes;
                FactWriteAnswer bound = commands.BindHandoff(arrangement.Handoff("handoff-HU", null,
                    RecordFault.None, closure, 7731, arrangement.Observed(92345670L)), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, bound.Status);
                Assert.Equal(appends, ports.EvidenceAppends);
                Assert.Equal(flushes, ports.EvidenceFlushes);

                //◆ BoundInference:
                //◆   From:       A known end still reported, then the exact Evidence retry reflushing once.
                //◆   Warrants:   The handoff left the end distinction and the unproved flush debt as they were.
                Assert.False(capture.IsEvidenceEndUnestablished());
                Assert.Equal(FactWriteStatus.Existing, capture.RecordSessionDiagnostics(late, arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(flushes + 1, ports.EvidenceFlushes);
                Assert.Equal(appends, ports.EvidenceAppends);
                Assert.True(control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                HandoffFact stored = ReleasedHandoff(arrangement, read, bound.Prefix);
                Assert.Null(stored.Evidence);
                Assert.Equal(RecordFault.Unestablished, stored.EvidenceFault);
                Assert.Equal("capture-HU", stored.Capture.Identity);
            }
        }

        //◆ Scope:
        //◆   Covers:     A failed Evidence append that leaves its end unknown, then an explicit disclosure retry.
        //◆   Excludes:   The known end with an unproved flush, checked by its own case.
        [Fact]
        public void BindHandoff_DisclosesUnestablishedWhenAnEvidenceAppendLeavesItsEndUnknown()
        {
            using (var arrangement = new RecordCourseArrangement("handoff-unknown-end"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands,
                    out IRecordCapture capture, out IRecordRead read);
                MonotonicCut cut = arrangement.Cut();
                CancellationToken token = CancellationToken.None;
                Assert.Equal(RecordOpenStatus.Opened,
                    control.Open(arrangement.Binding, RecordOpenPurpose.Live, cut, token).Status);
                commands.Activate(arrangement.Activation("meaning-HK"), cut, token);
                FactWriteAnswer sample = capture.RecordSample(arrangement.Sample("tick-HK", 7.5), cut, token);
                Assert.Equal(FactWriteStatus.Committed, sample.Status);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Submit a row larger than the writer buffer against a locked append range.
                //◇   Because:    A buffered small write can succeed and leave only its flush uncertain.
                GapFact gap = arrangement.Gap("gap-HK", GapKind.Unknown, new string('x', 16384), null);
                using (arrangement.HoldAppendRange(RecordStream.Evidence, sample.Prefix.End,
                    arrangement.MaximumRowBytes))
                {
                    Assert.Equal(FactWriteStatus.Uncertain, capture.RecordGap(gap, cut, token).Status);
                }
                Assert.True(capture.IsEvidenceEndUnestablished());

                FactWriteAnswer bound = commands.BindHandoff(arrangement.Handoff("handoff-HK", null,
                    RecordFault.None, null, 7731, arrangement.Observed(92345670L)), cut, token);
                Assert.Equal(FactWriteStatus.Committed, bound.Status);
                Assert.True(capture.IsEvidenceEndUnestablished());
                //◆ BoundInference:
                //◆   From:       Existing for an explicit disclosure of the same handoff.
                //◆   Warrants:   The stored result is null with Unestablished, the only result a disclosure matches.
                Assert.Equal(FactWriteStatus.Existing, commands.BindHandoff(arrangement.Handoff("handoff-HK", null,
                    RecordFault.Unestablished, null, 7731, arrangement.Observed(92345670L)), cut, token).Status);
                Assert.True(control.Close(cut, token).CommandsClosed);

                HandoffFact stored = ReleasedHandoff(arrangement, read, bound.Prefix);
                Assert.Null(stored.Evidence);
                Assert.Equal(RecordFault.Unestablished, stored.EvidenceFault);
                Assert.Null(stored.Capture);
            }
        }

        //◆ Scope:
        //◆   Covers:     A healthy held control. One lawful Evidence row after capture closure separates the closure
        //◆               snapshot from the extent Record selects.
        //◆   Excludes:   Finalize's own exact-prefix and closure checks.
        [Fact]
        public void BindHandoff_SelectsTheLaterLawfulEvidencePrefixAndKeepsTheCaptureClosureAsItsOwnFact()
        {
            using (var arrangement = new RecordCourseArrangement("handoff-healthy-held"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl control, out IRecordCommands commands,
                    out IRecordCapture capture, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-HS"), arrangement.Cut(), CancellationToken.None);
                CaptureClosure closure = arrangement.Closure("capture-HS", ImmutableArray<string>.Empty,
                    ImmutableArray<string>.Empty, ImmutableArray<string>.Empty);
                FactWriteAnswer sealedCapture = capture.CloseCapture(closure, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, sealedCapture.Status);
                FactWriteAnswer later = capture.RecordSample(arrangement.Sample("tick-HS-after", 9.5),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, later.Status);
                Assert.Equal(sealedCapture.Prefix.LastSequence + 1, later.Prefix.LastSequence);

                int flushes = ports.EvidenceFlushes;
                FactWriteAnswer bound = commands.BindHandoff(arrangement.Handoff("handoff-HS", null,
                    RecordFault.None, closure, 7731, arrangement.Observed(92345670L)), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, bound.Status);
                Assert.Equal(flushes, ports.EvidenceFlushes);
                Assert.True(control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                HandoffFact stored = ReleasedHandoff(arrangement, read, bound.Prefix);
                Assert.Equal(RecordFault.None, stored.EvidenceFault);
                AssertSameEvidence(later.Prefix, stored.Evidence);
                Assert.Equal("capture-HS", stored.Capture.Identity);
            }
        }

        //◆ Scope:
        //◆   Covers:     A never-established Evidence stream, and a reopened live course whose earlier Evidence file
        //◆               exists while this course holds no Evidence handle.
        //◆   Excludes:   Recovery's own later Evidence standing.
        [Fact]
        public void BindHandoff_DisclosesUnestablishedWithoutAnEvidenceProbeWhenNoHandleIsEstablished()
        {
            using (var arrangement = new RecordCourseArrangement("handoff-never-established"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl control, out IRecordCommands commands,
                    out IRecordCapture capture, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-HN"), arrangement.Cut(), CancellationToken.None);
                HandoffFact selected = arrangement.Handoff("handoff-HN", null, RecordFault.None, null, 7731,
                    arrangement.Observed(92345670L));
                FactWriteAnswer bound = commands.BindHandoff(selected, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, bound.Status);
                Assert.Equal(0, ports.EvidenceOpens);
                Assert.Empty(ports.EvidenceReads);
                Assert.False(File.Exists(arrangement.EvidencePath));
                Assert.Equal(FactWriteStatus.Existing, commands.BindHandoff(arrangement.Handoff("handoff-HN", null,
                    RecordFault.Unestablished, null, 7731, arrangement.Observed(92345670L)), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Existing, commands.BindHandoff(selected, arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.True(control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                HandoffFact stored = ReleasedHandoff(arrangement, read, bound.Prefix);
                Assert.Null(stored.Evidence);
                Assert.Equal(RecordFault.Unestablished, stored.EvidenceFault);
            }

            using (var arrangement = new RecordCourseArrangement("handoff-reopened-without-handle"))
            {
                arrangement.Course(out IRecordControl first, out IRecordCommands firstCommands,
                    out IRecordCapture firstCapture, out IRecordRead firstRead);
                Assert.Equal(RecordOpenStatus.Opened, first.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                firstCommands.Activate(arrangement.Activation("meaning-HR"), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, firstCapture.RecordSample(arrangement.Sample("tick-HR", 6.5),
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.True(first.Close(arrangement.Cut(), CancellationToken.None).EvidenceClosed);
                Assert.True(File.Exists(arrangement.EvidencePath));

                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl reopened, out IRecordCommands commands,
                    out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, reopened.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                FactWriteAnswer bound = commands.BindHandoff(arrangement.Handoff("handoff-HR", null,
                    RecordFault.None, null, 7731, arrangement.Observed(92345670L)), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, bound.Status);
                Assert.Equal(0, ports.EvidenceOpens);
                Assert.Empty(ports.EvidenceReads);
                Assert.True(reopened.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                //◆ BoundInference:
                //◆   From:       Null with Unestablished although an earlier Evidence file exists.
                //◆   Warrants:   A null handle yields no Missing, no Corrupt and no trusted extent.
                HandoffFact stored = ReleasedHandoff(arrangement, read, bound.Prefix);
                Assert.Null(stored.Evidence);
                Assert.Equal(RecordFault.Unestablished, stored.EvidenceFault);
            }
        }

        //◆ Scope:
        //◆   Covers:     A handoff whose Commands flush was unproved, retried after Evidence grows, while its slot is
        //◆               busy and after its standing changes, then against changed caller facts, a supplied extent
        //◆               and an unreadable accepted row.
        //◆   Excludes:   A handoff cache or a Commands scan. Only the accepted row's bounded locator is read.
        [Fact]
        public void BindHandoff_AnswersARetryFromTheAcceptedRowWithoutTheCurrentEvidence()
        {
            using (var arrangement = new RecordCourseArrangement("handoff-retry"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl control, out IRecordCommands commands,
                    out IRecordCapture capture, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                FactWriteAnswer activated = commands.Activate(arrangement.Activation("meaning-RT"), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, activated.Status);
                FactWriteAnswer selected = capture.RecordSample(arrangement.Sample("tick-RT-1", 3.5),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, selected.Status);
                long rowOffset = activated.Prefix.End;
                HandoffFact request = arrangement.Handoff("handoff-RT", null, RecordFault.None);

                ports.FaultNextFlush();
                Assert.Equal(FactWriteStatus.Uncertain, commands.BindHandoff(request, arrangement.Cut(),
                    CancellationToken.None).Status);
                int appends = ports.Appends;
                int flushes = ports.Flushes;

                Assert.Equal(FactWriteStatus.Committed, capture.RecordSample(arrangement.Sample("tick-RT-2", 4.5),
                    arrangement.Cut(), CancellationToken.None).Status);
                FactWriteAnswer busyRetry = null;
                FactWriteAnswer busyNew = null;
                ports.ForgetReads();
                ports.RunDuringNextAppend(RecordStream.Evidence, () =>
                {
                    busyRetry = commands.BindHandoff(request, arrangement.Cut(), CancellationToken.None);
                    busyNew = commands.BindHandoff(arrangement.Handoff("handoff-RT-new", null, RecordFault.None),
                        arrangement.Cut(), CancellationToken.None);
                });
                Assert.Equal(FactWriteStatus.Committed, capture.RecordSample(arrangement.Sample("tick-RT-3", 5.5),
                    arrangement.Cut(), CancellationToken.None).Status);
                //◆ BoundInference:
                //◆   From:       Existing while another Evidence write held the slot, after one more Commands flush.
                //◆   Warrants:   The retry settled the unproved acknowledgement and answered without Evidence.
                Assert.Equal(FactWriteStatus.Existing, busyRetry.Status);
                Assert.Equal(flushes + 1, ports.Flushes);
                //◆ BoundInference:
                //◆   From:       Busy for a new selection while the Evidence slot was held.
                //◆   Warrants:   That attempt stays owed and wrote no row.
                Assert.Equal(FactWriteStatus.Refused, busyNew.Status);
                Assert.Equal(RecordFault.Busy, busyNew.Fault);
                Assert.Equal(appends, ports.Appends);
                Assert.Empty(ports.EvidenceReads);
                Assert.NotEmpty(ports.Reads);
                Assert.All(ports.Reads, observed => Assert.True(observed.Offset >= rowOffset));

                ResourceSample unproved = arrangement.Sample("tick-RT-4", 6.5);
                ports.FaultNextEvidenceFlush();
                Assert.Equal(FactWriteStatus.Uncertain, capture.RecordSample(unproved, arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Existing, commands.BindHandoff(request, arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Existing, capture.RecordSample(unproved, arrangement.Cut(),
                    CancellationToken.None).Status);

                Assert.Equal(FactWriteStatus.Conflict, commands.BindHandoff(arrangement.Handoff("handoff-RT", null,
                    RecordFault.None, request.Capture, 7731, arrangement.Observed(92345671L)), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, commands.BindHandoff(arrangement.Handoff("handoff-RT", null,
                    RecordFault.None, request.Capture, 7732, request.Observed), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, commands.BindHandoff(arrangement.Handoff("handoff-RT", null,
                    RecordFault.Unestablished, null, 7731, request.Observed), arrangement.Cut(),
                    CancellationToken.None).Status);
                FactWriteAnswer supplied = commands.BindHandoff(arrangement.Handoff("handoff-RT", selected.Prefix,
                    RecordFault.None), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, supplied.Status);
                Assert.Equal(RecordFault.Invalid, supplied.Fault);
                Assert.Equal(RecordFault.Invalid, commands.BindHandoff(arrangement.Handoff("handoff-RT", null,
                    RecordFault.IoFailure), arrangement.Cut(), CancellationToken.None).Fault);
                Assert.Equal(RecordFault.Invalid, commands.BindHandoff(arrangement.Handoff("handoff-RT", null,
                    RecordFault.Unestablished), arrangement.Cut(), CancellationToken.None).Fault);
                Assert.Equal(appends, ports.Appends);

                //◆ BoundInference:
                //◆   From:       Expired when the accepted row's own head read lapses.
                //◆   Warrants:   An unreadable accepted row establishes neither Existing nor Conflict.
                ports.ExpireReadAt(RecordStream.Commands, rowOffset);
                Assert.Equal(FactWriteStatus.Expired, commands.BindHandoff(request, arrangement.Cut(),
                    CancellationToken.None).Status);
                FactWriteAnswer settled = commands.BindHandoff(request, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, settled.Status);
                Assert.Equal(appends, ports.Appends);
                Assert.True(control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                HandoffFact stored = ReleasedHandoff(arrangement, read, settled.Prefix);
                Assert.Equal(RecordFault.None, stored.EvidenceFault);
                AssertSameEvidence(selected.Prefix, stored.Evidence);
                Assert.Equal(1, HandoffRows(arrangement, read));
            }
        }

        private static void AssertSameEvidence(RecordPrefix expected, RecordPrefix actual)
        {
            Assert.NotNull(actual);
            Assert.Equal(RecordStream.Evidence, actual.Stream);
            Assert.Equal(expected.SourceId, actual.SourceId);
            Assert.Equal(expected.End, actual.End);
            Assert.Equal(expected.LastSequence, actual.LastSequence);
            Assert.Equal(expected.ChainDigest, actual.ChainDigest);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Read the handoff back through the actual deny-writer probe after close.
        //◇   Because:    The stored row, not the write answer, is what a later reader relies on.
        private static HandoffFact ReleasedHandoff(RecordCourseArrangement arrangement, IRecordRead read,
            RecordPrefix commands)
        {
            ReleaseRead released = read.ReadReleasedHandoff(arrangement.Binding, commands, arrangement.Cut(),
                CancellationToken.None);
            Assert.Equal(ReleaseReadStatus.WriterExcluded, released.Status);
            Assert.NotNull(released.Handoff);
            return released.Handoff;
        }

        private static int HandoffRows(RecordCourseArrangement arrangement, IRecordRead read)
        {
            SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                CancellationToken.None);
            Assert.Equal(RecordReadStatus.Read, read.OpenCommands(arrangement.Root, sources.Commands,
                out ICommandFactReader reader, arrangement.Cut(), CancellationToken.None));
            arrangement.Retain(reader);
            CommandPage page = reader.ReadNext(64, arrangement.MaximumRowBytes * 64, arrangement.Cut(),
                CancellationToken.None);
            Assert.Equal(RecordReadStatus.Read, page.Status);
            Assert.Equal(ReaderCloseStatus.Retired, reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            int rows = 0;
            for (int index = 0; index < page.Facts.Length; index++)
                if (page.Facts[index].Kind == CommandFactKind.Handoff) rows++;
            return rows;
        }

        //◆ Scope:
        //◆   Covers:     Forward the native close while controlling the acknowledgement. Check exact handle retention
        //◆               and blocked later probes.
        //◆   Excludes:   A held native close.
        [Fact]
        public void Close_RetainsAHandleAnsweredOwedUntilItsOwnCleanupObservesTheEnd()
        {
            using (var arrangement = new RecordCourseArrangement("owed-custody"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl control, out IRecordCommands commands,
                    out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-P"), arrangement.Cut(), CancellationToken.None);

                ports.HoldNextCloseOwed();
                ActivationRead established = read.ReadActivation(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, established.Status);
                Assert.Equal("meaning-P", established.Activation.MeaningDigest);
                Assert.Equal(1L, established.Commands.LastSequence);

                ActivationRead blocked = read.ReadActivation(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Unavailable, blocked.Status);
                Assert.Equal(RecordFault.Unestablished, blocked.Fault);
                Assert.Null(blocked.Activation);

                Assert.Equal(FactWriteStatus.Committed, commands.Admit(arrangement.Admission("adm-40", 1L, "#user"),
                    arrangement.Cut(), CancellationToken.None).Write.Status);

                ports.ReleaseHeldClose();
                ActivationRead recovered = read.ReadActivation(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, recovered.Status);
                Assert.Equal("meaning-P", recovered.Activation.MeaningDigest);
                Assert.Equal(2L, recovered.Commands.LastSequence);

                RecordCloseAnswer retired = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed);
                Assert.True(retired.EvidenceClosed);
                Assert.Equal(RecordFault.None, retired.Fault);

                arrangement.Course(out IRecordControl reopened, out IRecordCommands reopenedCommands,
                    out IRecordRead reopenedRead);
                RecordOpenAnswer again = reopened.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, again.Status);
                Assert.Equal(2L, again.Commands.LastSequence);
                Assert.Equal("meaning-P", again.Activation.MeaningDigest);
            }
        }

        //◆ Scope:        Use real files to distinguish lazy Evidence absence from the first actual Evidence write.
        [Fact]
        public void RecordSample_EstablishesEvidenceLazilyAndRoundTripsEveryObservedQuantity()
        {
            using (var arrangement = new RecordCourseArrangement("evidence-lazy"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordRead read);
                RecordOpenAnswer opened = control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, opened.Status);
                Assert.NotNull(opened.Commands);
                Assert.Null(opened.Evidence);
                Assert.True(File.Exists(arrangement.CommandsPath));
                Assert.False(File.Exists(arrangement.EvidencePath));

                commands.Activate(arrangement.Activation("meaning-Q"), arrangement.Cut(), CancellationToken.None);
                SourceRead beforeEvidence = read.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, beforeEvidence.Status);
                Assert.Equal(RecordFault.Missing, beforeEvidence.Fault);
                Assert.Null(beforeEvidence.Evidence);

                FactWriteAnswer first = capture.RecordSample(arrangement.Sample("tick-1", 55.5), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, first.Status);
                Assert.Equal(RecordFault.None, first.Fault);
                Assert.Equal(RecordStream.Evidence, first.Prefix.Stream);
                Assert.Equal(1L, first.Prefix.LastSequence);
                Assert.True(File.Exists(arrangement.EvidencePath));
                Assert.Equal(first.Prefix.End, new FileInfo(arrangement.EvidencePath).Length);
                Assert.NotEqual(opened.Commands.SourceId, first.Prefix.SourceId);
                Assert.NotEqual(opened.Commands.ChainDigest, first.Prefix.ChainDigest);

                Assert.Equal(FactWriteStatus.Existing, capture.RecordSample(arrangement.Sample("tick-1", 55.5),
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, capture.RecordSample(arrangement.Sample("tick-1", 55.75),
                    arrangement.Cut(), CancellationToken.None).Status);

                FactWriteAnswer gap = capture.RecordGap(arrangement.Gap("gap-1", GapKind.Missing,
                    "no sample was taken in this interval", arrangement.Admission("adm-50", 5L, "#x").Reference),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, gap.Status);
                Assert.Equal(2L, gap.Prefix.LastSequence);
                Assert.Equal(FactWriteStatus.Existing, capture.RecordGap(arrangement.Gap("gap-1", GapKind.Missing,
                    "no sample was taken in this interval", arrangement.Admission("adm-50", 5L, "#x").Reference),
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, capture.RecordGap(arrangement.Gap("gap-1", GapKind.Truncated,
                    "no sample was taken in this interval", arrangement.Admission("adm-50", 5L, "#x").Reference),
                    arrangement.Cut(), CancellationToken.None).Status);

                Assert.Equal(FactWriteStatus.Committed, capture.RecordGap(arrangement.Gap("gap-2", GapKind.Unknown,
                    "the sampler's own standing was never observed", null), arrangement.Cut(),
                    CancellationToken.None).Status);

                long beforeForeign = new FileInfo(arrangement.EvidencePath).Length;
                FactWriteAnswer foreign = capture.RecordGap(arrangement.Gap("gap-3", GapKind.Missing, "elsewhere",
                    new CommandReference("exec-somewhere-else", "adm-50", 5L)), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, foreign.Status);
                Assert.Equal(RecordFault.ForeignBinding, foreign.Fault);
                Assert.Equal(beforeForeign, new FileInfo(arrangement.EvidencePath).Length);

                Assert.Equal(FactWriteStatus.Expired, capture.RecordSample(arrangement.Sample("tick-late", 1.0),
                    arrangement.Lapsed(), CancellationToken.None).Status);
                using (var withdraw = new CancellationTokenSource())
                {
                    withdraw.Cancel();
                    Assert.Equal(FactWriteStatus.Cancelled, capture.RecordSample(
                        arrangement.Sample("tick-withdrawn", 2.0), arrangement.Cut(), withdraw.Token).Status);
                }
                Assert.Equal(beforeForeign, new FileInfo(arrangement.EvidencePath).Length);

                RecordCloseAnswer retired = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed);
                Assert.True(retired.EvidenceClosed);

                arrangement.Course(out IRecordControl reopened, out IRecordCommands reopenedCommands,
                    out IRecordCapture reopenedCapture, out IRecordRead reopenedRead);
                RecordOpenAnswer again = reopened.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, again.Status);
                Assert.Null(again.Evidence);
                Assert.Equal(FactWriteStatus.Existing, reopenedCapture.RecordSample(
                    arrangement.Sample("tick-1", 55.5), arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, reopenedCapture.RecordSample(
                    arrangement.Sample("tick-1", 60.0), arrangement.Cut(), CancellationToken.None).Status);
                FactWriteAnswer fourth = reopenedCapture.RecordSample(arrangement.Sample("tick-2", 61.125),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, fourth.Status);
                Assert.Equal(4L, fourth.Prefix.LastSequence);
                Assert.True(reopened.Close(arrangement.Cut(), CancellationToken.None).EvidenceClosed);

                SourceRead sources = reopenedRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(RecordFault.None, sources.Fault);
                Assert.Equal(4L, sources.Evidence.LastSequence);
                Assert.Equal(new FileInfo(arrangement.EvidencePath).Length, sources.Evidence.End);

                Assert.Equal(RecordReadStatus.Read, reopenedRead.OpenEvidence(arrangement.Root, sources.Evidence,
                    out IEvidenceFactReader reader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                EvidencePage page = reader.ReadNext(1, arrangement.MaximumRowBytes, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Single(page.Facts);
                Assert.Equal(2L, page.NextSequence);
                RecordedEvidence sample = page.Facts[0];
                Assert.Equal(1L, sample.Sequence);
                Assert.Equal(EvidenceFactKind.ResourceSample, sample.Kind);
                Assert.Null(sample.Gap);
                Assert.Equal("tick-1", sample.ResourceSample.TickId);
                Assert.Equal(Disposition.Observed, sample.ResourceSample.CpuPercent.Disposition);
                Assert.Equal(55.5, sample.ResourceSample.CpuPercent.Value);
                Assert.Equal(TimeSpan.FromMilliseconds(8750), sample.ResourceSample.CpuBusyTime.Value);
                Assert.Equal(TimeSpan.FromMilliseconds(32000), sample.ResourceSample.CpuCapacityTime.Value);
                Assert.Equal(6442450944L, sample.ResourceSample.MemoryInUseBytes.Value);
                Assert.Equal(2147483648L, sample.ResourceSample.MemoryAvailableBytes.Value);
                Assert.Equal(Disposition.Unavailable, sample.ResourceSample.FreeDiskBytes.Disposition);
                Assert.Equal(-1L, sample.ResourceSample.FreeDiskBytes.Value);
                Assert.Equal(2, sample.ResourceSample.Own.Length);
                Assert.Equal(4120, sample.ResourceSample.Own[0].Process.Pid);
                Assert.Equal(arrangement.Moment(11), sample.ResourceSample.Own[0].Process.StartTime);
                Assert.Equal("runtime-host", sample.ResourceSample.Own[0].Process.Role);
                Assert.Equal(734003200L, sample.ResourceSample.Own[0].PrivateBytes.Value);
                Assert.Equal(TimeSpan.FromMilliseconds(2345), sample.ResourceSample.Own[0].ProcessorTime.Value);
                Assert.Equal(Disposition.Unavailable, sample.ResourceSample.Own[0].IoWriteBytes.Disposition);
                Assert.Equal(-7L, sample.ResourceSample.Own[0].IoWriteBytes.Value);
                Assert.Equal(915, sample.ResourceSample.Own[1].Process.Pid);
                Assert.Equal(arrangement.Moment(3), sample.ResourceSample.Own[1].Process.StartTime);
                Assert.Equal(Disposition.Absent, sample.ResourceSample.Own[1].CpuPercentOfMachine.Disposition);
                Assert.Equal(-273.5, sample.ResourceSample.Own[1].CpuPercentOfMachine.Value);
                Assert.Equal(TimeSpan.FromTicks(-99L), sample.ResourceSample.Own[1].ProcessorTime.Value);
                Assert.Equal(102345670L, sample.ResourceSample.Observed.SourceTick);

                EvidencePage second = reader.ReadNext(1, arrangement.MaximumRowBytes, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, second.Status);
                Assert.Equal(3L, second.NextSequence);
                RecordedEvidence stored = second.Facts[0];
                Assert.Equal(2L, stored.Sequence);
                Assert.Equal(EvidenceFactKind.Gap, stored.Kind);
                Assert.Null(stored.ResourceSample);
                Assert.Equal("gap-1", stored.Gap.Identity);
                Assert.Equal(GapKind.Missing, stored.Gap.Kind);
                Assert.Equal("ResourceSeries", stored.Gap.Source);
                Assert.Equal("no sample was taken in this interval", stored.Gap.Reason);
                Assert.Equal("adm-50", stored.Gap.Command.AdmissionId);
                Assert.Equal(arrangement.ExecutionId, stored.Gap.Command.ExecutionId);
                Assert.Equal(5L, stored.Gap.Command.Sequence);
                Assert.Equal("window-3", stored.Gap.WindowId);
                Assert.Equal("the sampler did not run", stored.Gap.Extent.Reason);
                Assert.Equal(112345670L, stored.Gap.Extent.From.SourceTick);
                Assert.Equal(112345680L, stored.Gap.Extent.To.SourceTick);
                Assert.Equal(EvidenceSourceKind.ResourceSeries, stored.Gap.Obligation.Source);
                Assert.Equal(EvidenceRequirement.Required, stored.Gap.Obligation.Requirement);
                Assert.Null(stored.Gap.Obligation.TriggerClass);

                EvidencePage third = reader.ReadNext(1, arrangement.MaximumRowBytes, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal("gap-2", third.Facts[0].Gap.Identity);
                Assert.Equal(GapKind.Unknown, third.Facts[0].Gap.Kind);
                Assert.Null(third.Facts[0].Gap.Command);

                EvidencePage rest = reader.ReadNext(10, arrangement.MaximumRowBytes * 4, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Single(rest.Facts);
                Assert.Equal(4L, rest.Facts[0].Sequence);
                Assert.Equal("tick-2", rest.Facts[0].ResourceSample.TickId);
                Assert.Equal(61.125, rest.Facts[0].ResourceSample.CpuPercent.Value);
                Assert.Equal(5L, rest.NextSequence);

                EvidencePage end = reader.ReadNext(10, arrangement.MaximumRowBytes * 4, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.End, end.Status);
                Assert.Empty(end.Facts);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);

                Assert.Equal(RecordReadStatus.Read, reopenedRead.OpenEvidence(arrangement.Root, sources.Evidence,
                    out IEvidenceFactReader tight, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(tight);
                EvidencePage refused = tight.ReadNext(10, 8L, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Refused, refused.Status);
                Assert.Equal(RecordFault.Capacity, refused.Fault);
                Assert.Empty(refused.Facts);
                tight.Close(arrangement.Cut(), CancellationToken.None);
            }
        }

        //◆ Scope:        Occupy the exact Evidence file path with a directory, then check usable Commands and sibling
        //◆               progress.
        [Fact]
        public void RecordSample_KeepsAnEvidenceOnlyPathFaultOutOfTheCommandsCourse()
        {
            using (var arrangement = new RecordCourseArrangement("evidence-fault"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-R"), arrangement.Cut(), CancellationToken.None);
                arrangement.BlockThisExecutionsEvidenceFilePath();

                FactWriteAnswer blocked = capture.RecordSample(arrangement.Sample("tick-R", 12.0),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Unavailable, blocked.Status);
                Assert.Equal(RecordFault.IoFailure, blocked.Fault);
                Assert.Null(blocked.Prefix);
                Assert.True(Directory.Exists(arrangement.EvidencePath));

                CommandAdmission admission = arrangement.Admission("adm-60", 1L, "#user");
                Assert.Equal(FactWriteStatus.Committed, commands.Admit(admission, arrangement.Cut(),
                    CancellationToken.None).Write.Status);
                Assert.Equal(IssueStatus.FreshIssued, commands.Issue(admission.Reference,
                    arrangement.Operation("#user"), "attempt-1", EffectReason.First, "first", arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, commands.RecordResult(admission.Reference, "attempt-1",
                    arrangement.Succeeded("provider-ok"), ContinuationKind.Continue, 0, null, arrangement.Cut(),
                    CancellationToken.None).Write.Status);

                FactWriteAnswer stillBlocked = capture.RecordSample(arrangement.Sample("tick-R", 12.0),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Unavailable, stillBlocked.Status);
                Assert.Equal(RecordFault.IoFailure, stillBlocked.Fault);

                ExecutionBinding sibling = arrangement.SiblingBinding();
                arrangement.Course(out IRecordControl other, out IRecordCommands otherCommands,
                    out IRecordCapture otherCapture, out IRecordRead otherRead);
                Assert.Equal(RecordOpenStatus.Opened, other.Open(sibling, RecordOpenPurpose.Live, arrangement.Cut(),
                    CancellationToken.None).Status);
                FactWriteAnswer healthy = otherCapture.RecordSample(arrangement.Sample("tick-S", 33.0),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, healthy.Status);
                Assert.Equal(1L, healthy.Prefix.LastSequence);
                Assert.True(other.Close(arrangement.Cut(), CancellationToken.None).EvidenceClosed);

                RecordCloseAnswer retired = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed);
                Assert.True(retired.EvidenceClosed);
                Assert.Equal(RecordFault.None, retired.Fault);
                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.NotNull(sources.Commands);
                Assert.Equal(4L, sources.Commands.LastSequence);
                Assert.Null(sources.Evidence);
                Assert.NotEqual(RecordFault.None, sources.Fault);
            }
        }

        //◆ Scope:
        //◆   Covers:     Reach overlap reentrantly through the instrumented file port. Control the close
        //◆               acknowledgement and check exact retained custody.
        //◆   Excludes:   A measured kernel stall.
        [Fact]
        public void Close_IsRefusedWhileThisCoursesOwnEvidenceCustodyIsUnsettled()
        {
            using (var arrangement = new RecordCourseArrangement("evidence-custody"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl control, out IRecordCommands commands,
                    out IRecordCapture capture, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-T"), arrangement.Cut(), CancellationToken.None);

                ports.CloseDuringNextAppend(control, RecordStream.Evidence);
                FactWriteAnswer sampled = capture.RecordSample(arrangement.Sample("tick-T", 44.0),
                    arrangement.Cut(), CancellationToken.None);
                RecordCloseAnswer duringAppend = ports.CloseDuringAppendAnswer;
                Assert.NotNull(duringAppend);
                Assert.False(duringAppend.CommandsClosed);
                Assert.False(duringAppend.EvidenceClosed);
                Assert.Equal(RecordFault.Busy, duringAppend.Fault);
                Assert.Equal(FactWriteStatus.Committed, sampled.Status);
                Assert.Equal(1L, sampled.Prefix.LastSequence);
                RecordCloseAnswer settled = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(settled.CommandsClosed);
                Assert.True(settled.EvidenceClosed);

                byte[] healthy = File.ReadAllBytes(arrangement.EvidencePath);
                byte[] damaged = new byte[healthy.Length];
                Array.Copy(healthy, damaged, healthy.Length);
                damaged[20] = (byte)(damaged[20] ^ 0x3C);
                File.WriteAllBytes(arrangement.EvidencePath, damaged);

                var second = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(second, out IRecordControl reopened,
                    out IRecordCommands reopenedCommands, out IRecordCapture reopenedCapture,
                    out IRecordRead reopenedRead);
                Assert.Equal(RecordOpenStatus.Opened, reopened.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);

                second.HoldNextCloseOwed();
                FactWriteAnswer refused = reopenedCapture.RecordSample(arrangement.Sample("tick-U", 45.0),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, refused.Status);
                Assert.Equal(RecordFault.Corrupt, refused.Fault);
                Assert.Equal(damaged.Length, new FileInfo(arrangement.EvidencePath).Length);

                RecordCloseAnswer owedClose = reopened.Close(arrangement.Cut(), CancellationToken.None);
                Assert.False(owedClose.CommandsClosed);
                Assert.False(owedClose.EvidenceClosed);

                Assert.Equal(FactWriteStatus.Committed, reopenedCommands.Admit(arrangement.Admission("adm-70", 1L,
                    "#user"), arrangement.Cut(), CancellationToken.None).Write.Status);

                //◆ Invariant:    The nested probe runs during the very close that is cleaning up retained custody,
                //◆               while cleanup admission is occupied.
                ActivationRead nested = null;
                second.RunDuringNextClose(() =>
                {
                    nested = reopenedRead.ReadActivation(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                        CancellationToken.None);
                });
                RecordCloseAnswer stillOwed = reopened.Close(arrangement.Cut(), CancellationToken.None);
                Assert.NotNull(nested);
                Assert.Equal(RecordReadStatus.Unavailable, nested.Status);
                Assert.Equal(RecordFault.Unestablished, nested.Fault);
                Assert.Null(nested.Activation);
                FactWriteAnswer lazy = reopenedCapture.RecordSample(arrangement.Sample("sample-drain-owed", 7.5),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Unavailable, lazy.Status);
                Assert.Equal(RecordFault.Unestablished, lazy.Fault);
                Assert.False(reopenedCapture.IsEvidenceEndUnestablished());
                Assert.False(stillOwed.CommandsClosed);
                Assert.False(stillOwed.EvidenceClosed);

                second.ReleaseHeldClose();
                RecordCloseAnswer ended = reopened.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(ended.CommandsClosed);
                Assert.True(ended.EvidenceClosed);
                Assert.Equal(RecordFault.None, ended.Fault);

                arrangement.Course(out IRecordControl successor, out IRecordCommands successorCommands,
                    out IRecordRead successorRead);
                RecordOpenAnswer again = successor.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, again.Status);
                Assert.Equal("meaning-T", again.Activation.MeaningDigest);
                Assert.Equal(2L, again.Commands.LastSequence);
            }
        }

        //◆ Scope:
        //◆   Covers:     Withhold the acknowledgement of a live Evidence handle's close during course Close. Check
        //◆               that Commands exclusion still refuses a real competing course until that close is observed.
        //◆   Excludes:   A held native close. The port forwards the physical close and withholds only its
        //◆               acknowledgement.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Observe Commands through a second real course's Open, not through the Close answer.
        //◇   Because:    Releasing Commands before Evidence would still answer neither stream closed. Only the
        //◇               physical Commands handle shows the order.
        [Fact]
        public void Close_KeepsCommandsExclusionWhileItsLiveEvidenceCloseIsUnacknowledged()
        {
            using (var arrangement = new RecordCourseArrangement("evidence-before-commands"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl control, out IRecordCommands commands,
                    out IRecordCapture capture, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, commands.Activate(arrangement.Activation("meaning-EC"),
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, capture.RecordSample(arrangement.Sample("tick-EC", 12.5),
                    arrangement.Cut(), CancellationToken.None).Status);

                arrangement.Course(out IRecordControl contender, out IRecordCommands contenderCommands,
                    out IRecordRead contenderRead);
                ports.HoldNextCloseOwed();
                try
                {
                    RecordCloseAnswer owed = control.Close(arrangement.Cut(), CancellationToken.None);
                    Assert.False(owed.CommandsClosed);
                    Assert.False(owed.EvidenceClosed);
                    Assert.Equal(RecordFault.IoFailure, owed.Fault);

                    RecordOpenAnswer excluded = contender.Open(arrangement.Binding, RecordOpenPurpose.Live,
                        arrangement.Cut(), CancellationToken.None);
                    Assert.True(excluded.Status == RecordOpenStatus.Busy, "Commands was released before its"
                        + " Evidence retirement was acknowledged; the competing open answered " + excluded.Status);
                    Assert.Equal(RecordFault.Busy, excluded.Fault);
                }
                finally
                {
                    ports.ReleaseHeldClose();
                }

                RecordCloseAnswer retired = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed);
                Assert.True(retired.EvidenceClosed);
                Assert.Equal(RecordFault.None, retired.Fault);
                Assert.Equal(RecordOpenStatus.Opened, contender.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void RecordWindow_RoundTripsEveryPromisedFrameFieldAndConvergesOnItsOwnKey()
        {
            using (var arrangement = new RecordCourseArrangement("window-roundtrip"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-W"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admission = arrangement.Admission("adm-90", 1L, "#capture");
                commands.Admit(admission, arrangement.Cut(), CancellationToken.None);

                FactWriteAnswer window = capture.RecordWindow(arrangement.Window("window-1", admission.Reference, 3),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, window.Status);
                Assert.Equal(RecordStream.Evidence, window.Prefix.Stream);
                Assert.Equal(1L, window.Prefix.LastSequence);
                Assert.Equal(FactWriteStatus.Committed, capture.RecordStill(
                    arrangement.Still("still-1", admission.Reference), arrangement.Cut(),
                    CancellationToken.None).Status);

                Assert.Equal(FactWriteStatus.Existing, capture.RecordWindow(
                    arrangement.Window("window-1", admission.Reference, 3), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, capture.RecordWindow(
                    arrangement.Window("window-1", admission.Reference, 4), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Existing, capture.RecordStill(
                    arrangement.Still("still-1", admission.Reference), arrangement.Cut(),
                    CancellationToken.None).Status);

                long before = new FileInfo(arrangement.EvidencePath).Length;
                var foreign = new CommandReference("exec-somewhere-else", "adm-90", 1L);
                FactWriteAnswer foreignWindow = capture.RecordWindow(arrangement.Window("window-2", foreign, 2),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, foreignWindow.Status);
                Assert.Equal(RecordFault.ForeignBinding, foreignWindow.Fault);
                FactWriteAnswer foreignStill = capture.RecordStill(arrangement.Still("still-2", foreign),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, foreignStill.Status);
                Assert.Equal(RecordFault.ForeignBinding, foreignStill.Fault);
                Assert.Equal(before, new FileInfo(arrangement.EvidencePath).Length);

                control.Close(arrangement.Cut(), CancellationToken.None);

                arrangement.Course(out IRecordControl reopened, out IRecordCommands reopenedCommands,
                    out IRecordCapture reopenedCapture, out IRecordRead reopenedRead);
                Assert.Equal(RecordOpenStatus.Opened, reopened.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Existing, reopenedCapture.RecordWindow(
                    arrangement.Window("window-1", admission.Reference, 3), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Existing, reopenedCapture.RecordStill(
                    arrangement.Still("still-1", admission.Reference), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.True(reopened.Close(arrangement.Cut(), CancellationToken.None).EvidenceClosed);

                SourceRead sources = reopenedRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(2L, sources.Evidence.LastSequence);
                Assert.Equal(RecordReadStatus.Read, reopenedRead.OpenEvidence(arrangement.Root, sources.Evidence,
                    out IEvidenceFactReader reader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                EvidencePage page = reader.ReadNext(10, arrangement.MaximumRowBytes * 4, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Equal(2, page.Facts.Length);

                RecordedEvidence storedWindow = page.Facts[0];
                Assert.Equal(1L, storedWindow.Sequence);
                Assert.Equal(EvidenceFactKind.Window, storedWindow.Kind);
                Assert.Null(storedWindow.Still);
                Assert.Null(storedWindow.ResourceSample);
                Assert.Equal("window-1", storedWindow.Window.WindowId);
                Assert.Equal(arrangement.ExecutionId, storedWindow.Window.Command.ExecutionId);
                Assert.Equal("adm-90", storedWindow.Window.Command.AdmissionId);
                Assert.Equal(TriggerClass.BlockingFailure, storedWindow.Window.TriggerClass);
                Assert.Equal(EvidenceSourceKind.FailureVideo, storedWindow.Window.Obligation.Source);
                Assert.Equal(EvidenceRequirement.Optional, storedWindow.Window.Obligation.Requirement);
                Assert.Equal(TriggerClass.BlockingFailure, storedWindow.Window.Obligation.TriggerClass);
                Assert.Equal("profile-digest-7", storedWindow.Window.ProfileDigest);
                Assert.True(storedWindow.Window.Clamped);
                Assert.Equal(142345670L, storedWindow.Window.From.SourceTick);
                Assert.Equal(142345680L, storedWindow.Window.To.SourceTick);
                Assert.Equal(142345675L, storedWindow.Window.Mark.SourceTick);
                Assert.Equal(2, storedWindow.Window.Missing.Length);
                Assert.Equal("the provider dropped this interval", storedWindow.Window.Missing[0].Reason);
                Assert.Equal(132345670L, storedWindow.Window.Missing[0].From.SourceTick);
                Assert.Equal("the encoder was not yet ready", storedWindow.Window.Missing[1].Reason);

                Assert.Equal(3, storedWindow.Window.Frames.Length);
                for (int i = 0; i < 3; i++)
                {
                    FrameReference frame = storedWindow.Window.Frames[i];
                    string identity = "window-1-f" + i.ToString();
                    Assert.Equal(identity, frame.Identity);
                    Assert.Equal("frames/" + identity + ".jpg", frame.RelativePath);
                    Assert.Equal(40960L + i, frame.Content.Length);
                    Assert.Equal(arrangement.FrameDigest(identity), frame.Content.Sha256);
                    Assert.Equal("session-1", frame.Session.SessionId);
                    Assert.Equal(2, frame.Session.Occurrence);
                    Assert.Equal(122345670L + i, frame.Source.SourceTick);
                    Assert.Equal(122345600L + i, frame.Represented.SourceTick);
                    Assert.Equal(Disposition.Observed, frame.Source.UtcDisposition);
                    Assert.Equal(i % 2 == 0 ? FrameRepresentation.Observed : FrameRepresentation.Held,
                        frame.Representation);
                    Assert.Equal((long)i, frame.Sequence);
                }

                RecordedEvidence storedStill = page.Facts[1];
                Assert.Equal(2L, storedStill.Sequence);
                Assert.Equal(EvidenceFactKind.Still, storedStill.Kind);
                Assert.Null(storedStill.Window);
                Assert.Equal("still-1", storedStill.Still.StillId);
                Assert.Equal(EvidenceSourceKind.VerificationStills, storedStill.Still.Obligation.Source);
                Assert.Null(storedStill.Still.Obligation.TriggerClass);
                Assert.Equal("still-1-frame", storedStill.Still.Frame.Identity);
                Assert.Equal(arrangement.FrameDigest("still-1-frame"), storedStill.Still.Frame.Content.Sha256);
                Assert.Equal(FrameRepresentation.Held, storedStill.Still.Frame.Representation);
                Assert.Equal(1L, storedStill.Still.Frame.Sequence);

                Assert.Equal(RecordReadStatus.End, reader.ReadNext(10, arrangement.MaximumRowBytes * 4,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void CloseCapture_BindsTheSuppliedSetsAndSealsNewWindowAndStillPromisesOnly()
        {
            using (var arrangement = new RecordCourseArrangement("capture-seal"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-X"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admission = arrangement.Admission("adm-91", 1L, "#capture");
                commands.Admit(admission, arrangement.Cut(), CancellationToken.None);

                Assert.Equal(FactWriteStatus.Committed, capture.RecordWindow(
                    arrangement.Window("window-a", admission.Reference, 2), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, capture.RecordStill(
                    arrangement.Still("still-a", admission.Reference), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, capture.RecordGap(
                    arrangement.Gap("gap-a", GapKind.Truncated, "capture ended early", admission.Reference),
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, capture.RecordSample(arrangement.Sample("tick-a", 18.0),
                    arrangement.Cut(), CancellationToken.None).Status);

                long before = new FileInfo(arrangement.EvidencePath).Length;
                FactWriteAnswer invented = capture.CloseCapture(arrangement.Closure("capture-1",
                    ImmutableArray.Create("window-a", "window-never"), ImmutableArray.Create("still-a"),
                    ImmutableArray.Create("gap-a")), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, invented.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, invented.Fault);
                Assert.Equal(before, new FileInfo(arrangement.EvidencePath).Length);

                CaptureClosure closure = arrangement.Closure("capture-1", ImmutableArray.Create("window-a"),
                    ImmutableArray.Create("still-a"), ImmutableArray.Create("gap-a"));
                FactWriteAnswer sealing = capture.CloseCapture(closure, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, sealing.Status);
                Assert.Equal(5L, sealing.Prefix.LastSequence);

                Assert.Equal(RecordFault.Closed, capture.RecordWindow(
                    arrangement.Window("window-b", admission.Reference, 2), arrangement.Cut(),
                    CancellationToken.None).Fault);
                Assert.Equal(RecordFault.Closed, capture.RecordStill(
                    arrangement.Still("still-b", admission.Reference), arrangement.Cut(),
                    CancellationToken.None).Fault);
                Assert.Equal(RecordFault.Closed, capture.CloseCapture(arrangement.Closure("capture-2",
                    ImmutableArray.Create("window-a"), ImmutableArray.Create("still-a"),
                    ImmutableArray.Create("gap-a")), arrangement.Cut(), CancellationToken.None).Fault);

                Assert.Equal(FactWriteStatus.Existing, capture.RecordWindow(
                    arrangement.Window("window-a", admission.Reference, 2), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Existing, capture.CloseCapture(closure, arrangement.Cut(),
                    CancellationToken.None).Status);

                //◆ Invariant:    A generic later gap remains writable but cannot amend the accepted capture closure's
                //◆               GapIds.
                FactWriteAnswer lateGap = capture.RecordGap(arrangement.Gap("gap-late", GapKind.Unavailable,
                    "a resource sample was not taken in this interval", null), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, lateGap.Status);
                Assert.Equal(6L, lateGap.Prefix.LastSequence);

                FactWriteAnswer afterSeal = capture.RecordSample(arrangement.Sample("tick-b", 19.0),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, afterSeal.Status);
                Assert.Equal(7L, afterSeal.Prefix.LastSequence);
                Assert.Equal(FactWriteStatus.Committed, commands.Admit(arrangement.Admission("adm-92", 2L, "#after"),
                    arrangement.Cut(), CancellationToken.None).Write.Status);
                control.Close(arrangement.Cut(), CancellationToken.None);

                arrangement.Course(out IRecordControl reopened, out IRecordCommands reopenedCommands,
                    out IRecordCapture reopenedCapture, out IRecordRead reopenedRead);
                Assert.Equal(RecordOpenStatus.Opened, reopened.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(RecordFault.Closed, reopenedCapture.RecordWindow(
                    arrangement.Window("window-c", admission.Reference, 2), arrangement.Cut(),
                    CancellationToken.None).Fault);
                Assert.Equal(FactWriteStatus.Existing, reopenedCapture.CloseCapture(closure, arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, reopenedCapture.RecordSample(
                    arrangement.Sample("tick-c", 20.0), arrangement.Cut(), CancellationToken.None).Status);
                Assert.True(reopened.Close(arrangement.Cut(), CancellationToken.None).EvidenceClosed);

                SourceRead sources = reopenedRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, reopenedRead.OpenEvidence(arrangement.Root, sources.Evidence,
                    out IEvidenceFactReader reader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                EvidencePage page = reader.ReadNext(20, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(8, page.Facts.Length);
                RecordedEvidence stored = page.Facts[4];
                Assert.Equal(EvidenceFactKind.CaptureClosed, stored.Kind);
                Assert.Equal("capture-1", stored.CaptureClosed.Identity);
                Assert.Equal(9L, stored.CaptureClosed.AdmissionMark);
                Assert.Equal(CaptureClosureReason.Ended, stored.CaptureClosed.Reason);
                Assert.Equal(152345670L, stored.CaptureClosed.SourceCutoff.SourceTick);
                Assert.Equal(1, stored.CaptureClosed.WindowIds.Length);
                Assert.Equal("window-a", stored.CaptureClosed.WindowIds[0]);
                Assert.Equal("still-a", stored.CaptureClosed.StillIds[0]);
                Assert.Equal(1, stored.CaptureClosed.GapIds.Length);
                Assert.Equal("gap-a", stored.CaptureClosed.GapIds[0]);

                RecordedEvidence storedLate = page.Facts[5];
                Assert.Equal(EvidenceFactKind.Gap, storedLate.Kind);
                Assert.Equal("gap-late", storedLate.Gap.Identity);
                Assert.Equal(GapKind.Unavailable, storedLate.Gap.Kind);
                Assert.Equal("a resource sample was not taken in this interval", storedLate.Gap.Reason);
                Assert.Null(storedLate.Gap.Command);
                Assert.Equal(EvidenceFactKind.ResourceSample, page.Facts[6].Kind);
                Assert.Equal("tick-b", page.Facts[6].ResourceSample.TickId);
                reader.Close(arrangement.Cut(), CancellationToken.None);
            }
        }

        //◆ Scope:        Exercise the fixture policy's maximum-sized window and a known oversized frame set against the
        //◆               configured row bound.
        [Fact]
        public void RecordWindow_AnswersCapacityForAFrameSetBeyondTheDeclaredRowBound()
        {
            using (var arrangement = new RecordCourseArrangement("window-capacity"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-Y"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admission = arrangement.Admission("adm-93", 1L, "#capture");
                commands.Admit(admission, arrangement.Cut(), CancellationToken.None);

                FactWriteAnswer dense = capture.RecordWindow(
                    arrangement.Window("window-dense", admission.Reference, 400), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, dense.Status);
                Assert.Equal(1L, dense.Prefix.LastSequence);
                long grown = new FileInfo(arrangement.EvidencePath).Length;
                //◆ Invariant:    Check independent bounds from the authored frame count and field widths, rather than
                //◆               accepting a size reported by the codec alone.
                Assert.True(grown > 400L * 250L, "the dense window did not carry its frames: " + grown.ToString());
                Assert.True(grown < arrangement.MaximumRowBytes,
                    "the dense window exceeded the row bound: " + grown.ToString());

                FactWriteAnswer oversize = capture.RecordWindow(
                    arrangement.Window("window-oversize", admission.Reference, 4096), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, oversize.Status);
                Assert.Equal(RecordFault.Capacity, oversize.Fault);
                Assert.Null(oversize.Prefix);
                Assert.Equal(grown, new FileInfo(arrangement.EvidencePath).Length);

                Assert.Equal(FactWriteStatus.Existing, capture.RecordWindow(
                    arrangement.Window("window-dense", admission.Reference, 400), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, capture.RecordWindow(
                    arrangement.Window("window-small", admission.Reference, 2), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, commands.Admit(arrangement.Admission("adm-94", 2L, "#after"),
                    arrangement.Cut(), CancellationToken.None).Write.Status);

                control.Close(arrangement.Cut(), CancellationToken.None);
                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, read.OpenEvidence(arrangement.Root, sources.Evidence,
                    out IEvidenceFactReader tight, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(tight);
                EvidencePage refused = tight.ReadNext(10, 4096L, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Refused, refused.Status);
                Assert.Equal(RecordFault.Capacity, refused.Fault);
                Assert.Empty(refused.Facts);
                tight.Close(arrangement.Cut(), CancellationToken.None);

                Assert.Equal(RecordReadStatus.Read, read.OpenEvidence(arrangement.Root, sources.Evidence,
                    out IEvidenceFactReader whole, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(whole);
                EvidencePage page = whole.ReadNext(10, arrangement.MaximumRowBytes * 4, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(2, page.Facts.Length);
                Assert.Equal(400, page.Facts[0].Window.Frames.Length);
                Assert.Equal("window-dense-f399", page.Facts[0].Window.Frames[399].Identity);
                Assert.Equal(399L, page.Facts[0].Window.Frames[399].Sequence);
                Assert.Equal("window-small", page.Facts[1].Window.WindowId);
                whole.Close(arrangement.Cut(), CancellationToken.None);
            }
        }

        private static void OpenRecovery(RecordCourseArrangement arrangement, ref IRecordControl control,
            out IRecordCommands commands, out IRecordCapture capture, out IRecordWork work, out IRecordRead read)
        {
            RecordCloseAnswer closed = control.Close(arrangement.Cut(), CancellationToken.None);
            Assert.True(closed.CommandsClosed && closed.EvidenceClosed);
            arrangement.Course(out control, out commands, out capture, out work, out read);
            Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                arrangement.Cut(), CancellationToken.None).Status);
        }

        [Fact]
        public void DefineRecoveredJob_PersistsTheCanonicalJobAfterClosureAndConvergesOnItsOwnKey()
        {
            using (var arrangement = new RecordCourseArrangement("define-job"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordWork work, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-Z"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admission = arrangement.Admission("adm-95", 1L, "#capture");
                commands.Admit(admission, arrangement.Cut(), CancellationToken.None);

                Assert.Equal(FactWriteStatus.Committed, capture.RecordWindow(
                    arrangement.Window("window-j1", admission.Reference, 2), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, capture.RecordWindow(
                    arrangement.Window("window-j2", admission.Reference, 3), arrangement.Cut(),
                    CancellationToken.None).Status);
                ImmutableArray<string> windowIds = ImmutableArray.Create("window-j1", "window-j2");
                CaptureClosure closure = arrangement.Closure("capture-j", windowIds,
                    ImmutableArray.Create(new string[0]), ImmutableArray.Create(new string[0]));
                Assert.Equal(FactWriteStatus.Committed, capture.CloseCapture(closure, arrangement.Cut(),
                    CancellationToken.None).Status);

                OpenRecovery(arrangement, ref control, out commands, out capture, out work, out read);
                VideoJob job = arrangement.Job("job-1", windowIds, 880000000L, 880000900L);
                FactWriteAnswer defined = work.DefineRecoveredJob(job, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, defined.Status);
                Assert.Equal(RecordFault.None, defined.Fault);
                Assert.Equal(RecordStream.Evidence, defined.Prefix.Stream);
                Assert.Equal(4L, defined.Prefix.LastSequence);

                FactWriteAnswer again = work.DefineRecoveredJob(arrangement.Job("job-1", windowIds, 880000000L,
                    880000900L), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, again.Status);
                Assert.Equal(4L, again.Prefix.LastSequence);
                Assert.Equal(FactWriteStatus.Conflict, work.DefineRecoveredJob(arrangement.Job("job-1", windowIds,
                    880000000L, 880009999L), arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, work.DefineRecoveredJob(arrangement.Job("job-1",
                    ImmutableArray.Create("window-j2", "window-j1"), 880000000L, 880000900L), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, work.DefineRecoveredJob(arrangement.Job("job-2",
                    ImmutableArray.Create("window-j1"), 880000000L, 880000400L), arrangement.Cut(),
                    CancellationToken.None).Status);
                control.Close(arrangement.Cut(), CancellationToken.None);

                arrangement.Course(out IRecordControl reopened, out IRecordCommands reopenedCommands,
                    out IRecordCapture reopenedCapture, out IRecordWork reopenedWork, out IRecordRead reopenedRead);
                Assert.Equal(RecordOpenStatus.Opened, reopened.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None).Status);
                FactWriteAnswer afterReopen = reopenedWork.DefineRecoveredJob(arrangement.Job("job-1", windowIds,
                    880000000L, 880000900L), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, afterReopen.Status);
                Assert.Equal(5L, afterReopen.Prefix.LastSequence);
                Assert.True(reopened.Close(arrangement.Cut(), CancellationToken.None).EvidenceClosed);

                SourceRead sources = reopenedRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(RecordFault.None, sources.Fault);
                Assert.Equal(5L, sources.Evidence.LastSequence);
                Assert.Equal(RecordReadStatus.Read, reopenedRead.OpenEvidence(arrangement.Root, sources.Evidence,
                    out IEvidenceFactReader reader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                EvidencePage page = reader.ReadNext(20, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(5, page.Facts.Length);
                RecordedEvidence stored = page.Facts[3];
                Assert.Equal(4L, stored.Sequence);
                Assert.Equal(EvidenceFactKind.Job, stored.Kind);
                Assert.Null(stored.Window);
                Assert.Null(stored.CaptureClosed);
                Assert.Equal("job-1", stored.Job.JobId);
                Assert.Equal("profile-digest-7", stored.Job.ProfileDigest);
                Assert.Equal("clock-domain-1", stored.Job.ClockDomain);
                Assert.Equal(880000000L, stored.Job.FirstTick);
                Assert.Equal(880000900L, stored.Job.LastTick);
                Assert.Equal(2, stored.Job.WindowIds.Length);
                Assert.Equal("window-j1", stored.Job.WindowIds[0]);
                Assert.Equal("window-j2", stored.Job.WindowIds[1]);
                RecordedEvidence second = page.Facts[4];
                Assert.Equal(EvidenceFactKind.Job, second.Kind);
                Assert.Equal("job-2", second.Job.JobId);
                Assert.Equal(1, second.Job.WindowIds.Length);
                Assert.Equal(880000400L, second.Job.LastTick);

                Assert.Equal(RecordReadStatus.End, reader.ReadNext(20, arrangement.MaximumRowBytes * 8,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void DefineRecoveredJob_RefusesABeforeClosureUnrecordedOrShapelessDefinition()
        {
            using (var arrangement = new RecordCourseArrangement("define-job-refusals"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordWork work, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AA"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admission = arrangement.Admission("adm-96", 1L, "#capture");
                commands.Admit(admission, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, capture.RecordWindow(
                    arrangement.Window("window-k1", admission.Reference, 2), arrangement.Cut(),
                    CancellationToken.None).Status);
                ImmutableArray<string> windowIds = ImmutableArray.Create("window-k1");
                OpenRecovery(arrangement, ref control, out commands, out capture, out work, out read);
                long beforeAny = new FileInfo(arrangement.EvidencePath).Length;

                FactWriteAnswer early = work.DefineRecoveredJob(arrangement.Job("job-early", windowIds, 1L, 2L),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, early.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, early.Fault);
                Assert.Null(early.Prefix);
                Assert.Equal(beforeAny, new FileInfo(arrangement.EvidencePath).Length);

                Assert.Equal(FactWriteStatus.Committed, work.CloseRecoveredCapture(arrangement.Closure("capture-k",
                    windowIds, ImmutableArray.Create(new string[0]), ImmutableArray.Create(new string[0])),
                    arrangement.Cut(), CancellationToken.None).Status);
                long afterClosure = new FileInfo(arrangement.EvidencePath).Length;

                Assert.Equal(RecordFault.PrerequisiteMissing, work.DefineRecoveredJob(arrangement.Job("job-unrecorded",
                    ImmutableArray.Create("window-k1", "window-never"), 1L, 2L), arrangement.Cut(),
                    CancellationToken.None).Fault);

                //◆ Invariant:    A window accepted under a sibling execution cannot satisfy this job's closed
                //◆               membership.
                ExecutionBinding sibling = arrangement.SiblingBinding();
                arrangement.Course(out IRecordControl other, out IRecordCommands otherCommands,
                    out IRecordCapture otherCapture, out IRecordRead otherRead);
                Assert.Equal(RecordOpenStatus.Opened, other.Open(sibling, RecordOpenPurpose.Live, arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, otherCapture.RecordWindow(
                    arrangement.Window("window-elsewhere", null, 2), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.True(other.Close(arrangement.Cut(), CancellationToken.None).EvidenceClosed);
                Assert.Equal(RecordFault.PrerequisiteMissing, work.DefineRecoveredJob(arrangement.Job("job-foreign",
                    ImmutableArray.Create("window-elsewhere"), 1L, 2L), arrangement.Cut(),
                    CancellationToken.None).Fault);

                Assert.Equal(RecordFault.Invalid, work.DefineRecoveredJob(null, arrangement.Cut(),
                    CancellationToken.None).Fault);
                Assert.Equal(RecordFault.Invalid, work.DefineRecoveredJob(arrangement.Job("", windowIds, 1L, 2L),
                    arrangement.Cut(), CancellationToken.None).Fault);
                Assert.Equal(RecordFault.Invalid, work.DefineRecoveredJob(arrangement.Job("job-empty",
                    ImmutableArray.Create(new string[0]), 1L, 2L), arrangement.Cut(),
                    CancellationToken.None).Fault);
                Assert.Equal(RecordFault.Invalid, work.DefineRecoveredJob(arrangement.Job("job-default",
                    default(ImmutableArray<string>), 1L, 2L), arrangement.Cut(), CancellationToken.None).Fault);

                Assert.Equal(afterClosure, new FileInfo(arrangement.EvidencePath).Length);
                FactWriteAnswer lawful = work.DefineRecoveredJob(arrangement.Job("job-ok", windowIds, 5L, 6L),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, lawful.Status);
                Assert.Equal(3L, lawful.Prefix.LastSequence);
                Assert.Equal(RecordFault.Closed, capture.RecordWindow(
                    arrangement.Window("window-k2", admission.Reference, 2), arrangement.Cut(),
                    CancellationToken.None).Fault);
                Assert.Equal(FactWriteStatus.Committed, commands.Admit(arrangement.Admission("adm-97", 2L, "#after"),
                    arrangement.Cut(), CancellationToken.None).Write.Status);

                control.Close(arrangement.Cut(), CancellationToken.None);
                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(3L, sources.Evidence.LastSequence);
                Assert.Equal(RecordReadStatus.Read, read.OpenEvidence(arrangement.Root, sources.Evidence,
                    out IEvidenceFactReader reader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                EvidencePage page = reader.ReadNext(20, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(3, page.Facts.Length);
                Assert.Equal(EvidenceFactKind.Window, page.Facts[0].Kind);
                Assert.Equal(EvidenceFactKind.CaptureClosed, page.Facts[1].Kind);
                Assert.Equal(EvidenceFactKind.Job, page.Facts[2].Kind);
                Assert.Equal("job-ok", page.Facts[2].Job.JobId);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        //◆ Scope:        Use the live owner's close-then-handoff order, keeping independent Evidence writes and actual
        //◆               writer release distinct.
        [Fact]
        public void CloseRecording_StillAdmitsTheHandoffItHandsOverWhileRefusingNewRecordingFacts()
        {
            using (var arrangement = new RecordCourseArrangement("closed-handoff"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordRead read);
                RecordOpenAnswer opened = control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, opened.Status);
                commands.Activate(arrangement.Activation("meaning-AB"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admitted = arrangement.Admission("adm-30", 1L, "#user");
                Assert.Equal(FactWriteStatus.Committed, commands.Admit(admitted, arrangement.Cut(),
                    CancellationToken.None).Write.Status);
                FactWriteAnswer sampled = capture.RecordSample(arrangement.Sample("tick-AB", 24.0),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, sampled.Status);

                FactWriteAnswer closed = commands.CloseRecording(new RecordingClosure("closure-AB",
                    new TerminalBasis(BasisKind.Command, "adm-30"), arrangement.Observed(162345670L)),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, closed.Status);

                long afterClosure = new FileInfo(arrangement.CommandsPath).Length;
                Assert.Equal(RecordFault.Closed, commands.Admit(arrangement.Admission("adm-31", 2L, "#late"),
                    arrangement.Cut(), CancellationToken.None).Write.Fault);
                Assert.Equal(RecordFault.Closed, commands.RecordLifecycle(
                    arrangement.Lifecycle("life-AB", LifecycleFactKind.Cleanup, null), null, arrangement.Cut(),
                    CancellationToken.None).Fault);
                Assert.Equal(RecordFault.Closed, commands.CloseRecording(new RecordingClosure("closure-AB-second",
                    new TerminalBasis(BasisKind.Command, "adm-30"), arrangement.Observed(162345671L)),
                    arrangement.Cut(), CancellationToken.None).Fault);
                Assert.Equal(afterClosure, new FileInfo(arrangement.CommandsPath).Length);

                //◆ Invariant:    Closing Commands does not seal session diagnostics on Evidence.
                FactWriteAnswer diagnosed = capture.RecordSessionDiagnostics(
                    arrangement.Unassigned("diag-AB", "after the closure"), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, diagnosed.Status);
                RecordPrefix evidence = diagnosed.Prefix;

                FactWriteAnswer bound = commands.BindHandoff(
                    arrangement.Handoff("handoff-AB", null, RecordFault.None), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, bound.Status);
                Assert.Equal(RecordFault.None, bound.Fault);
                Assert.Equal(RecordStream.Commands, bound.Prefix.Stream);
                Assert.Equal(4L, bound.Prefix.LastSequence);

                Assert.Equal(FactWriteStatus.Existing, commands.BindHandoff(
                    arrangement.Handoff("handoff-AB", null, RecordFault.None), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Existing, commands.CloseRecording(new RecordingClosure("closure-AB",
                    new TerminalBasis(BasisKind.Command, "adm-30"), arrangement.Observed(162345670L)),
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, commands.BindHandoff(arrangement.Handoff("handoff-AB", null,
                    RecordFault.None, null, 7731, arrangement.Observed(92345670L)), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(RecordFault.Invalid, commands.BindHandoff(
                    arrangement.Handoff("handoff-AB", null, RecordFault.IoFailure), arrangement.Cut(),
                    CancellationToken.None).Fault);

                RecordCloseAnswer retired = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed);
                Assert.True(retired.EvidenceClosed);
                Assert.Equal(RecordFault.None, retired.Fault);

                ReleaseRead released = read.ReadReleasedHandoff(arrangement.Binding, bound.Prefix,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(ReleaseReadStatus.WriterExcluded, released.Status);
                Assert.Equal(RecordFault.None, released.Fault);
                Assert.Equal("handoff-AB", released.Handoff.Identity);
                Assert.Equal(evidence.SourceId, released.Handoff.Evidence.SourceId);

                //◆ BoundInference:
                //◆   From:       Refused with ForeignBinding over an otherwise exact Commands extent.
                //◆   Warrants:   A descriptor naming another execution is a different logical binding even where
                //◆               the walk under this one authenticates the same source, extent and digests.
                ReleaseRead foreignExecution = read.ReadReleasedHandoff(arrangement.Binding,
                    new RecordPrefix(new ExecutionBinding(arrangement.Root, arrangement.ExecutionId + "-other",
                        arrangement.Binding.ActivationId), RecordStream.Commands, bound.Prefix.SourceId,
                        bound.Prefix.End, bound.Prefix.LastSequence, bound.Prefix.ChainDigest),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(ReleaseReadStatus.Refused, foreignExecution.Status);
                Assert.Equal(RecordFault.ForeignBinding, foreignExecution.Fault);
                Assert.Null(foreignExecution.Handoff);

                arrangement.Course(out IRecordControl reopened, out IRecordCommands reopenedCommands,
                    out IRecordRead reopenedRead);
                RecordOpenAnswer again = reopened.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, again.Status);
                Assert.Equal(4L, again.Commands.LastSequence);
                Assert.Equal(FactWriteStatus.Existing, reopenedCommands.BindHandoff(
                    arrangement.Handoff("handoff-AB", null, RecordFault.None), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(RecordFault.Closed, reopenedCommands.Admit(arrangement.Admission("adm-32", 3L,
                    "#later"), arrangement.Cut(), CancellationToken.None).Write.Fault);
                Assert.True(reopened.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                SourceRead sources = reopenedRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(4L, sources.Commands.LastSequence);
                Assert.Equal(RecordReadStatus.Read, reopenedRead.OpenCommands(arrangement.Root, sources.Commands,
                    out ICommandFactReader reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(20, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Equal(4, page.Facts.Length);
                Assert.Equal(CommandFactKind.RecordingClosed, page.Facts[2].Kind);
                Assert.Equal("closure-AB", page.Facts[2].RecordingClosed.Identity);
                Assert.Equal(CommandFactKind.Handoff, page.Facts[3].Kind);
                Assert.Equal("handoff-AB", page.Facts[3].Handoff.Identity);
                Assert.Equal(TerminalDeliveryStanding.Delivered, page.Facts[3].Handoff.Delivery);
                Assert.Equal(evidence.SourceId, page.Facts[3].Handoff.Evidence.SourceId);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        //◆ Invariant:    All progress observations use a fixed time so distinct payload meaning drives identity.
        [Fact]
        public void RecordProgress_KeepsEveryObservationAndExactlyOneTerminalPerJob()
        {
            using (var arrangement = new RecordCourseArrangement("job-progress"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordWork work, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AC"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admission = arrangement.Admission("adm-98", 1L, "#capture");
                commands.Admit(admission, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, capture.RecordWindow(
                    arrangement.Window("window-p", admission.Reference, 2), arrangement.Cut(),
                    CancellationToken.None).Status);
                ImmutableArray<string> windowIds = ImmutableArray.Create("window-p");
                Assert.Equal(FactWriteStatus.Committed, capture.CloseCapture(arrangement.Closure("capture-p",
                    windowIds, ImmutableArray.Create(new string[0]), ImmutableArray.Create(new string[0])),
                    arrangement.Cut(), CancellationToken.None).Status);
                OpenRecovery(arrangement, ref control, out commands, out capture, out work, out read);
                //◆ Invariant:    The opaque job key includes the separator and non-ASCII text to expose lossy key
                //◆               interpretation.
                const string JobId = "job|α/β ✓ 1";
                Assert.Equal(FactWriteStatus.Committed, work.DefineRecoveredJob(arrangement.Job(JobId, windowIds, 10L,
                    20L), arrangement.Cut(), CancellationToken.None).Status);

                QualifiedArtifact none = null;
                FactWriteAnswer firstA = work.RecordProgress(arrangement.Progress(JobId, "attempt-A",
                    JobStanding.Processing, "encoder started", none), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, firstA.Status);
                Assert.Equal(4L, firstA.Prefix.LastSequence);
                FactWriteAnswer secondA = work.RecordProgress(arrangement.Progress(JobId, "attempt-A",
                    JobStanding.Processing, "half the frames muxed", none), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, secondA.Status);
                Assert.Equal(5L, secondA.Prefix.LastSequence);

                FactWriteAnswer retried = work.RecordProgress(arrangement.Progress(JobId, "attempt-A",
                    JobStanding.Processing, "encoder started", none), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, retried.Status);
                Assert.Equal(5L, retried.Prefix.LastSequence);

                Assert.Equal(FactWriteStatus.Committed, work.RecordProgress(arrangement.Progress(JobId,
                    "attempt-B", JobStanding.Processing, "encoder started", none), arrangement.Cut(),
                    CancellationToken.None).Status);

                QualifiedArtifact output = arrangement.Artifact("art-p", JobId, admission.Reference);
                FactWriteAnswer settled = work.RecordProgress(arrangement.Progress(JobId, "attempt-B",
                    JobStanding.Completed, "muxed and qualified", output), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, settled.Status);
                Assert.Equal(7L, settled.Prefix.LastSequence);
                Assert.Equal(FactWriteStatus.Existing, work.RecordProgress(arrangement.Progress(JobId,
                    "attempt-B", JobStanding.Completed, "muxed and qualified", output), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, work.RecordProgress(arrangement.Progress(JobId,
                    "attempt-A", JobStanding.Irrecoverable, "gave up", none), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, work.RecordProgress(arrangement.Progress(JobId,
                    "attempt-A", JobStanding.Completed, "muxed and qualified", output), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, work.RecordProgress(arrangement.Progress(JobId,
                    "attempt-B", JobStanding.Processing, "cleaning up", none), arrangement.Cut(),
                    CancellationToken.None).Status);
                control.Close(arrangement.Cut(), CancellationToken.None);

                arrangement.Course(out IRecordControl reopened, out IRecordCommands reopenedCommands,
                    out IRecordCapture reopenedCapture, out IRecordWork reopenedWork, out IRecordRead reopenedRead);
                Assert.Equal(RecordOpenStatus.Opened, reopened.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Existing, reopenedWork.RecordProgress(arrangement.Progress(JobId,
                    "attempt-B", JobStanding.Completed, "muxed and qualified", output), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, reopenedWork.RecordProgress(arrangement.Progress(JobId,
                    "attempt-A", JobStanding.Irrecoverable, "gave up", none), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Existing, reopenedWork.RecordProgress(arrangement.Progress(JobId,
                    "attempt-A", JobStanding.Processing, "encoder started", none), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.True(reopened.Close(arrangement.Cut(), CancellationToken.None).EvidenceClosed);

                SourceRead sources = reopenedRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(8L, sources.Evidence.LastSequence);
                Assert.Equal(RecordReadStatus.Read, reopenedRead.OpenEvidence(arrangement.Root, sources.Evidence,
                    out IEvidenceFactReader reader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                EvidencePage page = reader.ReadNext(20, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(8, page.Facts.Length);

                RecordedEvidence storedA = page.Facts[3];
                Assert.Equal(EvidenceFactKind.JobProgress, storedA.Kind);
                Assert.Equal(JobId, storedA.JobProgress.JobId);
                Assert.Equal("attempt-A", storedA.JobProgress.AttemptId);
                Assert.Equal(JobStanding.Processing, storedA.JobProgress.Standing);
                Assert.Equal("encoder started", storedA.JobProgress.Reason);
                Assert.Equal(5150, storedA.JobProgress.Worker.Pid);
                Assert.Equal(arrangement.Moment(7), storedA.JobProgress.Worker.StartTime);
                Assert.Equal("video-worker", storedA.JobProgress.Worker.Role);
                Assert.Equal(6271, storedA.JobProgress.Encoder.Pid);
                Assert.Equal(arrangement.Moment(5), storedA.JobProgress.Encoder.StartTime);
                Assert.Equal(172345670L, storedA.JobProgress.Observed.SourceTick);
                Assert.Null(storedA.JobProgress.Output);
                Assert.Equal("half the frames muxed", page.Facts[4].JobProgress.Reason);
                Assert.Equal("attempt-B", page.Facts[5].JobProgress.AttemptId);

                RecordedEvidence storedTerminal = page.Facts[6];
                Assert.Equal(JobStanding.Completed, storedTerminal.JobProgress.Standing);
                Assert.Equal("art-p", storedTerminal.JobProgress.Output.ArtifactId);
                Assert.Equal(JobId, storedTerminal.JobProgress.Output.JobId);
                Assert.Equal("mp4-h264", storedTerminal.JobProgress.Output.Representation);
                Assert.Equal("qualification-rule-7", storedTerminal.JobProgress.Output.QualificationRule);
                Assert.Equal("media/art-p.mp4", storedTerminal.JobProgress.Output.RelativePath);
                Assert.Equal(9437184L, storedTerminal.JobProgress.Output.Content.Length);
                Assert.Equal(arrangement.FrameDigest("art-p"), storedTerminal.JobProgress.Output.Content.Sha256);
                Assert.Equal("source-digest-3", storedTerminal.JobProgress.Output.SourceDigest);
                Assert.Equal(arrangement.ExecutionId, storedTerminal.JobProgress.Output.Command.ExecutionId);
                Assert.Equal(JobStanding.Processing, page.Facts[7].JobProgress.Standing);
                Assert.Equal("cleaning up", page.Facts[7].JobProgress.Reason);

                Assert.Equal(RecordReadStatus.End, reader.ReadNext(20, arrangement.MaximumRowBytes * 8,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void RecordArtifactAndAbsence_RequireOnlyTheirActualWithinRecordPrerequisites()
        {
            using (var arrangement = new RecordCourseArrangement("work-prerequisites"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordWork work, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AD"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admission = arrangement.Admission("adm-99", 1L, "#capture");
                commands.Admit(admission, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, capture.RecordWindow(
                    arrangement.Window("window-q", admission.Reference, 2), arrangement.Cut(),
                    CancellationToken.None).Status);
                ImmutableArray<string> windowIds = ImmutableArray.Create("window-q");
                Assert.Equal(FactWriteStatus.Committed, capture.CloseCapture(arrangement.Closure("capture-q",
                    windowIds, ImmutableArray.Create(new string[0]), ImmutableArray.Create(new string[0])),
                    arrangement.Cut(), CancellationToken.None).Status);
                OpenRecovery(arrangement, ref control, out commands, out capture, out work, out read);
                Assert.Equal(FactWriteStatus.Committed, work.DefineRecoveredJob(arrangement.Job("job-lost", windowIds,
                    10L, 20L), arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, work.DefineRecoveredJob(arrangement.Job("job-done", windowIds,
                    10L, 20L), arrangement.Cut(), CancellationToken.None).Status);

                var still = new QualifiedArtifact("still-1", null, admission.Reference, "jpeg", null,
                    "stills/still-1.jpg", new ContentBinding(40960L, arrangement.FrameDigest("still-1")), null,
                    arrangement.Observed(202345670L));
                FactWriteAnswer stillKept = work.RecordArtifact(still, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, stillKept.Status);
                Assert.Equal(FactWriteStatus.Existing, work.RecordArtifact(still, arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, work.RecordArtifact(arrangement.Artifact("art-q",
                    "job-done", admission.Reference), arrangement.Cut(), CancellationToken.None).Status);

                long beforeRefusals = new FileInfo(arrangement.EvidencePath).Length;
                Assert.Equal(RecordFault.PrerequisiteMissing, work.RecordArtifact(arrangement.Artifact("art-never",
                    "job-never", admission.Reference), arrangement.Cut(), CancellationToken.None).Fault);
                Assert.Equal(RecordFault.PrerequisiteMissing, work.RecordProgress(arrangement.Progress("job-never",
                    "attempt-1", JobStanding.Processing, "running", null), arrangement.Cut(),
                    CancellationToken.None).Fault);
                Assert.Equal(RecordFault.PrerequisiteMissing, work.RecordAbsence(arrangement.Absence("frame-1",
                    "job-done", Disposition.Absent, "removed after muxing"), arrangement.Cut(),
                    CancellationToken.None).Fault);
                Assert.Equal(beforeRefusals, new FileInfo(arrangement.EvidencePath).Length);

                Assert.Equal(FactWriteStatus.Committed, work.RecordProgress(arrangement.Progress("job-lost",
                    "attempt-1", JobStanding.Irrecoverable, "encoder never started", null), arrangement.Cut(),
                    CancellationToken.None).Status);
                long beforeIrrecoverable = new FileInfo(arrangement.EvidencePath).Length;
                Assert.Equal(RecordFault.PrerequisiteMissing, work.RecordAbsence(arrangement.Absence("frame-2",
                    "job-lost", Disposition.Absent, "removed after muxing"), arrangement.Cut(),
                    CancellationToken.None).Fault);
                Assert.Equal(beforeIrrecoverable, new FileInfo(arrangement.EvidencePath).Length);

                Assert.Equal(FactWriteStatus.Committed, work.RecordProgress(arrangement.Progress("job-done",
                    "attempt-1", JobStanding.Completed, "muxed", arrangement.Artifact("art-q", "job-done",
                        admission.Reference)), arrangement.Cut(), CancellationToken.None).Status);
                FactWriteAnswer gone = work.RecordAbsence(arrangement.Absence("frame-3", "job-done",
                    Disposition.Absent, "removed after muxing"), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, gone.Status);
                Assert.Equal(FactWriteStatus.Existing, work.RecordAbsence(arrangement.Absence("frame-3",
                    "job-done", Disposition.Absent, "removed after muxing"), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, work.RecordAbsence(arrangement.Absence("frame-3",
                    "job-done", Disposition.Unavailable, "could not be read"), arrangement.Cut(),
                    CancellationToken.None).Status);
                long beforeUnavailable = new FileInfo(arrangement.EvidencePath).Length;
                FactWriteAnswer unavailable = work.RecordAbsence(arrangement.Absence("frame-4",
                    "job-done", Disposition.Unavailable, "still present but unreadable"), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, unavailable.Status);
                Assert.Equal(RecordFault.Invalid, unavailable.Fault);
                Assert.Equal(beforeUnavailable, new FileInfo(arrangement.EvidencePath).Length);
                Assert.Equal(FactWriteStatus.Committed, commands.Admit(arrangement.Admission("adm-100", 2L,
                    "#after"), arrangement.Cut(), CancellationToken.None).Write.Status);
                Assert.Equal(FactWriteStatus.Committed, capture.RecordSample(arrangement.Sample("tick-q", 31.0),
                    arrangement.Cut(), CancellationToken.None).Status);
                control.Close(arrangement.Cut(), CancellationToken.None);

                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(RecordReadStatus.Read, read.OpenEvidence(arrangement.Root, sources.Evidence,
                    out IEvidenceFactReader reader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                EvidencePage page = reader.ReadNext(30, arrangement.MaximumRowBytes * 16, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(10, page.Facts.Length);

                RecordedEvidence storedStill = page.Facts[4];
                Assert.Equal(EvidenceFactKind.QualifiedArtifact, storedStill.Kind);
                Assert.Equal("still-1", storedStill.Artifact.ArtifactId);
                Assert.Null(storedStill.Artifact.JobId);
                Assert.Null(storedStill.Artifact.QualificationRule);
                Assert.Null(storedStill.Artifact.SourceDigest);
                Assert.Equal("jpeg", storedStill.Artifact.Representation);
                Assert.Equal("stills/still-1.jpg", storedStill.Artifact.RelativePath);
                Assert.Equal(40960L, storedStill.Artifact.Content.Length);
                Assert.Equal(202345670L, storedStill.Artifact.Observed.SourceTick);

                RecordedEvidence storedAbsence = page.Facts[8];
                Assert.Equal(EvidenceFactKind.InputAbsence, storedAbsence.Kind);
                Assert.Equal("frame-3", storedAbsence.InputAbsence.FrameId);
                Assert.Equal("frames/frame-3.jpg", storedAbsence.InputAbsence.RelativePath);
                Assert.Equal("job-done", storedAbsence.InputAbsence.CompletedJobId);
                Assert.Equal(Disposition.Absent, storedAbsence.InputAbsence.Absence);
                Assert.Equal("removed after muxing", storedAbsence.InputAbsence.Reason);
                Assert.Equal(192345670L, storedAbsence.InputAbsence.Observed.SourceTick);
                Assert.Equal(EvidenceFactKind.ResourceSample, page.Facts[9].Kind);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        //◆ Scope:        Round-trip command and lifecycle references independently and together, including both absent
        //◆               and exact retry after reopen.
        [Fact]
        public void RecordWindow_CarriesItsLifecycleCauseOrItsCommandWithoutInventingEither()
        {
            using (var arrangement = new RecordCourseArrangement("window-cause"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AE"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admission = arrangement.Admission("adm-110", 1L, "#capture");
                commands.Admit(admission, arrangement.Cut(), CancellationToken.None);

                const string Cause = "life|deadline α/β ✓";
                Assert.Equal(FactWriteStatus.Committed, capture.RecordWindow(
                    arrangement.Window("window-cause", null, 2, Cause), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, capture.RecordWindow(
                    arrangement.Window("window-command", admission.Reference, 2, null), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, capture.RecordWindow(
                    arrangement.Window("window-neither", null, 1, null), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, capture.RecordWindow(
                    arrangement.Window("window-both", admission.Reference, 1, Cause), arrangement.Cut(),
                    CancellationToken.None).Status);
                //◆ Invariant:    An undeclared missing-extent array differs from an established empty array.
                var undeclared = new WindowFact("window-default-missing", null, TriggerClass.ExecutionTimeout,
                    new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional,
                        TriggerClass.ExecutionTimeout),
                    "profile-digest-7", arrangement.Observed(212345670L), arrangement.Observed(212345680L), false,
                    arrangement.Observed(212345675L), ImmutableArray.Create(new FrameReference[0]),
                    default(ImmutableArray<MissingExtent>), Cause);
                Assert.Equal(FactWriteStatus.Committed, capture.RecordWindow(undeclared, arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Existing, capture.RecordWindow(undeclared, arrangement.Cut(),
                    CancellationToken.None).Status);

                long before = new FileInfo(arrangement.EvidencePath).Length;
                Assert.Equal(FactWriteStatus.Existing, capture.RecordWindow(
                    arrangement.Window("window-cause", null, 2, Cause), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, capture.RecordWindow(
                    arrangement.Window("window-cause", null, 2, "life|something-else"), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, capture.RecordWindow(
                    arrangement.Window("window-cause", null, 2, null), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(before, new FileInfo(arrangement.EvidencePath).Length);
                control.Close(arrangement.Cut(), CancellationToken.None);

                arrangement.Course(out IRecordControl reopened, out IRecordCommands reopenedCommands,
                    out IRecordCapture reopenedCapture, out IRecordRead reopenedRead);
                Assert.Equal(RecordOpenStatus.Opened, reopened.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Existing, reopenedCapture.RecordWindow(
                    arrangement.Window("window-cause", null, 2, Cause), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.True(reopened.Close(arrangement.Cut(), CancellationToken.None).EvidenceClosed);

                SourceRead sources = reopenedRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(5L, sources.Evidence.LastSequence);
                Assert.Equal(RecordReadStatus.Read, reopenedRead.OpenEvidence(arrangement.Root, sources.Evidence,
                    out IEvidenceFactReader reader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                EvidencePage page = reader.ReadNext(10, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(5, page.Facts.Length);

                WindowFact defaulted = page.Facts[4].Window;
                Assert.Equal("window-default-missing", defaulted.WindowId);
                Assert.True(defaulted.Missing.IsDefault);
                Assert.Equal(Cause, defaulted.LifecycleFactIdentity);
                Assert.Empty(defaulted.Frames);
                Assert.False(defaulted.Clamped);
                Assert.Equal(TriggerClass.ExecutionTimeout, defaulted.TriggerClass);

                WindowFact cause = page.Facts[0].Window;
                Assert.Equal("window-cause", cause.WindowId);
                Assert.Equal(Cause, cause.LifecycleFactIdentity);
                Assert.Null(cause.Command);
                Assert.Equal(142345675L, cause.Mark.SourceTick);
                Assert.Equal(2, cause.Missing.Length);
                Assert.Equal("the provider dropped this interval", cause.Missing[0].Reason);
                Assert.Equal(2, cause.Frames.Length);
                Assert.True(cause.Clamped);
                Assert.Equal(TriggerClass.BlockingFailure, cause.TriggerClass);

                WindowFact commanded = page.Facts[1].Window;
                Assert.Equal("window-command", commanded.WindowId);
                Assert.Null(commanded.LifecycleFactIdentity);
                Assert.Equal(arrangement.ExecutionId, commanded.Command.ExecutionId);
                Assert.Equal("adm-110", commanded.Command.AdmissionId);

                WindowFact neither = page.Facts[2].Window;
                Assert.Null(neither.LifecycleFactIdentity);
                Assert.Null(neither.Command);

                WindowFact both = page.Facts[3].Window;
                Assert.Equal(Cause, both.LifecycleFactIdentity);
                Assert.Equal("adm-110", both.Command.AdmissionId);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        //◆ Scope:        Refuse a boundary window's flush at the file port, then verify same-prefix retry and exact
        //◆               retained cause.
        [Fact]
        public void RecordWindow_KeepsTheOriginalCauseWhenItsReplyIsUnknownAndRetried()
        {
            using (var arrangement = new RecordCourseArrangement("window-cause-uncertain"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl control, out IRecordCommands commands,
                    out IRecordCapture capture, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AF"), arrangement.Cut(), CancellationToken.None);
                //◆ Invariant:    Create Evidence first so the injected flush refusal is the window's rather than the
                //◆               stream head's.
                Assert.Equal(FactWriteStatus.Committed, capture.RecordSample(arrangement.Sample("tick-AF", 12.5),
                    arrangement.Cut(), CancellationToken.None).Status);
                int appendsBefore = ports.EvidenceAppends;

                const string Cause = "life|original-boundary";
                ports.FaultNextEvidenceFlush();
                FactWriteAnswer uncertain = capture.RecordWindow(
                    arrangement.Window("window-unknown", null, 2, Cause), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Uncertain, uncertain.Status);
                Assert.Equal(RecordFault.IoFailure, uncertain.Fault);
                Assert.Equal(0, ports.EvidenceFlushFaultsOwed);
                Assert.Equal(appendsBefore + 1, ports.EvidenceAppends);

                FactWriteAnswer converged = capture.RecordWindow(
                    arrangement.Window("window-unknown", null, 2, Cause), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, converged.Status);
                Assert.Equal(appendsBefore + 1, ports.EvidenceAppends);
                Assert.Equal(FactWriteStatus.Conflict, capture.RecordWindow(
                    arrangement.Window("window-unknown", null, 2, "life|a-different-cause"), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(appendsBefore + 1, ports.EvidenceAppends);
                control.Close(arrangement.Cut(), CancellationToken.None);

                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(RecordReadStatus.Read, read.OpenEvidence(arrangement.Root, sources.Evidence,
                    out IEvidenceFactReader reader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                EvidencePage page = reader.ReadNext(10, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(2, page.Facts.Length);
                Assert.Equal(EvidenceFactKind.Window, page.Facts[1].Kind);
                Assert.Equal("window-unknown", page.Facts[1].Window.WindowId);
                Assert.Equal(Cause, page.Facts[1].Window.LifecycleFactIdentity);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        //◆ Scope:
        //◆   Covers:     Refuse live open of retained V3 Commands, recover its activation, and refuse recovery of an
        //◆               unsupported version of the same stream.
        //◆   Excludes:   An authored command write on a retained recovery course.
        [Fact]
        public void Open_RefusesAValidRetainedCommandsFormatForLive_PreservesItsBytes_AndLetsRecoveryReadIt()
        {
            using (var arrangement = new RecordCourseArrangement("format-retained-live"))
            {
                ActivationSnapshot activation = arrangement.Activation("meaning-V3");
                byte[] retained = RetainedCommandsStream(arrangement, activation, (byte)'3');
                Directory.CreateDirectory(Path.GetDirectoryName(arrangement.CommandsPath));
                File.WriteAllBytes(arrangement.CommandsPath, retained);

                arrangement.Course(out IRecordControl live, out _, out _);
                RecordOpenAnswer refused = live.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Refused, refused.Status);
                Assert.True(refused.UnsupportedFormat);
                Assert.Null(refused.Commands);
                Assert.Null(refused.Activation);
                Assert.Equal(retained, BytesAfter("the live refusal", arrangement.CommandsPath));

                arrangement.Course(out IRecordControl recovery, out _, out _);
                RecordOpenAnswer opened = recovery.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None);
                RecordCloseAnswer released;
                try
                {
                    Assert.True(opened.Status == RecordOpenStatus.Opened,
                        "recovery did not open the retained stream: " + opened.Status + "/" + opened.Fault);
                    Assert.False(opened.UnsupportedFormat);
                    Assert.NotNull(opened.Commands);
                    Assert.NotNull(opened.Activation);
                    Assert.Equal(activation.InvocationId, opened.Activation.InvocationId);
                    Assert.Equal(activation.MeaningDigest, opened.Activation.MeaningDigest);
                    Assert.Equal(activation.Policy.Digest, opened.Activation.Policy.Digest);
                }
                finally { released = recovery.Close(arrangement.Cut(), CancellationToken.None); }
                Assert.True(released.CommandsClosed, "the recovery course did not release the retained stream");
                Assert.Equal(retained, BytesAfter("the recovery course released it", arrangement.CommandsPath));

                byte[] unknown = RetainedCommandsStream(arrangement, activation, (byte)'2');
                Assert.Equal(retained.Length, unknown.Length);
                File.WriteAllBytes(arrangement.CommandsPath, unknown);
                arrangement.Course(out IRecordControl unreadable, out _, out _);
                RecordOpenAnswer refusedRecovery = unreadable.Open(arrangement.Binding,
                    RecordOpenPurpose.Recovery, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Refused, refusedRecovery.Status);
                Assert.True(refusedRecovery.UnsupportedFormat);
                Assert.Null(refusedRecovery.Activation);
                Assert.Equal(unknown, BytesAfter("the recovery refusal", arrangement.CommandsPath));
            }
        }

        //◆ Scope:        Round-trip current meaning fields and reject their codes under a retained-format head.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Relabel the head over a current payload.
        //◇   Because:    This catches reinterpretation of current codes as retained ones. Genuine retained V4
        //◇               payloads have their own hand-authored fixture.
        [Fact]
        public void Admit_RoundTripsThePureReadsOwnFields_AndARetainedFormatHeadRefusesTheirCodes()
        {
            using (var arrangement = new RecordCourseArrangement("format-observe-read"))
            {
                CommandAdmission observing = arrangement.ObservingAdmission("adm-obs", 1L, "#cell", "data-testid");
                ActivationSnapshot activation = arrangement.Activation("meaning-OBS");
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(activation, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed,
                    commands.Admit(observing, arrangement.Cut(), CancellationToken.None).Write.Status);
                control.Close(arrangement.Cut(), CancellationToken.None);

                arrangement.Course(out _, out _, out IRecordRead reopened);
                SourceRead sources = reopened.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(RecordReadStatus.Read, reopened.OpenCommands(arrangement.Root, sources.Commands,
                    out ICommandFactReader reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(8, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Equal(CommandFactKind.Admission, page.Facts[1].Kind);
                ProtectedCommandMeaning meaning = page.Facts[1].Command.Admission.Meaning;
                Assert.Equal(CommandIntent.ObserveValue, meaning.Intent);
                Assert.True(meaning.SingleObservation);
                Assert.Equal(BrowserReadKind.Attribute, meaning.ReadSelection.Kind);
                Assert.Equal("data-testid", meaning.ReadSelection.AttributeName);
                Assert.Equal(TimeSpan.FromSeconds(30), meaning.EffectiveTimeout);
                Assert.Equal("authored", meaning.TimeoutSource);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);

                byte[] relabelled = RelabelledCommandsStream(arrangement, activation, observing, (byte)'4');
                File.WriteAllBytes(arrangement.CommandsPath, relabelled);
                arrangement.Course(out _, out _, out IRecordRead retainedRead);
                SourceRead retainedSources = retainedRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, retainedSources.Status);
                ICommandFactReader retainedReader;
                Assert.Equal(RecordReadStatus.Read, retainedRead.OpenCommands(arrangement.Root,
                    retainedSources.Commands, out retainedReader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(retainedReader);
                CommandPage refused = retainedReader.ReadNext(8, arrangement.MaximumRowBytes * 8,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Unavailable, refused.Status);
                Assert.Equal(RecordFault.Corrupt, refused.Fault);
                Assert.Equal(CommandFactKind.Activation, Assert.Single(refused.Facts).Kind);
                Assert.Equal(ReaderCloseStatus.Retired,
                    retainedReader.Close(arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(relabelled, BytesAfter("the retained read", arrangement.CommandsPath));
            }
        }

        //◆ Scope:
        //◆   Covers:     Refuse all four authored command rows on a genuine retained V6 recovery course, for its own
        //◆               retained admission as well as a new one, leaving its bytes and its own-layout reader
        //◆               intact, while the same authored admission commits on a current live course.
        //◆   Excludes:   Every other row family, which has its own builder, and any unsupported historical layout
        //◆               beyond this V6 fixture.
        [Fact]
        public void AdmitIssueResultAndUncertainty_AreRefusedOnARetainedV6Course_AndLeaveItsBytesAndReaderIntact()
        {
            using (var arrangement = new RecordCourseArrangement("format-retained-admit"))
            {
                //◆ Invariant:    The fixture is the deployed V6 head text with the genuine V6 admission payload at
                //◆               sequence 2, so the refusal is judged against real retained bytes rather than a
                //◆               relabelled current stream.
                byte[] retained = RetainedStreamWithPayload(arrangement,
                    arrangement.Activation("meaning-V6-admit"), RetainedV6AdmissionPayload, (byte)'6');
                Directory.CreateDirectory(Path.GetDirectoryName(arrangement.CommandsPath));
                File.WriteAllBytes(arrangement.CommandsPath, retained);

                arrangement.Course(out IRecordControl live, out IRecordCommands liveCommands, out _);
                RecordOpenAnswer refusedLive = live.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Refused, refusedLive.Status);
                Assert.True(refusedLive.UnsupportedFormat);
                //◆ Invariant:    A course that never opened still refuses on its closed tenure, so the live refusal
                //◆               is not the one under test here.
                CommandWriteAnswer unopened = liveCommands.Admit(arrangement.Admission("adm-v6-unopened", 3L,
                    "#unopened"), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, unopened.Write.Status);
                Assert.Equal(RecordFault.Closed, unopened.Write.Fault);

                arrangement.Course(out IRecordControl recovery, out IRecordCommands recoveryCommands,
                    out IRecordRead recoveryRead);
                RecordOpenAnswer opened = recovery.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, opened.Status);
                Assert.False(opened.UnsupportedFormat);
                Assert.Equal(2L, opened.Commands.LastSequence);
                Assert.Equal((long)retained.Length, opened.Commands.End);
                Assert.Equal("meaning-V6-admit", opened.Activation.MeaningDigest);

                CommandWriteAnswer authored = recoveryCommands.Admit(arrangement.Admission("adm-v6-new", 3L,
                    "#new"), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, authored.Write.Status);
                Assert.Equal(RecordFault.Invalid, authored.Write.Fault);
                Assert.Null(authored.Write.Prefix);
                Assert.Null(authored.Command);

                //◆ Invariant:    The same refusal covers the three siblings acting on this stream's own retained
                //◆               admission, whose exact reference and meaning come from the fixture's own decoded
                //◆               bytes so each call satisfies its prerequisites and reaches the shared guard.
                RecordedCommandDecode retainedRow = RecordFactPayloads.DecodeCommand(
                    ImmutableArray.Create(RetainedV6AdmissionPayload), 2L, RecordFormat.V6);
                Assert.True(retainedRow.Valid);
                CommandReference retainedCommand = retainedRow.Fact.Command.Admission.Reference;
                ProtectedCommandMeaning retainedAuthored = retainedRow.Fact.Command.Admission.Meaning;

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Contrast the retained reference with one this course never admitted.
                //◇   Because:    Invalid separates the shared format guard from the earlier prerequisite, attempt
                //◇               and binding refusals, so this pair establishes that each sibling reached the guard
                //◇               with a real retained row rather than stopping before it.
                CommandWriteAnswer unknownCommand = recoveryCommands.RecordResult(
                    new CommandReference(retainedCommand.ExecutionId, "adm-never-admitted", 9L), null,
                    arrangement.LocallyFailed("no such admission"), ContinuationKind.Continue, 0, null,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, unknownCommand.Write.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, unknownCommand.Write.Fault);

                IssueAnswer issued = recoveryCommands.Issue(retainedCommand,
                    new OperationBinding(arrangement.Binding, retainedAuthored.Intent, retainedAuthored.SessionId,
                        retainedAuthored.OriginalTarget, retainedAuthored.ProtectedInputDigest),
                    "attempt-retained", EffectReason.First, "the retained admission was reached", arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, issued.Write.Status);
                Assert.Equal(RecordFault.Invalid, issued.Write.Fault);
                //◆ Invariant:    A refused issuance authorizes no effect, so nothing may be dispatched for this
                //◆               retained command.
                Assert.Equal(IssueStatus.Refused, issued.Status);
                Assert.Null(issued.Issuance);
                Assert.Null(issued.ExistingResult);

                CommandWriteAnswer settled = recoveryCommands.RecordResult(retainedCommand, null,
                    arrangement.LocallyFailed("the retained attempt was settled"), ContinuationKind.Continue, 0,
                    null, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, settled.Write.Status);
                Assert.Equal(RecordFault.Invalid, settled.Write.Fault);
                Assert.Null(settled.Command);

                CommandWriteAnswer unknownReply = recoveryCommands.RecordUncertainty(retainedCommand, null,
                    UncertaintyKind.DeliveryUnconfirmed, arrangement.LostObservations("provider-code-retained"),
                    ContinuationKind.Stop, 0, null, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, unknownReply.Write.Status);
                Assert.Equal(RecordFault.Invalid, unknownReply.Write.Fault);
                Assert.Null(unknownReply.Command);

                //◆ Invariant:    No refusal reached a byte effect. Length is observed while the course still holds
                //◆               the file, because each accepted append is flushed through before it answers.
                Assert.Equal((long)retained.Length, new FileInfo(arrangement.CommandsPath).Length);
                Assert.True(recovery.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);
                Assert.Equal(retained, BytesAfter("the four refused authored rows", arrangement.CommandsPath));

                //◆ Invariant:    The retained stream keeps its own reader: its row still decodes by the stated V6
                //◆               layout, with no current pattern vector.
                arrangement.Course(out _, out _, out IRecordRead retainedRead);
                SourceRead sources = retainedRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(2L, sources.Commands.LastSequence);
                Assert.Equal(RecordReadStatus.Read, retainedRead.OpenCommands(arrangement.Root, sources.Commands,
                    out ICommandFactReader reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(8, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Equal(2, page.Facts.Length);
                Assert.Equal(CommandFactKind.Admission, page.Facts[1].Kind);
                ProtectedCommandMeaning retainedMeaning = page.Facts[1].Command.Admission.Meaning;
                Assert.NotNull(retainedMeaning.ReadSelection);
                Assert.True(retainedMeaning.ExpectedPatternFlags.IsDefault);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(retained, BytesAfter("the retained read", arrangement.CommandsPath));
            }

            //◆ Invariant:    The same authored admission shape commits on an ordinary current live course, so the
            //◆               refusal follows the stream's stated format and not the request.
            using (var arrangement = new RecordCourseArrangement("format-current-admit"))
            {
                arrangement.Course(out IRecordControl current, out IRecordCommands currentCommands,
                    out IRecordRead currentRead);
                Assert.Equal(RecordOpenStatus.Opened, current.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, currentCommands.Activate(
                    arrangement.Activation("meaning-V7-admit"), arrangement.Cut(), CancellationToken.None).Status);
                CommandWriteAnswer committed = currentCommands.Admit(arrangement.Admission("adm-v6-new", 3L,
                    "#new"), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, committed.Write.Status);
                Assert.Equal(RecordFault.None, committed.Write.Fault);
                Assert.NotNull(committed.Command);
                Assert.Equal("adm-v6-new", committed.Command.Admission.Reference.AdmissionId);
                Assert.True(current.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                SourceRead written = currentRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, written.Status);
                Assert.Equal(RecordReadStatus.Read, currentRead.OpenCommands(arrangement.Root, written.Commands,
                    out ICommandFactReader reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(8, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Equal(2, page.Facts.Length);
                Assert.Equal("adm-v6-new", page.Facts[1].Command.Admission.Reference.AdmissionId);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     Hand-authored retained V4 admission layout.
        //◇   Fact:       The 160-byte fixture has TextContent and no attribute, probe, single-observation, comparison
        //◇               or polarity fields. The current writer did not generate these bytes.
        private static readonly byte[] RetainedV4AdmissionPayload =
        {
            0x02, 0x00, 0x00, 0x00,
            0x01, 0x01, 0x00, 0x00, 0x00, 0x61, 0x00,
            0x00,
            0x01,
            0x01,
            0x01,
            0x01, 0x01, 0x00, 0x00, 0x00, 0x65, 0x00,
            0x01, 0x01, 0x00, 0x00, 0x00, 0x61, 0x00,
            0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x01,
            0x01, 0x01, 0x00, 0x00, 0x00, 0x31, 0x00,
            0x02, 0x00, 0x00, 0x00,
            0x09, 0x00, 0x00, 0x00,
            0x01, 0x01, 0x00, 0x00, 0x00, 0x63, 0x00,
            0x01, 0x02, 0x00, 0x00, 0x00, 0x23, 0x00, 0x74, 0x00,
            0x00,
            0x01, 0x01, 0x00, 0x00, 0x00, 0x73, 0x00,
            0x01, 0x01, 0x00, 0x00, 0x00, 0x64, 0x00,
            0x00, 0x00, 0x00, 0x00,
            0x00,
            0xFF, 0xFF, 0xFF, 0xFF,
            0x00,
            0x00, 0xE1, 0xF5, 0x05, 0x00, 0x00, 0x00, 0x00,
            0x01, 0x01, 0x00, 0x00, 0x00, 0x74, 0x00,
            0x01,
            0x01, 0x00, 0x00, 0x00,
            0x00,
            0x00,
            0x00, 0x00, 0x00, 0x00,
            0x01, 0x00, 0x00, 0x00,
            0x00,
            0x04, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00,
            0x00,
            0x00,
            0x00, 0x00, 0x00, 0x00,
            0x00,
            0x00, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00,
            0x04, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
        };

        //◇ CiteReliedOnFact:
        //◇   Source:     Hand-authored retained V5 admission layout.
        //◇   Fact:       The 173-byte fixture includes Attribute v, single-observation true, Contains and negated true,
        //◇               with no probe texts. Those nondefault fields distinguish stored meaning from derived defaults.
        private static readonly byte[] RetainedV5AdmissionPayload =
        {
            0x02, 0x00, 0x00, 0x00,
            0x01, 0x01, 0x00, 0x00, 0x00, 0x61, 0x00,
            0x00,
            0x01,
            0x01,
            0x01,
            0x01, 0x01, 0x00, 0x00, 0x00, 0x65, 0x00,
            0x01, 0x01, 0x00, 0x00, 0x00, 0x61, 0x00,
            0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x01,
            0x01, 0x01, 0x00, 0x00, 0x00, 0x31, 0x00,
            0x02, 0x00, 0x00, 0x00,
            0x09, 0x00, 0x00, 0x00,
            0x01, 0x01, 0x00, 0x00, 0x00, 0x63, 0x00,
            0x01, 0x02, 0x00, 0x00, 0x00, 0x23, 0x00, 0x74, 0x00,
            0x00,
            0x01, 0x01, 0x00, 0x00, 0x00, 0x73, 0x00,
            0x01, 0x01, 0x00, 0x00, 0x00, 0x64, 0x00,
            0x00, 0x00, 0x00, 0x00,
            0x00,
            0xFF, 0xFF, 0xFF, 0xFF,
            0x00,
            0x00, 0xE1, 0xF5, 0x05, 0x00, 0x00, 0x00, 0x00,
            0x01, 0x01, 0x00, 0x00, 0x00, 0x74, 0x00,
            0x01,
            0x05, 0x00, 0x00, 0x00,
            0x00,
            0x00,
            0x00, 0x00, 0x00, 0x00,
            0x01, 0x01, 0x00, 0x00, 0x00, 0x76, 0x00,
            0x01,
            0x01, 0x00, 0x00, 0x00,
            0x01,
            0x01, 0x00, 0x00, 0x00,
            0x00,
            0x04, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00,
            0x00,
            0x00,
            0x00, 0x00, 0x00, 0x00,
            0x00,
            0x00, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00,
            0x04, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
        };

        //◇ CiteReliedOnFact:
        //◇   Source:     M2 native login receipt f1661f9f423960587d60fd6eb6ff193e804401b2,
        //◇               P30C-RETAINED-V6/provenance.json.
        //◇   Fact:       Sequence 2 was chain-authenticated from genesis. Its 1254-byte payload at offset 2000 has
        //◇               SHA-256 76f48a75756b4e5953c035cb63af4b9e925a85ee4854541a1c6903f15b600809.
        //◇ CiteReliedOnFact:
        //◇   Source:     C:/MW/t/q05-m2-login-native2/5e84fc2f.
        //◇   Fact:       The file beneath subdirectories 440cf0c31111051c6724b84228d6b7be718a3f3 and
        //◇               00ef1a8879ab1f2619023ace1 is commands.mrf, 267967 bytes with SHA-256
        //◇               b71161a87aa45643ef877053e7cddd4a5d4ff409bce0046553bb962109141c8a.
        private static readonly byte[] RetainedV6AdmissionPayload =
        {
            0x02, 0x00, 0x00, 0x00, 0x01, 0x02, 0x00, 0x00, 0x00, 0x66, 0x00, 0x32,
            0x00, 0x00, 0x01, 0x01, 0x01, 0x01, 0x40, 0x00, 0x00, 0x00, 0x34, 0x00,
            0x34, 0x00, 0x30, 0x00, 0x63, 0x00, 0x66, 0x00, 0x30, 0x00, 0x63, 0x00,
            0x33, 0x00, 0x31, 0x00, 0x31, 0x00, 0x31, 0x00, 0x31, 0x00, 0x30, 0x00,
            0x35, 0x00, 0x31, 0x00, 0x63, 0x00, 0x36, 0x00, 0x37, 0x00, 0x32, 0x00,
            0x34, 0x00, 0x62, 0x00, 0x38, 0x00, 0x34, 0x00, 0x32, 0x00, 0x32, 0x00,
            0x38, 0x00, 0x64, 0x00, 0x36, 0x00, 0x62, 0x00, 0x37, 0x00, 0x62, 0x00,
            0x65, 0x00, 0x37, 0x00, 0x31, 0x00, 0x38, 0x00, 0x61, 0x00, 0x33, 0x00,
            0x66, 0x00, 0x33, 0x00, 0x30, 0x00, 0x30, 0x00, 0x65, 0x00, 0x66, 0x00,
            0x31, 0x00, 0x61, 0x00, 0x38, 0x00, 0x38, 0x00, 0x37, 0x00, 0x39, 0x00,
            0x61, 0x00, 0x62, 0x00, 0x31, 0x00, 0x66, 0x00, 0x32, 0x00, 0x36, 0x00,
            0x31, 0x00, 0x39, 0x00, 0x30, 0x00, 0x32, 0x00, 0x33, 0x00, 0x61, 0x00,
            0x63, 0x00, 0x65, 0x00, 0x31, 0x00, 0x01, 0x02, 0x00, 0x00, 0x00, 0x66,
            0x00, 0x32, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x01,
            0x01, 0x01, 0x00, 0x00, 0x00, 0x30, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x01, 0x2d, 0x00, 0x00, 0x00, 0x4c, 0x00, 0x6f, 0x00,
            0x67, 0x00, 0x69, 0x00, 0x6e, 0x00, 0x57, 0x00, 0x69, 0x00, 0x74, 0x00,
            0x68, 0x00, 0x57, 0x00, 0x65, 0x00, 0x62, 0x00, 0x41, 0x00, 0x64, 0x00,
            0x64, 0x00, 0x72, 0x00, 0x65, 0x00, 0x73, 0x00, 0x73, 0x00, 0x43, 0x00,
            0x6c, 0x00, 0x69, 0x00, 0x65, 0x00, 0x6e, 0x00, 0x74, 0x00, 0x4e, 0x00,
            0x61, 0x00, 0x6d, 0x00, 0x65, 0x00, 0x55, 0x00, 0x73, 0x00, 0x65, 0x00,
            0x72, 0x00, 0x4e, 0x00, 0x61, 0x00, 0x6d, 0x00, 0x65, 0x00, 0x50, 0x00,
            0x61, 0x00, 0x73, 0x00, 0x73, 0x00, 0x77, 0x00, 0x6f, 0x00, 0x72, 0x00,
            0x64, 0x00, 0x01, 0x5f, 0x00, 0x00, 0x00, 0x66, 0x00, 0x69, 0x00, 0x6c,
            0x00, 0x65, 0x00, 0x3a, 0x00, 0x2f, 0x00, 0x2f, 0x00, 0x2f, 0x00, 0x43,
            0x00, 0x3a, 0x00, 0x2f, 0x00, 0x4d, 0x00, 0x57, 0x00, 0x2f, 0x00, 0x74,
            0x00, 0x2f, 0x00, 0x71, 0x00, 0x30, 0x00, 0x35, 0x00, 0x2d, 0x00, 0x6d,
            0x00, 0x32, 0x00, 0x2d, 0x00, 0x6c, 0x00, 0x6f, 0x00, 0x67, 0x00, 0x69,
            0x00, 0x6e, 0x00, 0x2d, 0x00, 0x6e, 0x00, 0x61, 0x00, 0x74, 0x00, 0x69,
            0x00, 0x76, 0x00, 0x65, 0x00, 0x32, 0x00, 0x2f, 0x00, 0x6d, 0x00, 0x65,
            0x00, 0x67, 0x00, 0x61, 0x00, 0x2d, 0x00, 0x73, 0x00, 0x72, 0x00, 0x2d,
            0x00, 0x37, 0x00, 0x65, 0x00, 0x37, 0x00, 0x33, 0x00, 0x64, 0x00, 0x31,
            0x00, 0x66, 0x00, 0x30, 0x00, 0x32, 0x00, 0x62, 0x00, 0x63, 0x00, 0x61,
            0x00, 0x34, 0x00, 0x38, 0x00, 0x35, 0x00, 0x66, 0x00, 0x62, 0x00, 0x32,
            0x00, 0x64, 0x00, 0x36, 0x00, 0x66, 0x00, 0x62, 0x00, 0x66, 0x00, 0x36,
            0x00, 0x33, 0x00, 0x38, 0x00, 0x63, 0x00, 0x37, 0x00, 0x30, 0x00, 0x64,
            0x00, 0x37, 0x00, 0x35, 0x00, 0x2f, 0x00, 0x62, 0x00, 0x6f, 0x00, 0x74,
            0x00, 0x68, 0x00, 0x2d, 0x00, 0x76, 0x00, 0x69, 0x00, 0x73, 0x00, 0x69,
            0x00, 0x62, 0x00, 0x6c, 0x00, 0x65, 0x00, 0x2e, 0x00, 0x68, 0x00, 0x74,
            0x00, 0x6d, 0x00, 0x6c, 0x00, 0x00, 0x01, 0x00, 0x00, 0x00, 0x00, 0x01,
            0x40, 0x00, 0x00, 0x00, 0x64, 0x00, 0x66, 0x00, 0x33, 0x00, 0x66, 0x00,
            0x36, 0x00, 0x31, 0x00, 0x39, 0x00, 0x38, 0x00, 0x30, 0x00, 0x34, 0x00,
            0x61, 0x00, 0x39, 0x00, 0x32, 0x00, 0x66, 0x00, 0x64, 0x00, 0x62, 0x00,
            0x34, 0x00, 0x30, 0x00, 0x35, 0x00, 0x37, 0x00, 0x31, 0x00, 0x39, 0x00,
            0x32, 0x00, 0x64, 0x00, 0x63, 0x00, 0x34, 0x00, 0x33, 0x00, 0x64, 0x00,
            0x64, 0x00, 0x37, 0x00, 0x34, 0x00, 0x38, 0x00, 0x65, 0x00, 0x61, 0x00,
            0x37, 0x00, 0x37, 0x00, 0x38, 0x00, 0x61, 0x00, 0x64, 0x00, 0x63, 0x00,
            0x35, 0x00, 0x32, 0x00, 0x62, 0x00, 0x63, 0x00, 0x34, 0x00, 0x39, 0x00,
            0x38, 0x00, 0x63, 0x00, 0x65, 0x00, 0x38, 0x00, 0x30, 0x00, 0x35, 0x00,
            0x32, 0x00, 0x34, 0x00, 0x63, 0x00, 0x30, 0x00, 0x31, 0x00, 0x34, 0x00,
            0x62, 0x00, 0x38, 0x00, 0x31, 0x00, 0x31, 0x00, 0x31, 0x00, 0x39, 0x00,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x05, 0x00, 0x00, 0x00, 0x01, 0x2d, 0x00,
            0x00, 0x00, 0x4c, 0x00, 0x6f, 0x00, 0x67, 0x00, 0x69, 0x00, 0x6e, 0x00,
            0x57, 0x00, 0x69, 0x00, 0x74, 0x00, 0x68, 0x00, 0x57, 0x00, 0x65, 0x00,
            0x62, 0x00, 0x41, 0x00, 0x64, 0x00, 0x64, 0x00, 0x72, 0x00, 0x65, 0x00,
            0x73, 0x00, 0x73, 0x00, 0x43, 0x00, 0x6c, 0x00, 0x69, 0x00, 0x65, 0x00,
            0x6e, 0x00, 0x74, 0x00, 0x4e, 0x00, 0x61, 0x00, 0x6d, 0x00, 0x65, 0x00,
            0x55, 0x00, 0x73, 0x00, 0x65, 0x00, 0x72, 0x00, 0x4e, 0x00, 0x61, 0x00,
            0x6d, 0x00, 0x65, 0x00, 0x50, 0x00, 0x61, 0x00, 0x73, 0x00, 0x73, 0x00,
            0x77, 0x00, 0x6f, 0x00, 0x72, 0x00, 0x64, 0x00, 0x01, 0x5f, 0x00, 0x00,
            0x00, 0x66, 0x00, 0x69, 0x00, 0x6c, 0x00, 0x65, 0x00, 0x3a, 0x00, 0x2f,
            0x00, 0x2f, 0x00, 0x2f, 0x00, 0x43, 0x00, 0x3a, 0x00, 0x2f, 0x00, 0x4d,
            0x00, 0x57, 0x00, 0x2f, 0x00, 0x74, 0x00, 0x2f, 0x00, 0x71, 0x00, 0x30,
            0x00, 0x35, 0x00, 0x2d, 0x00, 0x6d, 0x00, 0x32, 0x00, 0x2d, 0x00, 0x6c,
            0x00, 0x6f, 0x00, 0x67, 0x00, 0x69, 0x00, 0x6e, 0x00, 0x2d, 0x00, 0x6e,
            0x00, 0x61, 0x00, 0x74, 0x00, 0x69, 0x00, 0x76, 0x00, 0x65, 0x00, 0x32,
            0x00, 0x2f, 0x00, 0x6d, 0x00, 0x65, 0x00, 0x67, 0x00, 0x61, 0x00, 0x2d,
            0x00, 0x73, 0x00, 0x72, 0x00, 0x2d, 0x00, 0x37, 0x00, 0x65, 0x00, 0x37,
            0x00, 0x33, 0x00, 0x64, 0x00, 0x31, 0x00, 0x66, 0x00, 0x30, 0x00, 0x32,
            0x00, 0x62, 0x00, 0x63, 0x00, 0x61, 0x00, 0x34, 0x00, 0x38, 0x00, 0x35,
            0x00, 0x66, 0x00, 0x62, 0x00, 0x32, 0x00, 0x64, 0x00, 0x36, 0x00, 0x66,
            0x00, 0x62, 0x00, 0x66, 0x00, 0x36, 0x00, 0x33, 0x00, 0x38, 0x00, 0x63,
            0x00, 0x37, 0x00, 0x30, 0x00, 0x64, 0x00, 0x37, 0x00, 0x35, 0x00, 0x2f,
            0x00, 0x62, 0x00, 0x6f, 0x00, 0x74, 0x00, 0x68, 0x00, 0x2d, 0x00, 0x76,
            0x00, 0x69, 0x00, 0x73, 0x00, 0x69, 0x00, 0x62, 0x00, 0x6c, 0x00, 0x65,
            0x00, 0x2e, 0x00, 0x68, 0x00, 0x74, 0x00, 0x6d, 0x00, 0x6c, 0x00, 0x01,
            0x07, 0x00, 0x00, 0x00, 0x63, 0x00, 0x6f, 0x00, 0x6d, 0x00, 0x70, 0x00,
            0x61, 0x00, 0x6e, 0x00, 0x79, 0x00, 0x01, 0x07, 0x00, 0x00, 0x00, 0x71,
            0x00, 0x61, 0x00, 0x2d, 0x00, 0x75, 0x00, 0x73, 0x00, 0x65, 0x00, 0x72,
            0x00, 0x01, 0x15, 0x00, 0x00, 0x00, 0x73, 0x00, 0x79, 0x00, 0x6e, 0x00,
            0x74, 0x00, 0x68, 0x00, 0x65, 0x00, 0x74, 0x00, 0x69, 0x00, 0x63, 0x00,
            0x2d, 0x00, 0x71, 0x00, 0x61, 0x00, 0x2d, 0x00, 0x70, 0x00, 0x61, 0x00,
            0x73, 0x00, 0x73, 0x00, 0x77, 0x00, 0x6f, 0x00, 0x72, 0x00, 0x64, 0x00,
            0x00, 0x00, 0xe1, 0xf5, 0x05, 0x00, 0x00, 0x00, 0x00, 0x01, 0x0f, 0x00,
            0x00, 0x00, 0x70, 0x00, 0x72, 0x00, 0x6f, 0x00, 0x64, 0x00, 0x75, 0x00,
            0x63, 0x00, 0x74, 0x00, 0x2d, 0x00, 0x64, 0x00, 0x65, 0x00, 0x66, 0x00,
            0x61, 0x00, 0x75, 0x00, 0x6c, 0x00, 0x74, 0x00, 0x01, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x01, 0x01, 0x2b, 0x00, 0x00, 0x00,
            0x6d, 0x00, 0x65, 0x00, 0x67, 0x00, 0x61, 0x00, 0x2d, 0x00, 0x63, 0x00,
            0x6c, 0x00, 0x6f, 0x00, 0x63, 0x00, 0x6b, 0x00, 0x2d, 0x00, 0x62, 0x00,
            0x64, 0x00, 0x30, 0x00, 0x31, 0x00, 0x39, 0x00, 0x39, 0x00, 0x32, 0x00,
            0x33, 0x00, 0x37, 0x00, 0x36, 0x00, 0x65, 0x00, 0x63, 0x00, 0x34, 0x00,
            0x66, 0x00, 0x39, 0x00, 0x35, 0x00, 0x62, 0x00, 0x62, 0x00, 0x38, 0x00,
            0x37, 0x00, 0x38, 0x00, 0x38, 0x00, 0x64, 0x00, 0x65, 0x00, 0x32, 0x00,
            0x38, 0x00, 0x65, 0x00, 0x66, 0x00, 0x62, 0x00, 0x36, 0x00, 0x31, 0x00,
            0x63, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x34,
            0x90, 0x64, 0xfd, 0x01, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x98,
            0x95, 0x74, 0xd5, 0x89, 0x3c, 0xdf, 0x08, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x98, 0x95, 0x74, 0xd5, 0x89, 0x3c, 0xdf, 0x08, 0x00,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x01,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00
        };

        //◇ CiteReliedOnFact:
        //◇   Source:     The same retained M2 commands.mrf identified with the admission payload.
        //◇   Fact:       These are its first 72 bytes. At payload offset 16 the int32 head code precedes the present,
        //◇               length-framed UTF-16LE version text. This fixture reads only that text.
        private static readonly byte[] RetainedV6StreamHead =
        {
            0x4d, 0x52, 0x46, 0x31, 0xda, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x01, 0x15, 0x00, 0x00,
            0x00, 0x6d, 0x00, 0x65, 0x00, 0x67, 0x00, 0x61, 0x00, 0x2d, 0x00, 0x72,
            0x00, 0x65, 0x00, 0x63, 0x00, 0x6f, 0x00, 0x72, 0x00, 0x64, 0x00, 0x2d,
            0x00, 0x66, 0x00, 0x72, 0x00, 0x61, 0x00, 0x6d, 0x00, 0x65, 0x00, 0x73,
            0x00, 0x2f, 0x00, 0x76, 0x00, 0x36, 0x00, 0x00, 0x00, 0x00, 0x00, 0x01,
        };

        //◆ Invariant:    Insert a V7 pattern vector after the retained meaning's comparison polarity without changing
        //◆               the surrounding meaning bytes.
        private static byte[] WithPatternVector(byte[] retained, int flags)
        {
            var built = new byte[retained.Length + 1 + 4 + flags];
            Array.Copy(retained, 0, built, 0, 133);
            built[133] = 1;
            BitConverter.GetBytes(flags).CopyTo(built, 134);
            for (int at = 0; at < flags; at++) built[138 + at] = 1;
            Array.Copy(retained, 133, built, 138 + flags, retained.Length - 133);
            return built;
        }

        private static string StatedFormat(byte[] head)
        {
            Assert.Equal(0, BitConverter.ToInt32(head, 16));
            Assert.Equal(1, head[20]);
            int units = BitConverter.ToInt32(head, 21);
            var text = new char[units];
            for (int at = 0; at < units; at++)
                text[at] = (char)(head[25 + 2 * at] | (head[26 + 2 * at] << 8));
            return new string(text);
        }

        private const int RetainedV5SelectionKindOffset = 110;

        private const int RetainedV5IntentOffset = 49;

        //◆ Scope:        Contrast independently authored V4 and V5 meanings, their defaults and code limits, with a
        //◆               current writer round trip. Activation uses the unchanged layout and is outside that
        //◆               compatibility comparison.
        [Fact]
        public void OpenCommands_DerivesTheOldDefaultsFromGenuineRetainedBytes_AndKeepsTheNewFieldsAtV6()
        {
            using (var arrangement = new RecordCourseArrangement("format-retained-verification"))
            {
                byte[] retained = RetainedStreamWithPayload(arrangement,
                    arrangement.Activation("meaning-V4-retained"), RetainedV4AdmissionPayload, (byte)'4');
                Directory.CreateDirectory(Path.GetDirectoryName(arrangement.CommandsPath));
                File.WriteAllBytes(arrangement.CommandsPath, retained);

                arrangement.Course(out _, out _, out IRecordRead read);
                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(RecordReadStatus.Read, read.OpenCommands(arrangement.Root, sources.Commands,
                    out ICommandFactReader reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(8, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Equal(2, page.Facts.Length);
                Assert.Equal(CommandFactKind.Admission, page.Facts[1].Kind);
                ProtectedCommandMeaning old = page.Facts[1].Command.Admission.Meaning;
                Assert.Equal("1", old.AuthoredId);
                Assert.Equal(2, old.Row);
                Assert.Equal(CommandIntent.VerifyProperty, old.Intent);
                Assert.Equal("#t", old.OriginalTarget);
                Assert.Equal("s", old.SessionId);
                Assert.Equal(TimeSpan.FromSeconds(10), old.EffectiveTimeout);
                Assert.Equal("t", old.TimeoutSource);
                Assert.Equal(BrowserReadKind.TextContent, old.ReadSelection.Kind);
                Assert.Empty(old.ReadSelection.Columns);
                Assert.Null(old.ReadSelection.AttributeName);
                Assert.False(old.SingleObservation);
                Assert.Equal(MatchRule.OrdinalEquals, old.Match);
                Assert.False(old.Negated);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(retained, BytesAfter("the retained read", arrangement.CommandsPath));
            }

            using (var arrangement = new RecordCourseArrangement("format-retained-v5"))
            {
                byte[] retained = RetainedStreamWithPayload(arrangement,
                    arrangement.Activation("meaning-V5-retained"), RetainedV5AdmissionPayload, (byte)'5');
                Directory.CreateDirectory(Path.GetDirectoryName(arrangement.CommandsPath));
                File.WriteAllBytes(arrangement.CommandsPath, retained);

                arrangement.Course(out _, out _, out IRecordRead read);
                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(RecordReadStatus.Read, read.OpenCommands(arrangement.Root, sources.Commands,
                    out ICommandFactReader reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(8, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Equal(2, page.Facts.Length);
                ProtectedCommandMeaning five = page.Facts[1].Command.Admission.Meaning;
                Assert.Equal(BrowserReadKind.Attribute, five.ReadSelection.Kind);
                Assert.Equal("v", five.ReadSelection.AttributeName);
                Assert.True(five.SingleObservation);
                Assert.Equal(MatchRule.Contains, five.Match);
                Assert.True(five.Negated);
                Assert.Null(five.ReadSelection.ProbeValue);
                Assert.Null(five.ReadSelection.ProbeText);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(retained, BytesAfter("the retained V5 read", arrangement.CommandsPath));
            }

            ImmutableArray<byte> fiveBytes = ImmutableArray.Create(RetainedV5AdmissionPayload);
            RecordedCommandDecode asFive = RecordFactPayloads.DecodeCommand(fiveBytes, 1L, RecordFormat.V5);
            Assert.True(asFive.Valid);
            Assert.Null(asFive.Fact.Command.Admission.Meaning.ReadSelection.ProbeText);
            byte[] probeCoded = (byte[])RetainedV5AdmissionPayload.Clone();
            probeCoded[RetainedV5SelectionKindOffset] = (byte)BrowserReadKind.TextProbeFull;
            Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(probeCoded), 1L,
                RecordFormat.V5).Valid);
            Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(probeCoded), 1L,
                RecordFormat.V6).Valid);

            //◆ Scope:        Decode retained V6 bytes with their own layout and contrast the format's all-literal
            //◆               default with V7.
            RecordedCommandDecode asSix = RecordFactPayloads.DecodeCommand(fiveBytes, 1L, RecordFormat.V6);
            Assert.True(asSix.Valid);
            ProtectedCommandMeaning six = asSix.Fact.Command.Admission.Meaning;
            Assert.Equal(BrowserReadKind.Attribute, six.ReadSelection.Kind);
            Assert.Equal("v", six.ReadSelection.AttributeName);
            Assert.True(six.SingleObservation);
            Assert.Equal(MatchRule.Contains, six.Match);
            Assert.True(six.Negated);
            Assert.True(six.ExpectedPatternFlags.IsDefault);
            Assert.False(RecordFactPayloads.DecodeCommand(fiveBytes, 1L, RecordFormat.V7).Valid);

            //◆ Scope:
            //◆   Covers:     Read the retained deployed head's stated version from its actual saved prefix.
            //◆   Excludes:   Full replay of the entire deployed Record.
            Assert.Equal("mega-record-frames/v6", StatedFormat(RetainedV6StreamHead));
            Assert.Equal(RecordFactPayloads.RetainedFormatId, StatedFormat(RetainedV6StreamHead));

            RecordedCommandDecode deployed = RecordFactPayloads.DecodeCommand(
                ImmutableArray.Create(RetainedV6AdmissionPayload), 2L, RecordFormat.V6);
            Assert.True(deployed.Valid);
            Assert.Equal(CommandFactKind.Admission, deployed.Fact.Kind);
            ProtectedCommandMeaning real = deployed.Fact.Command.Admission.Meaning;
            Assert.NotNull(real.OriginalCommand);
            Assert.NotNull(real.ReadSelection);
            Assert.True(real.ExpectedPatternFlags.IsDefault);
            //◆ Invariant:    The raw cells outnumber expected values, so their count cannot delimit the pattern vector.
            Assert.False(real.OriginalFields.IsDefault);
            Assert.True(real.OriginalFields.Length > 1);

            //◆ Invariant:    SelectorMatchCount is admitted only in formats whose kind range includes it.
            byte[] countCoded = (byte[])RetainedV5AdmissionPayload.Clone();
            countCoded[RetainedV5SelectionKindOffset] = (byte)BrowserReadKind.SelectorMatchCount;
            BrowserReadSelection countedSelection = RecordFactPayloads.DecodeCommand(
                ImmutableArray.Create(countCoded), 1L, RecordFormat.V6).Fact.Command.Admission.Meaning
                .ReadSelection;
            Assert.Equal(BrowserReadKind.SelectorMatchCount, countedSelection.Kind);
            Assert.Null(countedSelection.ProbeValue);
            Assert.Null(countedSelection.ProbeText);
            Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(countCoded), 1L,
                RecordFormat.V5).Valid);
            byte[] beyondCoded = (byte[])RetainedV5AdmissionPayload.Clone();
            beyondCoded[RetainedV5SelectionKindOffset] = 0xFF;
            foreach (RecordFormat format in new[] { RecordFormat.V5, RecordFormat.V6 })
                Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(beyondCoded), 1L,
                    format).Valid);

            //◆ Invariant:    The current writer format still enforces the selector-kind boundary.
            byte[] countedCurrent = WithPatternVector(countCoded, 1);
            RecordedCommandDecode currentCount = RecordFactPayloads.DecodeCommand(
                ImmutableArray.Create(countedCurrent), 1L, RecordFactPayloads.WriteFormat);
            Assert.True(currentCount.Valid);
            ProtectedCommandMeaning counting = currentCount.Fact.Command.Admission.Meaning;
            Assert.Equal(BrowserReadKind.SelectorMatchCount, counting.ReadSelection.Kind);
            Assert.Equal(new[] { true }, counting.ExpectedPatternFlags);
            Assert.False(RecordFactPayloads.DecodeCommand(
                ImmutableArray.Create(WithPatternVector(beyondCoded, 1)), 1L,
                RecordFactPayloads.WriteFormat).Valid);

            //◆ Invariant:    DisabledState is admitted only from V8, the first format whose kind range includes it.
            byte[] stateCoded = (byte[])RetainedV5AdmissionPayload.Clone();
            stateCoded[RetainedV5SelectionKindOffset] = (byte)BrowserReadKind.DisabledState;
            byte[] stateCurrent = WithPatternVector(stateCoded, 1);
            Assert.Equal(RecordFormat.V8, RecordFactPayloads.WriteFormat);
            Assert.Equal(BrowserReadKind.DisabledState, RecordFactPayloads.DecodeCommand(
                ImmutableArray.Create(stateCurrent), 1L, RecordFormat.V8).Fact.Command.Admission.Meaning
                .ReadSelection.Kind);
            Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(stateCurrent), 1L,
                RecordFormat.V7).Valid);
            Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(stateCoded), 1L,
                RecordFormat.V6).Valid);
            byte[] pastState = (byte[])stateCurrent.Clone();
            pastState[RetainedV5SelectionKindOffset] = (byte)(BrowserReadKind.DisabledState + 1);
            Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(pastState), 1L,
                RecordFormat.V8).Valid);

            //◆ Invariant:    The ReplaceText intent is admitted beginning in V6.
            byte[] replacingCoded = (byte[])RetainedV5AdmissionPayload.Clone();
            replacingCoded[RetainedV5IntentOffset] = (byte)CommandIntent.ReplaceText;
            Assert.Equal(CommandIntent.ReplaceText, RecordFactPayloads.DecodeCommand(
                ImmutableArray.Create(replacingCoded), 1L, RecordFormat.V6).Fact.Command.Admission.Meaning.Intent);
            Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(replacingCoded), 1L,
                RecordFormat.V5).Valid);

            using (var arrangement = new RecordCourseArrangement("format-current-verification"))
            {
                CommandAdmission verifying = arrangement.VerifyingAdmission("adm-cmp", 1L, "#combo", "value",
                    MatchRule.Contains, true);
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-CMP"), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed,
                    commands.Admit(verifying, arrangement.Cut(), CancellationToken.None).Write.Status);
                control.Close(arrangement.Cut(), CancellationToken.None);

                arrangement.Course(out _, out _, out IRecordRead reopened);
                SourceRead sources = reopened.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, reopened.OpenCommands(arrangement.Root, sources.Commands,
                    out ICommandFactReader reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(8, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                ProtectedCommandMeaning now = page.Facts[1].Command.Admission.Meaning;
                Assert.Equal(MatchRule.Contains, now.Match);
                Assert.True(now.Negated);
                Assert.True(now.SingleObservation);
                Assert.Equal("value", now.ReadSelection.AttributeName);
                Assert.Null(now.ReadSelection.ProbeValue);
                Assert.Null(now.ReadSelection.ProbeText);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }

            //◆ Scope:        Round-trip a scalar pattern through the real current writer and reader with five raw
            //◆               authored cells.
            using (var arrangement = new RecordCourseArrangement("format-current-pattern"))
            {
                CommandAdmission patterning = arrangement.PatterningAdmission("adm-pat", 1L, "#code",
                    "data-value", "^OT-[0-9]+$");
                Assert.Equal(5, patterning.Meaning.OriginalFields.Length);
                Assert.Equal(1, patterning.Meaning.ExpectedPatternFlags.Length);
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-PAT"), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed,
                    commands.Admit(patterning, arrangement.Cut(), CancellationToken.None).Write.Status);
                control.Close(arrangement.Cut(), CancellationToken.None);

                arrangement.Course(out _, out _, out IRecordRead reopened);
                SourceRead sources = reopened.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, reopened.OpenCommands(arrangement.Root, sources.Commands,
                    out ICommandFactReader reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(8, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                ProtectedCommandMeaning back = page.Facts[1].Command.Admission.Meaning;
                Assert.Equal(new[] { true }, back.ExpectedPatternFlags);
                Assert.Equal(5, back.OriginalFields.Length);
                Assert.Equal("^OT-[0-9]+$", back.OriginalFields[4]);
                Assert.Equal("data-value", back.ReadSelection.AttributeName);
                Assert.Equal(CommandIntent.VerifyProperty, back.Intent);
                Assert.True(back.SingleObservation);
                Assert.Equal(MatchRule.OrdinalEquals, back.Match);
                Assert.False(back.Negated);
                Assert.Equal(TimeSpan.FromSeconds(30), back.EffectiveTimeout);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }

            //◆ Scope:        Exercise malformed pattern presence, count and flag framing at the codec seam.
            byte[] patternedBytes = WithPatternVector(RetainedV5AdmissionPayload, 1);
            Assert.Equal(0x01, patternedBytes[133]);
            Assert.Equal(1, BitConverter.ToInt32(patternedBytes, 134));
            RecordedCommandDecode asSeven = RecordFactPayloads.DecodeCommand(
                ImmutableArray.Create(patternedBytes), 1L, RecordFormat.V7);
            Assert.True(asSeven.Valid);
            Assert.Equal(new[] { true },
                asSeven.Fact.Command.Admission.Meaning.ExpectedPatternFlags);

            foreach (int impossible in new[] { 0, -1, int.MaxValue, 64 })
            {
                byte[] bad = (byte[])patternedBytes.Clone();
                BitConverter.GetBytes(impossible).CopyTo(bad, 134);
                Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(bad), 1L,
                    RecordFormat.V7).Valid);
            }
            byte[] noncanonical = (byte[])patternedBytes.Clone();
            Assert.Equal(0x01, noncanonical[138]);
            noncanonical[138] = 2;
            Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(noncanonical), 1L,
                RecordFormat.V7).Valid);
            byte[] noncanonicalPresence = (byte[])patternedBytes.Clone();
            noncanonicalPresence[133] = 2;
            Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(noncanonicalPresence), 1L,
                RecordFormat.V7).Valid);

            //◆ BoundInference:
            //◆   From:       A well-framed but rule-invalid vector.
            //◆   Warrants:   Record keeps its exact value for the rule owner to judge.
            byte[] allLiteral = (byte[])patternedBytes.Clone();
            allLiteral[138] = 0;
            RecordedCommandDecode refusedShape = RecordFactPayloads.DecodeCommand(
                ImmutableArray.Create(allLiteral), 1L, RecordFormat.V7);
            Assert.True(refusedShape.Valid);
            ProtectedCommandMeaning kept = refusedShape.Fact.Command.Admission.Meaning;
            Assert.Equal(new[] { false }, kept.ExpectedPatternFlags);
            Assert.Equal(CommandIntent.VerifyProperty, kept.Intent);
            Assert.Equal(MatchRule.Contains, kept.Match);
            Assert.True(kept.Negated);
            Assert.Equal("v", kept.ReadSelection.AttributeName);
            Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(patternedBytes), 1L,
                RecordFormat.V6).Valid);

            foreach (BrowserReadKind kind in new[] { BrowserReadKind.TextProbeFull, BrowserReadKind.TextProbePartial })
            {
                using (var arrangement = new RecordCourseArrangement("format-current-probe-" + (int)kind))
                {
                    CommandAdmission probing = arrangement.ProbingAdmission("adm-prb", 1L, "xpath=//*[@id='t']",
                        kind, "it's", "a b ");
                    arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordRead read);
                    Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                        arrangement.Cut(), CancellationToken.None).Status);
                    commands.Activate(arrangement.Activation("meaning-PRB"), arrangement.Cut(),
                        CancellationToken.None);
                    Assert.Equal(FactWriteStatus.Committed,
                        commands.Admit(probing, arrangement.Cut(), CancellationToken.None).Write.Status);
                    control.Close(arrangement.Cut(), CancellationToken.None);

                    arrangement.Course(out _, out _, out IRecordRead reopened);
                    SourceRead sources = reopened.ReadSources(arrangement.Root, arrangement.Binding,
                        arrangement.Cut(), CancellationToken.None);
                    Assert.Equal(RecordReadStatus.Read, reopened.OpenCommands(arrangement.Root, sources.Commands,
                        out ICommandFactReader reader, arrangement.Cut(), CancellationToken.None));
                    arrangement.Retain(reader);
                    CommandPage page = reader.ReadNext(8, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                        CancellationToken.None);
                    BrowserReadSelection back = page.Facts[1].Command.Admission.Meaning.ReadSelection;
                    Assert.Equal(kind, back.Kind);
                    Assert.Equal("it's", back.ProbeValue);
                    Assert.Equal("a b ", back.ProbeText);
                    Assert.Null(back.AttributeName);
                    Assert.Equal(ReaderCloseStatus.Retired,
                        reader.Close(arrangement.Cut(), CancellationToken.None).Status);
                }
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Round-trip a keyed and a whole-cell table row through the current builder and V8 decoder.
        //◇   Because:    Only a table row carries the key element, and a keyed row carries no RowKey.
        [Fact]
        public void KeyElement_RoundTripsForATableRowAtV8_AndTheWriterRefusesItOnAnyOtherKind()
        {
            using (var arrangement = new RecordCourseArrangement("format-key-element"))
            {
                foreach (string rowKey in new[] { null, "row-3" })
                {
                    string keyElement = rowKey == null ? "text=\"Ada\"" : null;
                    CommandAdmission admission = arrangement.CollectingAdmission("adm-key", 1L, "#grid",
                        new BrowserReadSelection(BrowserReadKind.TableRow, "Id", rowKey, ImmutableArray.Create("Name"),
                            keyElement: keyElement));
                    RecordedCommandDecode decoded = RecordFactPayloads.DecodeCommand(Built(admission), 1L,
                        RecordFormat.V8);
                    Assert.True(decoded.Valid);
                    BrowserReadSelection back = decoded.Fact.Command.Admission.Meaning.ReadSelection;
                    Assert.Equal(BrowserReadKind.TableRow, back.Kind);
                    Assert.Equal("Id", back.KeyColumn);
                    Assert.Equal(rowKey, back.RowKey);
                    Assert.Equal(keyElement, back.KeyElement);
                    Assert.Equal(new[] { "Name" }, back.Columns);
                }
                CommandAdmission misplaced = arrangement.CollectingAdmission("adm-bad", 1L, "#grid",
                    new BrowserReadSelection(BrowserReadKind.Attribute, null, null, ImmutableArray<string>.Empty, "id",
                        keyElement: "text=\"Ada\""));
                Assert.Throws<InvalidDataException>(() => Built(misplaced));
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Round-trip a declared and an undeclared activation through the current builder and V8
        //◇               decoder, then cut the declared tail and write a declaration on another intent.
        //◇   Because:    Only an activation carries the declaration's presence byte, so every other recorded meaning
        //◇               keeps its V8 bytes, and a declaration can never ride a line that cannot honor it.
        [Fact]
        public void ExpectedRequest_RoundTripsOnAnActivationAtV8_AndTheWriterRefusesItOnAnyOtherIntent()
        {
            using (var arrangement = new RecordCourseArrangement("format-expected-request"))
            {
                var declared = new ExpectedRequest("POST", "http://127.0.0.1:4100", "/api/save", 201,
                    TimeSpan.FromMilliseconds(1500));
                ImmutableArray<byte> carried = Built(arrangement.DeclaringAdmission("adm-req", 1L, "#save", declared));
                RecordedCommandDecode decoded = RecordFactPayloads.DecodeCommand(carried, 1L, RecordFormat.V8);
                Assert.True(decoded.Valid);
                ExpectedRequest back = decoded.Fact.Command.Admission.Meaning.ExpectedRequest;
                Assert.NotNull(back);
                Assert.Equal("POST", back.Method);
                Assert.Equal("http://127.0.0.1:4100", back.Origin);
                Assert.Equal("/api/save", back.Path);
                Assert.Equal(201, back.Status);
                Assert.Equal(TimeSpan.FromMilliseconds(1500), back.CloseAfter);
                Assert.Equal(CommandIntent.ActivateTarget, decoded.Fact.Command.Admission.Meaning.Intent);

                ImmutableArray<byte> plain = Built(arrangement.DeclaringAdmission("adm-req", 1L, "#save", null));
                RecordedCommandDecode undeclared = RecordFactPayloads.DecodeCommand(plain, 1L, RecordFormat.V8);
                Assert.True(undeclared.Valid);
                Assert.Null(undeclared.Fact.Command.Admission.Meaning.ExpectedRequest);
                Assert.True(carried.Length > plain.Length);
                Assert.False(RecordFactPayloads.DecodeCommand(carried, 1L, RecordFormat.V7).Valid);
                for (int cut = carried.Length - 1; cut > carried.Length - 30; cut--)
                {
                    byte[] shorter = new byte[cut];
                    for (int at = 0; at < cut; at++) shorter[at] = carried[at];
                    Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(shorter), 1L,
                        RecordFormat.V8).Valid);
                }
                Assert.Throws<InvalidDataException>(() => Built(arrangement.DeclaringAdmission("adm-bad", 1L, "#name",
                    declared, CommandIntent.EnterText)));
                ImmutableArray<byte> typing = Built(arrangement.DeclaringAdmission("adm-req", 1L, "#save", null,
                    CommandIntent.EnterText));
                Assert.Equal(plain.Length - 1, typing.Length);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Record the status check and a replacement with otherwise identical meaning, and read each
        //◇               at V8 and V7.
        //◇   Because:    The check's intent code is the first above V7's bound, so only V8 may read it, while its
        //◇               bytes otherwise equal the replacement's.
        [Fact]
        public void CheckHttpStatus_RoundTripsAtV8_AndV7RefusesItsIntentCode()
        {
            using (var arrangement = new RecordCourseArrangement("format-status-check"))
            {
                ImmutableArray<byte> checkedStatus = Built(arrangement.CheckingAdmission("adm-check", 1L,
                    "/api/health"));
                RecordedCommandDecode decoded = RecordFactPayloads.DecodeCommand(checkedStatus, 1L, RecordFormat.V8);
                Assert.True(decoded.Valid);
                ProtectedCommandMeaning meaning = decoded.Fact.Command.Admission.Meaning;
                Assert.Equal(CommandIntent.CheckHttpStatus, meaning.Intent);
                Assert.Equal("/api/health", meaning.OriginalTarget);
                Assert.Null(meaning.ExpectedRequest);
                Assert.Equal(EffectiveClassification.ContinuationPermitted,
                    decoded.Fact.Command.Admission.Classification);
                Assert.False(RecordFactPayloads.DecodeCommand(checkedStatus, 1L, RecordFormat.V7).Valid);
                ImmutableArray<byte> replacing = Built(arrangement.CheckingAdmission("adm-check", 1L, "/api/health",
                    CommandIntent.ReplaceText));
                Assert.Equal(replacing.Length, checkedStatus.Length);
                Assert.True(RecordFactPayloads.DecodeCommand(replacing, 1L, RecordFormat.V7).Valid);
            }
        }

        private static ImmutableArray<byte> Built(CommandAdmission admission)
        {
            var fact = new CommandFact(admission, CommandStage.Admitted, null, null, UncertaintyKind.None, null,
                ContinuationKind.Continue, 0, admission.Revision);
            return RecordFactPayloads.BuildCommand(CommandFactKind.Admission, fact, null);
        }

        private static byte[] RetainedStreamWithPayload(RecordCourseArrangement arrangement,
            ActivationSnapshot activation, byte[] payload, byte version)
        {
            ImmutableArray<byte> head = RecordFactPayloads.BuildStreamHead(arrangement.Binding,
                RecordStream.Commands);
            var stated = new byte[head.Length];
            for (int i = 0; i < head.Length; i++) stated[i] = head[i];
            stated[9 + (RecordFactPayloads.FormatId.Length - 1) * 2] = version;
            BuiltFrame first = RecordFraming.Build(RecordFraming.GenesisChainDigest, 0L,
                ImmutableArray.Create(stated));
            BuiltFrame second = RecordFraming.Build(first.ChainDigest, 1L,
                RecordFactPayloads.BuildActivation(activation));
            BuiltFrame third = RecordFraming.Build(second.ChainDigest, 2L, ImmutableArray.Create(payload));
            var bytes = new byte[first.Bytes.Length + second.Bytes.Length + third.Bytes.Length];
            first.Bytes.CopyTo(bytes, 0);
            second.Bytes.CopyTo(bytes, first.Bytes.Length);
            third.Bytes.CopyTo(bytes, first.Bytes.Length + second.Bytes.Length);
            return bytes;
        }

        private static byte[] RelabelledCommandsStream(RecordCourseArrangement arrangement,
            ActivationSnapshot activation, CommandAdmission admission, byte version)
        {
            ImmutableArray<byte> head = RecordFactPayloads.BuildStreamHead(arrangement.Binding,
                RecordStream.Commands);
            var stated = new byte[head.Length];
            for (int i = 0; i < head.Length; i++) stated[i] = head[i];
            stated[9 + (RecordFactPayloads.FormatId.Length - 1) * 2] = version;
            var fact = new CommandFact(admission, CommandStage.Admitted, null, null, UncertaintyKind.None, null,
                ContinuationKind.Continue, 0, admission.Revision);
            BuiltFrame first = RecordFraming.Build(RecordFraming.GenesisChainDigest, 0L,
                ImmutableArray.Create(stated));
            BuiltFrame second = RecordFraming.Build(first.ChainDigest, 1L,
                RecordFactPayloads.BuildActivation(activation));
            BuiltFrame third = RecordFraming.Build(second.ChainDigest, 2L,
                RecordFactPayloads.BuildCommand(CommandFactKind.Admission, fact, null));
            var bytes = new byte[first.Bytes.Length + second.Bytes.Length + third.Bytes.Length];
            first.Bytes.CopyTo(bytes, 0);
            second.Bytes.CopyTo(bytes, first.Bytes.Length);
            third.Bytes.CopyTo(bytes, first.Bytes.Length + second.Bytes.Length);
            return bytes;
        }

        //◆ Scope:        Extend a real retained V3 Evidence stream using its stated shape, then verify unchanged
        //◆               original bytes, typed readback and absence of the newer origin field.
        [Fact]
        public void RecordGap_AppendsToARetainedEvidenceStreamInItsOwnShape_AndReadsEveryRowBack()
        {
            using (var arrangement = new RecordCourseArrangement("format-retained-append"))
            {
                GapFact retainedGap = arrangement.Gap("gap-retained", GapKind.Missing, "the series did not run",
                    null, EvidenceSourceKind.ResourceSeries);
                byte[] retainedEvidence = RetainedEvidenceStream(arrangement, retainedGap);
                byte[] retainedCommands = RetainedCommandsStream(arrangement,
                    arrangement.Activation("meaning-V3-append"), (byte)'3');
                Directory.CreateDirectory(Path.GetDirectoryName(arrangement.CommandsPath));
                File.WriteAllBytes(arrangement.CommandsPath, retainedCommands);
                File.WriteAllBytes(arrangement.EvidencePath, retainedEvidence);

                GapFact appended = arrangement.Gap("gap-appended", GapKind.Unknown, "the source was not read",
                    null, EvidenceSourceKind.BrowserFrames);
                arrangement.Course(out IRecordControl control, out _, out IRecordCapture capture, out _);
                RecordCloseAnswer closed;
                try
                {
                    Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding,
                        RecordOpenPurpose.Recovery, arrangement.Cut(), CancellationToken.None).Status);
                    Assert.Equal(FactWriteStatus.Committed,
                        capture.RecordGap(appended, arrangement.Cut(), CancellationToken.None).Status);
                }
                finally { closed = control.Close(arrangement.Cut(), CancellationToken.None); }
                Assert.True(closed.EvidenceClosed, "the retained Evidence stream was not released");

                byte[] extended = BytesAfter("the retained append", arrangement.EvidencePath);
                Assert.True(extended.Length > retainedEvidence.Length, "nothing was appended");
                for (int i = 0; i < retainedEvidence.Length; i++)
                    Assert.Equal(retainedEvidence[i], extended[i]);

                arrangement.Course(out _, out _, out _, out IRecordRead reopened);
                ImmutableArray<RecordedEvidence> rows = EvidenceRows(arrangement, reopened, arrangement.Binding);
                Assert.Equal(2, rows.Length);
                GapFact first = rows[0].Gap;
                Assert.Equal("gap-retained", first.Identity);
                Assert.Equal(GapKind.Missing, first.Kind);
                Assert.Equal("the series did not run", first.Reason);
                Assert.Equal("ResourceSeries", first.Source);
                Assert.Equal("window-3", first.WindowId);
                Assert.Equal(EvidenceRequirement.Required, first.Obligation.Requirement);
                Assert.Null(first.Origin);

                GapFact second = rows[1].Gap;
                Assert.Equal("gap-appended", second.Identity);
                Assert.Equal(GapKind.Unknown, second.Kind);
                Assert.Equal("the source was not read", second.Reason);
                Assert.Equal("ResourceSeries", second.Source);
                Assert.Null(second.Origin);

                //◆ Invariant:    The current writer preserves the same stated origin. The retained V3 layout explains
                //◆               its earlier absence.
                using (var fresh = new RecordCourseArrangement("format-fresh-append"))
                {
                    GapFact onFresh = fresh.Gap("gap-fresh", GapKind.Unknown, "the source was not read", null,
                        EvidenceSourceKind.BrowserFrames);
                    fresh.Course(out IRecordControl freshControl, out _, out IRecordCapture freshCapture, out _);
                    RecordCloseAnswer freshClosed;
                    try
                    {
                        Assert.Equal(RecordOpenStatus.Opened, freshControl.Open(fresh.Binding,
                            RecordOpenPurpose.Live, fresh.Cut(), CancellationToken.None).Status);
                        Assert.Equal(FactWriteStatus.Committed,
                            freshCapture.RecordGap(onFresh, fresh.Cut(), CancellationToken.None).Status);
                    }
                    finally { freshClosed = freshControl.Close(fresh.Cut(), CancellationToken.None); }
                    Assert.True(freshClosed.EvidenceClosed, "the fresh Evidence stream was not released");
                    fresh.Course(out _, out _, out _, out IRecordRead freshReopened);
                    ImmutableArray<RecordedEvidence> freshRows = EvidenceRows(fresh, freshReopened, fresh.Binding);
                    Assert.Equal(EvidenceSourceKind.BrowserFrames, Assert.Single(freshRows).Gap.Origin);
                }
            }
        }

        private static ImmutableArray<RecordedEvidence> EvidenceRows(RecordCourseArrangement arrangement,
            IRecordRead source, ExecutionBinding binding)
        {
            SourceRead sources = source.ReadSources(arrangement.Root, binding, arrangement.Cut(),
                CancellationToken.None);
            Assert.Equal(RecordReadStatus.Read, sources.Status);
            Assert.Equal(RecordReadStatus.Read, source.OpenEvidence(arrangement.Root, sources.Evidence,
                out IEvidenceFactReader reader, out _, out _, arrangement.Cut(), CancellationToken.None));
            arrangement.Retain(reader);
            var rows = new List<RecordedEvidence>();
            bool ended = false;
            for (int pages = 0; pages < 16; pages++)
            {
                EvidencePage page = reader.ReadNext(16, arrangement.MaximumRowBytes, arrangement.Cut(),
                    CancellationToken.None);
                if (page.Status == RecordReadStatus.End) { ended = true; break; }
                Assert.Equal(RecordReadStatus.Read, page.Status);
                for (int at = 0; at < page.Facts.Length; at++) rows.Add(page.Facts[at]);
            }
            Assert.True(ended, "the read never reached End, so these rows are not the whole chain");
            Assert.Equal(ReaderCloseStatus.Retired,
                reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            return ImmutableArray.Create(rows.ToArray());
        }

        //◆ Invariant:    Build a V3 Evidence head and its independently shaped retained Gap.
        private static byte[] RetainedEvidenceStream(RecordCourseArrangement arrangement, GapFact gap)
        {
            ImmutableArray<byte> head = RecordFactPayloads.BuildStreamHead(arrangement.Binding,
                RecordStream.Evidence);
            var stated = new byte[head.Length];
            for (int i = 0; i < head.Length; i++) stated[i] = head[i];
            stated[9 + (RecordFactPayloads.FormatId.Length - 1) * 2] = (byte)'3';
            BuiltFrame first = RecordFraming.Build(RecordFraming.GenesisChainDigest, 0L,
                ImmutableArray.Create(stated));
            BuiltFrame second = RecordFraming.Build(first.ChainDigest, 1L,
                RecordFactPayloads.BuildGap(gap, RecordFormat.V3));
            var bytes = new byte[first.Bytes.Length + second.Bytes.Length];
            first.Bytes.CopyTo(bytes, 0);
            second.Bytes.CopyTo(bytes, first.Bytes.Length);
            return bytes;
        }

        private static byte[] BytesAfter(string stage, string path)
        {
            try { return File.ReadAllBytes(path); }
            catch (IOException error)
            {
                throw new IOException("the record stream " + path + " was still held after " + stage + ": "
                    + error.Message, error);
            }
        }

        private static byte[] RetainedCommandsStream(RecordCourseArrangement arrangement,
            ActivationSnapshot activation, byte version)
        {
            ImmutableArray<byte> head = RecordFactPayloads.BuildStreamHead(arrangement.Binding,
                RecordStream.Commands);
            var stated = new byte[head.Length];
            for (int i = 0; i < head.Length; i++) stated[i] = head[i];
            stated[9 + (RecordFactPayloads.FormatId.Length - 1) * 2] = version;
            BuiltFrame first = RecordFraming.Build(RecordFraming.GenesisChainDigest, 0L,
                ImmutableArray.Create(stated));
            BuiltFrame second = RecordFraming.Build(first.ChainDigest, 1L,
                RecordFactPayloads.BuildActivation(activation));
            var bytes = new byte[first.Bytes.Length + second.Bytes.Length];
            first.Bytes.CopyTo(bytes, 0);
            second.Bytes.CopyTo(bytes, first.Bytes.Length);
            return bytes;
        }

        //◆ Scope:        Read the current and retained format identities from authenticated heads. Refuse an unknown
        //◆               version without changing its bytes.
        [Fact]
        public void Open_RefusesAStreamHeadNamingAnUnestablishedFormatAndKeepsHealthyProgress()
        {
            using (var arrangement = new RecordCourseArrangement("format-version"))
            {
                ImmutableArray<byte> current = RecordFactPayloads.BuildStreamHead(arrangement.Binding,
                    RecordStream.Commands);
                Assert.True(RecordFactPayloads.DecodeStreamHead(current).Valid);

                //◆ Invariant:    The fixture calculates the version-text offset from the head's own fixed code,
                //◆               presence and length layout.
                int lastCharAt = 9 + (RecordFactPayloads.FormatId.Length - 1) * 2;
                byte[] older = new byte[current.Length];
                for (int i = 0; i < current.Length; i++) older[i] = current[i];
                Assert.Equal((byte)RecordFactPayloads.FormatId[RecordFactPayloads.FormatId.Length - 1],
                    older[lastCharAt]);
                foreach (string retained in new[] { RecordFactPayloads.LatestRetainedFormatId,
                    RecordFactPayloads.RetainedFormatId,
                    RecordFactPayloads.PriorRetainedFormatId, RecordFactPayloads.EarlierRetainedFormatId,
                    RecordFactPayloads.EarliestFormatId })
                {
                    Assert.Equal(RecordFactPayloads.FormatId.Length, retained.Length);
                    older[lastCharAt] = (byte)retained[retained.Length - 1];
                    Assert.True(RecordFactPayloads.DecodeStreamHead(ImmutableArray.Create(older)).Valid);
                    Assert.False(RecordFactPayloads.DecodeStreamHead(ImmutableArray.Create(older))
                        .UnsupportedFormat);
                }
                older[lastCharAt] = (byte)'2';
                Assert.False(RecordFactPayloads.DecodeStreamHead(ImmutableArray.Create(older)).Valid);
                Assert.True(RecordFactPayloads.DecodeStreamHead(ImmutableArray.Create(older)).UnsupportedFormat);
                older[lastCharAt] = (byte)'x';
                Assert.False(RecordFactPayloads.DecodeStreamHead(ImmutableArray.Create(older)).UnsupportedFormat);
                older[lastCharAt] = (byte)'2';

                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AG"), arrangement.Cut(), CancellationToken.None);
                control.Close(arrangement.Cut(), CancellationToken.None);

                BuiltFrame framed = RecordFraming.Build(RecordFraming.GenesisChainDigest, 0L,
                    ImmutableArray.Create(older));
                var onDisk = new byte[framed.Bytes.Length];
                framed.Bytes.CopyTo(onDisk);
                File.WriteAllBytes(arrangement.CommandsPath, onDisk);

                arrangement.Course(out IRecordControl stale, out IRecordCommands olderCommands,
                    out IRecordRead olderRead);
                RecordOpenAnswer refused = stale.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Refused, refused.Status);
                Assert.Null(refused.Commands);
                Assert.Null(refused.Activation);
                Assert.True(refused.UnsupportedFormat);
                Assert.Equal(onDisk, File.ReadAllBytes(arrangement.CommandsPath));
                ActivationRead unread = olderRead.ReadActivation(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Unavailable, unread.Status);
                Assert.Equal(RecordFault.Corrupt, unread.Fault);
                Assert.True(unread.UnsupportedFormat);
                Assert.Null(unread.Activation);

                ExecutionBinding fresh = arrangement.SiblingBinding();
                arrangement.Course(out IRecordControl healthy, out IRecordCommands healthyCommands,
                    out IRecordCapture healthyCapture, out IRecordRead healthyRead);
                Assert.Equal(RecordOpenStatus.Opened, healthy.Open(fresh, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, healthyCommands.Activate(arrangement.Activation(
                    "meaning-AH"), arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, healthyCapture.RecordWindow(
                    arrangement.Window("window-fresh", null, 1, "life|fresh"), arrangement.Cut(),
                    CancellationToken.None).Status);
                RecordCloseAnswer retired = healthy.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed);
                Assert.True(retired.EvidenceClosed);
            }
        }

        //◆ Scope:        Copy an older accepted pair after the actual origin grows. Check exact staged bytes, original
        //◆               provenance, ordinary readback and idempotent retry.
        [Fact]
        public void CopyStablePrefixes_WritesTheExactPrefixPairAndProvesItFromTheCopy()
        {
            using (var arrangement = new RecordCourseArrangement("source-copy"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordWork work, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AJ"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admission = arrangement.Admission("adm-120", 1L, "#user");
                commands.Admit(admission, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, capture.RecordSample(arrangement.Sample("tick-AJ", 44.5),
                    arrangement.Cut(), CancellationToken.None).Status);
                control.Close(arrangement.Cut(), CancellationToken.None);

                SourceRead accepted = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, accepted.Status);
                RecordPrefix acceptedCommands = accepted.Commands;
                RecordPrefix acceptedEvidence = accepted.Evidence;
                byte[] originCommands = File.ReadAllBytes(arrangement.CommandsPath);
                byte[] originEvidence = File.ReadAllBytes(arrangement.EvidencePath);
                Assert.Equal(originCommands.Length, (int)acceptedCommands.End);

                arrangement.Course(out IRecordControl grown, out IRecordCommands grownCommands,
                    out IRecordCapture grownCapture, out IRecordRead grownRead);
                Assert.Equal(RecordOpenStatus.Opened, grown.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, grownCommands.Admit(arrangement.Admission("adm-121", 2L,
                    "#later"), arrangement.Cut(), CancellationToken.None).Write.Status);
                Assert.Equal(FactWriteStatus.Committed, grownCapture.RecordSample(arrangement.Sample("tick-AK",
                    45.0), arrangement.Cut(), CancellationToken.None).Status);
                grown.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(new FileInfo(arrangement.CommandsPath).Length > acceptedCommands.End);
                Assert.True(new FileInfo(arrangement.EvidencePath).Length > acceptedEvidence.End);

                StorageRoot stage = arrangement.StageRoot("pair");
                SourceRead copied = work.CopyStablePrefixes(acceptedCommands, acceptedEvidence, stage,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, copied.Status);
                Assert.Equal(RecordFault.None, copied.Fault);

                Assert.Equal(acceptedCommands.SourceId, copied.Commands.SourceId);
                Assert.Equal(acceptedCommands.ChainDigest, copied.Commands.ChainDigest);
                Assert.Equal(acceptedCommands.End, copied.Commands.End);
                Assert.Equal(acceptedCommands.LastSequence, copied.Commands.LastSequence);
                Assert.Equal(RecordStream.Commands, copied.Commands.Stream);
                Assert.Equal(arrangement.RootPath, copied.Commands.Binding.Root.Identity);
                Assert.Equal(arrangement.ExecutionId, copied.Commands.Binding.ExecutionId);
                Assert.Equal(acceptedEvidence.SourceId, copied.Evidence.SourceId);
                Assert.Equal(acceptedEvidence.ChainDigest, copied.Evidence.ChainDigest);
                Assert.Equal(acceptedEvidence.End, copied.Evidence.End);
                Assert.Null(copied.Finalized);
                Assert.Null(copied.FinalizedCommands);

                byte[] stagedCommands = File.ReadAllBytes(arrangement.StagedPath(stage, "commands.mrf"));
                byte[] stagedEvidence = File.ReadAllBytes(arrangement.StagedPath(stage, "evidence.mrf"));
                Assert.Equal((int)acceptedCommands.End, stagedCommands.Length);
                Assert.Equal((int)acceptedEvidence.End, stagedEvidence.Length);
                for (int i = 0; i < stagedCommands.Length; i++)
                    Assert.Equal(originCommands[i], stagedCommands[i]);
                for (int i = 0; i < stagedEvidence.Length; i++)
                    Assert.Equal(originEvidence[i], stagedEvidence[i]);

                Assert.Equal(RecordReadStatus.Read, read.OpenCommands(stage, copied.Commands,
                    out ICommandFactReader reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(20, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Equal(2, page.Facts.Length);
                Assert.Equal("meaning-AJ", page.Facts[0].Activation.MeaningDigest);
                Assert.Equal("adm-120", page.Facts[1].Command.Admission.Reference.AdmissionId);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);

                SourceRead again = work.CopyStablePrefixes(acceptedCommands, acceptedEvidence, stage,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, again.Status);
                Assert.Equal(acceptedCommands.ChainDigest, again.Commands.ChainDigest);
                Assert.Equal(stagedCommands.Length,
                    (int)new FileInfo(arrangement.StagedPath(stage, "commands.mrf")).Length);
                Assert.Equal(stagedEvidence.Length,
                    (int)new FileInfo(arrangement.StagedPath(stage, "evidence.mrf")).Length);
            }
        }

        [Fact]
        public void CopyStablePrefixes_KeepsAbsentEvidenceAbsentAndRefusesWhatItCannotProve()
        {
            using (var arrangement = new RecordCourseArrangement("source-copy-refusals"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordWork work, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AL"), arrangement.Cut(), CancellationToken.None);
                commands.Admit(arrangement.Admission("adm-122", 1L, "#user"), arrangement.Cut(),
                    CancellationToken.None);
                control.Close(arrangement.Cut(), CancellationToken.None);

                SourceRead accepted = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordFault.Missing, accepted.Fault);
                Assert.Null(accepted.Evidence);

                StorageRoot absent = arrangement.StageRoot("absent");
                SourceRead copied = work.CopyStablePrefixes(accepted.Commands, null, absent, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, copied.Status);
                Assert.Equal(RecordFault.Missing, copied.Fault);
                Assert.Null(copied.Evidence);
                Assert.True(File.Exists(arrangement.StagedPath(absent, "commands.mrf")));
                Assert.False(File.Exists(arrangement.StagedPath(absent, "evidence.mrf")));

                StorageRoot foreign = arrangement.StageRoot("foreign");
                var elsewhere = new ExecutionBinding(arrangement.Root, "exec-not-here-0001",
                    arrangement.Binding.ActivationId);
                SourceRead wrongBinding = work.CopyStablePrefixes(
                    new RecordPrefix(elsewhere, RecordStream.Commands, accepted.Commands.SourceId,
                        accepted.Commands.End, accepted.Commands.LastSequence, accepted.Commands.ChainDigest),
                    null, foreign, arrangement.Cut(), CancellationToken.None);
                Assert.NotEqual(RecordReadStatus.Read, wrongBinding.Status);
                Assert.Null(wrongBinding.Commands);
                Assert.False(File.Exists(arrangement.StagedPath(foreign, "commands.mrf")));

                StorageRoot changed = arrangement.StageRoot("changed");
                SourceRead wrongChain = work.CopyStablePrefixes(
                    new RecordPrefix(arrangement.Binding, RecordStream.Commands, accepted.Commands.SourceId,
                        accepted.Commands.End, accepted.Commands.LastSequence,
                        "0000000000000000000000000000000000000000000000000000000000000000"),
                    null, changed, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Changed, wrongChain.Status);
                Assert.Equal(RecordFault.ForeignBinding, wrongChain.Fault);
                Assert.False(File.Exists(arrangement.StagedPath(changed, "commands.mrf")));

                StorageRoot occupied = arrangement.StageRoot("occupied");
                Directory.CreateDirectory(Path.GetDirectoryName(arrangement.StagedPath(occupied, "commands.mrf")));
                byte[] someoneElse = new byte[] { 7, 7, 7, 7, 7, 7, 7, 7 };
                File.WriteAllBytes(arrangement.StagedPath(occupied, "commands.mrf"), someoneElse);
                SourceRead conflicting = work.CopyStablePrefixes(accepted.Commands, null, occupied,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Changed, conflicting.Status);
                Assert.Equal(RecordFault.ForeignBinding, conflicting.Fault);
                Assert.Equal(someoneElse.Length,
                    (int)new FileInfo(arrangement.StagedPath(occupied, "commands.mrf")).Length);

                StorageRoot expired = arrangement.StageRoot("expired");
                SourceRead lapsed = work.CopyStablePrefixes(accepted.Commands, null, expired, arrangement.Lapsed(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Expired, lapsed.Status);
                Assert.Null(lapsed.Commands);
                Assert.False(File.Exists(arrangement.StagedPath(expired, "commands.mrf")));

                SourceRead ontoItself = work.CopyStablePrefixes(accepted.Commands, null, arrangement.Root,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Refused, ontoItself.Status);
                Assert.Equal(RecordFault.Invalid, ontoItself.Fault);

                StorageRoot healthy = arrangement.StageRoot("healthy");
                SourceRead good = work.CopyStablePrefixes(accepted.Commands, null, healthy, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, good.Status);
                Assert.Equal(accepted.Commands.ChainDigest, good.Commands.ChainDigest);
                Assert.Equal((int)accepted.Commands.End,
                    (int)new FileInfo(arrangement.StagedPath(healthy, "commands.mrf")).Length);
            }
        }

        //◆ Scope:
        //◆   Covers:     Refuse a staged pair whose two prefixes carry identical execution and activation strings but
        //◆               two different original roots, before any stage file or folder exists, while each origin's
        //◆               own pair still copies and rebinds through ordinary ReadSources.
        //◆   Excludes:   Payload membership and the caller's own stage removal.
        [Fact]
        public void CopyStablePrefixes_RefusesAPairFromTwoOriginsBeforeStagingAndStillCopiesEachOriginsOwnPair()
        {
            using (var arrangement = new RecordCourseArrangement("source-copy-two-origins"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordWork work, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AS"), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, commands.Admit(arrangement.Admission("adm-140", 1L, "#user"),
                    arrangement.Cut(), CancellationToken.None).Write.Status);
                Assert.Equal(FactWriteStatus.Committed, capture.RecordSample(arrangement.Sample("tick-AS", 41.5),
                    arrangement.Cut(), CancellationToken.None).Status);
                control.Close(arrangement.Cut(), CancellationToken.None);
                SourceRead first = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, first.Status);
                Assert.NotNull(first.Evidence);

                //◆ Invariant:    The second origin is a real Record written by its own course at its own physical
                //◆               root under the identical execution and activation text, so only the persisted
                //◆               original root separates the two authentic pairs. Its rows are its own; the
                //◆               fixture's activation snapshot belongs to the first origin and is not written here.
                StorageRoot secondRoot = arrangement.StageRoot("origin-second");
                var secondBinding = new ExecutionBinding(secondRoot, arrangement.ExecutionId,
                    arrangement.Binding.ActivationId);
                arrangement.Course(out IRecordControl secondControl, out IRecordCommands secondCommands,
                    out IRecordCapture secondCapture, out IRecordWork secondWork, out IRecordRead secondRead);
                Assert.Equal(RecordOpenStatus.Opened, secondControl.Open(secondBinding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, secondCommands.Admit(
                    arrangement.Admission("adm-141", 1L, "#elsewhere"), arrangement.Cut(), CancellationToken.None)
                    .Write.Status);
                Assert.Equal(FactWriteStatus.Committed, secondCapture.RecordSample(arrangement.Sample("tick-AT",
                    42.5), arrangement.Cut(), CancellationToken.None).Status);
                secondControl.Close(arrangement.Cut(), CancellationToken.None);
                SourceRead second = secondRead.ReadSources(secondRoot, secondBinding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, second.Status);
                Assert.NotNull(second.Evidence);

                //◆ Invariant:    Both authenticated pairs are genuine and distinct: equal identity text, unequal
                //◆               original roots and unequal stream identities.
                Assert.Equal(first.Commands.Binding.ExecutionId, second.Commands.Binding.ExecutionId);
                Assert.Equal(first.Commands.Binding.ActivationId, second.Evidence.Binding.ActivationId);
                Assert.NotEqual(first.Commands.Binding.Root.Identity, second.Evidence.Binding.Root.Identity);
                Assert.NotEqual(first.Evidence.SourceId, second.Evidence.SourceId);
                Assert.NotEqual(first.Commands.SourceId, second.Commands.SourceId);

                StorageRoot crossed = arrangement.StageRoot("crossed-origins");
                SourceRead refused = work.CopyStablePrefixes(first.Commands, second.Evidence, crossed,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Refused, refused.Status);
                Assert.Equal(RecordFault.Invalid, refused.Fault);
                Assert.Null(refused.Commands);
                Assert.Null(refused.Evidence);
                //◆ Invariant:    Refusal precedes every stage effect, so the stage folder the copy would have
                //◆               created does not exist.
                Assert.False(Directory.Exists(crossed.Identity),
                    "the refused cross-origin pair still reached the stage: " + crossed.Identity);

                StorageRoot reversed = arrangement.StageRoot("crossed-reversed");
                SourceRead refusedReverse = secondWork.CopyStablePrefixes(second.Commands, first.Evidence, reversed,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Refused, refusedReverse.Status);
                Assert.Equal(RecordFault.Invalid, refusedReverse.Fault);
                Assert.False(Directory.Exists(reversed.Identity),
                    "the refused reversed pair still reached the stage: " + reversed.Identity);

                //◆ Invariant:    One origin's own pair stages and then rebinds together under that single original
                //◆               binding at the stage, which is what the cross-origin pair could never do.
                StorageRoot stage = arrangement.StageRoot("one-origin");
                SourceRead copied = work.CopyStablePrefixes(first.Commands, first.Evidence, stage,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, copied.Status);
                Assert.Equal(RecordFault.None, copied.Fault);
                SourceRead staged = read.ReadSources(stage, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, staged.Status);
                Assert.Equal(RecordFault.None, staged.Fault);
                Assert.Equal(first.Commands.ChainDigest, staged.Commands.ChainDigest);
                Assert.Equal(first.Commands.End, staged.Commands.End);
                Assert.Equal(first.Evidence.ChainDigest, staged.Evidence.ChainDigest);
                Assert.Equal(first.Evidence.End, staged.Evidence.End);

                StorageRoot secondStage = arrangement.StageRoot("origin-second-copy");
                SourceRead secondCopied = secondWork.CopyStablePrefixes(second.Commands, second.Evidence,
                    secondStage, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, secondCopied.Status);
                Assert.Equal(RecordFault.None, secondCopied.Fault);
                SourceRead secondStaged = secondRead.ReadSources(secondStage, secondBinding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, secondStaged.Status);
                Assert.Equal(second.Commands.ChainDigest, secondStaged.Commands.ChainDigest);
                Assert.Equal(second.Evidence.ChainDigest, secondStaged.Evidence.ChainDigest);
                Assert.Equal(second.Evidence.End, secondStaged.Evidence.End);
            }
        }

        //◆ Scope:
        //◆   Covers:     Call Close from the instrumented copy append and check the held slots leave another
        //◆               execution's work independent.
        //◆   Excludes:   A kernel-held copy.
        [Fact]
        public void CopyStablePrefixes_HoldsThisCourseWhileItActsAndLeavesAnotherExecutionAlone()
        {
            using (var arrangement = new RecordCourseArrangement("source-copy-custody"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl control, out IRecordCommands commands,
                    out IRecordCapture capture, out IRecordWork work, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AM"), arrangement.Cut(), CancellationToken.None);
                commands.Admit(arrangement.Admission("adm-123", 1L, "#user"), arrangement.Cut(),
                    CancellationToken.None);

                SourceRead accepted = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, accepted.Status);

                ExecutionBinding sibling = arrangement.SiblingBinding();
                arrangement.Course(out IRecordControl other, out IRecordCommands otherCommands,
                    out IRecordRead otherRead);
                Assert.Equal(RecordOpenStatus.Opened, other.Open(sibling, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);

                ports.CloseDuringNextAppend(control, RecordStream.Commands);
                StorageRoot stage = arrangement.StageRoot("custody");
                SourceRead copied = work.CopyStablePrefixes(accepted.Commands, null, stage, arrangement.Cut(),
                    CancellationToken.None);
                RecordCloseAnswer duringCopy = ports.CloseDuringAppendAnswer;
                Assert.NotNull(duringCopy);
                Assert.False(duringCopy.CommandsClosed);
                Assert.False(duringCopy.EvidenceClosed);
                Assert.Equal(RecordFault.Busy, duringCopy.Fault);
                Assert.Equal(RecordReadStatus.Read, copied.Status);
                Assert.Equal((int)accepted.Commands.End,
                    (int)new FileInfo(arrangement.StagedPath(stage, "commands.mrf")).Length);

                Assert.Equal(FactWriteStatus.Committed, otherCommands.Activate(arrangement.Activation("meaning-AN"),
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.True(other.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                RecordCloseAnswer retired = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed);
                Assert.True(retired.EvidenceClosed);
                Assert.Equal(RecordFault.None, retired.Fault);
            }
        }

        //◆ Scope:        Inject expiry between real copied frames at the file port. Check physical partial stage,
        //◆               refusal to adopt it and successful fresh copy after caller cleanup.
        [Fact]
        public void CopyStablePrefixes_LeavesAnHonestPartialStageOnMidCopyExpiryThenRecoversAfterTheCallerClearsIt()
        {
            using (var arrangement = new RecordCourseArrangement("source-copy-midlapse"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl control, out IRecordCommands commands,
                    out IRecordCapture capture, out IRecordWork work, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AO"), arrangement.Cut(), CancellationToken.None);
                commands.Admit(arrangement.Admission("adm-130", 1L, "#user"), arrangement.Cut(),
                    CancellationToken.None);

                SourceRead accepted = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, accepted.Status);
                Assert.True(accepted.Commands.LastSequence >= 2L);
                //◆ Invariant:    Read the original bytes only after its writer releases the file.

                StorageRoot stage = arrangement.StageRoot("midlapse");
                ports.ExpireAfterNextAppend(RecordStream.Commands);
                SourceRead interrupted = work.CopyStablePrefixes(accepted.Commands, null, stage, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Expired, interrupted.Status);
                Assert.Null(interrupted.Commands);

                string stagedPath = arrangement.StagedPath(stage, "commands.mrf");
                byte[] partial = File.ReadAllBytes(stagedPath);
                Assert.True(partial.Length > 0);
                Assert.True(partial.Length < accepted.Commands.End);

                SourceRead retriedWithoutClear = work.CopyStablePrefixes(accepted.Commands, null, stage,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Changed, retriedWithoutClear.Status);
                Assert.Equal(RecordFault.ForeignBinding, retriedWithoutClear.Fault);
                Assert.Equal(partial.Length, (int)new FileInfo(stagedPath).Length);

                Directory.Delete(stage.Identity, true);

                SourceRead healthy = work.CopyStablePrefixes(accepted.Commands, null, stage, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, healthy.Status);
                Assert.Equal(RecordFault.Missing, healthy.Fault);
                Assert.Equal(accepted.Commands.ChainDigest, healthy.Commands.ChainDigest);
                Assert.Equal(accepted.Commands.End, healthy.Commands.End);
                byte[] restaged = File.ReadAllBytes(stagedPath);
                Assert.Equal(accepted.Commands.End, (long)restaged.Length);

                RecordCloseAnswer retired = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed);
                Assert.True(retired.EvidenceClosed);

                byte[] origin = File.ReadAllBytes(arrangement.CommandsPath);
                Assert.Equal(accepted.Commands.End, (long)origin.Length);
                for (int i = 0; i < partial.Length; i++) Assert.Equal(origin[i], partial[i]);
                Assert.Equal(origin.Length, restaged.Length);
                for (int i = 0; i < origin.Length; i++) Assert.Equal(origin[i], restaged[i]);
            }
        }

        //◆ Scope:        Inject a proven torn tail and require exclusive recovery authority and exact observed length
        //◆               before a native truncate. Check unchanged retained bytes and live progress afterward.
        [Fact]
        public void TruncateIncomplete_DropsOnlyTheProvenTornTailAndLetsTheRecordReopen()
        {
            using (var arrangement = new RecordCourseArrangement("tail-repair"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AP"), arrangement.Cut(), CancellationToken.None);
                commands.Admit(arrangement.Admission("adm-140", 1L, "#user"), arrangement.Cut(),
                    CancellationToken.None);
                Assert.True(control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                byte[] healthy = File.ReadAllBytes(arrangement.CommandsPath);
                int[] starts = FrameStarts(healthy);
                Assert.Equal(3, starts.Length);
                long retainedEnd = starts[2];
                int torn = starts[2] + 6;
                var tornBytes = new byte[torn];
                Array.Copy(healthy, tornBytes, torn);
                File.WriteAllBytes(arrangement.CommandsPath, tornBytes);

                arrangement.Course(out IRecordControl afterTear, out IRecordCommands tearCommands,
                    out IRecordRead tearRead);
                RecordOpenAnswer tornOpen = afterTear.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Refused, tornOpen.Status);
                Assert.Equal(RecordFault.IncompleteTail, tornOpen.Fault);
                Assert.Equal((long)torn, new FileInfo(arrangement.CommandsPath).Length);

                var files = new RecordFiles(arrangement.Clock);
                FileOpenAnswer liveOpen = files.Open(arrangement.Binding, RecordStream.Commands,
                    RecordOpenPurpose.Live, true, arrangement.Cut(), CancellationToken.None, out IRecordFile live);
                Assert.Equal(FileIoStanding.Completed, liveOpen.Standing);
                Assert.Equal((long)torn, liveOpen.Length);
                FileWriteAnswer refusedLive = live.TruncateIncomplete(torn, retainedEnd, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FileIoStanding.Failed, refusedLive.Standing);
                Assert.Equal(RecordFault.Invalid, refusedLive.Fault);
                Assert.False(refusedLive.Flushed);
                Assert.Equal(ReaderCloseStatus.Retired,
                    live.Close(arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal((long)torn, new FileInfo(arrangement.CommandsPath).Length);

                FileOpenAnswer recoveryOpen = files.Open(arrangement.Binding, RecordStream.Commands,
                    RecordOpenPurpose.Recovery, true, arrangement.Cut(), CancellationToken.None,
                    out IRecordFile repairing);
                Assert.Equal(FileIoStanding.Completed, recoveryOpen.Standing);

                ExecutionBinding sibling = arrangement.SiblingBinding();
                arrangement.Course(out IRecordControl other, out IRecordCommands otherCommands,
                    out IRecordRead otherRead);
                Assert.Equal(RecordOpenStatus.Opened, other.Open(sibling, RecordOpenPurpose.Live, arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, otherCommands.Activate(
                    arrangement.Activation("meaning-AP-other"), arrangement.Cut(), CancellationToken.None).Status);
                CommandWriteAnswer siblingWrite = otherCommands.Admit(arrangement.Admission("adm-141", 1L, "#other"),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, siblingWrite.Write.Status);
                Assert.Equal(2L, siblingWrite.Write.Prefix.LastSequence);
                Assert.True(other.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                FileWriteAnswer stale = repairing.TruncateIncomplete(torn + 1, retainedEnd, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FileIoStanding.Failed, stale.Standing);
                Assert.Equal(RecordFault.ForeignBinding, stale.Fault);
                Assert.Equal((long)torn, stale.ObservedEnd);
                FileWriteAnswer empty = repairing.TruncateIncomplete(torn, torn, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordFault.Invalid, empty.Fault);
                FileWriteAnswer inverted = repairing.TruncateIncomplete(torn, -1L, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordFault.Invalid, inverted.Fault);
                Assert.Equal((long)torn, new FileInfo(arrangement.CommandsPath).Length);

                FileWriteAnswer repaired = repairing.TruncateIncomplete(torn, retainedEnd, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FileIoStanding.Completed, repaired.Standing);
                Assert.Equal(RecordFault.None, repaired.Fault);
                Assert.True(repaired.Flushed);
                Assert.Equal(retainedEnd, repaired.ObservedEnd);

                FileWriteAnswer again = repairing.TruncateIncomplete(retainedEnd, retainedEnd, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FileIoStanding.Failed, again.Standing);
                Assert.Equal(RecordFault.Invalid, again.Fault);
                Assert.Equal(ReaderCloseStatus.Retired,
                    repairing.Close(arrangement.Cut(), CancellationToken.None).Status);

                byte[] shortened = File.ReadAllBytes(arrangement.CommandsPath);
                Assert.Equal(retainedEnd, (long)shortened.Length);
                for (int i = 0; i < shortened.Length; i++) Assert.Equal(healthy[i], shortened[i]);

                arrangement.Course(out IRecordControl resumed, out IRecordCommands resumedCommands,
                    out IRecordRead resumedRead);
                RecordOpenAnswer reopened = resumed.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, reopened.Status);
                Assert.Equal(RecordFault.None, reopened.Fault);
                Assert.Equal(1L, reopened.Commands.LastSequence);
                Assert.Equal("meaning-AP", reopened.Activation.MeaningDigest);
                CommandWriteAnswer admitted = resumedCommands.Admit(arrangement.Admission("adm-142", 1L, "#after"),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, admitted.Write.Status);
                Assert.Equal(2L, admitted.Write.Prefix.LastSequence);
                Assert.True(resumed.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                SourceRead sources = resumedRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(2L, sources.Commands.LastSequence);
                Assert.Equal(RecordReadStatus.Read, resumedRead.OpenCommands(arrangement.Root, sources.Commands,
                    out ICommandFactReader reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(20, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Equal(2, page.Facts.Length);
                Assert.Equal(CommandFactKind.Activation, page.Facts[0].Kind);
                Assert.Equal("meaning-AP", page.Facts[0].Activation.MeaningDigest);
                Assert.Equal(CommandFactKind.Admission, page.Facts[1].Kind);
                Assert.Equal("adm-142", page.Facts[1].Command.Admission.Reference.AdmissionId);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void DecodeLifecycle_OnlyCurrentFormatAdmitsRunnerLost()
        {
            using (var arrangement = new RecordCourseArrangement("runner-lost-format"))
            {
                ImmutableArray<byte> loss = RecordFactPayloads.BuildLifecycle(
                    arrangement.Lifecycle("runner-lost", LifecycleFactKind.RunnerLost, null), null);
                ImmutableArray<byte> earlier = RecordFactPayloads.BuildLifecycle(
                    arrangement.Lifecycle("ownership-ended", LifecycleFactKind.LiveOwnershipEnded, null), null);
                RecordedCommandDecode current = RecordFactPayloads.DecodeCommand(loss, 1L, RecordFormat.V7);
                Assert.True(current.Valid);
                Assert.Equal(LifecycleFactKind.RunnerLost, current.Fact.Lifecycle.Kind);
                Assert.True(RecordFactPayloads.DecodeCommand(loss, 1L, RecordFormat.V8).Valid);

                foreach (RecordFormat retained in new[] { RecordFormat.V3, RecordFormat.V4, RecordFormat.V5, RecordFormat.V6 })
                {
                    Assert.False(RecordFactPayloads.DecodeCommand(loss, 1L, retained).Valid);
                    RecordedCommandDecode decoded = RecordFactPayloads.DecodeCommand(earlier, 1L, retained);
                    Assert.True(decoded.Valid);
                    Assert.Equal(LifecycleFactKind.LiveOwnershipEnded, decoded.Fact.Lifecycle.Kind);
                }
            }
        }

        //◆ Scope:
        //◆   Covers:     Contrast all five recovered fact types on ordinary live and real recovery courses. Check exact
        //◆               persisted retries and the first-terminal latch.
        //◆   Excludes:   Physical process death or successor operation.
        [Fact]
        public void RecoveredFacts_NeedTheExclusiveRecoveryCourseAndNeverReplaceAnAcceptedTerminal()
        {
            using (var arrangement = new RecordCourseArrangement("recovered-writes"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordWork work, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AQ"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admission = arrangement.Admission("adm-150", 1L, "#user");
                Assert.Equal(FactWriteStatus.Committed, commands.Admit(admission, arrangement.Cut(),
                    CancellationToken.None).Write.Status);
                var accepted = new TerminalProposal(TerminalOutcome.Succeeded, 1L, arrangement.Observed(202345670L),
                    new TerminalBasis(BasisKind.Command, "adm-150"));
                CommandWriteAnswer completed = commands.RecordResult(admission.Reference, null,
                    arrangement.Succeeded("provider-ok"), ContinuationKind.Continue, 0, accepted, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, completed.Write.Status);
                Assert.Equal(TerminalOutcome.Succeeded, completed.Terminal.Outcome);
                FactWriteAnswer windowed = capture.RecordWindow(arrangement.Window("window-AQ", admission.Reference,
                    2), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, windowed.Status);

                LifecycleFact ended = arrangement.Lifecycle("life-AQ", LifecycleFactKind.LiveOwnershipEnded, null);
                var proposed = new TerminalProposal(TerminalOutcome.Interrupted, 1L,
                    arrangement.Observed(202345680L), new TerminalBasis(BasisKind.Lifecycle, "life-AQ"));
                CaptureClosure captureClosure = arrangement.Closure("capture-AQ",
                    ImmutableArray.Create("window-AQ"), ImmutableArray.Create(new string[0]),
                    ImmutableArray.Create(new string[0]));
                VideoJob job = arrangement.Job("job-AQ", ImmutableArray.Create("window-AQ"), 142345670L, 142345680L);
                var recordingClosure = new RecordingClosure("closure-AQ",
                    new TerminalBasis(BasisKind.Command, "adm-150"), arrangement.Observed(202345690L));

                long commandsAt = new FileInfo(arrangement.CommandsPath).Length;
                long evidenceAt = new FileInfo(arrangement.EvidencePath).Length;
                FactWriteAnswer liveLifecycle = work.RecordRecoveredLifecycle(ended, proposed, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, liveLifecycle.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, liveLifecycle.Fault);
                Assert.Equal(RecordFault.PrerequisiteMissing, work.CloseRecoveredCapture(captureClosure,
                    arrangement.Cut(), CancellationToken.None).Fault);
                Assert.Equal(RecordFault.PrerequisiteMissing, work.CloseRecoveredRecording(recordingClosure,
                    arrangement.Cut(), CancellationToken.None).Fault);
                Assert.Equal(RecordFault.PrerequisiteMissing, work.DefineRecoveredJob(job, arrangement.Cut(),
                    CancellationToken.None).Fault);
                Assert.Equal(RecordFault.PrerequisiteMissing, work.BindRecoveredHandoff(
                    arrangement.Handoff("handoff-AQ", windowed.Prefix, RecordFault.None), arrangement.Cut(),
                    CancellationToken.None).Fault);
                Assert.Equal(commandsAt, new FileInfo(arrangement.CommandsPath).Length);
                Assert.Equal(evidenceAt, new FileInfo(arrangement.EvidencePath).Length);

                RecordCloseAnswer released = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(released.CommandsClosed);
                Assert.True(released.EvidenceClosed);

                arrangement.Course(out IRecordControl recovery, out IRecordCommands recoveryCommands,
                    out IRecordCapture recoveryCapture, out IRecordWork recoveryWork, out IRecordRead recoveryRead);
                RecordOpenAnswer opened = recovery.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, opened.Status);
                Assert.Equal("meaning-AQ", opened.Activation.MeaningDigest);
                Assert.Equal(3L, opened.Commands.LastSequence);

                FactWriteAnswer early = recoveryWork.DefineRecoveredJob(job, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, early.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, early.Fault);

                FactWriteAnswer recovered = recoveryWork.RecordRecoveredLifecycle(ended, proposed, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, recovered.Status);
                Assert.Equal(4L, recovered.Prefix.LastSequence);

                CommandWriteAnswer converged = recoveryCommands.Admit(admission, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, converged.Write.Status);
                Assert.Equal(TerminalOutcome.Succeeded, converged.Terminal.Outcome);
                Assert.Equal("adm-150", converged.Terminal.Basis.FactId);

                long afterRecovered = new FileInfo(arrangement.CommandsPath).Length;
                Assert.Equal(FactWriteStatus.Existing, recoveryWork.RecordRecoveredLifecycle(ended, proposed,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, recoveryWork.RecordRecoveredLifecycle(
                    arrangement.Lifecycle("life-AQ", LifecycleFactKind.BoundaryObservation, null), proposed,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(afterRecovered, new FileInfo(arrangement.CommandsPath).Length);

                FactWriteAnswer closedCapture = recoveryWork.CloseRecoveredCapture(captureClosure, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, closedCapture.Status);
                FactWriteAnswer defined = recoveryWork.DefineRecoveredJob(job, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, defined.Status);
                Assert.Equal(3L, defined.Prefix.LastSequence);

                Assert.Equal(FactWriteStatus.Committed, recoveryWork.CloseRecoveredRecording(recordingClosure,
                    arrangement.Cut(), CancellationToken.None).Status);
                FactWriteAnswer handed = recoveryWork.BindRecoveredHandoff(
                    arrangement.Handoff("handoff-AQ", defined.Prefix, RecordFault.None), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, handed.Status);
                Assert.Equal(6L, handed.Prefix.LastSequence);
                Assert.Equal(RecordFault.Closed, recoveryCommands.Admit(arrangement.Admission("adm-151", 2L,
                    "#late"), arrangement.Cut(), CancellationToken.None).Write.Fault);

                RecordCloseAnswer retired = recovery.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed);
                Assert.True(retired.EvidenceClosed);

                SourceRead sources = recoveryRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(6L, sources.Commands.LastSequence);
                Assert.Equal(3L, sources.Evidence.LastSequence);
                Assert.Equal(RecordReadStatus.Read, recoveryRead.OpenCommands(arrangement.Root, sources.Commands,
                    out ICommandFactReader reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(20, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Equal(6, page.Facts.Length);
                Assert.Equal(TerminalOutcome.Succeeded, page.Facts[2].Terminal.Outcome);
                Assert.Equal(CommandFactKind.Lifecycle, page.Facts[3].Kind);
                Assert.Equal("life-AQ", page.Facts[3].Lifecycle.Identity);
                Assert.Equal(LifecycleFactKind.LiveOwnershipEnded, page.Facts[3].Lifecycle.Kind);
                Assert.Equal(TerminalOutcome.Interrupted, page.Facts[3].Terminal.Outcome);
                Assert.Equal("life-AQ", page.Facts[3].Terminal.Basis.FactId);
                Assert.Equal(CommandFactKind.RecordingClosed, page.Facts[4].Kind);
                Assert.Equal("closure-AQ", page.Facts[4].RecordingClosed.Identity);
                Assert.Equal(CommandFactKind.Handoff, page.Facts[5].Kind);
                Assert.Equal("handoff-AQ", page.Facts[5].Handoff.Identity);
                Assert.Equal(3L, page.Facts[5].Handoff.Evidence.LastSequence);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);

                Assert.Equal(RecordReadStatus.Read, recoveryRead.OpenEvidence(arrangement.Root, sources.Evidence,
                    out IEvidenceFactReader evidenceReader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(evidenceReader);
                EvidencePage evidence = evidenceReader.ReadNext(10, arrangement.MaximumRowBytes * 8,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, evidence.Status);
                Assert.Equal(3, evidence.Facts.Length);
                Assert.Equal(EvidenceFactKind.Window, evidence.Facts[0].Kind);
                Assert.Equal("window-AQ", evidence.Facts[0].Window.WindowId);
                Assert.Equal(EvidenceFactKind.CaptureClosed, evidence.Facts[1].Kind);
                Assert.Equal("capture-AQ", evidence.Facts[1].CaptureClosed.Identity);
                Assert.Equal(EvidenceFactKind.Job, evidence.Facts[2].Kind);
                Assert.Equal("job-AQ", evidence.Facts[2].Job.JobId);
                Assert.Equal("window-AQ", evidence.Facts[2].Job.WindowIds[0]);
                Assert.Equal("profile-digest-7", evidence.Facts[2].Job.ProfileDigest);
                Assert.Equal(142345670L, evidence.Facts[2].Job.FirstTick);
                Assert.Equal(ReaderCloseStatus.Retired,
                    evidenceReader.Close(arrangement.Cut(), CancellationToken.None).Status);

                arrangement.Course(out IRecordControl later, out IRecordCommands laterCommands,
                    out IRecordRead laterRead);
                Assert.Equal(RecordOpenStatus.Opened, later.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Existing, laterCommands.RecordLifecycle(ended, proposed,
                    arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        //◆ Scope:
        //◆   Covers:     Use the same inert Participant on the same closed course through live and recovery entries.
        //◆               Only recovery may append it before finalization. Vary one forged field at a time and check
        //◆               exact retry and stable earlier facts.
        //◆   Excludes:   Actual death of a host or worker.
        [Fact]
        public void RecordRecoveredLifecycle_AppendsInertParticipantsAfterClosureAndRefusesEveryOtherShapeOrEntry()
        {
            using (var arrangement = new RecordCourseArrangement("operational-participant"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordWork work, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-OP"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admission = arrangement.Admission("adm-OP", 1L, "#user");
                Assert.Equal(FactWriteStatus.Committed, commands.Admit(admission, arrangement.Cut(),
                    CancellationToken.None).Write.Status);
                var basis = new TerminalBasis(BasisKind.Command, "adm-OP");
                var elected = new TerminalProposal(TerminalOutcome.Succeeded, 1L, arrangement.Observed(322345670L),
                    basis);
                CommandWriteAnswer completed = commands.RecordResult(admission.Reference, null,
                    arrangement.Succeeded("provider-ok"), ContinuationKind.Continue, 0, elected, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, completed.Write.Status);
                Assert.Equal(TerminalOutcome.Succeeded, completed.Terminal.Outcome);
                Assert.Equal(FactWriteStatus.Committed, capture.RecordWindow(arrangement.Window("window-OP",
                    admission.Reference, 2), arrangement.Cut(), CancellationToken.None).Status);
                FactWriteAnswer sealedCapture = capture.CloseCapture(arrangement.Closure("capture-OP",
                    ImmutableArray.Create("window-OP"), ImmutableArray.Create(new string[0]),
                    ImmutableArray.Create(new string[0])), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, sealedCapture.Status);
                RecordPrefix evidence = sealedCapture.Prefix;
                Assert.Equal(FactWriteStatus.Committed, commands.CloseRecording(new RecordingClosure("closure-OP",
                    basis, arrangement.Observed(322345671L)), arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, commands.BindHandoff(arrangement.Handoff("handoff-OP",
                    null, RecordFault.None), arrangement.Cut(), CancellationToken.None).Status);
                RecordCloseAnswer released = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(released.CommandsClosed);
                Assert.True(released.EvidenceClosed);
                long evidenceBytes = new FileInfo(arrangement.EvidencePath).Length;
                Assert.Equal(evidenceBytes, evidence.End);

                arrangement.Course(out IRecordControl recovery, out IRecordCommands recoveryCommands,
                    out IRecordCapture recoveryCapture, out IRecordWork recoveryWork, out IRecordRead recoveryRead);
                RecordOpenAnswer opened = recovery.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, opened.Status);
                Assert.Equal(5L, opened.Commands.LastSequence);

                var worker = new ParticipantIdentity(9312, arrangement.Moment(13), "shared-video-worker");
                ObservationTime seen = arrangement.Observed(322345680L);
                ObservationTime found = arrangement.Observed(322345679L);
                var present = new LifecycleFact("participant-OP", LifecycleFactKind.Participant,
                    BoundaryKind.SharedVideoWorker, BoundaryObservationKind.ProcessIdentityObserved,
                    ObservedEffect.None, TerminalDeliveryStanding.None, "worker-OP", worker, null, seen, found,
                    null, OwnClosureScope.None, null, null, 0L);

                long afterReplay = new FileInfo(arrangement.CommandsPath).Length;
                FactWriteAnswer liveEntry = recoveryCommands.RecordLifecycle(present, null, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, liveEntry.Status);
                Assert.Equal(RecordFault.Closed, liveEntry.Fault);
                Assert.Equal(afterReplay, new FileInfo(arrangement.CommandsPath).Length);

                FactWriteAnswer appended = recoveryWork.RecordRecoveredLifecycle(present, null, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, appended.Status);
                Assert.Equal(RecordFault.None, appended.Fault);
                Assert.Equal(6L, appended.Prefix.LastSequence);

                long afterParticipant = new FileInfo(arrangement.CommandsPath).Length;
                FactWriteAnswer retried = recoveryWork.RecordRecoveredLifecycle(present, null, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, retried.Status);
                Assert.Equal(6L, retried.Prefix.LastSequence);
                var restated = new LifecycleFact("participant-OP", LifecycleFactKind.Participant,
                    BoundaryKind.SharedVideoWorker, BoundaryObservationKind.ProcessIdentityObserved,
                    ObservedEffect.None, TerminalDeliveryStanding.None, "worker-OP",
                    new ParticipantIdentity(9999, arrangement.Moment(13), "shared-video-worker"), null, seen,
                    found, null, OwnClosureScope.None, null, null, 0L);
                FactWriteAnswer changed = recoveryWork.RecordRecoveredLifecycle(restated, null, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, changed.Status);
                Assert.Equal(RecordFault.Invalid, changed.Fault);
                Assert.Equal(afterParticipant, new FileInfo(arrangement.CommandsPath).Length);

                RefusesAfterClosure(arrangement, recoveryWork, arrangement.Lifecycle("life-OP",
                    LifecycleFactKind.LiveOwnershipEnded, null), new TerminalProposal(TerminalOutcome.Interrupted,
                    1L, arrangement.Observed(322345681L), new TerminalBasis(BasisKind.Lifecycle, "life-OP")),
                    afterParticipant);

                //◆ Invariant:    Every forged Participant differs from the accepted control in one field only.
                RefusesAfterClosure(arrangement, recoveryWork, new LifecycleFact("forged-kind",
                    LifecycleFactKind.BoundaryObservation, BoundaryKind.SharedVideoWorker,
                    BoundaryObservationKind.ProcessIdentityObserved, ObservedEffect.None,
                    TerminalDeliveryStanding.None, "worker-OP", worker, null, seen, found, null,
                    OwnClosureScope.None, null, null, 0L), null, afterParticipant);
                RefusesAfterClosure(arrangement, recoveryWork, new LifecycleFact("forged-terminal",
                    LifecycleFactKind.Participant, BoundaryKind.SharedVideoWorker,
                    BoundaryObservationKind.ProcessIdentityObserved, ObservedEffect.None,
                    TerminalDeliveryStanding.None, "worker-OP", worker, null, seen, found, null,
                    OwnClosureScope.None, null, null, 0L),
                    new TerminalProposal(TerminalOutcome.Interrupted, 1L, arrangement.Observed(322345682L),
                        new TerminalBasis(BasisKind.Lifecycle, "forged-terminal")), afterParticipant);
                RefusesAfterClosure(arrangement, recoveryWork, new LifecycleFact("forged-boundary",
                    LifecycleFactKind.Participant, BoundaryKind.Chrome,
                    BoundaryObservationKind.ProcessIdentityObserved, ObservedEffect.None,
                    TerminalDeliveryStanding.None, "worker-OP", worker, null, seen, found, null,
                    OwnClosureScope.None, null, null, 0L), null, afterParticipant);
                RefusesAfterClosure(arrangement, recoveryWork, new LifecycleFact("forged-finding",
                    LifecycleFactKind.Participant, BoundaryKind.SharedVideoWorker,
                    BoundaryObservationKind.Disconnected, ObservedEffect.None, TerminalDeliveryStanding.None,
                    "worker-OP", worker, null, seen, found, null, OwnClosureScope.None, null, null, 0L), null,
                    afterParticipant);
                RefusesAfterClosure(arrangement, recoveryWork, new LifecycleFact("forged-no-identity",
                    LifecycleFactKind.Participant, BoundaryKind.SharedVideoWorker,
                    BoundaryObservationKind.ProcessIdentityObserved, ObservedEffect.None,
                    TerminalDeliveryStanding.None, "worker-OP", null, null, seen, found, null,
                    OwnClosureScope.None, null, null, 0L), null, afterParticipant);
                RefusesAfterClosure(arrangement, recoveryWork, new LifecycleFact("forged-pid",
                    LifecycleFactKind.Participant, BoundaryKind.SharedVideoWorker,
                    BoundaryObservationKind.ProcessIdentityObserved, ObservedEffect.None,
                    TerminalDeliveryStanding.None, "worker-OP",
                    new ParticipantIdentity(0, arrangement.Moment(13), "shared-video-worker"), null, seen, found,
                    null, OwnClosureScope.None, null, null, 0L), null, afterParticipant);
                RefusesAfterClosure(arrangement, recoveryWork, new LifecycleFact("forged-birth",
                    LifecycleFactKind.Participant, BoundaryKind.SharedVideoWorker,
                    BoundaryObservationKind.ProcessIdentityObserved, ObservedEffect.None,
                    TerminalDeliveryStanding.None, "worker-OP",
                    new ParticipantIdentity(9312, default(DateTimeOffset), "shared-video-worker"), null, seen,
                    found, null, OwnClosureScope.None, null, null, 0L), null, afterParticipant);
                RefusesAfterClosure(arrangement, recoveryWork, new LifecycleFact("forged-command",
                    LifecycleFactKind.Participant, BoundaryKind.SharedVideoWorker,
                    BoundaryObservationKind.ProcessIdentityObserved, ObservedEffect.None,
                    TerminalDeliveryStanding.None, "worker-OP", worker, admission.Reference, seen, found, null,
                    OwnClosureScope.None, null, null, 0L), null, afterParticipant);
                RefusesAfterClosure(arrangement, recoveryWork, new LifecycleFact("forged-effect",
                    LifecycleFactKind.Participant, BoundaryKind.SharedVideoWorker,
                    BoundaryObservationKind.ProcessIdentityObserved, ObservedEffect.Observed,
                    TerminalDeliveryStanding.None, "worker-OP", worker, null, seen, found, null,
                    OwnClosureScope.None, null, null, 0L), null, afterParticipant);
                RefusesAfterClosure(arrangement, recoveryWork, new LifecycleFact("forged-delivery",
                    LifecycleFactKind.Participant, BoundaryKind.SharedVideoWorker,
                    BoundaryObservationKind.ProcessIdentityObserved, ObservedEffect.None,
                    TerminalDeliveryStanding.Delivered, "worker-OP", worker, null, seen, found, null,
                    OwnClosureScope.None, null, null, 0L), null, afterParticipant);
                RefusesAfterClosure(arrangement, recoveryWork, new LifecycleFact("forged-own-closure",
                    LifecycleFactKind.Participant, BoundaryKind.SharedVideoWorker,
                    BoundaryObservationKind.ProcessIdentityObserved, ObservedEffect.None,
                    TerminalDeliveryStanding.None, "worker-OP", worker, null, seen, found, found,
                    OwnClosureScope.None, null, null, 0L), null, afterParticipant);
                RefusesAfterClosure(arrangement, recoveryWork, new LifecycleFact("forged-closure-scope",
                    LifecycleFactKind.Participant, BoundaryKind.SharedVideoWorker,
                    BoundaryObservationKind.ProcessIdentityObserved, ObservedEffect.None,
                    TerminalDeliveryStanding.None, "worker-OP", worker, null, seen, found, null,
                    OwnClosureScope.Execution, null, null, 0L), null, afterParticipant);
                RefusesAfterClosure(arrangement, recoveryWork, new LifecycleFact("forged-closure-target",
                    LifecycleFactKind.Participant, BoundaryKind.SharedVideoWorker,
                    BoundaryObservationKind.ProcessIdentityObserved, ObservedEffect.None,
                    TerminalDeliveryStanding.None, "worker-OP", worker, null, seen, found, null,
                    OwnClosureScope.None, new ObservedSession("session-OP", 1), null, 0L), null, afterParticipant);
                RefusesAfterClosure(arrangement, recoveryWork, new LifecycleFact("forged-session",
                    LifecycleFactKind.Participant, BoundaryKind.SharedVideoWorker,
                    BoundaryObservationKind.ProcessIdentityObserved, ObservedEffect.None,
                    TerminalDeliveryStanding.None, "worker-OP", worker, null, seen, found, null,
                    OwnClosureScope.None, null, new ObservedSession("session-OP", 1), 0L), null, afterParticipant);

                RefusesAfterClosure(arrangement, recoveryWork, new LifecycleFact("forged-absence-instant",
                    LifecycleFactKind.Participant, BoundaryKind.RuntimeHost,
                    BoundaryObservationKind.ProcessNotPresent, ObservedEffect.None, TerminalDeliveryStanding.None,
                    "host-OP", new ParticipantIdentity(7731, arrangement.Moment(9), "runtime-host"), null, seen,
                    found, null, OwnClosureScope.None, null, null, 0L), null, afterParticipant);
                //◆ Invariant:    An absence cannot carry a source occurrence, even when its tick is unknown and only a
                //◆               UTC bracket was stated.
                RefusesAfterClosure(arrangement, recoveryWork, new LifecycleFact("forged-absence-bracket",
                    LifecycleFactKind.Participant, BoundaryKind.RuntimeHost,
                    BoundaryObservationKind.ProcessNotPresent, ObservedEffect.None, TerminalDeliveryStanding.None,
                    "host-OP", new ParticipantIdentity(7731, arrangement.Moment(9), "runtime-host"), null, seen,
                    new ObservationTime("clock-domain-1", false, 0L, 322345690L, Disposition.Observed,
                        arrangement.Moment(21), arrangement.Moment(22), TimeShape.Point,
                        TimeSpan.FromMilliseconds(1)),
                    null, OwnClosureScope.None, null, null, 0L), null, afterParticipant);

                var exited = new LifecycleFact("participant-OP-exit", LifecycleFactKind.Participant,
                    BoundaryKind.SharedVideoWorker, BoundaryObservationKind.ProcessExitObserved,
                    ObservedEffect.None, TerminalDeliveryStanding.None, "worker-OP", worker, null, seen, found,
                    null, OwnClosureScope.None, null, null, 0L);
                FactWriteAnswer ended = recoveryWork.RecordRecoveredLifecycle(exited, null, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, ended.Status);
                Assert.Equal(7L, ended.Prefix.LastSequence);

                var absent = new LifecycleFact("participant-OP-absent", LifecycleFactKind.Participant,
                    BoundaryKind.RuntimeHost, BoundaryObservationKind.ProcessNotPresent, ObservedEffect.None,
                    TerminalDeliveryStanding.None, "host-OP",
                    new ParticipantIdentity(7731, arrangement.Moment(9), "runtime-host"), null, seen, null, null,
                    OwnClosureScope.None, null, null, 0L);
                FactWriteAnswer missing = recoveryWork.RecordRecoveredLifecycle(absent, null, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, missing.Status);
                Assert.Equal(8L, missing.Prefix.LastSequence);

                CommandWriteAnswer converged = recoveryCommands.Admit(admission, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, converged.Write.Status);
                Assert.Equal(TerminalOutcome.Succeeded, converged.Terminal.Outcome);
                Assert.Equal("adm-OP", converged.Terminal.Basis.FactId);
                Assert.Equal(evidenceBytes, new FileInfo(arrangement.EvidencePath).Length);

                FactWriteAnswer settled = recoveryWork.Finalize(arrangement.Finalized("final-OP", basis, evidence,
                    EvidenceCompleteness.Complete), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, settled.Status);
                Assert.Equal(9L, settled.Prefix.LastSequence);
                long afterFinalized = new FileInfo(arrangement.CommandsPath).Length;
                var late = new LifecycleFact("participant-OP-late", LifecycleFactKind.Participant,
                    BoundaryKind.SharedVideoWorker, BoundaryObservationKind.ProcessExitObserved,
                    ObservedEffect.None, TerminalDeliveryStanding.None, "worker-OP", worker, null, seen, found,
                    null, OwnClosureScope.None, null, null, 0L);
                RefusesAfterClosure(arrangement, recoveryWork, late, null, afterFinalized);
                Assert.Equal(FactWriteStatus.Existing, recoveryWork.RecordRecoveredLifecycle(present, null,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(afterFinalized, new FileInfo(arrangement.CommandsPath).Length);
                Assert.Equal(evidenceBytes, new FileInfo(arrangement.EvidencePath).Length);
                RecordCloseAnswer retired = recovery.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed);

                SourceRead sources = recoveryRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(9L, sources.Commands.LastSequence);
                Assert.Equal(settled.Prefix.End, sources.FinalizedCommands.End);
                Assert.Equal(RecordReadStatus.Read, recoveryRead.OpenCommands(arrangement.Root, sources.Commands,
                    out ICommandFactReader reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(20, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Equal(9, page.Facts.Length);
                Assert.Equal(CommandFactKind.Admission, page.Facts[1].Kind);
                Assert.Equal("adm-OP", page.Facts[1].Command.Admission.Reference.AdmissionId);
                Assert.Equal(TerminalOutcome.Succeeded, page.Facts[2].Terminal.Outcome);
                Assert.Equal(CommandFactKind.RecordingClosed, page.Facts[3].Kind);
                Assert.Equal("closure-OP", page.Facts[3].RecordingClosed.Identity);
                Assert.Equal(CommandFactKind.Handoff, page.Facts[4].Kind);
                Assert.Equal("handoff-OP", page.Facts[4].Handoff.Identity);
                Assert.Equal(evidence.LastSequence, page.Facts[4].Handoff.Evidence.LastSequence);
                Assert.Equal(CommandFactKind.Lifecycle, page.Facts[5].Kind);
                LifecycleFact storedWorker = page.Facts[5].Lifecycle;
                Assert.Equal("participant-OP", storedWorker.Identity);
                Assert.Equal(LifecycleFactKind.Participant, storedWorker.Kind);
                Assert.Equal(BoundaryKind.SharedVideoWorker, storedWorker.Boundary);
                Assert.Equal(BoundaryObservationKind.ProcessIdentityObserved, storedWorker.Observation);
                Assert.Equal("worker-OP", storedWorker.ParticipantId);
                Assert.Equal(9312, storedWorker.Participant.Pid);
                Assert.Equal(arrangement.Moment(13), storedWorker.Participant.StartTime);
                Assert.Equal("shared-video-worker", storedWorker.Participant.Role);
                Assert.Equal(322345680L, storedWorker.Observed.SourceTick);
                Assert.Equal(322345679L, storedWorker.Source.SourceTick);
                Assert.Equal(ObservedEffect.None, storedWorker.Effect);
                Assert.Equal(TerminalDeliveryStanding.None, storedWorker.Delivery);
                Assert.Equal(OwnClosureScope.None, storedWorker.ClosureScope);
                Assert.Null(storedWorker.Command);
                Assert.Null(storedWorker.OwnClosureBegan);
                Assert.Null(storedWorker.ClosureTarget);
                Assert.Null(storedWorker.Session);
                Assert.Null(page.Facts[5].Terminal);
                Assert.Equal(CommandFactKind.Lifecycle, page.Facts[6].Kind);
                Assert.Equal("participant-OP-exit", page.Facts[6].Lifecycle.Identity);
                Assert.Equal(BoundaryObservationKind.ProcessExitObserved, page.Facts[6].Lifecycle.Observation);
                Assert.Equal(322345679L, page.Facts[6].Lifecycle.Source.SourceTick);
                Assert.Null(page.Facts[6].Terminal);
                Assert.Equal(CommandFactKind.Lifecycle, page.Facts[7].Kind);
                Assert.Equal("participant-OP-absent", page.Facts[7].Lifecycle.Identity);
                Assert.Equal(BoundaryKind.RuntimeHost, page.Facts[7].Lifecycle.Boundary);
                Assert.Equal(BoundaryObservationKind.ProcessNotPresent, page.Facts[7].Lifecycle.Observation);
                Assert.Equal(7731, page.Facts[7].Lifecycle.Participant.Pid);
                Assert.Null(page.Facts[7].Lifecycle.Source);
                Assert.Null(page.Facts[7].Terminal);
                Assert.Equal(CommandFactKind.Finalized, page.Facts[8].Kind);
                Assert.Equal("final-OP", page.Facts[8].Finalized.Identity);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        private static void RefusesAfterClosure(RecordCourseArrangement arrangement, IRecordWork work,
            LifecycleFact forged, TerminalProposal terminal, long commandsBytes)
        {
            FactWriteAnswer refused = work.RecordRecoveredLifecycle(forged, terminal, arrangement.Cut(),
                CancellationToken.None);
            Assert.Equal(FactWriteStatus.Refused, refused.Status);
            Assert.Equal(RecordFault.Closed, refused.Fault);
            Assert.Equal(commandsBytes, new FileInfo(arrangement.CommandsPath).Length);
        }

        [Fact]
        public void Finalize_BindsTheAcceptedEvidencePrefixAndSealsEveryLaterEvidenceAppend()
        {
            using (var arrangement = new RecordCourseArrangement("finalize"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordWork work, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AR"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admission = arrangement.Admission("adm-160", 1L, "#user");
                Assert.Equal(FactWriteStatus.Committed, commands.Admit(admission, arrangement.Cut(),
                    CancellationToken.None).Write.Status);
                var elected = new TerminalProposal(TerminalOutcome.Succeeded, 1L, arrangement.Observed(202345670L),
                    new TerminalBasis(BasisKind.Command, "adm-160"));
                Assert.Equal(FactWriteStatus.Committed, commands.RecordResult(admission.Reference, null,
                    arrangement.Succeeded("provider-ok"), ContinuationKind.Continue, 0, elected, arrangement.Cut(),
                    CancellationToken.None).Write.Status);
                FactWriteAnswer sampled = capture.RecordSample(arrangement.Sample("tick-AR", 19.5),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, sampled.Status);
                FactWriteAnswer sealedCapture = capture.CloseCapture(arrangement.Closure("capture-AR",
                    ImmutableArray.Create(new string[0]), ImmutableArray.Create(new string[0]),
                    ImmutableArray.Create(new string[0])), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, sealedCapture.Status);
                Assert.Equal(FactWriteStatus.Committed, commands.CloseRecording(new RecordingClosure("closure-AR",
                    new TerminalBasis(BasisKind.Command, "adm-160"), arrangement.Observed(202345680L)),
                    arrangement.Cut(), CancellationToken.None).Status);

                long beforeFinalizing = new FileInfo(arrangement.CommandsPath).Length;
                Assert.Equal(RecordFault.Invalid, work.Finalize(null, arrangement.Cut(),
                    CancellationToken.None).Fault);
                FactWriteAnswer foreignBasis = work.Finalize(arrangement.Finalized("final-AR",
                    new TerminalBasis(BasisKind.Lifecycle, "life-AR"), sealedCapture.Prefix,
                    EvidenceCompleteness.Degraded), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, foreignBasis.Status);
                Assert.Equal(RecordFault.ForeignBinding, foreignBasis.Fault);
                FactWriteAnswer wrongBoundary = work.Finalize(arrangement.Finalized("final-AR",
                    new TerminalBasis(BasisKind.Command, "adm-160"), sampled.Prefix,
                    EvidenceCompleteness.Degraded), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, wrongBoundary.Status);
                Assert.Equal(RecordFault.ForeignBinding, wrongBoundary.Fault);
                Assert.Equal(beforeFinalizing, new FileInfo(arrangement.CommandsPath).Length);

                FinalizedFact finalized = arrangement.Finalized("final-AR",
                    new TerminalBasis(BasisKind.Command, "adm-160"), sealedCapture.Prefix,
                    EvidenceCompleteness.Degraded);
                FactWriteAnswer settled = work.Finalize(finalized, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, settled.Status);
                Assert.Equal(RecordStream.Commands, settled.Prefix.Stream);
                Assert.Equal(5L, settled.Prefix.LastSequence);
                Assert.Equal(new FileInfo(arrangement.CommandsPath).Length, settled.Prefix.End);

                CommandWriteAnswer converged = commands.Admit(admission, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, converged.Write.Status);
                Assert.Equal(TerminalOutcome.Succeeded, converged.Terminal.Outcome);
                Assert.Equal("adm-160", converged.Terminal.Basis.FactId);

                long sealedEvidence = new FileInfo(arrangement.EvidencePath).Length;
                Assert.Equal(sealedCapture.Prefix.End, sealedEvidence);
                Assert.Equal(RecordFault.Closed, capture.RecordSample(arrangement.Sample("tick-AR-late", 20.5),
                    arrangement.Cut(), CancellationToken.None).Fault);
                //◆ Invariant:    Samples and gaps discriminate finalization's full seal from capture closure's narrower
                //◆               seal.
                Assert.Equal(RecordFault.Closed, capture.RecordGap(arrangement.Gap("gap-AR", GapKind.Missing,
                    "after finalization", null), arrangement.Cut(), CancellationToken.None).Fault);
                Assert.Equal(FactWriteStatus.Existing, capture.RecordSample(arrangement.Sample("tick-AR", 19.5),
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(sealedEvidence, new FileInfo(arrangement.EvidencePath).Length);

                Assert.Equal(FactWriteStatus.Existing, work.Finalize(finalized, arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, work.Finalize(arrangement.Finalized("final-AR",
                    new TerminalBasis(BasisKind.Command, "adm-160"), sealedCapture.Prefix,
                    EvidenceCompleteness.Owed), arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(RecordFault.Closed, work.Finalize(arrangement.Finalized("final-AR-second",
                    new TerminalBasis(BasisKind.Command, "adm-160"), sealedCapture.Prefix,
                    EvidenceCompleteness.Degraded), arrangement.Cut(), CancellationToken.None).Fault);
                Assert.Equal(settled.Prefix.End, new FileInfo(arrangement.CommandsPath).Length);

                RecordCloseAnswer retired = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed);
                Assert.True(retired.EvidenceClosed);

                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal("final-AR", sources.Finalized.Identity);
                Assert.Equal(EvidenceCompleteness.Degraded, sources.Finalized.Completeness);
                Assert.Equal(ObservedEffect.Observed, sources.Finalized.RemainingCleanup);
                Assert.Equal("adm-160", sources.Finalized.Terminal.FactId);
                Assert.Equal(BasisKind.Command, sources.Finalized.Terminal.Kind);
                Assert.Equal(sealedCapture.Prefix.ChainDigest, sources.Finalized.Evidence.ChainDigest);
                Assert.Equal(sealedCapture.Prefix.End, sources.Finalized.Evidence.End);
                Assert.Equal(5L, sources.FinalizedCommands.LastSequence);
                Assert.Equal(settled.Prefix.End, sources.FinalizedCommands.End);
                Assert.Equal(settled.Prefix.ChainDigest, sources.FinalizedCommands.ChainDigest);

                Assert.Equal(RecordReadStatus.Read, read.OpenCommands(arrangement.Root, sources.FinalizedCommands,
                    out ICommandFactReader reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(20, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Equal(5, page.Facts.Length);
                Assert.Equal(CommandFactKind.Finalized, page.Facts[4].Kind);
                Assert.Equal("final-AR", page.Facts[4].Finalized.Identity);
                Assert.Equal(EvidenceCompleteness.Degraded, page.Facts[4].Finalized.Completeness);
                Assert.Equal(sealedCapture.Prefix.SourceId, page.Facts[4].Finalized.Evidence.SourceId);
                Assert.Null(page.Facts[4].Terminal);
                Assert.Equal(RecordReadStatus.End, reader.ReadNext(20, arrangement.MaximumRowBytes,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        //◆ Invariant:    Local and configured publication remain separate facts across a tail append. A configured
        //◆               failure cannot erase the verified local report.
        [Fact]
        public void RecordPublication_KeepsVerifiedLocalReadinessApartFromAFailedConfiguredCopy()
        {
            using (var arrangement = new RecordCourseArrangement("publication"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordWork work, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AS"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admission = arrangement.Admission("adm-170", 1L, "#user");
                commands.Admit(admission, arrangement.Cut(), CancellationToken.None);
                var elected = new TerminalProposal(TerminalOutcome.Failed, 1L, arrangement.Observed(202345671L),
                    new TerminalBasis(BasisKind.Command, "adm-170"));
                commands.RecordResult(admission.Reference, null, arrangement.LocallyFailed("a refused setting"),
                    ContinuationKind.Stop, 1, elected, arrangement.Cut(), CancellationToken.None);
                FactWriteAnswer sampled = capture.RecordSample(arrangement.Sample("tick-AS", 31.0),
                    arrangement.Cut(), CancellationToken.None);
                FactWriteAnswer closedCapture = capture.CloseCapture(arrangement.Closure("capture-AS",
                    ImmutableArray.Create(new string[0]), ImmutableArray.Create(new string[0]),
                    ImmutableArray.Create(new string[0])), arrangement.Cut(), CancellationToken.None);
                FactWriteAnswer closedRecording = commands.CloseRecording(new RecordingClosure("closure-AS",
                    new TerminalBasis(BasisKind.Command, "adm-170"), arrangement.Observed(202345681L)),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, closedRecording.Status);

                FactWriteAnswer early = work.RecordPublication(arrangement.Publication("pub-early",
                    closedRecording.Prefix, closedCapture.Prefix, PublicationScope.Local,
                    PublicationStanding.Verified, null), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, early.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, early.Fault);

                FactWriteAnswer settled = work.Finalize(arrangement.Finalized("final-AS",
                    new TerminalBasis(BasisKind.Command, "adm-170"), closedCapture.Prefix,
                    EvidenceCompleteness.Complete), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, settled.Status);
                RecordPrefix boundary = settled.Prefix;

                FactWriteAnswer wrongExtent = work.RecordPublication(arrangement.Publication("pub-local",
                    closedRecording.Prefix, closedCapture.Prefix, PublicationScope.Local,
                    PublicationStanding.Verified, null), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, wrongExtent.Status);
                Assert.Equal(RecordFault.ForeignBinding, wrongExtent.Fault);

                PublicationFact local = arrangement.Publication("pub-local", boundary, closedCapture.Prefix,
                    PublicationScope.Local, PublicationStanding.Verified, null);
                Assert.Equal(FactWriteStatus.Committed, work.RecordPublication(local, arrangement.Cut(),
                    CancellationToken.None).Status);

                FactWriteAnswer configured = work.RecordPublication(arrangement.Publication("pub-configured",
                    boundary, closedCapture.Prefix, PublicationScope.Configured, PublicationStanding.Failed,
                    "the share rejected the copy"), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, configured.Status);
                Assert.Equal(7L, configured.Prefix.LastSequence);
                Assert.Equal(FactWriteStatus.Existing, work.RecordPublication(local, arrangement.Cut(),
                    CancellationToken.None).Status);

                long afterPublications = new FileInfo(arrangement.CommandsPath).Length;
                Assert.Equal(FactWriteStatus.Conflict, work.RecordPublication(arrangement.Publication("pub-local",
                    boundary, closedCapture.Prefix, PublicationScope.Local, PublicationStanding.Failed,
                    "a changed story"), arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(afterPublications, new FileInfo(arrangement.CommandsPath).Length);
                Assert.True(control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(7L, sources.Commands.LastSequence);
                Assert.Equal(5L, sources.FinalizedCommands.LastSequence);
                Assert.Equal(boundary.End, sources.FinalizedCommands.End);
                Assert.Equal(boundary.ChainDigest, sources.FinalizedCommands.ChainDigest);
                Assert.True(sources.Commands.End > sources.FinalizedCommands.End);
                Assert.Equal(EvidenceCompleteness.Complete, sources.Finalized.Completeness);

                Assert.Equal(RecordReadStatus.Read, read.OpenCommands(arrangement.Root, sources.Commands,
                    out ICommandFactReader reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(20, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(7, page.Facts.Length);
                Assert.Equal(CommandFactKind.Publication, page.Facts[5].Kind);
                Assert.Equal("pub-local", page.Facts[5].Publication.Identity);
                Assert.Equal(PublicationScope.Local, page.Facts[5].Publication.Scope);
                Assert.Equal(PublicationStanding.Verified, page.Facts[5].Publication.Standing);
                Assert.Null(page.Facts[5].Publication.Reason);
                Assert.Equal(boundary.ChainDigest, page.Facts[5].Publication.Commands.ChainDigest);
                Assert.Equal(CommandFactKind.Publication, page.Facts[6].Kind);
                Assert.Equal("pub-configured", page.Facts[6].Publication.Identity);
                Assert.Equal(PublicationScope.Configured, page.Facts[6].Publication.Scope);
                Assert.Equal(PublicationStanding.Failed, page.Facts[6].Publication.Standing);
                Assert.Equal("the share rejected the copy", page.Facts[6].Publication.Reason);
                Assert.Equal(PublicationStanding.Verified, page.Facts[5].Publication.Standing);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);

                //◆ Invariant:    A reopened finalized course publishes against the descriptors decoded from its own
                //◆               finalized row, and accepts an execution named in another ASCII case while
                //◆               persisting exactly the spelling supplied.
                arrangement.Course(out IRecordControl reopened, out IRecordCommands reopenedCommands,
                    out IRecordCapture reopenedCapture, out IRecordWork reopenedWork, out IRecordRead reopenedRead);
                Assert.Equal(RecordOpenStatus.Opened, reopened.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, reopenedWork.RecordPublication(
                    arrangement.Publication("pub-reopened", sources.FinalizedCommands, sources.Finalized.Evidence,
                        PublicationScope.Local, PublicationStanding.Verified, null), arrangement.Cut(),
                    CancellationToken.None).Status);

                string alias = arrangement.ExecutionId.ToUpperInvariant();
                Assert.NotEqual(arrangement.ExecutionId, alias);
                var aliased = new ExecutionBinding(arrangement.Root, alias, arrangement.Binding.ActivationId);
                Assert.Equal(FactWriteStatus.Committed, reopenedWork.RecordPublication(
                    arrangement.Publication("pub-aliased",
                        new RecordPrefix(aliased, RecordStream.Commands, sources.FinalizedCommands.SourceId,
                            sources.FinalizedCommands.End, sources.FinalizedCommands.LastSequence,
                            sources.FinalizedCommands.ChainDigest),
                        new RecordPrefix(aliased, RecordStream.Evidence, sources.Finalized.Evidence.SourceId,
                            sources.Finalized.Evidence.End, sources.Finalized.Evidence.LastSequence,
                            sources.Finalized.Evidence.ChainDigest),
                        PublicationScope.Local, PublicationStanding.Verified, null), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.True(reopened.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                SourceRead afterAlias = reopenedRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, afterAlias.Status);
                Assert.Equal(RecordReadStatus.Read, reopenedRead.OpenCommands(arrangement.Root,
                    afterAlias.Commands, out ICommandFactReader aliasReader, arrangement.Cut(),
                    CancellationToken.None));
                arrangement.Retain(aliasReader);
                CommandPage persisted = aliasReader.ReadNext(20, arrangement.MaximumRowBytes * 8,
                    arrangement.Cut(), CancellationToken.None);
                RecordedCommand aliasRow = persisted.Facts[8];
                Assert.Equal(CommandFactKind.Publication, aliasRow.Kind);
                Assert.Equal("pub-aliased", aliasRow.Publication.Identity);
                Assert.Equal(alias, aliasRow.Publication.Commands.Binding.ExecutionId);
                Assert.Equal(alias, aliasRow.Publication.Evidence.Binding.ExecutionId);
                Assert.Equal(arrangement.RootPath, aliasRow.Publication.Commands.Binding.Root.Identity);
                Assert.Equal(ReaderCloseStatus.Retired,
                    aliasReader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void Finalize_RefusesACompleteClaimOverAnEmptySourceAndStillFinalizesItHonestly()
        {
            using (var arrangement = new RecordCourseArrangement("finalize-empty"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordWork work, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AT"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admission = arrangement.Admission("adm-180", 1L, "#user");
                commands.Admit(admission, arrangement.Cut(), CancellationToken.None);
                var basis = new TerminalBasis(BasisKind.Command, "adm-180");

                FactWriteAnswer unterminated = work.Finalize(arrangement.Finalized("final-AT", basis, null,
                    EvidenceCompleteness.Owed), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, unterminated.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, unterminated.Fault);

                commands.RecordResult(admission.Reference, null, arrangement.Succeeded("provider-ok"),
                    ContinuationKind.Continue, 0,
                    new TerminalProposal(TerminalOutcome.Succeeded, 1L, arrangement.Observed(202345672L), basis),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordFault.PrerequisiteMissing, work.Finalize(arrangement.Finalized("final-AT", basis,
                    null, EvidenceCompleteness.Owed), arrangement.Cut(), CancellationToken.None).Fault);
                Assert.Equal(FactWriteStatus.Committed, commands.CloseRecording(new RecordingClosure("closure-AT",
                    basis, arrangement.Observed(202345682L)), arrangement.Cut(), CancellationToken.None).Status);

                long beforeFinalizing = new FileInfo(arrangement.CommandsPath).Length;
                FactWriteAnswer overclaimed = work.Finalize(arrangement.Finalized("final-AT", basis, null,
                    EvidenceCompleteness.Complete), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, overclaimed.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, overclaimed.Fault);
                Assert.False(File.Exists(arrangement.EvidencePath));
                Assert.Equal(beforeFinalizing, new FileInfo(arrangement.CommandsPath).Length);

                FactWriteAnswer settled = work.Finalize(arrangement.Finalized("final-AT", basis, null,
                    EvidenceCompleteness.Owed), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, settled.Status);
                Assert.Equal(5L, settled.Prefix.LastSequence);
                Assert.False(File.Exists(arrangement.EvidencePath));

                Assert.Equal(RecordFault.Closed, capture.RecordSample(arrangement.Sample("tick-AT", 12.0),
                    arrangement.Cut(), CancellationToken.None).Fault);
                Assert.False(File.Exists(arrangement.EvidencePath));

                Assert.Equal(FactWriteStatus.Committed, work.RecordPublication(arrangement.Publication("pub-AT",
                    settled.Prefix, null, PublicationScope.Local, PublicationStanding.Verified, null),
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, work.RecordPublication(arrangement.Publication("pub-AT-2",
                    settled.Prefix, new RecordPrefix(arrangement.Binding, RecordStream.Evidence, "invented", 48L, 0L,
                        settled.Prefix.ChainDigest), PublicationScope.Local, PublicationStanding.Verified, null),
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.True(control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(RecordFault.Missing, sources.Fault);
                Assert.Null(sources.Evidence);
                Assert.Equal("final-AT", sources.Finalized.Identity);
                Assert.Equal(EvidenceCompleteness.Owed, sources.Finalized.Completeness);
                Assert.Null(sources.Finalized.Evidence);
                Assert.Equal(5L, sources.FinalizedCommands.LastSequence);
                Assert.True(sources.Commands.End > sources.FinalizedCommands.End);
            }
        }

        //◆ Scope:        Exercise public exclusive recovery repair with real torn bytes. Contrast complete damage and
        //◆               foreign head binding, and check healthy continued writes.
        [Fact]
        public void Open_RepairsOnlyTheRecoveryCoursesOwnTornTailAndNeverCommittedDamage()
        {
            using (var arrangement = new RecordCourseArrangement("recovery-open"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AU"), arrangement.Cut(), CancellationToken.None);
                commands.Admit(arrangement.Admission("adm-190", 1L, "#one"), arrangement.Cut(),
                    CancellationToken.None);
                commands.Admit(arrangement.Admission("adm-191", 2L, "#two"), arrangement.Cut(),
                    CancellationToken.None);
                Assert.True(control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                byte[] healthy = File.ReadAllBytes(arrangement.CommandsPath);
                int[] starts = FrameStarts(healthy);
                Assert.Equal(4, starts.Length);
                long trustedEnd = starts[3];
                int torn = starts[3] + 9;
                var tornBytes = new byte[torn];
                Array.Copy(healthy, tornBytes, torn);
                File.WriteAllBytes(arrangement.CommandsPath, tornBytes);

                arrangement.Course(out IRecordControl live, out IRecordCommands liveCommands, out IRecordRead liveRead);
                RecordOpenAnswer refused = live.Open(arrangement.Binding, RecordOpenPurpose.Live, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Refused, refused.Status);
                Assert.Equal(RecordFault.IncompleteTail, refused.Fault);
                Assert.Equal((long)torn, new FileInfo(arrangement.CommandsPath).Length);

                arrangement.Course(out IRecordControl recovery, out IRecordCommands recoveryCommands,
                    out IRecordRead recoveryRead);
                RecordOpenAnswer repaired = recovery.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, repaired.Status);
                Assert.Equal(RecordFault.None, repaired.Fault);
                Assert.Equal(trustedEnd, repaired.Commands.End);
                Assert.Equal(2L, repaired.Commands.LastSequence);
                Assert.Equal("meaning-AU", repaired.Activation.MeaningDigest);
                Assert.Equal(trustedEnd, new FileInfo(arrangement.CommandsPath).Length);

                Assert.Equal(FactWriteStatus.Existing, recoveryCommands.Admit(arrangement.Admission("adm-190", 1L,
                    "#one"), arrangement.Cut(), CancellationToken.None).Write.Status);
                CommandWriteAnswer resumed = recoveryCommands.Admit(arrangement.Admission("adm-192", 3L, "#three"),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, resumed.Write.Status);
                Assert.Equal(3L, resumed.Write.Prefix.LastSequence);
                Assert.True(recovery.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                byte[] afterRepair = File.ReadAllBytes(arrangement.CommandsPath);
                Assert.True(afterRepair.Length > trustedEnd);
                for (int i = 0; i < trustedEnd; i++) Assert.Equal(healthy[i], afterRepair[i]);

                SourceRead sources = recoveryRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(3L, sources.Commands.LastSequence);
                Assert.Equal(RecordReadStatus.Read, recoveryRead.OpenCommands(arrangement.Root, sources.Commands,
                    out ICommandFactReader reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(20, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(3, page.Facts.Length);
                Assert.Equal("adm-190", page.Facts[1].Command.Admission.Reference.AdmissionId);
                Assert.Equal("adm-192", page.Facts[2].Command.Admission.Reference.AdmissionId);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);

                byte[] damaged = new byte[healthy.Length];
                Array.Copy(healthy, damaged, healthy.Length);
                int inside = starts[1] + 20;
                damaged[inside] = (byte)(damaged[inside] ^ 0x5A);
                File.WriteAllBytes(arrangement.CommandsPath, damaged);
                arrangement.Course(out IRecordControl overDamage, out IRecordCommands damageCommands,
                    out IRecordRead damageRead);
                RecordOpenAnswer corrupt = overDamage.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Refused, corrupt.Status);
                Assert.Equal(RecordFault.Corrupt, corrupt.Fault);
                Assert.Equal(healthy.Length, (int)new FileInfo(arrangement.CommandsPath).Length);

                File.WriteAllBytes(arrangement.CommandsPath, tornBytes);
                arrangement.Course(out IRecordControl foreign, out IRecordCommands foreignCommands,
                    out IRecordRead foreignRead);
                RecordOpenAnswer mismatched = foreign.Open(arrangement.ForeignActivationBinding(),
                    RecordOpenPurpose.Recovery, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Refused, mismatched.Status);
                Assert.Equal(RecordFault.ForeignBinding, mismatched.Fault);
                Assert.Equal((long)torn, new FileInfo(arrangement.CommandsPath).Length);
            }
        }

        //◆ Scope:        Reach the same repair on first actual Evidence use, independently of the Commands open.
        [Fact]
        public void RecordSample_RepairsATornEvidenceTailOnlyForTheRecoveryCourse()
        {
            using (var arrangement = new RecordCourseArrangement("recovery-evidence"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AV"), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, capture.RecordSample(arrangement.Sample("tick-AV1", 11.0),
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, capture.RecordSample(arrangement.Sample("tick-AV2", 22.0),
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.True(control.Close(arrangement.Cut(), CancellationToken.None).EvidenceClosed);

                byte[] healthy = File.ReadAllBytes(arrangement.EvidencePath);
                int[] starts = FrameStarts(healthy);
                Assert.Equal(3, starts.Length);
                long trustedEnd = starts[2];
                int torn = starts[2] + 9;
                var tornBytes = new byte[torn];
                Array.Copy(healthy, tornBytes, torn);
                File.WriteAllBytes(arrangement.EvidencePath, tornBytes);

                arrangement.Course(out IRecordControl live, out IRecordCommands liveCommands,
                    out IRecordCapture liveCapture, out IRecordRead liveRead);
                Assert.Equal(RecordOpenStatus.Opened, live.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                FactWriteAnswer refused = liveCapture.RecordSample(arrangement.Sample("tick-AV3", 33.0),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, refused.Status);
                Assert.Equal(RecordFault.IncompleteTail, refused.Fault);
                Assert.Equal((long)torn, new FileInfo(arrangement.EvidencePath).Length);
                Assert.Equal(FactWriteStatus.Committed, liveCommands.Admit(arrangement.Admission("adm-200", 1L,
                    "#live"), arrangement.Cut(), CancellationToken.None).Write.Status);
                Assert.True(live.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                arrangement.Course(out IRecordControl recovery, out IRecordCommands recoveryCommands,
                    out IRecordCapture recoveryCapture, out IRecordRead recoveryRead);
                Assert.Equal(RecordOpenStatus.Opened, recovery.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None).Status);
                FactWriteAnswer appended = recoveryCapture.RecordSample(arrangement.Sample("tick-AV3", 33.0),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, appended.Status);
                Assert.Equal(2L, appended.Prefix.LastSequence);
                Assert.Equal(FactWriteStatus.Existing, recoveryCapture.RecordSample(
                    arrangement.Sample("tick-AV1", 11.0), arrangement.Cut(), CancellationToken.None).Status);
                Assert.True(recovery.Close(arrangement.Cut(), CancellationToken.None).EvidenceClosed);

                byte[] afterRepair = File.ReadAllBytes(arrangement.EvidencePath);
                for (int i = 0; i < trustedEnd; i++) Assert.Equal(healthy[i], afterRepair[i]);

                SourceRead sources = recoveryRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(2L, sources.Evidence.LastSequence);
                Assert.Equal(RecordReadStatus.Read, recoveryRead.OpenEvidence(arrangement.Root, sources.Evidence,
                    out IEvidenceFactReader evidenceReader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(evidenceReader);
                EvidencePage page = evidenceReader.ReadNext(10, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(2, page.Facts.Length);
                Assert.Equal("tick-AV1", page.Facts[0].ResourceSample.TickId);
                Assert.Equal("tick-AV3", page.Facts[1].ResourceSample.TickId);
                Assert.Equal(ReaderCloseStatus.Retired,
                    evidenceReader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        //◆ Scope:        Acquire a departed writer's existing Evidence for a recovery course: drop its proven torn
        //◆               tail, append nothing of this operation's own, and keep the accepted rows and later writes
        //◆               exact on the repaired stream.
        [Fact]
        public void EstablishExistingEvidence_DropsTheProvenTornTailAndAppendsNothing_LeavingTheAcceptedRowsExact()
        {
            using (var arrangement = new RecordCourseArrangement("existing-evidence-torn"))
            {
                MonotonicCut cut = arrangement.Cut();
                CancellationToken token = CancellationToken.None;
                arrangement.Course(out IRecordControl live, out IRecordCommands liveCommands,
                    out IRecordCapture liveCapture, out IRecordRead liveRead);
                Assert.Equal(RecordOpenStatus.Opened,
                    live.Open(arrangement.Binding, RecordOpenPurpose.Live, cut, token).Status);
                Assert.Equal(FactWriteStatus.Committed,
                    liveCommands.Activate(arrangement.Activation("meaning-XE"), cut, token).Status);
                Assert.Equal(FactWriteStatus.Committed,
                    liveCapture.RecordSample(arrangement.Sample("tick-XE1", 11.0), cut, token).Status);
                Assert.Equal(FactWriteStatus.Committed,
                    liveCapture.RecordSample(arrangement.Sample("tick-XE2", 22.0), cut, token).Status);
                Assert.True(live.Close(cut, token).EvidenceClosed);

                byte[] healthy = File.ReadAllBytes(arrangement.EvidencePath);
                int[] starts = FrameStarts(healthy);
                Assert.Equal(3, starts.Length);
                long trustedEnd = starts[2];
                var tornBytes = new byte[starts[2] + 9];
                Array.Copy(healthy, tornBytes, tornBytes.Length);
                File.WriteAllBytes(arrangement.EvidencePath, tornBytes);

                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl recovery,
                    out IRecordCommands recoveryCommands, out IRecordCapture recoveryCapture,
                    out IRecordWork recoveryWork, out IRecordRead recoveryRead);
                Assert.Equal(RecordOpenStatus.Opened,
                    recovery.Open(arrangement.Binding, RecordOpenPurpose.Recovery, cut, token).Status);

                Assert.Equal(RecordOpenStatus.Opened,
                    recoveryWork.EstablishExistingEvidence(cut, token, out RecordFault acquired));

                Assert.Equal(RecordFault.None, acquired);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Read the port's own Evidence append count beside the file length.
                //◇   Because:    A length equal to the trusted end is also what a head append to an empty stream
                //◇               would leave; only the count excludes a write by this operation.
                Assert.Equal(0, ports.EvidenceAppends);
                Assert.Equal(trustedEnd, new FileInfo(arrangement.EvidencePath).Length);
                byte[] repaired = ObservedBytes(arrangement.EvidencePath);
                for (int i = 0; i < trustedEnd; i++) Assert.Equal(healthy[i], repaired[i]);

                FactWriteAnswer extended = recoveryCapture.RecordSample(arrangement.Sample("tick-XE3", 33.0), cut,
                    token);
                Assert.Equal(FactWriteStatus.Committed, extended.Status);
                Assert.Equal(2L, extended.Prefix.LastSequence);
                Assert.Equal(1, ports.EvidenceAppends);
                //◆ BoundInference:
                //◆   From:       Existing for a row written before the tear.
                //◆   Warrants:   The acquisition folded the authenticated prefix's accepted keys, so no accepted
                //◆               observation can be authored a second time.
                Assert.Equal(FactWriteStatus.Existing, recoveryCapture.RecordSample(
                    arrangement.Sample("tick-XE1", 11.0), cut, token).Status);
                Assert.True(recovery.Close(cut, token).EvidenceClosed);

                SourceRead sources = recoveryRead.ReadSources(arrangement.Root, arrangement.Binding, cut, token);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(2L, sources.Evidence.LastSequence);
                Assert.Equal(RecordReadStatus.Read, recoveryRead.OpenEvidence(arrangement.Root, sources.Evidence,
                    out IEvidenceFactReader rows, out _, out _, cut, token));
                arrangement.Retain(rows);
                EvidencePage page = rows.ReadNext(10, arrangement.MaximumRowBytes * 8, cut, token);
                Assert.Equal(2, page.Facts.Length);
                Assert.Equal("tick-XE1", page.Facts[0].ResourceSample.TickId);
                Assert.Equal("tick-XE3", page.Facts[1].ResourceSample.TickId);
                Assert.Equal(ReaderCloseStatus.Retired, rows.Close(cut, token).Status);
            }
        }

        //◆ Scope:        Refuse a missing Evidence file, and refuse a zero-length one on the single read that
        //◆               finds no head, creating nothing and releasing the handle this course was handed.
        [Fact]
        public void EstablishExistingEvidence_CreatesNothingWhenAbsent_AndRefusesAZeroLengthStreamAsDamage()
        {
            using (var arrangement = new RecordCourseArrangement("existing-evidence-absent"))
            {
                MonotonicCut cut = arrangement.Cut();
                CancellationToken token = CancellationToken.None;
                arrangement.Course(out IRecordControl live, out IRecordCommands liveCommands,
                    out IRecordRead liveRead);
                Assert.Equal(RecordOpenStatus.Opened,
                    live.Open(arrangement.Binding, RecordOpenPurpose.Live, cut, token).Status);
                Assert.Equal(FactWriteStatus.Committed,
                    liveCommands.Activate(arrangement.Activation("meaning-XA"), cut, token).Status);
                Assert.True(live.Close(cut, token).CommandsClosed);
                Assert.False(File.Exists(arrangement.EvidencePath));

                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl absent, out IRecordCommands absentCommands,
                    out IRecordCapture absentCapture, out IRecordWork absentWork, out IRecordRead absentRead);
                Assert.Equal(RecordOpenStatus.Opened,
                    absent.Open(arrangement.Binding, RecordOpenPurpose.Recovery, cut, token).Status);

                Assert.Equal(RecordOpenStatus.Unavailable,
                    absentWork.EstablishExistingEvidence(cut, token, out RecordFault missing));

                Assert.Equal(RecordFault.Missing, missing);
                Assert.False(File.Exists(arrangement.EvidencePath));
                Assert.Equal(0, ports.EvidenceAppends);
                Assert.Empty(ports.EvidenceReads);
                Assert.True(absent.Close(cut, token).CommandsClosed);

                File.WriteAllBytes(arrangement.EvidencePath, new byte[0]);
                var emptyPorts = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(emptyPorts, out IRecordControl empty,
                    out IRecordCommands emptyCommands, out IRecordCapture emptyCapture, out IRecordWork emptyWork,
                    out IRecordRead emptyRead);
                Assert.Equal(RecordOpenStatus.Opened,
                    empty.Open(arrangement.Binding, RecordOpenPurpose.Recovery, cut, token).Status);
                emptyPorts.ForgetReads();

                Assert.Equal(RecordOpenStatus.Refused,
                    emptyWork.EstablishExistingEvidence(cut, token, out RecordFault zeroLength));

                //◆ BoundInference:
                //◆   From:       Corrupt with one Evidence read, no append and no flush.
                //◆   Warrants:   The walk read the stream, found no authenticated head and refused. An empty stream
                //◆               carries the same fault for this writer as it does for any reader of it.
                Assert.Equal(RecordFault.Corrupt, zeroLength);
                Assert.Single(emptyPorts.EvidenceReads);
                Assert.Equal(0L, emptyPorts.EvidenceReads[0].Offset);
                Assert.Equal(0, emptyPorts.EvidenceReads[0].Returned);
                Assert.Equal(0, emptyPorts.EvidenceAppends);
                Assert.Equal(0, emptyPorts.EvidenceFlushes);
                Assert.Equal(0L, new FileInfo(arrangement.EvidencePath).Length);
                Released(arrangement, 0L);
                Assert.True(empty.Close(cut, token).CommandsClosed);
            }
        }

        //◆ Scope:        Answer a held Evidence writer from the course's own accepted state, and refuse an unknown
        //◆               append end or an owed flush even while that writer is held.
        [Fact]
        public void EstablishExistingEvidence_AnswersTheHeldWriterWithoutFileWork_AndRefusesAnUnknownEndOrOwedFlush()
        {
            using (var arrangement = new RecordCourseArrangement("existing-evidence-held"))
            {
                MonotonicCut cut = arrangement.Cut();
                CancellationToken token = CancellationToken.None;
                arrangement.Course(out IRecordControl live, out IRecordCommands liveCommands,
                    out IRecordCapture liveCapture, out IRecordRead liveRead);
                Assert.Equal(RecordOpenStatus.Opened,
                    live.Open(arrangement.Binding, RecordOpenPurpose.Live, cut, token).Status);
                Assert.Equal(FactWriteStatus.Committed,
                    liveCommands.Activate(arrangement.Activation("meaning-XH"), cut, token).Status);
                Assert.Equal(FactWriteStatus.Committed,
                    liveCapture.RecordSample(arrangement.Sample("tick-XH1", 11.0), cut, token).Status);
                Assert.True(live.Close(cut, token).EvidenceClosed);
                long authored = new FileInfo(arrangement.EvidencePath).Length;

                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl held, out IRecordCommands heldCommands,
                    out IRecordCapture heldCapture, out IRecordWork heldWork, out IRecordRead heldRead);
                Assert.Equal(RecordOpenStatus.Opened,
                    held.Open(arrangement.Binding, RecordOpenPurpose.Recovery, cut, token).Status);
                Assert.Equal(RecordOpenStatus.Opened,
                    heldWork.EstablishExistingEvidence(cut, token, out RecordFault first));
                Assert.Equal(RecordFault.None, first);
                int readsAfterAcquisition = ports.EvidenceReads.Count;
                Assert.True(readsAfterAcquisition > 0);
                ports.ForgetReads();

                Assert.Equal(RecordOpenStatus.Opened,
                    heldWork.EstablishExistingEvidence(cut, token, out RecordFault again));

                Assert.Equal(RecordFault.None, again);
                Assert.Empty(ports.EvidenceReads);
                Assert.Equal(0, ports.EvidenceAppends);
                Assert.Equal(authored, new FileInfo(arrangement.EvidencePath).Length);
                //◆ BoundInference:
                //◆   From:       A sharing violation on an exclusive reopen.
                //◆   Warrants:   The course still holds the one Evidence writer it acquired. The second answer
                //◆               neither reopened nor released it.
                IOException exclusive = Assert.Throws<IOException>(() =>
                {
                    using (File.Open(arrangement.EvidencePath, FileMode.Open, FileAccess.ReadWrite,
                        FileShare.None)) { }
                });
                Assert.Equal(32, exclusive.HResult & 0xffff);
                FactWriteAnswer continued = heldCapture.RecordSample(arrangement.Sample("tick-XH2", 22.0), cut,
                    token);
                Assert.Equal(FactWriteStatus.Committed, continued.Status);
                Assert.Equal(2L, continued.Prefix.LastSequence);
                Assert.Equal(1, ports.EvidenceAppends);

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Submit a row larger than the writer buffer against a locked append range.
                //◇   Because:    A buffered small write can succeed and leave only its flush uncertain.
                GapFact blocked = arrangement.Gap("gap-XH", GapKind.Unknown, new string('x', 16384), null);
                using (arrangement.HoldAppendRange(RecordStream.Evidence, continued.Prefix.End,
                    arrangement.MaximumRowBytes))
                {
                    FactWriteAnswer lost = heldCapture.RecordGap(blocked, cut, token);
                    Assert.Equal(FactWriteStatus.Uncertain, lost.Status);
                    Assert.Equal(RecordFault.IoFailure, lost.Fault);
                    Assert.Equal(RecordOpenStatus.Unavailable,
                        heldWork.EstablishExistingEvidence(cut, token, out RecordFault unknownEnd));
                    Assert.Equal(RecordFault.Unestablished, unknownEnd);
                }
                Assert.True(held.Close(cut, token).EvidenceClosed);

                var flushPorts = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(flushPorts, out IRecordControl owed,
                    out IRecordCommands owedCommands, out IRecordCapture owedCapture, out IRecordWork owedWork,
                    out IRecordRead owedRead);
                Assert.Equal(RecordOpenStatus.Opened,
                    owed.Open(arrangement.Binding, RecordOpenPurpose.Recovery, cut, token).Status);
                flushPorts.FaultNextEvidenceFlush();
                Assert.Equal(FactWriteStatus.Uncertain,
                    owedCapture.RecordSample(arrangement.Sample("tick-XH3", 33.0), cut, token).Status);

                Assert.Equal(RecordOpenStatus.Unavailable,
                    owedWork.EstablishExistingEvidence(cut, token, out RecordFault owedFlush));

                Assert.Equal(RecordFault.Unestablished, owedFlush);
                Assert.True(owed.Close(cut, token).EvidenceClosed);
            }
        }

        //◆ Scope:        Refuse every existing Evidence state this operation cannot authenticate or is not
        //◆               authorized for, leaving the physical bytes and the writer exclusion as they were.
        [Fact]
        public void EstablishExistingEvidence_RefusesAnUnauthenticatedForeignOrDamagedStream_AndReleasesTheHandle()
        {
            using (var arrangement = new RecordCourseArrangement("existing-evidence-refused"))
            {
                MonotonicCut cut = arrangement.Cut();
                CancellationToken token = CancellationToken.None;
                arrangement.Course(out IRecordControl live, out IRecordCommands liveCommands,
                    out IRecordCapture liveCapture, out IRecordRead liveRead);
                Assert.Equal(RecordOpenStatus.Opened,
                    live.Open(arrangement.Binding, RecordOpenPurpose.Live, cut, token).Status);
                Assert.Equal(FactWriteStatus.Committed,
                    liveCommands.Activate(arrangement.Activation("meaning-XR"), cut, token).Status);
                Assert.Equal(FactWriteStatus.Committed,
                    liveCapture.RecordSample(arrangement.Sample("tick-XR1", 11.0), cut, token).Status);
                Assert.Equal(FactWriteStatus.Committed,
                    liveCapture.RecordSample(arrangement.Sample("tick-XR2", 22.0), cut, token).Status);
                Assert.True(live.Close(cut, token).EvidenceClosed);
                byte[] healthy = File.ReadAllBytes(arrangement.EvidencePath);
                int[] starts = FrameStarts(healthy);

                var tornTail = new byte[starts[2] + 9];
                Array.Copy(healthy, tornTail, tornTail.Length);
                File.WriteAllBytes(arrangement.EvidencePath, tornTail);
                Refused(arrangement, RecordOpenPurpose.Live, RecordOpenStatus.Refused,
                    RecordFault.PrerequisiteMissing, tornTail);

                var tornHead = new byte[9];
                Array.Copy(healthy, tornHead, tornHead.Length);
                File.WriteAllBytes(arrangement.EvidencePath, tornHead);
                Refused(arrangement, RecordOpenPurpose.Recovery, RecordOpenStatus.Refused,
                    RecordFault.IncompleteTail, tornHead);

                var damaged = (byte[])healthy.Clone();
                int inside = starts[1] + 20;
                damaged[inside] = (byte)(damaged[inside] ^ 0x5A);
                File.WriteAllBytes(arrangement.EvidencePath, damaged);
                Refused(arrangement, RecordOpenPurpose.Recovery, RecordOpenStatus.Refused, RecordFault.Corrupt,
                    damaged);

                //◆ BoundInference:
                //◆   From:       A valid own Commands open followed by a refused foreign Evidence head.
                //◆   Warrants:   The identity refusal came from the Evidence stream's own authenticated head. A
                //◆               foreign binding supplied to Open would have been refused at the Commands guard
                //◆               instead, establishing nothing about Evidence.
                File.WriteAllBytes(arrangement.EvidencePath, ForeignEvidence(arrangement, cut, token));
                byte[] foreign = File.ReadAllBytes(arrangement.EvidencePath);
                Refused(arrangement, RecordOpenPurpose.Recovery, RecordOpenStatus.Refused,
                    RecordFault.ForeignBinding, foreign);

                File.WriteAllBytes(arrangement.EvidencePath, healthy);
                arrangement.Course(out IRecordControl lapsed, out IRecordCommands lapsedCommands,
                    out IRecordCapture lapsedCapture, out IRecordWork lapsedWork, out IRecordRead lapsedRead);
                Assert.Equal(RecordOpenStatus.Opened,
                    lapsed.Open(arrangement.Binding, RecordOpenPurpose.Recovery, cut, token).Status);
                Assert.Equal(RecordOpenStatus.Expired,
                    lapsedWork.EstablishExistingEvidence(arrangement.Lapsed(), token, out RecordFault expired));
                Assert.Equal(RecordFault.None, expired);
                Assert.True(lapsed.Close(cut, token).CommandsClosed);
                Assert.Equal(healthy.Length, File.ReadAllBytes(arrangement.EvidencePath).Length);
                Released(arrangement, healthy.Length);
            }
        }

        //◆ Scope:        Read an empty Commands stream with no supplied binding: damage, not a created header and
        //◆               not a throw, and distinct from absence, a healthy head-only stream and a torn head.
        [Fact]
        public void DiscoverActivation_ReadsAnEmptyCommandsStreamAsDamage_AndKeepsAbsenceAndATornHeadDistinct()
        {
            using (var arrangement = new RecordCourseArrangement("read-empty-commands"))
            {
                MonotonicCut cut = arrangement.Cut();
                CancellationToken token = CancellationToken.None;
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Give the reading course the instrumented port and never open it.
                //◇   Because:    Every count this case reads then belongs to the read entries alone, so a zero
                //◇               append and flush count is the reader's own fact rather than an arithmetic result.
                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl unopened,
                    out IRecordCommands unopenedCommands, out IRecordCapture unopenedCapture,
                    out IRecordWork unopenedWork, out IRecordRead read);

                ActivationRead absent = read.DiscoverActivation(arrangement.Root, arrangement.ExecutionId, cut,
                    token);
                Assert.Equal(RecordReadStatus.Absent, absent.Status);
                Assert.Equal(RecordFault.Missing, absent.Fault);
                Assert.False(Directory.Exists(Path.GetDirectoryName(arrangement.CommandsPath)));

                Directory.CreateDirectory(Path.GetDirectoryName(arrangement.CommandsPath));
                File.WriteAllBytes(arrangement.CommandsPath, new byte[0]);

                ActivationRead empty = read.DiscoverActivation(arrangement.Root, arrangement.ExecutionId, cut,
                    token);

                Assert.Equal(RecordReadStatus.Unavailable, empty.Status);
                Assert.Equal(RecordFault.Corrupt, empty.Fault);
                Assert.Null(empty.Activation);
                Assert.Null(empty.Commands);
                Assert.Equal(0, ports.Appends);
                Assert.Equal(0, ports.Flushes);
                //◆ BoundInference:
                //◆   From:       An exclusive reopen of a still-empty Commands file after the read.
                //◆   Warrants:   The read released its handle and created no header, so a zero-byte stream stays
                //◆               exactly that for its own writer to finish.
                using (FileStream released = File.Open(arrangement.CommandsPath, FileMode.Open,
                    FileAccess.ReadWrite, FileShare.None))
                    Assert.Equal(0L, released.Length);

                //◆ BoundInference:
                //◆   From:       Opened over that same empty file, then NoActivation on the next read.
                //◆   Warrants:   An acquiring writer still gives a stream it observed empty its authenticated head.
                //◆               Only the writer does, and the reader that follows reads it.
                arrangement.Course(out IRecordControl live, out IRecordCommands liveCommands,
                    out IRecordRead liveRead);
                Assert.Equal(RecordOpenStatus.Opened,
                    live.Open(arrangement.Binding, RecordOpenPurpose.Live, cut, token).Status);
                Assert.True(live.Close(cut, token).CommandsClosed);
                byte[] headOnly = File.ReadAllBytes(arrangement.CommandsPath);
                Assert.True(headOnly.Length > 0);

                ActivationRead headRead = read.DiscoverActivation(arrangement.Root, arrangement.ExecutionId, cut,
                    token);
                Assert.Equal(RecordReadStatus.NoActivation, headRead.Status);
                Assert.Equal(RecordFault.None, headRead.Fault);
                Assert.Equal(0L, headRead.Commands.LastSequence);
                Assert.Equal(arrangement.ExecutionId, headRead.Commands.Binding.ExecutionId);

                File.WriteAllBytes(arrangement.CommandsPath, new byte[] { headOnly[0] });
                ActivationRead torn = read.DiscoverActivation(arrangement.Root, arrangement.ExecutionId, cut,
                    token);
                Assert.Equal(RecordReadStatus.Incomplete, torn.Status);
                Assert.Equal(RecordFault.IncompleteTail, torn.Fault);
                Assert.Equal(1L, new FileInfo(arrangement.CommandsPath).Length);
                Assert.Equal(0, ports.Appends);
                Assert.Equal(0, ports.Flushes);
            }
        }

        //◆ Scope:
        //◆   Covers:     The folder key Record gives valid and invalid execution IDs, and the folder its own writer
        //◆               creates for an uppercase ID.
        //◆   Excludes:   How a directory already on disk is displayed; the key names no observed folder.
        [Fact]
        public void ExecutionFolderKey_FoldsAValidIdToItsFolderName_AndGivesNoKeyForAnInvalidId()
        {
            using (var arrangement = new RecordCourseArrangement("folder-key"))
            {
                MonotonicCut cut = arrangement.Cut();
                CancellationToken token = CancellationToken.None;
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordRead read);

                Assert.Equal("exec-b.x_1", read.ExecutionFolderKey("Exec-B.X_1"));
                Assert.Equal("exec-b", read.ExecutionFolderKey("exec-b"));
                Assert.Equal(new string('z', 96), read.ExecutionFolderKey(new string('Z', 96)));
                string[] invalid =
                {
                    null, "", "Bad Id", ".exec", "exec.", "CON", "con.txt", "COM1", "exéc", "EXEC-K",
                    new string('a', 97),
                };
                foreach (string executionId in invalid)
                    Assert.True(read.ExecutionFolderKey(executionId) == null, "a key for " + executionId);
                Assert.False(Directory.Exists(Path.GetDirectoryName(arrangement.CommandsPath)));

                string upper = arrangement.ExecutionId.ToUpperInvariant();
                ExecutionBinding uppercase = new ExecutionBinding(arrangement.Root, upper,
                    arrangement.Binding.ActivationId);
                Assert.Equal(RecordOpenStatus.Opened,
                    control.Open(uppercase, RecordOpenPurpose.Live, cut, token).Status);
                Assert.True(control.Close(cut, token).CommandsClosed);
                //◆ Invariant:    Enumerated names keep the spelling on disk, so this compares the created folder's
                //◆               case, which a case-insensitive existence check cannot.
                string root = Path.GetDirectoryName(Path.GetDirectoryName(arrangement.CommandsPath));
                List<string> created = new List<string>();
                foreach (string folder in Directory.GetDirectories(root)) created.Add(Path.GetFileName(folder));
                Assert.Contains(read.ExecutionFolderKey(upper), created);
                Assert.DoesNotContain(upper, created);
            }
        }

        //◆ Scope:        Read an empty Evidence stream beside valid Commands as damage, keeping the accepted
        //◆               Commands prefix and writing nothing.
        [Fact]
        public void ReadSources_ReadsAnEmptyEvidenceStreamAsDamage_AndKeepsTheAcceptedCommandsPrefix()
        {
            using (var arrangement = new RecordCourseArrangement("read-empty-evidence"))
            {
                MonotonicCut cut = arrangement.Cut();
                CancellationToken token = CancellationToken.None;
                arrangement.Course(out IRecordControl live, out IRecordCommands liveCommands,
                    out IRecordRead liveRead);
                Assert.Equal(RecordOpenStatus.Opened,
                    live.Open(arrangement.Binding, RecordOpenPurpose.Live, cut, token).Status);
                Assert.Equal(FactWriteStatus.Committed,
                    liveCommands.Activate(arrangement.Activation("meaning-XV"), cut, token).Status);
                Assert.True(live.Close(cut, token).CommandsClosed);
                Assert.False(File.Exists(arrangement.EvidencePath));
                File.WriteAllBytes(arrangement.EvidencePath, new byte[0]);

                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl unopened,
                    out IRecordCommands unopenedCommands, out IRecordCapture unopenedCapture,
                    out IRecordWork unopenedWork, out IRecordRead read);

                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, cut, token);

                Assert.Equal(RecordReadStatus.Unavailable, sources.Status);
                Assert.Equal(RecordFault.Corrupt, sources.Fault);
                Assert.Null(sources.Evidence);
                Assert.NotNull(sources.Commands);
                Assert.Equal(1L, sources.Commands.LastSequence);
                Assert.Equal(0, ports.EvidenceAppends);
                Assert.Equal(0, ports.EvidenceFlushes);
                Assert.Equal(0L, new FileInfo(arrangement.EvidencePath).Length);
                Released(arrangement, 0L);
            }
        }

        //◆ Scope:        Keep both acquiring writers' head-creation failure answers and their healthy next try. An
        //◆               interrupted append leaves its stream empty; an unproved flush leaves behind the head its
        //◆               own retry authenticates, so only the first stream is untouched.
        [Fact]
        public void HeadCreation_KeepsItsInterruptedAndUnprovedAnswers_AndSucceedsOnTheHealthyRetry()
        {
            using (var arrangement = new RecordCourseArrangement("head-creation-failure"))
            {
                MonotonicCut cut = arrangement.Cut();
                CancellationToken token = CancellationToken.None;
                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl first, out IRecordCommands firstCommands,
                    out IRecordCapture firstCapture, out IRecordWork firstWork, out IRecordRead firstRead);
                Assert.Equal(RecordOpenStatus.Opened,
                    first.Open(arrangement.Binding, RecordOpenPurpose.Live, cut, token).Status);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Arm the expiry through a later accepted append on this same port.
                //◇   Because:    A head append is its own course's first submission, so the only way to interrupt
                //◇               one with the existing hook is to arm it while another course is still writing.
                ports.ExpireAfterNextAppend(RecordStream.Commands);
                Assert.Equal(FactWriteStatus.Committed,
                    firstCommands.Activate(arrangement.Activation("meaning-XH"), cut, token).Status);
                Assert.True(first.Close(cut, token).CommandsClosed);

                ExecutionBinding interruptedBinding = arrangement.SiblingBinding();
                string interruptedPath = Path.Combine(arrangement.RootPath, interruptedBinding.ExecutionId,
                    "commands.mrf");
                arrangement.InstrumentedCourse(ports, out IRecordControl interrupted,
                    out IRecordCommands interruptedCommands, out IRecordCapture interruptedCapture,
                    out IRecordWork interruptedWork, out IRecordRead interruptedRead);

                RecordOpenAnswer stopped = interrupted.Open(interruptedBinding, RecordOpenPurpose.Live, cut, token);

                Assert.Equal(RecordOpenStatus.Unavailable, stopped.Status);
                Assert.Equal(RecordFault.None, stopped.Fault);
                Assert.Null(stopped.Commands);
                Assert.Equal(0L, new FileInfo(interruptedPath).Length);
                using (FileStream released = File.Open(interruptedPath, FileMode.Open, FileAccess.ReadWrite,
                    FileShare.None))
                    Assert.Equal(0L, released.Length);
                arrangement.InstrumentedCourse(ports, out IRecordControl retried,
                    out IRecordCommands retriedCommands, out IRecordCapture retriedCapture,
                    out IRecordWork retriedWork, out IRecordRead retriedRead);
                Assert.Equal(RecordOpenStatus.Opened,
                    retried.Open(interruptedBinding, RecordOpenPurpose.Live, cut, token).Status);
                Assert.True(new FileInfo(interruptedPath).Length > 0);
                Assert.True(retried.Close(cut, token).CommandsClosed);

                ExecutionBinding unprovedBinding = arrangement.SiblingBinding();
                string unprovedPath = Path.Combine(arrangement.RootPath, unprovedBinding.ExecutionId,
                    "evidence.mrf");
                var unprovedPorts = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(unprovedPorts, out IRecordControl unproved,
                    out IRecordCommands unprovedCommands, out IRecordCapture unprovedCapture,
                    out IRecordWork unprovedWork, out IRecordRead unprovedRead);
                Assert.Equal(RecordOpenStatus.Opened,
                    unproved.Open(unprovedBinding, RecordOpenPurpose.Live, cut, token).Status);
                unprovedPorts.FaultNextEvidenceFlush();

                FactWriteAnswer owed = unprovedCapture.RecordSample(arrangement.Sample("tick-XH1", 11.0), cut,
                    token);

                Assert.Equal(FactWriteStatus.Unavailable, owed.Status);
                Assert.Equal(RecordFault.IoFailure, owed.Fault);
                Assert.Equal(1, unprovedPorts.EvidenceAppends);
                Assert.Equal(1, unprovedPorts.EvidenceFlushes);
                Assert.True(unproved.Close(cut, token).EvidenceClosed);

                //◆ BoundInference:
                //◆   From:       Committed on the next course over the same Evidence file.
                //◆   Warrants:   The refused creation left a stream its own retry can authenticate and extend. The
                //◆               head reached the file through the released handle, not through a second append.
                var retryPorts = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(retryPorts, out IRecordControl healthy,
                    out IRecordCommands healthyCommands, out IRecordCapture healthyCapture,
                    out IRecordWork healthyWork, out IRecordRead healthyRead);
                Assert.Equal(RecordOpenStatus.Opened,
                    healthy.Open(unprovedBinding, RecordOpenPurpose.Live, cut, token).Status);
                FactWriteAnswer committed = healthyCapture.RecordSample(arrangement.Sample("tick-XH2", 22.0), cut,
                    token);
                Assert.Equal(FactWriteStatus.Committed, committed.Status);
                Assert.Equal(1L, committed.Prefix.LastSequence);
                Assert.Equal(1, retryPorts.EvidenceAppends);
                Assert.True(File.Exists(unprovedPath));
            }
        }

        //◆ Scope:        Keep an existing-only walk's own elapsed standing when this operation's cut ends inside
        //◆               the native read, and leave the stream acquirable by its next healthy try.
        [Fact]
        public void EstablishExistingEvidence_KeepsAnElapsedWalksOwnStanding_AndAcquiresOnTheHealthyRetry()
        {
            using (var arrangement = new RecordCourseArrangement("existing-evidence-elapsed"))
            {
                MonotonicCut cut = arrangement.Cut();
                CancellationToken token = CancellationToken.None;
                byte[] healthy = AuthoredEvidence(arrangement, "meaning-XE1", cut, token);

                InterruptedWalk(arrangement, healthy, true, RecordOpenStatus.Expired);

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Pin the ordinary lazy create-mode answer for the same interrupted walk here.
                //◇   Because:    This case's subject is the existing-only disposition, so the create path's own
                //◇               answer must be seen to stay exactly as it is, on the identical stimulus.
                var createPorts = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(createPorts, out IRecordControl creating,
                    out IRecordCommands creatingCommands, out IRecordCapture creatingCapture,
                    out IRecordWork creatingWork, out IRecordRead creatingRead);
                Assert.Equal(RecordOpenStatus.Opened,
                    creating.Open(arrangement.Binding, RecordOpenPurpose.Live, cut, token).Status);
                createPorts.ExpireReadAt(RecordStream.Evidence, 0L);
                FactWriteAnswer lazy = creatingCapture.RecordSample(arrangement.Sample("tick-XE9", 99.0), cut,
                    token);
                Assert.Equal(FactWriteStatus.Unavailable, lazy.Status);
                Assert.Equal(RecordFault.None, lazy.Fault);
                Assert.Equal(0, createPorts.EvidenceAppends);
                Assert.Equal(healthy.Length, new FileInfo(arrangement.EvidencePath).Length);
                Assert.True(creating.Close(cut, token).EvidenceClosed);
            }
        }

        //◆ Scope:        Keep an existing-only walk's own cancelled standing when cancellation reaches the native
        //◆               read, and leave the stream acquirable by its next healthy try.
        [Fact]
        public void EstablishExistingEvidence_KeepsACancelledWalksOwnStanding_AndAcquiresOnTheHealthyRetry()
        {
            using (var arrangement = new RecordCourseArrangement("existing-evidence-cancelled"))
            {
                MonotonicCut cut = arrangement.Cut();
                CancellationToken token = CancellationToken.None;
                byte[] healthy = AuthoredEvidence(arrangement, "meaning-XC1", cut, token);

                InterruptedWalk(arrangement, healthy, false, RecordOpenStatus.Cancelled);
            }
        }

        //◆ Scope:        Author one accepted Evidence row through a live course and return the exact closed bytes.
        private static byte[] AuthoredEvidence(RecordCourseArrangement arrangement, string meaning,
            MonotonicCut cut, CancellationToken token)
        {
            arrangement.Course(out IRecordControl live, out IRecordCommands commands, out IRecordCapture capture,
                out IRecordRead read);
            Assert.Equal(RecordOpenStatus.Opened,
                live.Open(arrangement.Binding, RecordOpenPurpose.Live, cut, token).Status);
            Assert.Equal(FactWriteStatus.Committed,
                commands.Activate(arrangement.Activation(meaning), cut, token).Status);
            Assert.Equal(FactWriteStatus.Committed,
                capture.RecordSample(arrangement.Sample("tick-XW1", 11.0), cut, token).Status);
            Assert.True(live.Close(cut, token).EvidenceClosed);
            return File.ReadAllBytes(arrangement.EvidencePath);
        }

        //◆ Scope:        Interrupt one existing-only acquisition inside its first native Evidence read and
        //◆               establish the exact standing, the unchanged bytes, the released writer and the next try.
        private static void InterruptedWalk(RecordCourseArrangement arrangement, byte[] healthy, bool elapse,
            RecordOpenStatus expected)
        {
            MonotonicCut cut = arrangement.Cut();
            CancellationToken token = CancellationToken.None;
            var ports = new RecordFilePorts(arrangement.Clock);
            arrangement.InstrumentedCourse(ports, out IRecordControl control, out IRecordCommands commands,
                out IRecordCapture capture, out IRecordWork work, out IRecordRead read);
            Assert.Equal(RecordOpenStatus.Opened,
                control.Open(arrangement.Binding, RecordOpenPurpose.Recovery, cut, token).Status);
            //◆ Invariant:    Arm the fault after the Commands open, naming the Evidence stream and its head frame's
            //◆               own offset, so only this acquisition's walk can consume it.
            if (elapse) ports.ExpireReadAt(RecordStream.Evidence, 0L);
            else ports.CancelReadAt(RecordStream.Evidence, 0L);

            Assert.Equal(expected, work.EstablishExistingEvidence(cut, token, out RecordFault interrupted));

            Assert.Equal(RecordFault.None, interrupted);
            Assert.Equal(0, ports.EvidenceAppends);
            Assert.Equal(healthy.Length, new FileInfo(arrangement.EvidencePath).Length);
            Released(arrangement, healthy.Length);
            byte[] after = File.ReadAllBytes(arrangement.EvidencePath);
            for (int i = 0; i < healthy.Length; i++) Assert.Equal(healthy[i], after[i]);

            //◆ BoundInference:
            //◆   From:       Opened on the next ask by the same course, with the armed fault already spent.
            //◆   Warrants:   The interrupted acquisition installed nothing and kept no handle, so the identical
            //◆               existing stream remains acquirable and its accepted keys still converge.
            Assert.Equal(RecordOpenStatus.Opened,
                work.EstablishExistingEvidence(cut, token, out RecordFault retried));
            Assert.Equal(RecordFault.None, retried);
            Assert.Equal(FactWriteStatus.Existing,
                capture.RecordSample(arrangement.Sample("tick-XW1", 11.0), cut, token).Status);
            Assert.Equal(0, ports.EvidenceAppends);
            Assert.True(control.Close(cut, token).EvidenceClosed);
        }

        //◆ Scope:        Establish the existing-only writer open's own dispositions: an absent stream, an absent
        //◆               execution folder under a reachable origin, an unreachable origin, and create mode's
        //◆               preserved authority to make both.
        [Fact]
        public void RecordFilesOpen_SeparatesAnAbsentStreamFromAnUnreachableOrigin_AndOnlyCreatesInCreateMode()
        {
            using (var arrangement = new RecordCourseArrangement("existing-evidence-open"))
            {
                MonotonicCut cut = arrangement.Cut();
                CancellationToken token = CancellationToken.None;
                var files = new RecordFiles(arrangement.Clock);
                string folder = Path.GetDirectoryName(arrangement.EvidencePath);
                Assert.False(Directory.Exists(folder));

                //◆ Duty:
                //◆   Actor:      This case.
                //◆   Do:         Own every handle this port hands back directly. Release each one before any
                //◆               assertion that can fail, so a failed expectation cannot leave native custody with
                //◆               the arrangement and mask itself behind an unconfirmed cleanup.
                FileOpenAnswer noFolder = files.Open(arrangement.Binding, RecordStream.Evidence,
                    RecordOpenPurpose.Recovery, false, cut, token, out IRecordFile unopened);
                if (unopened != null) unopened.Close(cut, token);
                Assert.Equal(FileIoStanding.Failed, noFolder.Standing);
                Assert.Equal(RecordFault.Missing, noFolder.Fault);
                Assert.Null(unopened);
                Assert.False(Directory.Exists(folder));

                var unreachable = new ExecutionBinding(
                    new StorageRoot(Path.Combine(arrangement.RootPath, "no-such-origin")),
                    arrangement.ExecutionId, arrangement.Binding.ActivationId);
                FileOpenAnswer noOrigin = files.Open(unreachable, RecordStream.Evidence,
                    RecordOpenPurpose.Recovery, false, cut, token, out IRecordFile unreachableFile);
                if (unreachableFile != null) unreachableFile.Close(cut, token);
                Assert.Equal(FileIoStanding.Failed, noOrigin.Standing);
                Assert.Equal(RecordFault.Unestablished, noOrigin.Fault);
                Assert.Null(unreachableFile);
                Assert.False(Directory.Exists(unreachable.Root.Identity));

                FileOpenAnswer created = files.Open(arrangement.Binding, RecordStream.Commands,
                    RecordOpenPurpose.Live, true, cut, token, out IRecordFile commandsFile);
                ReaderCloseAnswer createdClose = commandsFile == null ? null : commandsFile.Close(cut, token);
                Assert.Equal(FileIoStanding.Completed, created.Standing);
                Assert.Equal(0L, created.Length);
                Assert.True(File.Exists(arrangement.CommandsPath));
                Assert.NotNull(createdClose);
                Assert.Equal(ReaderCloseStatus.Retired, createdClose.Status);

                FileOpenAnswer absentStream = files.Open(arrangement.Binding, RecordStream.Evidence,
                    RecordOpenPurpose.Recovery, false, cut, token, out IRecordFile stillAbsent);
                if (stillAbsent != null) stillAbsent.Close(cut, token);
                Assert.Equal(FileIoStanding.Failed, absentStream.Standing);
                Assert.Equal(RecordFault.Missing, absentStream.Fault);
                Assert.Null(stillAbsent);
                Assert.False(File.Exists(arrangement.EvidencePath));

                //◆ BoundInference:
                //◆   From:       A completed existing-only open of the zero-length Commands file.
                //◆   Warrants:   The port opens what is already there whatever its length. Refusing a stream with no
                //◆               authenticated head is the Record course's own judgement, not this open's.
                FileOpenAnswer existing = files.Open(arrangement.Binding, RecordStream.Commands,
                    RecordOpenPurpose.Recovery, false, cut, token, out IRecordFile reopened);
                ReaderCloseAnswer existingClose = reopened == null ? null : reopened.Close(cut, token);
                Assert.Equal(FileIoStanding.Completed, existing.Standing);
                Assert.Equal(RecordFault.None, existing.Fault);
                Assert.Equal(0L, existing.Length);
                Assert.NotNull(existingClose);
                Assert.Equal(ReaderCloseStatus.Retired, existingClose.Status);
            }
        }

        //◆ Scope:        Open one recovery course over the already-written Evidence bytes, ask once, and establish
        //◆               the exact standing, the unchanged bytes and the released writer.
        private static void Refused(RecordCourseArrangement arrangement, RecordOpenPurpose purpose,
            RecordOpenStatus expected, RecordFault expectedFault, byte[] before)
        {
            MonotonicCut cut = arrangement.Cut();
            CancellationToken token = CancellationToken.None;
            arrangement.Course(out IRecordControl control, out IRecordCommands commands,
                out IRecordCapture capture, out IRecordWork work, out IRecordRead read);
            Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, purpose, cut, token).Status);
            Assert.Equal(expected, work.EstablishExistingEvidence(cut, token, out RecordFault fault));
            Assert.Equal(expectedFault, fault);
            Assert.True(control.Close(cut, token).CommandsClosed);
            byte[] after = File.ReadAllBytes(arrangement.EvidencePath);
            Assert.Equal(before.Length, after.Length);
            for (int i = 0; i < before.Length; i++) Assert.Equal(before[i], after[i]);
            Released(arrangement, before.Length);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Read the physical bytes under a share that tolerates the course's own writer.
        //◇   Because:    The course still holds this file while the case observes it, and an ordinary read share
        //◇               would collide with that writer's access instead of reporting the bytes.
        private static byte[] ObservedBytes(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                var bytes = new byte[stream.Length];
                int at = 0;
                while (at < bytes.Length)
                {
                    int got = stream.Read(bytes, at, bytes.Length - at);
                    if (got == 0) break;
                    at += got;
                }
                Assert.Equal(bytes.Length, at);
                return bytes;
            }
        }

        //◆ BoundInference:
        //◆   From:       An exclusive reopen of the Evidence file.
        //◆   Warrants:   No writer handle from this course remains open on it. It establishes nothing about a close
        //◆               whose own native answer was never observed.
        private static void Released(RecordCourseArrangement arrangement, long expectedLength)
        {
            using (FileStream released = File.Open(arrangement.EvidencePath, FileMode.Open, FileAccess.ReadWrite,
                FileShare.None))
                Assert.Equal(expectedLength, released.Length);
        }

        //◆ Scope:        Author a second execution's real Evidence stream and return its exact bytes.
        private static byte[] ForeignEvidence(RecordCourseArrangement arrangement, MonotonicCut cut,
            CancellationToken token)
        {
            ExecutionBinding sibling = arrangement.SiblingBinding();
            arrangement.Course(out IRecordControl control, out IRecordCommands commands,
                out IRecordCapture capture, out IRecordRead read);
            Assert.Equal(RecordOpenStatus.Opened, control.Open(sibling, RecordOpenPurpose.Live, cut, token).Status);
            Assert.Equal(FactWriteStatus.Committed,
                capture.RecordSample(arrangement.Sample("tick-XF1", 44.0), cut, token).Status);
            Assert.True(control.Close(cut, token).EvidenceClosed);
            return File.ReadAllBytes(Path.Combine(arrangement.RootPath, sibling.ExecutionId, "evidence.mrf"));
        }

        //◆ Scope:        Round-trip original session diagnostics, including non-ASCII identity and cumulative observer
        //◆               scalars, on lazily acquired Evidence.
        [Fact]
        public void RecordSessionDiagnostics_EstablishesEvidenceLazilyAndRoundTripsNonAsciiIdentityAndExactSession()
        {
            using (var arrangement = new RecordCourseArrangement("session-diagnostics"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordRead read);
                RecordOpenAnswer opened = control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, opened.Status);
                Assert.Null(opened.Evidence);
                Assert.False(File.Exists(arrangement.EvidencePath));
                commands.Activate(arrangement.Activation("meaning-AW"), arrangement.Cut(), CancellationToken.None);

                const string Identity = "sesión-診断-1";
                UnassignedDiagnostics authored = arrangement.Unassigned(Identity, "consola: línea 日本語");
                FactWriteAnswer first = capture.RecordSessionDiagnostics(authored, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, first.Status);
                Assert.Equal(RecordStream.Evidence, first.Prefix.Stream);
                Assert.Equal(1L, first.Prefix.LastSequence);
                Assert.True(File.Exists(arrangement.EvidencePath));

                Assert.Equal(FactWriteStatus.Existing, capture.RecordSessionDiagnostics(
                    arrangement.Unassigned(Identity, "consola: línea 日本語"), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, capture.RecordSessionDiagnostics(
                    arrangement.Unassigned(Identity, "a different line"), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, capture.RecordSessionDiagnostics(
                    arrangement.Unassigned(Identity, "consola: línea 日本語", 58L, 3L, 1536L, true, 2),
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Null(capture.RecordSessionDiagnostics(null, arrangement.Cut(), CancellationToken.None)
                    .Prefix);

                RecordCloseAnswer retired = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.EvidenceClosed);

                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(1L, sources.Evidence.LastSequence);
                Assert.Equal(RecordReadStatus.Read, read.OpenEvidence(arrangement.Root, sources.Evidence,
                    out IEvidenceFactReader reader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                EvidencePage page = reader.ReadNext(10, arrangement.MaximumRowBytes, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Single(page.Facts);
                RecordedEvidence stored = page.Facts[0];
                Assert.Equal(EvidenceFactKind.SessionDiagnostics, stored.Kind);
                Assert.Equal(Identity, stored.SessionDiagnostics.Identity);
                Assert.Equal("consola: línea 日本語", stored.SessionDiagnostics.Diagnostics[0].Message);
                Assert.Equal("console", stored.SessionDiagnostics.Diagnostics[0].Kind);
                Assert.Equal(42, stored.SessionDiagnostics.Diagnostics[0].OmittedBytes);
                Assert.Equal(DiagnosticsCollection.Observed, stored.SessionDiagnostics.Collection);
                Assert.Equal("session-1", stored.SessionDiagnostics.Session.SessionId);
                Assert.Equal(3, stored.SessionDiagnostics.Session.Occurrence);
                Assert.Equal(82345671L, stored.SessionDiagnostics.Observed.SourceTick);
                Assert.Equal(57L, stored.SessionDiagnostics.Received);
                Assert.Equal(3L, stored.SessionDiagnostics.Dropped);
                Assert.Equal(1536L, stored.SessionDiagnostics.DroppedBytes);
                Assert.True(stored.SessionDiagnostics.CountsExact);
                Assert.Equal(2, stored.SessionDiagnostics.CallbacksActing);
                Assert.Null(stored.Gap);
                Assert.Null(stored.ResourceSample);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void EvidenceEndObservation_WitnessesAnUnknownNativeAppendEndUntilTheCourseCloses()
        {
            using (var arrangement = new RecordCourseArrangement("evidence-append-end"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands,
                    out IRecordCapture capture, out IRecordRead read);
                MonotonicCut cut = arrangement.Cut();
                CancellationToken token = CancellationToken.None;
                Assert.False(capture.IsEvidenceEndUnestablished());
                Assert.Equal(RecordOpenStatus.Opened,
                    control.Open(arrangement.Binding, RecordOpenPurpose.Live, cut, token).Status);
                Assert.Equal(FactWriteStatus.Committed,
                    commands.Activate(arrangement.Activation("active"), cut, token).Status);
                FactWriteAnswer sample = capture.RecordSample(arrangement.Sample("sample-before", 7.5), cut, token);
                Assert.Equal(FactWriteStatus.Committed, sample.Status);
                Assert.False(capture.IsEvidenceEndUnestablished());

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Submit a row larger than the writer buffer against a locked append range.
                //◇   Because:    A buffered small write can succeed and leave only its flush uncertain.
                GapFact gap = arrangement.Gap("gap-blocked", GapKind.Unknown, new string('x', 16384), null);
                using (arrangement.HoldAppendRange(RecordStream.Evidence, sample.Prefix.End,
                    arrangement.MaximumRowBytes))
                {
                    FactWriteAnswer lost = capture.RecordGap(gap, cut, token);
                    Assert.Equal(FactWriteStatus.Uncertain, lost.Status);
                    Assert.Equal(RecordFault.IoFailure, lost.Fault);
                    Assert.True(capture.IsEvidenceEndUnestablished());
                    Assert.Equal(FactWriteStatus.Committed,
                        commands.Admit(arrangement.Admission("admission-after", 1, "#value"), cut, token).Write.Status);
                }

                FactWriteAnswer stillUnavailable = capture.RecordGap(gap, cut, token);
                Assert.Equal(FactWriteStatus.Unavailable, stillUnavailable.Status);
                Assert.Equal(RecordFault.Unestablished, stillUnavailable.Fault);
                RecordCloseAnswer closed = control.Close(cut, token);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);
                Assert.False(capture.IsEvidenceEndUnestablished());
                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, cut, token);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(sample.Prefix.End, sources.Evidence.End);
                Assert.Equal(sample.Prefix.ChainDigest, sources.Evidence.ChainDigest);
                Assert.Equal(2L, sources.Commands.LastSequence);
            }
        }

        [Fact]
        public void EvidenceEndObservation_DoesNotTreatAnUnknownCommandsAppendAsAnEvidenceFailure()
        {
            using (var arrangement = new RecordCourseArrangement("commands-append-end"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands,
                    out IRecordCapture capture, out IRecordRead read);
                MonotonicCut cut = arrangement.Cut();
                CancellationToken token = CancellationToken.None;
                Assert.Equal(RecordOpenStatus.Opened,
                    control.Open(arrangement.Binding, RecordOpenPurpose.Live, cut, token).Status);
                FactWriteAnswer activation = commands.Activate(arrangement.Activation("active"), cut, token);
                Assert.Equal(FactWriteStatus.Committed, activation.Status);
                using (arrangement.HoldAppendRange(RecordStream.Commands, activation.Prefix.End,
                    arrangement.MaximumRowBytes))
                {
                    FactWriteAnswer lost = commands.Admit(
                        arrangement.Admission("command-blocked", 1, new string('x', 16384)), cut, token).Write;
                    Assert.Equal(FactWriteStatus.Uncertain, lost.Status);
                    Assert.Equal(RecordFault.IoFailure, lost.Fault);
                    Assert.False(capture.IsEvidenceEndUnestablished());
                    Assert.Equal(FactWriteStatus.Committed,
                        capture.RecordSample(arrangement.Sample("sample-after", 7.5), cut, token).Status);
                }
                RecordCloseAnswer closed = control.Close(cut, token);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);
                Assert.Equal(RecordReadStatus.Read, read.ReadSources(arrangement.Root, arrangement.Binding,
                    cut, token).Status);
            }
        }

        [Fact]
        public void CloseCapture_AcceptsTheOriginalGapAfterItsUncertainAppendIsReflushed()
        {
            using (var arrangement = new RecordCourseArrangement("capture-gap-uncertain"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl control, out IRecordCommands commands,
                    out IRecordCapture capture, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                try
                {
                    Assert.Equal(FactWriteStatus.Committed, commands.Activate(arrangement.Activation("gap-activation"),
                        arrangement.Cut(), CancellationToken.None).Status);
                    Assert.Equal(FactWriteStatus.Committed, capture.RecordSample(arrangement.Sample("gap-sample", 7.5),
                        arrangement.Cut(), CancellationToken.None).Status);
                    int before = ports.EvidenceAppends;
                    GapFact gap = arrangement.Gap("gap-original", GapKind.Unknown, "sample unavailable", null);
                    ports.FaultNextEvidenceFlush();

                    Assert.Equal(FactWriteStatus.Uncertain, capture.RecordGap(gap, arrangement.Cut(),
                        CancellationToken.None).Status);
                    Assert.Equal(0, ports.EvidenceFlushFaultsOwed);
                    Assert.Equal(before + 1, ports.EvidenceAppends);
                    Assert.False(capture.IsEvidenceEndUnestablished());
                    Assert.Equal(FactWriteStatus.Existing, capture.RecordGap(gap, arrangement.Cut(),
                        CancellationToken.None).Status);
                    Assert.Equal(before + 1, ports.EvidenceAppends);
                    CaptureClosure closure = arrangement.Closure("capture-gap", ImmutableArray<string>.Empty,
                        ImmutableArray<string>.Empty, ImmutableArray.Create(gap.Identity));
                    Assert.Equal(FactWriteStatus.Committed, capture.CloseCapture(closure, arrangement.Cut(),
                        CancellationToken.None).Status);
                }
                finally
                {
                    control.Close(arrangement.Cut(), CancellationToken.None);
                }
            }
        }

        //◆ Scope:        Inject an unproved diagnostics flush at the file port. Check exact retry and preserved
        //◆               coverage without another append.
        [Fact]
        public void RecordSessionDiagnostics_KeepsTheOriginalBatchWhenItsReplyIsUnknownAndRetried()
        {
            using (var arrangement = new RecordCourseArrangement("session-diagnostics-uncertain"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl control, out IRecordCommands commands,
                    out IRecordCapture capture, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AX"), arrangement.Cut(), CancellationToken.None);
                //◆ Invariant:    Establish the Evidence head before refusing the diagnostics flush.
                Assert.Equal(FactWriteStatus.Committed, capture.RecordSample(arrangement.Sample("tick-AX", 7.5),
                    arrangement.Cut(), CancellationToken.None).Status);
                int appendsBefore = ports.EvidenceAppends;

                ports.FaultNextEvidenceFlush();
                UnassignedDiagnostics batch = arrangement.Unassigned("diag-unknown", "an unacknowledged line");
                FactWriteAnswer uncertain = capture.RecordSessionDiagnostics(batch, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Uncertain, uncertain.Status);
                Assert.Equal(RecordFault.IoFailure, uncertain.Fault);
                Assert.Equal(0, ports.EvidenceFlushFaultsOwed);
                Assert.Equal(appendsBefore + 1, ports.EvidenceAppends);

                FactWriteAnswer converged = capture.RecordSessionDiagnostics(batch, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, converged.Status);
                Assert.Equal(appendsBefore + 1, ports.EvidenceAppends);
                Assert.Equal(FactWriteStatus.Conflict, capture.RecordSessionDiagnostics(
                    arrangement.Unassigned("diag-unknown", "a different line"), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(appendsBefore + 1, ports.EvidenceAppends);
                control.Close(arrangement.Cut(), CancellationToken.None);

                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(RecordReadStatus.Read, read.OpenEvidence(arrangement.Root, sources.Evidence,
                    out IEvidenceFactReader reader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                EvidencePage page = reader.ReadNext(10, arrangement.MaximumRowBytes * 4, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(2, page.Facts.Length);
                Assert.Equal(EvidenceFactKind.SessionDiagnostics, page.Facts[1].Kind);
                Assert.Equal("an unacknowledged line", page.Facts[1].SessionDiagnostics.Diagnostics[0].Message);
                Assert.Equal(57L, page.Facts[1].SessionDiagnostics.Received);
                Assert.Equal(3L, page.Facts[1].SessionDiagnostics.Dropped);
                Assert.Equal(1536L, page.Facts[1].SessionDiagnostics.DroppedBytes);
                Assert.True(page.Facts[1].SessionDiagnostics.CountsExact);
                Assert.Equal(2, page.Facts[1].SessionDiagnostics.CallbacksActing);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        //◆ Invariant:    Session diagnostics stays writable after capture closure. Finalization seals new Evidence,
        //◆               while exact retries still converge.
        [Fact]
        public void RecordSessionDiagnostics_StaysWritableAfterCaptureClosedButSealedAfterFinalization()
        {
            using (var arrangement = new RecordCourseArrangement("session-diagnostics-boundaries"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordWork work, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AY"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admission = arrangement.Admission("adm-160", 1L, "#user");
                commands.Admit(admission, arrangement.Cut(), CancellationToken.None);
                var elected = new TerminalProposal(TerminalOutcome.Succeeded, 1L, arrangement.Observed(232345670L),
                    new TerminalBasis(BasisKind.Command, "adm-160"));
                commands.RecordResult(admission.Reference, null, arrangement.Succeeded("provider-ok"),
                    ContinuationKind.Continue, 0, elected, arrangement.Cut(), CancellationToken.None);
                FactWriteAnswer closedCapture = capture.CloseCapture(arrangement.Closure("capture-AY",
                    ImmutableArray.Create(new string[0]), ImmutableArray.Create(new string[0]),
                    ImmutableArray.Create(new string[0])), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, closedCapture.Status);

                FactWriteAnswer beforeFinalize = capture.RecordSessionDiagnostics(
                    arrangement.Unassigned("diag-AY-before", "still open for business"), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, beforeFinalize.Status);

                commands.CloseRecording(new RecordingClosure("closure-AY",
                    new TerminalBasis(BasisKind.Command, "adm-160"), arrangement.Observed(232345680L)),
                    arrangement.Cut(), CancellationToken.None);
                FactWriteAnswer settled = work.Finalize(arrangement.Finalized("final-AY",
                    new TerminalBasis(BasisKind.Command, "adm-160"), beforeFinalize.Prefix,
                    EvidenceCompleteness.Degraded), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, settled.Status);

                long sealedLength = new FileInfo(arrangement.EvidencePath).Length;
                Assert.Equal(RecordFault.Closed, capture.RecordSessionDiagnostics(
                    arrangement.Unassigned("diag-AY-after", "too late"), arrangement.Cut(),
                    CancellationToken.None).Fault);
                Assert.Equal(sealedLength, new FileInfo(arrangement.EvidencePath).Length);
                Assert.Equal(FactWriteStatus.Existing, capture.RecordSessionDiagnostics(
                    arrangement.Unassigned("diag-AY-before", "still open for business"), arrangement.Cut(),
                    CancellationToken.None).Status);

                Assert.True(control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);
                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal("final-AY", sources.Finalized.Identity);
                Assert.Equal(settled.Prefix.End, sources.FinalizedCommands.End);
            }
        }

        //◆ BoundInference:
        //◆   From:       An exact Finalize retry after publication.
        //◆   Warrants:   Its acknowledgment may be current Commands. ReadSources still supplies the unchanged stable
        //◆               finalized boundary.
        [Fact]
        public void Finalize_ExactRetryAfterPublicationAcksTheCurrentPrefixNotTheStableBoundary()
        {
            using (var arrangement = new RecordCourseArrangement("finalize-retry-after-publication"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordWork work, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AZ"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admission = arrangement.Admission("adm-170", 1L, "#user");
                commands.Admit(admission, arrangement.Cut(), CancellationToken.None);
                var elected = new TerminalProposal(TerminalOutcome.Succeeded, 1L, arrangement.Observed(242345670L),
                    new TerminalBasis(BasisKind.Command, "adm-170"));
                commands.RecordResult(admission.Reference, null, arrangement.Succeeded("provider-ok"),
                    ContinuationKind.Continue, 0, elected, arrangement.Cut(), CancellationToken.None);
                FactWriteAnswer closedCapture = capture.CloseCapture(arrangement.Closure("capture-AZ",
                    ImmutableArray.Create(new string[0]), ImmutableArray.Create(new string[0]),
                    ImmutableArray.Create(new string[0])), arrangement.Cut(), CancellationToken.None);
                commands.CloseRecording(new RecordingClosure("closure-AZ",
                    new TerminalBasis(BasisKind.Command, "adm-170"), arrangement.Observed(242345680L)),
                    arrangement.Cut(), CancellationToken.None);

                FinalizedFact finalized = arrangement.Finalized("final-AZ",
                    new TerminalBasis(BasisKind.Command, "adm-170"), closedCapture.Prefix,
                    EvidenceCompleteness.Degraded);
                FactWriteAnswer settled = work.Finalize(finalized, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, settled.Status);
                RecordPrefix stableBoundary = settled.Prefix;

                FactWriteAnswer published = work.RecordPublication(arrangement.Publication("pub-AZ",
                    stableBoundary, closedCapture.Prefix, PublicationScope.Local, PublicationStanding.Verified,
                    null), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, published.Status);
                Assert.True(published.Prefix.LastSequence > stableBoundary.LastSequence);

                FactWriteAnswer retried = work.Finalize(finalized, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, retried.Status);
                Assert.Equal(published.Prefix.LastSequence, retried.Prefix.LastSequence);
                Assert.Equal(published.Prefix.End, retried.Prefix.End);
                Assert.NotEqual(stableBoundary.LastSequence, retried.Prefix.LastSequence);

                Assert.True(control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(stableBoundary.End, sources.FinalizedCommands.End);
                Assert.Equal(stableBoundary.LastSequence, sources.FinalizedCommands.LastSequence);
                Assert.Equal(stableBoundary.ChainDigest, sources.FinalizedCommands.ChainDigest);
                Assert.NotEqual(sources.Commands.End, sources.FinalizedCommands.End);
            }
        }

        //◆ Invariant:    Zero-event diagnostics and absent session can carry exact or inexact observed coverage.
        [Fact]
        public void RecordSessionDiagnostics_PersistsDurableCoverageOnAZeroEventNullSessionReading()
        {
            using (var arrangement = new RecordCourseArrangement("session-diagnostics-coverage-only"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-BA"), arrangement.Cut(), CancellationToken.None);

                UnassignedDiagnostics authored = arrangement.UnassignedCoverageOnly("diag-coverage-only", 1200L,
                    17L, 4096L, false, 3);
                Assert.True(authored.Diagnostics.IsDefault);
                Assert.Null(authored.Session);
                FactWriteAnswer committed = capture.RecordSessionDiagnostics(authored, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, committed.Status);

                Assert.Equal(FactWriteStatus.Existing, capture.RecordSessionDiagnostics(
                    arrangement.UnassignedCoverageOnly("diag-coverage-only", 1200L, 17L, 4096L, false, 3),
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, capture.RecordSessionDiagnostics(
                    arrangement.UnassignedCoverageOnly("diag-coverage-only", 1200L, 17L, 4096L, true, 3),
                    arrangement.Cut(), CancellationToken.None).Status);

                Assert.True(control.Close(arrangement.Cut(), CancellationToken.None).EvidenceClosed);

                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(RecordReadStatus.Read, read.OpenEvidence(arrangement.Root, sources.Evidence,
                    out IEvidenceFactReader reader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                EvidencePage page = reader.ReadNext(10, arrangement.MaximumRowBytes, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Single(page.Facts);
                UnassignedDiagnostics stored = page.Facts[0].SessionDiagnostics;
                Assert.Equal("diag-coverage-only", stored.Identity);
                Assert.True(stored.Diagnostics.IsDefault);
                Assert.Null(stored.Session);
                Assert.Equal(DiagnosticsCollection.Observed, stored.Collection);
                Assert.Equal(1200L, stored.Received);
                Assert.Equal(17L, stored.Dropped);
                Assert.Equal(4096L, stored.DroppedBytes);
                Assert.False(stored.CountsExact);
                Assert.Equal(3, stored.CallbacksActing);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        //◆ Scope:        Vary each negative diagnostic scalar independently and verify no row was accepted.
        [Fact]
        public void RecordSessionDiagnostics_RefusesEveryNegativeCoverageScalarThenAcceptsTheHealthyFollowUp()
        {
            using (var arrangement = new RecordCourseArrangement("session-diagnostics-negative"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-BB"), arrangement.Cut(), CancellationToken.None);

                UnassignedDiagnostics[] negatives =
                {
                    arrangement.Unassigned("diag-negative", "msg", -1L, 3L, 1536L, true, 2),
                    arrangement.Unassigned("diag-negative", "msg", 57L, -3L, 1536L, true, 2),
                    arrangement.Unassigned("diag-negative", "msg", 57L, 3L, -1536L, true, 2),
                    arrangement.Unassigned("diag-negative", "msg", 57L, 3L, 1536L, true, -2),
                };
                foreach (UnassignedDiagnostics tainted in negatives)
                {
                    FactWriteAnswer refused = capture.RecordSessionDiagnostics(tainted, arrangement.Cut(),
                        CancellationToken.None);
                    Assert.Equal(FactWriteStatus.Refused, refused.Status);
                    Assert.Equal(RecordFault.Invalid, refused.Fault);
                }

                FactWriteAnswer healthy = capture.RecordSessionDiagnostics(
                    arrangement.Unassigned("diag-negative", "msg", 57L, 3L, 1536L, true, 2), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, healthy.Status);

                Assert.True(control.Close(arrangement.Cut(), CancellationToken.None).EvidenceClosed);
                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(RecordReadStatus.Read, read.OpenEvidence(arrangement.Root, sources.Evidence,
                    out IEvidenceFactReader reader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                EvidencePage page = reader.ReadNext(10, arrangement.MaximumRowBytes, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Single(page.Facts);
                Assert.Equal(57L, page.Facts[0].SessionDiagnostics.Received);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        //◆ Scope:        Reject missing diagnostics schema tags and negative encoded counters at the codec boundary.
        [Fact]
        public void DecodeEvidence_FailsClosed_OnASessionDiagnosticsFrameMissingItsTagOrCarryingANegativeScalar()
        {
            using (var arrangement = new RecordCourseArrangement("session-diagnostics-decode-boundary"))
            {
                UnassignedDiagnostics healthy = arrangement.Unassigned("diag-decode-boundary", "console line",
                    57L, 3L, 1536L, true, 2);
                ImmutableArray<byte> current = RecordFactPayloads.BuildSessionDiagnostics(healthy);
                Assert.True(RecordFactPayloads.DecodeEvidence(current, 1, RecordFactPayloads.WriteFormat).Valid);

                //◆ Invariant:    Locate the tag from the kind and independently length-framed Identity bytes.
                int tagAt = 4 + 1 + 4 + healthy.Identity.Length * 2 + 1;
                byte[] bytes = new byte[current.Length];
                for (int i = 0; i < current.Length; i++) bytes[i] = current[i];
                Assert.Equal((byte)2, bytes[tagAt]);

                byte[] untagged = new byte[bytes.Length - 1];
                Array.Copy(bytes, 0, untagged, 0, tagAt);
                Array.Copy(bytes, tagAt + 1, untagged, tagAt, bytes.Length - tagAt - 1);
                Assert.False(RecordFactPayloads.DecodeEvidence(ImmutableArray.Create(untagged), 1, RecordFactPayloads.WriteFormat).Valid);

                UnassignedDiagnostics tainted = arrangement.Unassigned("diag-decode-boundary", "console line",
                    57L, 3L, 1536L, true, -2);
                ImmutableArray<byte> malformed = RecordFactPayloads.BuildSessionDiagnostics(tainted);
                Assert.False(RecordFactPayloads.DecodeEvidence(malformed, 1, RecordFactPayloads.WriteFormat).Valid);
            }
        }

        //◆ Scope:        Distinguish typed origin, explicit unknown origin and the V3 absence of the field. A newer
        //◆               body missing the required presence byte is damage.
        [Fact]
        public void GapCodec_CarriesEachStatedOrigin_KeepsTheRetainedShapeUnestablished_AndRefusesAnOmittedField()
        {
            using (var arrangement = new RecordCourseArrangement("gap-origin-codec"))
            {
                GapFact browserFrames = arrangement.Gap("gap-origin-frames", GapKind.Missing, "frames lost", null,
                    EvidenceSourceKind.BrowserFrames);
                ImmutableArray<byte> stated = RecordFactPayloads.BuildGap(browserFrames, RecordFormat.V4);
                RecordedEvidenceDecode read = RecordFactPayloads.DecodeEvidence(stated, 1, RecordFormat.V4);
                Assert.True(read.Valid);
                Assert.Equal(EvidenceSourceKind.BrowserFrames, read.Fact.Gap.Origin);
                Assert.Equal("ResourceSeries", read.Fact.Gap.Source);

                GapFact unestablished = arrangement.Gap("gap-origin-unknown", GapKind.Unknown, "source unknown",
                    null, null);
                ImmutableArray<byte> explicitly = RecordFactPayloads.BuildGap(unestablished, RecordFormat.V4);
                RecordedEvidenceDecode unknown = RecordFactPayloads.DecodeEvidence(explicitly, 1, RecordFormat.V4);
                Assert.True(unknown.Valid);
                Assert.Null(unknown.Fact.Gap.Origin);

                ImmutableArray<byte> retainedUnknown = RecordFactPayloads.BuildGap(unestablished, RecordFormat.V3);
                Assert.Equal(retainedUnknown.Length + 1, explicitly.Length);
                for (int i = 0; i < retainedUnknown.Length; i++) Assert.Equal(retainedUnknown[i], explicitly[i]);
                ImmutableArray<byte> retainedStated = RecordFactPayloads.BuildGap(browserFrames, RecordFormat.V3);
                Assert.Equal(retainedStated.Length + 5, stated.Length);
                for (int i = 0; i < retainedStated.Length; i++) Assert.Equal(retainedStated[i], stated[i]);

                RecordedEvidenceDecode old = RecordFactPayloads.DecodeEvidence(retainedStated, 1, RecordFormat.V3);
                Assert.True(old.Valid);
                Assert.Null(old.Fact.Gap.Origin);
                Assert.Equal("ResourceSeries", old.Fact.Gap.Source);

                Assert.False(RecordFactPayloads.DecodeEvidence(retainedStated, 1, RecordFormat.V4).Valid);
                Assert.False(RecordFactPayloads.DecodeEvidence(retainedUnknown, 1, RecordFormat.V4).Valid);
            }
        }

        private static RecordPrefix StagedOriginal(RecordCourseArrangement arrangement, string mark,
            bool closeCapture, out TerminalBasis basis)
        {
            arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                out IRecordWork work, out IRecordRead read);
            Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                arrangement.Cut(), CancellationToken.None).Status);
            commands.Activate(arrangement.Activation("meaning-" + mark), arrangement.Cut(), CancellationToken.None);
            CommandAdmission admission = arrangement.Admission("adm-" + mark, 1L, "#user");
            Assert.Equal(FactWriteStatus.Committed, commands.Admit(admission, arrangement.Cut(),
                CancellationToken.None).Write.Status);
            basis = new TerminalBasis(BasisKind.Command, "adm-" + mark);
            var elected = new TerminalProposal(TerminalOutcome.Succeeded, 1L, arrangement.Observed(252345670L),
                basis);
            Assert.Equal(FactWriteStatus.Committed, commands.RecordResult(admission.Reference, null,
                arrangement.Succeeded("provider-ok"), ContinuationKind.Continue, 0, elected, arrangement.Cut(),
                CancellationToken.None).Write.Status);
            FactWriteAnswer windowed = capture.RecordWindow(arrangement.Window("window-" + mark,
                admission.Reference, 2), arrangement.Cut(), CancellationToken.None);
            Assert.Equal(FactWriteStatus.Committed, windowed.Status);
            RecordPrefix evidence = windowed.Prefix;
            if (closeCapture)
            {
                FactWriteAnswer sealedCapture = capture.CloseCapture(arrangement.Closure("capture-" + mark,
                    ImmutableArray.Create("window-" + mark), ImmutableArray.Create(new string[0]),
                    ImmutableArray.Create(new string[0])), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, sealedCapture.Status);
                evidence = sealedCapture.Prefix;
            }
            RecordCloseAnswer released = control.Close(arrangement.Cut(), CancellationToken.None);
            Assert.True(released.CommandsClosed);
            Assert.True(released.EvidenceClosed);
            return evidence;
        }

        //◆ Scope:
        //◆   Covers:     Observe no Evidence append and later closed admission after read-only sealing.
        //◆   Excludes:   A directly inspected private handle field.
        [Fact]
        public void Finalize_SealsAnExistingEvidenceStreamThisCourseNeverWrote()
        {
            using (var arrangement = new RecordCourseArrangement("finalize-existing-evidence"))
            {
                TerminalBasis basis;
                RecordPrefix evidence = StagedOriginal(arrangement, "BA", true, out basis);
                long evidenceBytes = new FileInfo(arrangement.EvidencePath).Length;
                Assert.Equal(evidenceBytes, evidence.End);

                arrangement.Course(out IRecordControl fresh, out IRecordCommands freshCommands,
                    out IRecordCapture freshCapture, out IRecordWork freshWork, out IRecordRead freshRead);
                Assert.Equal(RecordOpenStatus.Opened, fresh.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, freshWork.CloseRecoveredRecording(
                    new RecordingClosure("closure-BA", basis, arrangement.Observed(252345690L)), arrangement.Cut(),
                    CancellationToken.None).Status);

                FactWriteAnswer settled = freshWork.Finalize(arrangement.Finalized("final-BA", basis, evidence,
                    EvidenceCompleteness.Complete), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, settled.Status);
                Assert.Equal(evidenceBytes, new FileInfo(arrangement.EvidencePath).Length);

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Probe the seal with a sample.
                //◇   Because:    Capture closure leaves samples writable, so its narrower seal cannot account for
                //◇               this refusal.
                FactWriteAnswer late = freshCapture.RecordSample(arrangement.Sample("tick-BA-late", 21.5),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, late.Status);
                Assert.Equal(RecordFault.Closed, late.Fault);
                Assert.Equal(evidenceBytes, new FileInfo(arrangement.EvidencePath).Length);
                Assert.True(fresh.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                SourceRead sources = freshRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(settled.Prefix.End, sources.FinalizedCommands.End);
                Assert.Equal(evidence.LastSequence, sources.Evidence.LastSequence);
            }
        }

        [Fact]
        public void Finalize_RefusesCompleteOverAnExistingEvidenceStreamWhoseCaptureWasNeverSealed()
        {
            using (var arrangement = new RecordCourseArrangement("finalize-existing-unsealed"))
            {
                TerminalBasis basis;
                RecordPrefix evidence = StagedOriginal(arrangement, "BB", false, out basis);
                long evidenceBytes = new FileInfo(arrangement.EvidencePath).Length;

                arrangement.Course(out IRecordControl fresh, out IRecordCommands freshCommands,
                    out IRecordCapture freshCapture, out IRecordWork freshWork, out IRecordRead freshRead);
                Assert.Equal(RecordOpenStatus.Opened, fresh.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, freshWork.CloseRecoveredRecording(
                    new RecordingClosure("closure-BB", basis, arrangement.Observed(252345690L)), arrangement.Cut(),
                    CancellationToken.None).Status);

                long commandsBytes = new FileInfo(arrangement.CommandsPath).Length;
                FactWriteAnswer overclaimed = freshWork.Finalize(arrangement.Finalized("final-BB", basis, evidence,
                    EvidenceCompleteness.Complete), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, overclaimed.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, overclaimed.Fault);
                Assert.Equal(commandsBytes, new FileInfo(arrangement.CommandsPath).Length);

                FactWriteAnswer disclosed = freshWork.Finalize(arrangement.Finalized("final-BB", basis, evidence,
                    EvidenceCompleteness.Degraded), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, disclosed.Status);
                Assert.Equal(evidenceBytes, new FileInfo(arrangement.EvidencePath).Length);
            }
        }

        //◆ Scope:        Require the whole current Evidence extent for a fresh seal. Contrast a shorter authenticated
        //◆               prefix and a retained close acknowledgement.
        [Fact]
        public void Finalize_RefusesAnEvidenceExtentThatIsNotTheStreamsWholeCurrentOneOrWhoseReadStaysOwed()
        {
            using (var arrangement = new RecordCourseArrangement("finalize-existing-extent"))
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
                    out IRecordWork work, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-BC"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admission = arrangement.Admission("adm-BC", 1L, "#user");
                commands.Admit(admission, arrangement.Cut(), CancellationToken.None);
                var basis = new TerminalBasis(BasisKind.Command, "adm-BC");
                commands.RecordResult(admission.Reference, null, arrangement.Succeeded("provider-ok"),
                    ContinuationKind.Continue, 0, new TerminalProposal(TerminalOutcome.Succeeded, 1L,
                        arrangement.Observed(262345670L), basis), arrangement.Cut(), CancellationToken.None);
                FactWriteAnswer windowed = capture.RecordWindow(arrangement.Window("window-BC",
                    admission.Reference, 2), arrangement.Cut(), CancellationToken.None);
                RecordPrefix olderAuthentic = windowed.Prefix;
                FactWriteAnswer sealedCapture = capture.CloseCapture(arrangement.Closure("capture-BC",
                    ImmutableArray.Create("window-BC"), ImmutableArray.Create(new string[0]),
                    ImmutableArray.Create(new string[0])), arrangement.Cut(), CancellationToken.None);
                RecordPrefix current = sealedCapture.Prefix;
                Assert.True(current.End > olderAuthentic.End);
                Assert.True(control.Close(arrangement.Cut(), CancellationToken.None).EvidenceClosed);
                long evidenceBytes = new FileInfo(arrangement.EvidencePath).Length;

                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl fresh, out IRecordCommands freshCommands,
                    out IRecordCapture freshCapture, out IRecordWork freshWork, out IRecordRead freshRead);
                Assert.Equal(RecordOpenStatus.Opened, fresh.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, freshWork.CloseRecoveredRecording(
                    new RecordingClosure("closure-BC", basis, arrangement.Observed(262345690L)), arrangement.Cut(),
                    CancellationToken.None).Status);
                long commandsBytes = new FileInfo(arrangement.CommandsPath).Length;

                FactWriteAnswer stale = freshWork.Finalize(arrangement.Finalized("final-BC", basis, olderAuthentic,
                    EvidenceCompleteness.Degraded), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, stale.Status);
                Assert.Equal(RecordFault.ForeignBinding, stale.Fault);
                Assert.Equal(commandsBytes, new FileInfo(arrangement.CommandsPath).Length);
                Assert.Equal(evidenceBytes, new FileInfo(arrangement.EvidencePath).Length);

                ports.HoldNextCloseOwed();
                FactWriteAnswer owed = freshWork.Finalize(arrangement.Finalized("final-BC", basis, current,
                    EvidenceCompleteness.Degraded), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Unavailable, owed.Status);
                Assert.Equal(RecordFault.Unestablished, owed.Fault);
                Assert.Equal(commandsBytes, new FileInfo(arrangement.CommandsPath).Length);

                ports.ReleaseHeldClose();
                FactWriteAnswer settled = freshWork.Finalize(arrangement.Finalized("final-BC", basis, current,
                    EvidenceCompleteness.Degraded), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, settled.Status);
                Assert.Equal(evidenceBytes, new FileInfo(arrangement.EvidencePath).Length);
            }
        }

        [Fact]
        public void Finalize_CreatesNothingForAnAbsentOriginEvidenceOrAnEndedCut()
        {
            using (var arrangement = new RecordCourseArrangement("finalize-existing-absent"))
            {
                TerminalBasis basis;
                RecordPrefix evidence = StagedOriginal(arrangement, "BD", true, out basis);

                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl fresh, out IRecordCommands freshCommands,
                    out IRecordCapture freshCapture, out IRecordWork freshWork, out IRecordRead freshRead);
                Assert.Equal(RecordOpenStatus.Opened, fresh.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, freshWork.CloseRecoveredRecording(
                    new RecordingClosure("closure-BD", basis, arrangement.Observed(272345690L)), arrangement.Cut(),
                    CancellationToken.None).Status);
                long commandsBytes = new FileInfo(arrangement.CommandsPath).Length;

                ports.ForgetReads();
                FactWriteAnswer lapsed = freshWork.Finalize(arrangement.Finalized("final-BD", basis, evidence,
                    EvidenceCompleteness.Degraded), arrangement.Lapsed(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Expired, lapsed.Status);
                Assert.Equal(0, ports.EvidenceReads.Count);
                Assert.Equal(commandsBytes, new FileInfo(arrangement.CommandsPath).Length);

                File.Delete(arrangement.EvidencePath);
                Assert.False(File.Exists(arrangement.EvidencePath));
                FactWriteAnswer absent = freshWork.Finalize(arrangement.Finalized("final-BD", basis, evidence,
                    EvidenceCompleteness.Degraded), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Unavailable, absent.Status);
                Assert.Equal(RecordFault.Missing, absent.Fault);
                Assert.False(File.Exists(arrangement.EvidencePath));
                Assert.Equal(commandsBytes, new FileInfo(arrangement.CommandsPath).Length);
            }
        }

        [Fact]
        public void Finalize_ConvergesOnItsAcceptedRowWhenTheOriginEvidenceIsGoneBeforeTheRetry()
        {
            using (var arrangement = new RecordCourseArrangement("finalize-existing-lost-ack"))
            {
                TerminalBasis basis;
                RecordPrefix evidence = StagedOriginal(arrangement, "BE", true, out basis);

                arrangement.Course(out IRecordControl fresh, out IRecordCommands freshCommands,
                    out IRecordCapture freshCapture, out IRecordWork freshWork, out IRecordRead freshRead);
                Assert.Equal(RecordOpenStatus.Opened, fresh.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, freshWork.CloseRecoveredRecording(
                    new RecordingClosure("closure-BE", basis, arrangement.Observed(282345690L)), arrangement.Cut(),
                    CancellationToken.None).Status);

                FinalizedFact finalized = arrangement.Finalized("final-BE", basis, evidence,
                    EvidenceCompleteness.Complete);
                FactWriteAnswer settled = freshWork.Finalize(finalized, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, settled.Status);
                long commandsBytes = new FileInfo(arrangement.CommandsPath).Length;

                File.Delete(arrangement.EvidencePath);
                FactWriteAnswer retried = freshWork.Finalize(finalized, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, retried.Status);
                Assert.False(File.Exists(arrangement.EvidencePath));
                Assert.Equal(commandsBytes, new FileInfo(arrangement.CommandsPath).Length);

                FactWriteAnswer second = freshWork.Finalize(arrangement.Finalized("final-BE-second", basis, evidence,
                    EvidenceCompleteness.Degraded), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, second.Status);
                Assert.Equal(RecordFault.Closed, second.Fault);
                Assert.False(File.Exists(arrangement.EvidencePath));
            }
        }

        //◆ Scope:        Feed real torn and corrupt Evidence to read-only finalization. Neither can authorize repair or
        //◆               change the underlying bytes.
        [Fact]
        public void Finalize_RefusesASuppliedExtentWhoseOwnLastFrameNoLongerAuthenticates()
        {
            using (var arrangement = new RecordCourseArrangement("finalize-existing-torn"))
            {
                TerminalBasis basis;
                RecordPrefix evidence = StagedOriginal(arrangement, "BF", true, out basis);
                byte[] healthy = File.ReadAllBytes(arrangement.EvidencePath);
                Assert.Equal(evidence.End, (long)healthy.Length);

                int[] starts = FrameStarts(healthy);
                int last = starts[starts.Length - 1];
                int payloadLength = BitConverter.ToInt32(healthy, last + 4);
                Assert.True(payloadLength > 0);
                var torn = new byte[healthy.Length];
                Array.Copy(healthy, torn, healthy.Length);
                torn[last + 16] = (byte)(torn[last + 16] ^ 0xFF);
                File.WriteAllBytes(arrangement.EvidencePath, torn);
                Assert.Equal(evidence.End, new FileInfo(arrangement.EvidencePath).Length);

                arrangement.Course(out IRecordControl fresh, out IRecordCommands freshCommands,
                    out IRecordCapture freshCapture, out IRecordWork freshWork, out IRecordRead freshRead);
                Assert.Equal(RecordOpenStatus.Opened, fresh.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, freshWork.CloseRecoveredRecording(
                    new RecordingClosure("closure-BF", basis, arrangement.Observed(292345690L)), arrangement.Cut(),
                    CancellationToken.None).Status);
                long commandsBytes = new FileInfo(arrangement.CommandsPath).Length;

                FactWriteAnswer refused = freshWork.Finalize(arrangement.Finalized("final-BF", basis, evidence,
                    EvidenceCompleteness.Degraded), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, refused.Status);
                Assert.Equal(RecordFault.Corrupt, refused.Fault);

                Assert.Equal(commandsBytes, new FileInfo(arrangement.CommandsPath).Length);
                byte[] afterRefusal = File.ReadAllBytes(arrangement.EvidencePath);
                Assert.Equal(torn.Length, afterRefusal.Length);
                for (int i = 0; i < torn.Length; i++) Assert.Equal(torn[i], afterRefusal[i]);
            }
        }

        //◆ Scope:        Verify that the read-only seal supplies the handoff's accepted prefix and the finalized row's
        //◆               Evidence latch used by publication, without an Evidence append.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Ask for the same handoff with the same prefix before and after sealing.
        //◇   Because:    Before sealing it conflicts on this course, isolating the effect of the accepted extent.
        [Fact]
        public void HandoffAndPublication_BindTheSealedEvidenceExtentOnACourseHoldingNoEvidenceHandle()
        {
            using (var arrangement = new RecordCourseArrangement("finalize-existing-consumers"))
            {
                TerminalBasis basis;
                RecordPrefix evidence = StagedOriginal(arrangement, "BG", true, out basis);

                arrangement.Course(out IRecordControl fresh, out IRecordCommands freshCommands,
                    out IRecordCapture freshCapture, out IRecordWork freshWork, out IRecordRead freshRead);
                Assert.Equal(RecordOpenStatus.Opened, fresh.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, freshWork.CloseRecoveredRecording(
                    new RecordingClosure("closure-BG", basis, arrangement.Observed(302345690L)), arrangement.Cut(),
                    CancellationToken.None).Status);

                long beforeHandoff = new FileInfo(arrangement.CommandsPath).Length;
                FactWriteAnswer early = freshWork.BindRecoveredHandoff(
                    arrangement.Handoff("handoff-BG", evidence, RecordFault.None), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, early.Status);
                Assert.Equal(RecordFault.ForeignBinding, early.Fault);
                Assert.Equal(beforeHandoff, new FileInfo(arrangement.CommandsPath).Length);

                long evidenceBytes = new FileInfo(arrangement.EvidencePath).Length;
                FinalizedFact finalized = arrangement.Finalized("final-BG", basis, evidence,
                    EvidenceCompleteness.Complete);
                FactWriteAnswer settled = freshWork.Finalize(finalized, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, settled.Status);

                FactWriteAnswer handed = freshWork.BindRecoveredHandoff(
                    arrangement.Handoff("handoff-BG", evidence, RecordFault.None), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, handed.Status);

                FactWriteAnswer published = freshWork.RecordPublication(arrangement.Publication("pub-BG",
                    settled.Prefix, evidence, PublicationScope.Local, PublicationStanding.Verified, null),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, published.Status);
                Assert.Equal(evidenceBytes, new FileInfo(arrangement.EvidencePath).Length);
                Assert.True(fresh.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                SourceRead sources = freshRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(settled.Prefix.End, sources.FinalizedCommands.End);
                Assert.Equal(RecordReadStatus.Read, freshRead.OpenCommands(arrangement.Root, sources.Commands,
                    out ICommandFactReader reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(20, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                RecordedCommand handoffRow = page.Facts[page.Facts.Length - 2];
                Assert.Equal(CommandFactKind.Handoff, handoffRow.Kind);
                Assert.Equal(evidence.End, handoffRow.Handoff.Evidence.End);
                Assert.Equal(evidence.LastSequence, handoffRow.Handoff.Evidence.LastSequence);
                RecordedCommand publicationRow = page.Facts[page.Facts.Length - 1];
                Assert.Equal(CommandFactKind.Publication, publicationRow.Kind);
                Assert.Equal(evidence.End, publicationRow.Publication.Evidence.End);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        //◆ Scope:        Reopen an already finalized source. Publish the accepted row's bound pair, test exact retry
        //◆               separately, and refuse foreign, grown, re-chained and absent extents.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use fresh publication identities for the refusing arms after exact acceptance succeeds.
        //◇   Because:    A fresh identity reaches the Evidence check instead of converging on the accepted row.
        //◇               A wrong comparison against the reopened course's absent prefix fails the positive arm
        //◇               and would also refuse the wrong non-null extents.
        [Fact]
        public void Publication_BindsTheFinalizedRowsOwnEvidenceExtentAndRefusesEveryOther_OnAReopenedFinalizedRecord()
        {
            using (var arrangement = new RecordCourseArrangement("publication-reopened-finalized"))
            {
                TerminalBasis basis;
                RecordPrefix evidence = StagedOriginal(arrangement, "BH", true, out basis);
                long evidenceBytes = new FileInfo(arrangement.EvidencePath).Length;

                arrangement.Course(out IRecordControl finalizing, out IRecordCommands finalizingCommands,
                    out IRecordCapture finalizingCapture, out IRecordWork finalizingWork,
                    out IRecordRead finalizingRead);
                Assert.Equal(RecordOpenStatus.Opened, finalizing.Open(arrangement.Binding,
                    RecordOpenPurpose.Recovery, arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, finalizingWork.CloseRecoveredRecording(
                    new RecordingClosure("closure-BH", basis, arrangement.Observed(312345690L)), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, finalizingWork.Finalize(arrangement.Finalized("final-BH",
                    basis, evidence, EvidenceCompleteness.Complete), arrangement.Cut(),
                    CancellationToken.None).Status);
                RecordCloseAnswer departed = finalizing.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(departed.CommandsClosed);
                Assert.True(departed.EvidenceClosed);

                arrangement.Course(out IRecordControl fresh, out IRecordCommands freshCommands,
                    out IRecordCapture freshCapture, out IRecordWork freshWork, out IRecordRead freshRead);
                RecordOpenAnswer reopened = fresh.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, reopened.Status);
                Assert.Null(reopened.Evidence);

                //◆ Scope:
                //◆   Covers:     Observe a Refused/Closed late sample with unchanged Evidence length.
                //◆   Excludes:   Which gate refused. EvidenceReady's no-handle check and WriteEvidenceRow's seal can
                //◆               both refuse without an append.
                //◇ CiteReliedOnFact:
                //◇   Source:     Acquire and AcceptPrefix on the reopened Record course.
                //◇   Fact:       Acquire establishes Commands only and AcceptPrefix stores extents per stream.
                //◇               That source trace establishes the course's absent Evidence prefix.
                FactWriteAnswer late = freshCapture.RecordSample(arrangement.Sample("tick-BH-late", 19.5),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, late.Status);
                Assert.Equal(RecordFault.Closed, late.Fault);
                Assert.Equal(evidenceBytes, new FileInfo(arrangement.EvidencePath).Length);

                SourceRead before = freshRead.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, before.Status);
                Assert.Equal("final-BH", before.Finalized.Identity);
                Assert.Equal(evidence.End, before.Finalized.Evidence.End);
                Assert.Equal(evidence.LastSequence, before.Finalized.Evidence.LastSequence);
                Assert.Equal(evidence.ChainDigest, before.Finalized.Evidence.ChainDigest);
                Assert.Equal(5L, before.FinalizedCommands.LastSequence);
                Assert.Equal(before.FinalizedCommands.End, before.Commands.End);
                Assert.Equal(before.FinalizedCommands.LastSequence, before.Commands.LastSequence);

                PublicationFact local = arrangement.Publication("pub-BH", before.FinalizedCommands, evidence,
                    PublicationScope.Local, PublicationStanding.Verified, null);
                FactWriteAnswer published = freshWork.RecordPublication(local, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, published.Status);
                Assert.Equal(evidenceBytes, new FileInfo(arrangement.EvidencePath).Length);

                long afterLocal = new FileInfo(arrangement.CommandsPath).Length;
                Assert.Equal(FactWriteStatus.Existing, freshWork.RecordPublication(local, arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(afterLocal, new FileInfo(arrangement.CommandsPath).Length);

                FactWriteAnswer grown = freshWork.RecordPublication(arrangement.Publication("pub-BH-grown",
                    before.FinalizedCommands, new RecordPrefix(arrangement.Binding, RecordStream.Evidence,
                        evidence.SourceId, evidence.End + 1L, evidence.LastSequence, evidence.ChainDigest),
                    PublicationScope.Local, PublicationStanding.Verified, null), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, grown.Status);
                Assert.Equal(RecordFault.ForeignBinding, grown.Fault);

                FactWriteAnswer foreign = freshWork.RecordPublication(arrangement.Publication("pub-BH-foreign",
                    before.FinalizedCommands, new RecordPrefix(arrangement.Binding, RecordStream.Evidence,
                        "another-executions-source", evidence.End, evidence.LastSequence, evidence.ChainDigest),
                    PublicationScope.Local, PublicationStanding.Verified, null), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, foreign.Status);
                Assert.Equal(RecordFault.ForeignBinding, foreign.Fault);

                FactWriteAnswer rechained = freshWork.RecordPublication(arrangement.Publication("pub-BH-rechained",
                    before.FinalizedCommands, new RecordPrefix(arrangement.Binding, RecordStream.Evidence,
                        evidence.SourceId, evidence.End, evidence.LastSequence, "a-different-chain-digest"),
                    PublicationScope.Local, PublicationStanding.Verified, null), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, rechained.Status);
                Assert.Equal(RecordFault.ForeignBinding, rechained.Fault);

                FactWriteAnswer absent = freshWork.RecordPublication(arrangement.Publication("pub-BH-absent",
                    before.FinalizedCommands, null, PublicationScope.Local, PublicationStanding.Verified, null),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, absent.Status);
                Assert.Equal(RecordFault.ForeignBinding, absent.Fault);

                FactWriteAnswer wrongCommands = freshWork.RecordPublication(arrangement.Publication(
                    "pub-BH-commands", new RecordPrefix(arrangement.Binding, RecordStream.Commands,
                        before.FinalizedCommands.SourceId, before.FinalizedCommands.End + 1L,
                        before.FinalizedCommands.LastSequence, before.FinalizedCommands.ChainDigest), evidence,
                    PublicationScope.Local, PublicationStanding.Verified, null), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, wrongCommands.Status);
                Assert.Equal(RecordFault.ForeignBinding, wrongCommands.Fault);
                Assert.Equal(afterLocal, new FileInfo(arrangement.CommandsPath).Length);

                Assert.Equal(FactWriteStatus.Committed, freshWork.RecordPublication(arrangement.Publication(
                    "pub-BH-configured", before.FinalizedCommands, evidence, PublicationScope.Configured,
                    PublicationStanding.Verified, null), arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(evidenceBytes, new FileInfo(arrangement.EvidencePath).Length);

                RecordCloseAnswer closed = fresh.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed);
                Assert.True(closed.EvidenceClosed);

                SourceRead after = freshRead.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, after.Status);
                Assert.Equal(before.FinalizedCommands.End, after.FinalizedCommands.End);
                Assert.Equal(7L, after.Commands.LastSequence);
                Assert.Equal(RecordReadStatus.Read, freshRead.OpenCommands(arrangement.Root, after.Commands,
                    out ICommandFactReader reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(20, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Equal(7, page.Facts.Length);
                Assert.Equal(CommandFactKind.Finalized, page.Facts[4].Kind);
                Assert.Equal(CommandFactKind.Publication, page.Facts[5].Kind);
                PublicationFact readLocal = page.Facts[5].Publication;
                Assert.Equal("pub-BH", readLocal.Identity);
                Assert.Equal(PublicationScope.Local, readLocal.Scope);
                Assert.Equal(local.Destination, readLocal.Destination);
                Assert.Equal(PublicationStanding.Verified, readLocal.Standing);
                Assert.Equal(before.FinalizedCommands.End, readLocal.Commands.End);
                Assert.Equal(evidence.End, readLocal.Evidence.End);
                Assert.Equal(evidence.LastSequence, readLocal.Evidence.LastSequence);
                Assert.Equal(evidence.ChainDigest, readLocal.Evidence.ChainDigest);
                Assert.Equal(CommandFactKind.Publication, page.Facts[6].Kind);
                PublicationFact readConfigured = page.Facts[6].Publication;
                Assert.Equal("pub-BH-configured", readConfigured.Identity);
                Assert.Equal(PublicationScope.Configured, readConfigured.Scope);
                Assert.Equal(PublicationStanding.Verified, readConfigured.Standing);
                Assert.Equal(before.FinalizedCommands.End, readConfigured.Commands.End);
                Assert.Equal(evidence.End, readConfigured.Evidence.End);
                Assert.Equal(evidence.ChainDigest, readConfigured.Evidence.ChainDigest);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        //◆ Scope:
        //◆   Covers:     Reopen a valid finalized row that bound no Evidence, publish lawful absence, and refuse an
        //◆               invented extent under a fresh identity.
        //◆   Excludes:   A damaged or undecoded finalized row.
        [Fact]
        public void Publication_StillAdmitsOnlyAnAbsentEvidencePrefix_WhenTheReopenedFinalizedRowBoundNone()
        {
            using (var arrangement = new RecordCourseArrangement("publication-reopened-no-evidence"))
            {
                arrangement.Course(out IRecordControl original, out IRecordCommands originalCommands,
                    out IRecordCapture originalCapture, out IRecordWork originalWork, out IRecordRead originalRead);
                Assert.Equal(RecordOpenStatus.Opened, original.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                originalCommands.Activate(arrangement.Activation("meaning-BI"), arrangement.Cut(),
                    CancellationToken.None);
                CommandAdmission admission = arrangement.Admission("adm-BI", 1L, "#user");
                Assert.Equal(FactWriteStatus.Committed, originalCommands.Admit(admission, arrangement.Cut(),
                    CancellationToken.None).Write.Status);
                var basis = new TerminalBasis(BasisKind.Command, "adm-BI");
                Assert.Equal(FactWriteStatus.Committed, originalCommands.RecordResult(admission.Reference, null,
                    arrangement.Succeeded("provider-ok"), ContinuationKind.Continue, 0,
                    new TerminalProposal(TerminalOutcome.Succeeded, 1L, arrangement.Observed(322345670L), basis),
                    arrangement.Cut(), CancellationToken.None).Write.Status);
                Assert.Equal(FactWriteStatus.Committed, originalCommands.CloseRecording(
                    new RecordingClosure("closure-BI", basis, arrangement.Observed(322345680L)), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, originalWork.Finalize(arrangement.Finalized("final-BI",
                    basis, null, EvidenceCompleteness.Owed), arrangement.Cut(), CancellationToken.None).Status);
                Assert.False(File.Exists(arrangement.EvidencePath));
                RecordCloseAnswer departed = original.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(departed.CommandsClosed);
                Assert.True(departed.EvidenceClosed);

                arrangement.Course(out IRecordControl fresh, out IRecordCommands freshCommands,
                    out IRecordCapture freshCapture, out IRecordWork freshWork, out IRecordRead freshRead);
                Assert.Equal(RecordOpenStatus.Opened, fresh.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None).Status);
                SourceRead before = freshRead.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, before.Status);
                Assert.Equal(RecordFault.Missing, before.Fault);
                Assert.Null(before.Evidence);
                Assert.Equal("final-BI", before.Finalized.Identity);
                Assert.Null(before.Finalized.Evidence);

                Assert.Equal(FactWriteStatus.Committed, freshWork.RecordPublication(arrangement.Publication(
                    "pub-BI", before.FinalizedCommands, null, PublicationScope.Local, PublicationStanding.Verified,
                    null), arrangement.Cut(), CancellationToken.None).Status);
                Assert.False(File.Exists(arrangement.EvidencePath));

                long afterLocal = new FileInfo(arrangement.CommandsPath).Length;
                FactWriteAnswer invented = freshWork.RecordPublication(arrangement.Publication("pub-BI-invented",
                    before.FinalizedCommands, new RecordPrefix(arrangement.Binding, RecordStream.Evidence,
                        "invented", 48L, 0L, before.FinalizedCommands.ChainDigest), PublicationScope.Local,
                    PublicationStanding.Verified, null), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, invented.Status);
                Assert.Equal(RecordFault.ForeignBinding, invented.Fault);
                Assert.Equal(afterLocal, new FileInfo(arrangement.CommandsPath).Length);
                Assert.False(File.Exists(arrangement.EvidencePath));

                RecordCloseAnswer closed = fresh.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed);
                Assert.True(closed.EvidenceClosed);
            }
        }

        //◆ Scope:        Inject a refusal at the next Commands frame's offset. Check retained facts and exact
        //◆               resumption.
        [Fact]
        public void ReadNext_PreservesTheAcceptedCommandsPageAcrossANamedReadFaultThenResumesExactlyOnAHealthyRetry()
        {
            using (var arrangement = new RecordCourseArrangement("read-fault-commands"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl control, out IRecordCommands commands,
                    out IRecordRead read);
                MonotonicCut cut = arrangement.Cut();
                Assert.Equal(RecordOpenStatus.Opened,
                    control.Open(arrangement.Binding, RecordOpenPurpose.Live, cut, CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-RF"), cut, CancellationToken.None);

                SourceRead afterActivation = read.ReadSources(arrangement.Root, arrangement.Binding, cut,
                    CancellationToken.None);
                RecordPrefix firstAccepted = afterActivation.Commands;

                commands.Admit(arrangement.Admission("adm-rf1", 1L, "#rf1"), cut, CancellationToken.None);
                commands.Admit(arrangement.Admission("adm-rf2", 2L, "#rf2"), cut, CancellationToken.None);
                commands.Admit(arrangement.Admission("adm-rf3", 3L, "#rf3"), cut, CancellationToken.None);

                SourceRead accepted = read.ReadSources(arrangement.Root, arrangement.Binding, cut,
                    CancellationToken.None);
                Assert.Equal(4L, accepted.Commands.LastSequence);

                Assert.Equal(RecordReadStatus.Read, read.OpenCommands(arrangement.Root, accepted.Commands,
                    out ICommandFactReader expiring, cut, CancellationToken.None));
                arrangement.Retain(expiring);
                ports.ExpireReadAt(RecordStream.Commands, firstAccepted.End);
                CommandPage lapsed = expiring.ReadNext(10, arrangement.MaximumRowBytes * 8, cut,
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Expired, lapsed.Status);
                Assert.Equal(RecordFault.None, lapsed.Fault);
                Assert.Single(lapsed.Facts);
                Assert.Equal(1L, lapsed.Facts[0].Sequence);
                Assert.Equal(CommandFactKind.Activation, lapsed.Facts[0].Kind);
                Assert.Equal("meaning-RF", lapsed.Facts[0].Activation.MeaningDigest);
                Assert.Equal(2L, lapsed.NextSequence);

                CommandPage resumed = expiring.ReadNext(10, arrangement.MaximumRowBytes * 8, cut,
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, resumed.Status);
                Assert.Equal(3, resumed.Facts.Length);
                Assert.Equal(2L, resumed.Facts[0].Sequence);
                Assert.Equal("adm-rf1", resumed.Facts[0].Command.Admission.Reference.AdmissionId);
                Assert.Equal(3L, resumed.Facts[1].Sequence);
                Assert.Equal("adm-rf2", resumed.Facts[1].Command.Admission.Reference.AdmissionId);
                Assert.Equal(4L, resumed.Facts[2].Sequence);
                Assert.Equal("adm-rf3", resumed.Facts[2].Command.Admission.Reference.AdmissionId);
                Assert.Equal(5L, resumed.NextSequence);
                Assert.Equal(RecordReadStatus.End,
                    expiring.ReadNext(10, arrangement.MaximumRowBytes * 8, cut, CancellationToken.None).Status);
                expiring.Close(cut, CancellationToken.None);

                Assert.Equal(RecordReadStatus.Read, read.OpenCommands(arrangement.Root, accepted.Commands,
                    out ICommandFactReader cancelling, cut, CancellationToken.None));
                arrangement.Retain(cancelling);
                ports.CancelReadAt(RecordStream.Commands, firstAccepted.End);
                CommandPage cancelled = cancelling.ReadNext(10, arrangement.MaximumRowBytes * 8, cut,
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Cancelled, cancelled.Status);
                Assert.Equal(RecordFault.None, cancelled.Fault);
                Assert.Single(cancelled.Facts);
                Assert.Equal(1L, cancelled.Facts[0].Sequence);
                Assert.Equal(2L, cancelled.NextSequence);

                CommandPage resumedAfterCancel = cancelling.ReadNext(10, arrangement.MaximumRowBytes * 8, cut,
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, resumedAfterCancel.Status);
                Assert.Equal(3, resumedAfterCancel.Facts.Length);
                Assert.Equal(2L, resumedAfterCancel.Facts[0].Sequence);
                Assert.Equal(5L, resumedAfterCancel.NextSequence);
                cancelling.Close(cut, CancellationToken.None);
            }
        }

        //◆ Scope:        Inject a refusal at the next Evidence frame's offset. Check retained samples and exact
        //◆               resumption.
        [Fact]
        public void ReadNext_PreservesTheAcceptedEvidencePageAcrossANamedReadFaultThenResumesExactlyOnAHealthyRetry()
        {
            using (var arrangement = new RecordCourseArrangement("read-fault-evidence"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl control, out IRecordCommands commands,
                    out IRecordCapture capture, out IRecordRead read);
                MonotonicCut cut = arrangement.Cut();
                Assert.Equal(RecordOpenStatus.Opened,
                    control.Open(arrangement.Binding, RecordOpenPurpose.Live, cut, CancellationToken.None).Status);

                FactWriteAnswer firstSample = capture.RecordSample(arrangement.Sample("tick-rf1", 11.5), cut,
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, firstSample.Status);
                RecordPrefix firstAccepted = firstSample.Prefix;

                FactWriteAnswer gap1 = capture.RecordGap(arrangement.Gap("gap-rf1", GapKind.Missing, "no sample",
                    arrangement.Admission("adm-rf50", 5L, "#rfx").Reference), cut, CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, gap1.Status);
                FactWriteAnswer gap2 = capture.RecordGap(arrangement.Gap("gap-rf2", GapKind.Missing, "no sample",
                    arrangement.Admission("adm-rf50", 5L, "#rfx").Reference), cut, CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, gap2.Status);
                Assert.Equal(3L, gap2.Prefix.LastSequence);

                SourceRead accepted = read.ReadSources(arrangement.Root, arrangement.Binding, cut,
                    CancellationToken.None);
                Assert.Equal(3L, accepted.Evidence.LastSequence);

                Assert.Equal(RecordReadStatus.Read, read.OpenEvidence(arrangement.Root, accepted.Evidence,
                    out IEvidenceFactReader expiring, out _, out _, cut, CancellationToken.None));
                arrangement.Retain(expiring);
                ports.ExpireReadAt(RecordStream.Evidence, firstAccepted.End);
                EvidencePage lapsed = expiring.ReadNext(10, arrangement.MaximumRowBytes * 8, cut,
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Expired, lapsed.Status);
                Assert.Equal(RecordFault.None, lapsed.Fault);
                Assert.Single(lapsed.Facts);
                Assert.Equal(1L, lapsed.Facts[0].Sequence);
                Assert.Equal(EvidenceFactKind.ResourceSample, lapsed.Facts[0].Kind);
                Assert.Equal("tick-rf1", lapsed.Facts[0].ResourceSample.TickId);
                Assert.Equal(2L, lapsed.NextSequence);

                EvidencePage resumed = expiring.ReadNext(10, arrangement.MaximumRowBytes * 8, cut,
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, resumed.Status);
                Assert.Equal(2, resumed.Facts.Length);
                Assert.Equal(2L, resumed.Facts[0].Sequence);
                Assert.Equal("gap-rf1", resumed.Facts[0].Gap.Identity);
                Assert.Equal(3L, resumed.Facts[1].Sequence);
                Assert.Equal("gap-rf2", resumed.Facts[1].Gap.Identity);
                Assert.Equal(4L, resumed.NextSequence);
                Assert.Equal(RecordReadStatus.End,
                    expiring.ReadNext(10, arrangement.MaximumRowBytes * 8, cut, CancellationToken.None).Status);
                expiring.Close(cut, CancellationToken.None);

                Assert.Equal(RecordReadStatus.Read, read.OpenEvidence(arrangement.Root, accepted.Evidence,
                    out IEvidenceFactReader cancelling, out _, out _, cut, CancellationToken.None));
                arrangement.Retain(cancelling);
                ports.CancelReadAt(RecordStream.Evidence, firstAccepted.End);
                EvidencePage cancelled = cancelling.ReadNext(10, arrangement.MaximumRowBytes * 8, cut,
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Cancelled, cancelled.Status);
                Assert.Equal(RecordFault.None, cancelled.Fault);
                Assert.Single(cancelled.Facts);
                Assert.Equal(1L, cancelled.Facts[0].Sequence);
                Assert.Equal(2L, cancelled.NextSequence);

                EvidencePage resumedAfterCancel = cancelling.ReadNext(10, arrangement.MaximumRowBytes * 8, cut,
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, resumedAfterCancel.Status);
                Assert.Equal(2, resumedAfterCancel.Facts.Length);
                Assert.Equal(4L, resumedAfterCancel.NextSequence);
                cancelling.Close(cut, CancellationToken.None);
            }
        }

        //◆ Invariant:    Compute mutation offsets by walking the fixed frame head, independently of the production
        //◆               reader.
        private static int[] FrameStarts(byte[] bytes)
        {
            var starts = new System.Collections.Generic.List<int>();
            int at = 0;
            while (at + 16 <= bytes.Length)
            {
                starts.Add(at);
                int payload = BitConverter.ToInt32(bytes, at + 4);
                at = at + 16 + payload + 32;
            }
            return starts.ToArray();
        }
    }
}
