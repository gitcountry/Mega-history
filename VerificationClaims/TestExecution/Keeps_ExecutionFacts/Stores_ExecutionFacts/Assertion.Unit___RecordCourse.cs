//◆ Proves the record course's actual open, admitted command, issuance, result, bounded read and truthful close.
//◆ Best-known arts: real-effect unit testing; independently authored expectations; positive boundary establishment.
//◇ Minimal sufficiency: real files under one owned root replace a simulated store; byte injection replaces no crash.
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
        //◆ One admitted command's whole course lands durably and reads back with every authored field intact, in
        //◆ sequence, through the public ports only.
        [Fact]
        public void Course_RoundTripsActivationAdmissionIssuanceAndResultThroughABoundedAuthenticatedRead()
        {
            using (var arrangement = new RecordCourseArrangement("roundtrip"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordRead read;
                arrangement.Course(out control, out commands, out read);
                RecordOpenAnswer opened = control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, opened.Status);
                Assert.Equal(RecordFault.None, opened.Fault);
                Assert.Null(opened.Activation);
                Assert.Equal(0L, opened.Commands.LastSequence);
                //◆ Open establishes Commands only. Evidence is explicitly null because nothing has needed it yet,
                //◆ which is lazy absence and not an empty healthy Evidence source; the distinct-stream guarantee
                //◆ is proven where a real Evidence stream exists, in
                //◆ RecordSample_EstablishesEvidenceLazilyAndRoundTripsEveryObservedQuantity.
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
                //◆ This course recorded no Evidence at all, so there is no Evidence file to read: the whole answer
                //◆ keeps its usable Commands prefix and says Missing with a null Evidence prefix. That is the lazy
                //◆ absence IRecordRead declares, not a zero-sequence empty source.
                Assert.Equal(RecordFault.Missing, sources.Fault);
                Assert.Equal(5L, sources.Commands.LastSequence);
                Assert.Null(sources.Evidence);
                Assert.False(File.Exists(arrangement.EvidencePath));
                Assert.Null(sources.Finalized);
                Assert.Null(sources.FinalizedCommands);

                ICommandFactReader reader;
                Assert.Equal(RecordReadStatus.Read, read.OpenCommands(arrangement.Root, sources.Commands, out reader,
                    arrangement.Cut(), CancellationToken.None));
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

        //◆ A second real course reaching the same file is refused while the first holds it, and acquires it after the
        //◆ first actually released, recovering the accepted activation without reopening it.
        //◇ Both participants are real courses on real handles: a scripted Busy answer would not establish exclusion.
        [Fact]
        public void Open_IsBusyForARealCompetingCourseAndRecoversForAHealthySuccessorAfterRelease()
        {
            using (var arrangement = new RecordCourseArrangement("contender"))
            {
                IRecordControl first;
                IRecordCommands firstCommands;
                IRecordRead firstRead;
                arrangement.Course(out first, out firstCommands, out firstRead);
                Assert.Equal(RecordOpenStatus.Opened, first.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, firstCommands.Activate(arrangement.Activation("meaning-B"),
                    arrangement.Cut(), CancellationToken.None).Status);

                IRecordControl second;
                IRecordCommands secondCommands;
                IRecordRead secondRead;
                arrangement.Course(out second, out secondCommands, out secondRead);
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

        //◆ An exact retry of a frozen activation converges, and any changed frozen field conflicts without replacing
        //◆ the accepted fact.
        //◇ The retry is a value-equal but distinct snapshot instance, so convergence cannot rest on reference identity.
        [Fact]
        public void Activate_ConvergesForAValueEqualRetryAndConflictsForAChangedFrozenField()
        {
            using (var arrangement = new RecordCourseArrangement("converge"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordRead read;
                arrangement.Course(out control, out commands, out read);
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

        //◆ Dispatch permission is granted once for an admitted command and never again, whether the retry arrives
        //◆ before or after its result.
        [Fact]
        public void Issue_PermitsDispatchOnceAndAnswersExistingForEveryLaterRequest()
        {
            using (var arrangement = new RecordCourseArrangement("issue-once"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordRead read;
                arrangement.Course(out control, out commands, out read);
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

                //◆ Authority is judged before any accepted row is read: a changed operation, a foreign execution and
                //◆ a different sequence are all refused even though this admission already holds an issuance, so no
                //◆ caller can borrow a valid course's issuance by naming only its admission identity.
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

                //◆ The operation's own execution binding is judged too: the exact reference and operation meaning
                //◆ bound to another root, execution or activation are each refused.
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

                //◆ A result may only be recorded against the exact command its accepted issuance names: a foreign
                //◆ execution or a different sequence sharing this admission identity and attempt is refused.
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

        //◆ A bounded page returns a prefix of the accepted facts and the next page continues from exactly the
        //◆ boundary row, neither skipping nor repeating it.
        [Fact]
        public void ReadNext_BoundsThePrefixAndContinuesFromTheExactBoundaryRow()
        {
            using (var arrangement = new RecordCourseArrangement("bounded-read"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordRead read;
                arrangement.Course(out control, out commands, out read);
                control.Open(arrangement.Binding, RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None);
                commands.Activate(arrangement.Activation("meaning-E"), arrangement.Cut(), CancellationToken.None);
                for (int i = 1; i <= 4; i++)
                    commands.Admit(arrangement.Admission("adm-" + i.ToString(), i, "#f" + i.ToString()),
                        arrangement.Cut(), CancellationToken.None);

                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(5L, sources.Commands.LastSequence);
                ICommandFactReader reader;
                read.OpenCommands(arrangement.Root, sources.Commands, out reader, arrangement.Cut(),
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

                ICommandFactReader tight;
                read.OpenCommands(arrangement.Root, sources.Commands, out tight, arrangement.Cut(),
                    CancellationToken.None);
                arrangement.Retain(tight);
                CommandPage refused = tight.ReadNext(10, 8L, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Refused, refused.Status);
                Assert.Equal(RecordFault.Capacity, refused.Fault);
                Assert.Empty(refused.Facts);
                tight.Close(arrangement.Cut(), CancellationToken.None);
            }
        }

        //◆ A torn unacknowledged tail and complete committed damage are different refusals, and neither repairs,
        //◆ truncates or blesses the bytes on disk.
        //◇ The stimuli are faithful byte-level injections at boundaries this test computes itself from the frame
        //◇ format. They establish the parser's distinctions; they are not an operating-system mid-flush event, whose
        //◇ proof is a separate actual-effects obligation.
        [Fact]
        public void Open_SeparatesATornUnacknowledgedTailFromCompleteCommittedDamage()
        {
            using (var arrangement = new RecordCourseArrangement("damage"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordRead read;
                arrangement.Course(out control, out commands, out read);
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
                IRecordControl afterTear;
                IRecordCommands tearCommands;
                IRecordRead tearRead;
                arrangement.Course(out afterTear, out tearCommands, out tearRead);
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
                IRecordControl afterDamage;
                IRecordCommands damageCommands;
                IRecordRead damageRead;
                arrangement.Course(out afterDamage, out damageCommands, out damageRead);
                RecordOpenAnswer corruptOpen = afterDamage.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Refused, corruptOpen.Status);
                Assert.Equal(RecordFault.Corrupt, corruptOpen.Fault);
                Assert.Equal(healthy.Length, new FileInfo(arrangement.CommandsPath).Length);

                File.WriteAllBytes(arrangement.CommandsPath, healthy);
                IRecordControl restored;
                IRecordCommands restoredCommands;
                IRecordRead restoredRead;
                arrangement.Course(out restored, out restoredCommands, out restoredRead);
                RecordOpenAnswer reopened = restored.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, reopened.Status);
                Assert.Equal("meaning-F", reopened.Activation.MeaningDigest);
            }
        }

        //◆ Open tells a refused source from an unavailable one. A stream whose own head frame names a different
        //◆ activation than the binding asked for is a rejection of what the caller named, so it is Refused with the
        //◆ fault saying which rejection it was. A folder that cannot be created is a genuine I/O failure: nothing the
        //◆ caller named is wrong, so it stays Unavailable and is never reported as a refusal.
        //◇ This is the shared mapping's negative control. Without it, a fallback that answered Unavailable for every
        //◇ failure, or one that answered Refused for every failure, would both look correct at this surface.
        [Fact]
        public void Open_SeparatesARefusedSourceFromAnUnavailableOne()
        {
            using (var arrangement = new RecordCourseArrangement("open-status"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordRead read;
                arrangement.Course(out control, out commands, out read);
                control.Open(arrangement.Binding, RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None);
                commands.Activate(arrangement.Activation("meaning-L"), arrangement.Cut(), CancellationToken.None);
                RecordCloseAnswer released = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(released.CommandsClosed && released.EvidenceClosed);

                IRecordControl foreign;
                IRecordCommands foreignCommands;
                IRecordRead foreignRead;
                arrangement.Course(out foreign, out foreignCommands, out foreignRead);
                RecordOpenAnswer disagreeing = foreign.Open(arrangement.ForeignActivationBinding(),
                    RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Refused, disagreeing.Status);
                Assert.Equal(RecordFault.ForeignBinding, disagreeing.Fault);
                Assert.Null(disagreeing.Commands);
                Assert.Null(disagreeing.Activation);

                IRecordControl blocked;
                IRecordCommands blockedCommands;
                IRecordRead blockedRead;
                arrangement.Course(out blocked, out blockedCommands, out blockedRead);
                RecordOpenAnswer unreachable = blocked.Open(arrangement.BlockedFolderBinding("open"),
                    RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Unavailable, unreachable.Status);
                Assert.Equal(RecordFault.IoFailure, unreachable.Fault);
                Assert.Null(unreachable.Commands);

                //◆ The original record is untouched by either refusal and still opens with its accepted activation.
                IRecordControl healthy;
                IRecordCommands healthyCommands;
                IRecordRead healthyRead;
                arrangement.Course(out healthy, out healthyCommands, out healthyRead);
                RecordOpenAnswer reopened = healthy.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, reopened.Status);
                Assert.Equal("meaning-L", reopened.Activation.MeaningDigest);
            }
        }

        //◆ A lapsed original cut stops the next submission before any byte is written, while the owned close of this
        //◆ course's files still completes after that cut.
        //◇ The cut is lapsed by construction, so the boundary is established positively and never by a sleep.
        [Fact]
        public void Write_RefusesANewSubmissionAfterTheOriginalCutWhileOwnedCloseStillCompletes()
        {
            using (var arrangement = new RecordCourseArrangement("elapsed"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordRead read;
                arrangement.Course(out control, out commands, out read);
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

        //◆ A submitted append whose flush did not prove durable gives no durable acknowledgement and hands back no
        //◆ fact, while its row and prefix are accepted at the place the bytes occupy. The exact retry therefore
        //◆ re-flushes that same prefix instead of appending a second copy, and only then answers Existing.
        //◇ The flush is refused at this unit's own file port, which is controlled evidence about this course's
        //◇ ordering. It is not proof that an operating-system flush stalled or failed in the field; a genuinely held
        //◇ native return stays a separate obligation.
        [Fact]
        public void Write_AnswersUncertainUntilAnExactRetryReflushesTheSubmittedPrefix()
        {
            using (var arrangement = new RecordCourseArrangement("uncertain-reflush"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                IRecordControl control;
                IRecordCommands commands;
                IRecordRead read;
                arrangement.InstrumentedCourse(ports, out control, out commands, out read);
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
                //◆ Uncertain acknowledges nothing: no fact is handed back, because only a proved flush does that.
                Assert.Null(uncertain.Command);
                Assert.Equal(appendsBefore + 1, ports.Appends);
                Assert.Equal(flushesBefore + 1, ports.Flushes);

                CommandWriteAnswer converged = commands.Admit(arrangement.Admission("adm-6", 1L, "#user"),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, converged.Write.Status);
                Assert.Equal("#user", converged.Command.Admission.Meaning.OriginalTarget);
                //◆ The retry re-flushed that same submitted prefix before answering Existing, and appended nothing:
                //◆ one more flush with no further append. A second copy of the row would break the sequence chain.
                Assert.Equal(appendsBefore + 1, ports.Appends);
                Assert.Equal(flushesBefore + 2, ports.Flushes);

                CommandWriteAnswer settled = commands.Admit(arrangement.Admission("adm-6", 1L, "#user"),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, settled.Write.Status);
                //◆ Once the prefix is proved durable there is nothing left to re-flush, so a further retry adds no
                //◆ flush at all; the re-flush is owed exactly while durability is unproved.
                Assert.Equal(appendsBefore + 1, ports.Appends);
                Assert.Equal(flushesBefore + 2, ports.Flushes);

                CommandWriteAnswer conflicting = commands.Admit(arrangement.Admission("adm-6", 1L, "#other"),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, conflicting.Write.Status);
                Assert.Equal(appendsBefore + 1, ports.Appends);

                control.Close(arrangement.Cut(), CancellationToken.None);
                IRecordControl reopened;
                IRecordCommands reopenedCommands;
                IRecordRead reopenedRead;
                arrangement.Course(out reopened, out reopenedCommands, out reopenedRead);
                RecordOpenAnswer again = reopened.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, again.Status);
                Assert.Equal(2L, again.Commands.LastSequence);
                Assert.Equal(FactWriteStatus.Existing, reopenedCommands.Admit(arrangement.Admission("adm-6", 1L,
                    "#user"), arrangement.Cut(), CancellationToken.None).Write.Status);
            }
        }

        //◆ No operation may claim a durable Existing while this tenure holds an unproved flush, including the answers
        //◆ Issue gives from an already accepted issuance or result row. The exact retry settles that original prefix
        //◆ before claiming anything, never re-appends and never issues a second FreshIssued; a flush that fails again
        //◆ stays Uncertain, and a healthy flush converges.
        //◇ The flush is refused at this unit's own file port, which is controlled evidence about this course's
        //◇ ordering, not proof that an operating-system flush stalled or failed.
        [Fact]
        public void Issue_SettlesTheUnprovedPrefixBeforeAnsweringExistingFromAnAcceptedRow()
        {
            using (var arrangement = new RecordCourseArrangement("issue-settle"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                IRecordControl control;
                IRecordCommands commands;
                IRecordRead read;
                arrangement.InstrumentedCourse(ports, out control, out commands, out read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-K"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admission = arrangement.Admission("adm-10", 1L, "#user");
                Assert.Equal(FactWriteStatus.Committed, commands.Admit(admission, arrangement.Cut(),
                    CancellationToken.None).Write.Status);
                int appends = ports.Appends;
                int flushes = ports.Flushes;

                //◆ The issuance row lands but its flush is refused: no dispatch permission is granted at all.
                ports.FaultNextFlush();
                IssueAnswer uncertain = commands.Issue(admission.Reference, arrangement.Operation("#user"),
                    "attempt-1", EffectReason.First, "first", arrangement.Cut(), CancellationToken.None);
                Assert.Equal(IssueStatus.Uncertain, uncertain.Status);
                Assert.Equal(FactWriteStatus.Uncertain, uncertain.Write.Status);
                Assert.Null(uncertain.Issuance);
                Assert.Equal(appends + 1, ports.Appends);
                Assert.Equal(flushes + 1, ports.Flushes);

                //◆ The retry would reach the accepted issuance row, but durability is still unproved and the flush
                //◆ fails again, so it stays Uncertain rather than claiming Existing, and it appends nothing.
                ports.FaultNextFlush();
                IssueAnswer stillUncertain = commands.Issue(admission.Reference, arrangement.Operation("#user"),
                    "attempt-1", EffectReason.First, "first", arrangement.Cut(), CancellationToken.None);
                Assert.Equal(IssueStatus.Uncertain, stillUncertain.Status);
                Assert.Equal(FactWriteStatus.Uncertain, stillUncertain.Write.Status);
                Assert.Null(stillUncertain.Issuance);
                Assert.Equal(appends + 1, ports.Appends);
                Assert.Equal(flushes + 2, ports.Flushes);

                //◆ A healthy flush settles that original prefix, and only then is the original accepted issuance
                //◆ handed back. Never a second FreshIssued and never a second append.
                IssueAnswer converged = commands.Issue(admission.Reference, arrangement.Operation("#user"),
                    "attempt-1", EffectReason.First, "first", arrangement.Cut(), CancellationToken.None);
                Assert.Equal(IssueStatus.ExistingIssuance, converged.Status);
                Assert.Equal(FactWriteStatus.Existing, converged.Write.Status);
                Assert.Equal("attempt-1", converged.Issuance.AttemptId);
                Assert.Equal(appends + 1, ports.Appends);
                Assert.Equal(flushes + 3, ports.Flushes);

                //◆ Once proved durable there is nothing left to settle, so a further retry adds no flush.
                IssueAnswer again = commands.Issue(admission.Reference, arrangement.Operation("#user"), "attempt-2",
                    EffectReason.ProvenIdempotent, "retry", arrangement.Cut(), CancellationToken.None);
                Assert.Equal(IssueStatus.ExistingIssuance, again.Status);
                Assert.Equal("attempt-1", again.Issuance.AttemptId);
                Assert.Equal(appends + 1, ports.Appends);
                Assert.Equal(flushes + 3, ports.Flushes);

                //◆ The same owning check guards a result row: its unproved flush withholds every later durable
                //◆ answer until the prefix settles.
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

        //◆ A close requested while this course's own Commands operation is in flight is refused Busy and releases
        //◆ nothing; the in-flight append still completes, and an ordinary close afterwards retires both streams.
        //◇ The close is made from inside the course's own append through its file port, so the operation really is in
        //◇ flight and the refusal is observed rather than argued from the Interlocked gate. It is single-threaded
        //◇ controlled evidence about this Protocol: a true concurrent race and a native in-flight refusal inside the
        //◇ file itself remain separate obligations.
        [Fact]
        public void Close_IsRefusedBusyWhileThisCoursesOwnCommandsOperationIsInFlight()
        {
            using (var arrangement = new RecordCourseArrangement("close-in-flight"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                IRecordControl control;
                IRecordCommands commands;
                IRecordRead read;
                arrangement.InstrumentedCourse(ports, out control, out commands, out read);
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

        //◆ Keep a valid Commands prefix when Evidence is absent and when it is damaged, and tell those two apart:
        //◆ absence is Read with Missing, damage is Incomplete or Unavailable with a damage fault. Neither answer is
        //◆ an empty healthy Evidence source, and neither is decided by Evidence being null alone.
        //◇ The sources are fresh isolated physical copies of the closed origin, so omitting or damaging one stream
        //◇ never touches the origin bytes. A copy establishes nothing about the original host's release.
        [Fact]
        public void ReadSources_KeepsValidCommandsAndSeparatesAbsentEvidenceFromDamagedEvidence()
        {
            using (var arrangement = new RecordCourseArrangement("evidence-tuple"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordRead read;
                arrangement.Course(out control, out commands, out capture, out read);
                control.Open(arrangement.Binding, RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None);
                commands.Activate(arrangement.Activation("meaning-J"), arrangement.Cut(), CancellationToken.None);
                commands.Admit(arrangement.Admission("adm-8", 1L, "#user"), arrangement.Cut(),
                    CancellationToken.None);
                //◆ The origin must actually have an Evidence stream for the damaged-copy partitions below to be
                //◆ about damage rather than about laziness, so this case produces one through the public capture
                //◆ port before closing. An Evidence file this course never wrote would simply be absent.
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

                //◆ A healthy Commands stream standing where Evidence belongs is not an Evidence source: its own head
                //◆ frame states which stream it is, so the substitution is refused as a foreign binding rather than
                //◆ decoded with the Commands reader or read as an empty healthy Evidence stream.
                StorageRoot swapped = arrangement.CopiedRoot("evidence-swapped", true);
                File.Copy(Path.Combine(swapped.Identity, arrangement.ExecutionId, "commands.mrf"),
                    arrangement.CopiedEvidencePath(swapped), true);
                SourceRead foreignStream = read.ReadSources(swapped, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Unavailable, foreignStream.Status);
                Assert.Equal(RecordFault.ForeignBinding, foreignStream.Fault);
                Assert.Null(foreignStream.Evidence);
                Assert.NotNull(foreignStream.Commands);

                //◆ The origin's own Evidence stream is untouched by any of the copies above.
                SourceRead origin = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, origin.Status);
                Assert.Equal(whole.Evidence.SourceId, origin.Evidence.SourceId);
                Assert.Equal(whole.Evidence.End, origin.Evidence.End);
            }
        }

        //◆ A completed command is recorded against its admission, with an effect issuance only when one was
        //◆ recorded. A result with no issuance commits, latches its terminal in the same frame, converges on an exact
        //◆ retry and conflicts on a changed one, survives reopen, and still authorizes no late effect. The command's
        //◆ admission stays required, the supplied reference must name that exact command, and an attempt identifier
        //◆ is accepted only when it names the issuance actually recorded.
        //◇ A null issuance records that no state-changing effect issuance exists. It does not say nothing was
        //◇ performed: the read-only leg supplies real provider reads and polls with no attempt, exactly as
        //◇ Surface.Offered___BrowserEffects.cs and PageLifecycle.Valid permit, and Record stores them unchanged.
        //◆ This is own-Unit contract handling. It is not a real Browser or Line join.
        [Fact]
        public void RecordResult_RecordsResultsWithAndWithoutAnEffectIssuanceAgainstTheirAdmission()
        {
            using (var arrangement = new RecordCourseArrangement("no-issuance"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordRead read;
                arrangement.Course(out control, out commands, out read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-M"), arrangement.Cut(), CancellationToken.None);

                //◆ No admission at all: a result has nothing to name, whatever attempt it claims.
                CommandWriteAnswer unadmitted = commands.RecordResult(
                    new CommandReference(arrangement.ExecutionId, "adm-never", 9L), null,
                    arrangement.LocallyFailed("never admitted"), ContinuationKind.Stop, 0, null, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, unadmitted.Write.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, unadmitted.Write.Fault);
                Assert.Null(unadmitted.Command);

                //◆ An admitted command that failed locally, with no provider ever reached and no issuance recorded.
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

                //◆ A foreign reference and a claimed attempt that no issuance supports are both refused.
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

                //◆ The canonical rules are unchanged by the absent issuance: an exact retry converges and any
                //◆ changed field conflicts.
                Assert.Equal(FactWriteStatus.Existing, commands.RecordResult(local.Reference, null,
                    arrangement.LocallyFailed("90001ms is outside the accepted range"), ContinuationKind.Stop, 1,
                    proposal, arrangement.Cut(), CancellationToken.None).Write.Status);
                Assert.Equal(FactWriteStatus.Conflict, commands.RecordResult(local.Reference, null,
                    arrangement.LocallyFailed("a different reason"), ContinuationKind.Stop, 1, proposal,
                    arrangement.Cut(), CancellationToken.None).Write.Status);

                //◆ A command whose effect was issued still requires exactly that attempt.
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

                //◆ A successful read-only verification: real reads and polls were performed and no effect issuance
                //◆ was recorded, so the observed work is kept and the attempt stays absent.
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

                //◆ Reopen decodes the no-issuance result rows as facts, not as damage, and a late Issue can never
                //◆ authorize an effect from one.
                IRecordControl reopened;
                IRecordCommands reopenedCommands;
                IRecordRead reopenedRead;
                arrangement.Course(out reopened, out reopenedCommands, out reopenedRead);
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
                ICommandFactReader reader;
                Assert.Equal(RecordReadStatus.Read, reopenedRead.OpenCommands(arrangement.Root, sources.Commands,
                    out reader, arrangement.Cut(), CancellationToken.None));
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

        //◆ A retained unknown and a later observed result are two accepted facts, each in its own slot. The unknown
        //◆ converges on its exact retry and conflicts on a changed meaning, a reply lost after the result landed
        //◆ still converges rather than conflicting, a new unknown after an accepted result is refused, and no retry
        //◆ of either ever yields a second FreshIssued. A read-only loss keeps no issuance and still denies a fresh
        //◆ effect, because the command may in fact have completed.
        [Fact]
        public void RecordUncertainty_RetainsTheUnknownBesideALaterObservedResult()
        {
            using (var arrangement = new RecordCourseArrangement("uncertainty"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordRead read;
                arrangement.Course(out control, out commands, out read);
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

                //◆ The unknown did not take the result slot, so the later observed result is accepted beside it.
                CommandWriteAnswer settled = commands.RecordResult(dispatched.Reference, "attempt-1",
                    arrangement.Succeeded("provider-ok"), ContinuationKind.Continue, 0, null, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, settled.Write.Status);
                Assert.Equal(CommandStage.Completed, settled.Command.Stage);

                //◆ A reply to the unknown lost after the result landed still converges on its own accepted row.
                Assert.Equal(FactWriteStatus.Existing, commands.RecordUncertainty(dispatched.Reference, "attempt-1",
                    UncertaintyKind.CompletionUnobserved, arrangement.LostObservations("provider-ok"),
                    ContinuationKind.Continue, 0, null, arrangement.Cut(), CancellationToken.None).Write.Status);

                //◆ A read-only loss: no effect was issued, so no attempt is named, and a fresh effect stays denied.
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

                //◆ A new unknown for a command whose result this course already accepted is refused.
                CommandAdmission done = arrangement.Admission("adm-32", 3L, "#done");
                commands.Admit(done, arrangement.Cut(), CancellationToken.None);
                commands.RecordResult(done.Reference, null, arrangement.Succeeded("provider-ok"),
                    ContinuationKind.Continue, 0, null, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, commands.RecordUncertainty(done.Reference, null,
                    UncertaintyKind.DeliveryUnconfirmed, arrangement.LostObservations("provider-ok"),
                    ContinuationKind.Stop, 0, null, arrangement.Cut(), CancellationToken.None).Write.Status);

                control.Close(arrangement.Cut(), CancellationToken.None);
                IRecordControl reopened;
                IRecordCommands reopenedCommands;
                IRecordRead reopenedRead;
                arrangement.Course(out reopened, out reopenedCommands, out reopenedRead);
                Assert.Equal(RecordOpenStatus.Opened, reopened.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                SourceRead sources = reopenedRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                ICommandFactReader reader;
                reopenedRead.OpenCommands(arrangement.Root, sources.Commands, out reader, arrangement.Cut(),
                    CancellationToken.None);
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

        //◆ A lifecycle fact and unassigned diagnostics are accepted on their own identities, a handoff binds the
        //◆ Evidence prefix this course accepted and answers with the Commands prefix as it stands after its own row,
        //◆ and only a real deny-writer probe at the original location witnesses release: it is Busy while the writer
        //◆ holds the file, WriterExcluded with the bound handoff once it has actually released, and refused for a
        //◆ copied root because the stream's own head frame names the original.
        //◇ Accepting a handoff is not release. The witness here is an ordinary file open that Windows refuses while
        //◇ any writer holds the file; it is not an operating-system stall claim and no machine object is used.
        [Fact]
        public void BindHandoff_BindsAcceptedEvidenceAndOnlyAnOriginProbeWitnessesRelease()
        {
            using (var arrangement = new RecordCourseArrangement("handoff"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordRead read;
                arrangement.Course(out control, out commands, out capture, out read);
                RecordOpenAnswer opened = control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, opened.Status);
                commands.Activate(arrangement.Activation("meaning-O"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admitted = arrangement.Admission("adm-30", 1L, "#user");
                commands.Admit(admitted, arrangement.Cut(), CancellationToken.None);

                //◆ A handoff can only bind an Evidence prefix this course actually accepted, and Open accepts none,
                //◆ so this case establishes Evidence through the public capture port first. The accepted prefix is
                //◆ the one that write itself answered with.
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
                //◆ A lifecycle observation may not be attributed to a command this course never admitted.
                Assert.Equal(RecordFault.PrerequisiteMissing, commands.RecordLifecycle(
                    arrangement.Lifecycle("life-2", LifecycleFactKind.Cleanup,
                        new CommandReference(arrangement.ExecutionId, "adm-never", 8L)), null, arrangement.Cut(),
                    CancellationToken.None).Fault);

                //◆ Session diagnostics are an Evidence fact now, not a Commands one: this converges/conflicts on
                //◆ the Evidence stream's own row and adds nothing to the Commands sequence counted below. This
                //◆ committed row is now the latest accepted Evidence prefix, and the handoff below must bind it.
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

                //◆ A changed Evidence prefix conflicts; the accepted one binds and the answer carries the Commands
                //◆ prefix after this very row, which no row can contain a digest of.
                Assert.Equal(RecordFault.ForeignBinding, commands.BindHandoff(
                    arrangement.Handoff("handoff-1", new RecordPrefix(arrangement.Binding, RecordStream.Evidence,
                        "not-this-source", 48L, 1L, evidence.ChainDigest), RecordFault.None),
                    arrangement.Cut(), CancellationToken.None).Fault);
                FactWriteAnswer bound = commands.BindHandoff(
                    arrangement.Handoff("handoff-1", evidence, RecordFault.None), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, bound.Status);
                Assert.NotNull(bound.Prefix);
                Assert.Equal(RecordStream.Commands, bound.Prefix.Stream);
                //◆ Independently counted committed Commands rows after the Commands stream head (seq0): Activate(1),
                //◆ Admit(2), RecordLifecycle("life-1")(3), BindHandoff("handoff-1")(4). Every repeat or refused
                //◆ call above (life-1 retry, life-2 foreign, the wrong-Evidence handoff) converges or is refused
                //◆ before WriteRow and appends nothing. The committed RecordSample and RecordSessionDiagnostics
                //◆ rows belong to the Evidence stream, which keeps its own head and its own sequence space, so
                //◆ they add nothing to this count.
                Assert.Equal(4L, bound.Prefix.LastSequence);

                //◆ The writer still holds Commands, so a real origin probe cannot witness a release.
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
                //◆ Two Evidence rows precede the bound prefix now: RecordSample(1), RecordSessionDiagnostics(2).
                Assert.Equal(2L, released.Handoff.Evidence.LastSequence);
                Assert.Equal(7731, released.Handoff.Host.Pid);

                //◆ A copied package cannot witness the origin's release: the stream's own head frame names the
                //◆ original root, so a binding rooted at the copy is refused rather than answered.
                var copiedBinding = new ExecutionBinding(copied, arrangement.ExecutionId,
                    arrangement.Binding.ActivationId);
                ReleaseRead fromCopy = read.ReadReleasedHandoff(copiedBinding, bound.Prefix, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(ReleaseReadStatus.Refused, fromCopy.Status);
                Assert.Equal(RecordFault.ForeignBinding, fromCopy.Fault);
                Assert.Null(fromCopy.Handoff);

                //◆ A prefix this stream does not have is refused, never answered from a different extent.
                ReleaseRead shifted = read.ReadReleasedHandoff(arrangement.Binding,
                    new RecordPrefix(arrangement.Binding, RecordStream.Commands, bound.Prefix.SourceId,
                        bound.Prefix.End, bound.Prefix.LastSequence - 1L, bound.Prefix.ChainDigest),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(ReleaseReadStatus.Refused, shifted.Status);
                Assert.Equal(RecordFault.ForeignBinding, shifted.Fault);
            }
        }

        //◆ A close request is not an ended custody. When a handle this course asked to close answers Owed, the course
        //◆ keeps that exact handle, acquires no new native custody, and refuses to report itself retired or release
        //◆ Commands exclusion until its own cleanup observes the end. Once the end is observed, the same close
        //◆ retires both streams, so the owed handle has a real owner and a real join point rather than being dropped.
        //◇ The port answer is faulted while the real close still forwards, so this establishes what the Protocol does
        //◇ with an Owed answer and in what order. It establishes nothing about operating-system custody: no handle is
        //◇ actually stuck, and a scripted close is not an operating-system proof.
        [Fact]
        public void Close_RetainsAHandleAnsweredOwedUntilItsOwnCleanupObservesTheEnd()
        {
            using (var arrangement = new RecordCourseArrangement("owed-custody"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                IRecordControl control;
                IRecordCommands commands;
                IRecordRead read;
                arrangement.InstrumentedCourse(ports, out control, out commands, out read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-P"), arrangement.Cut(), CancellationToken.None);

                //◆ ReadActivation takes exactly one probe through ReadHeader. Its own close is held Owed: the real
                //◆ close still forwards, so nothing is actually stuck, but the acknowledgement stays withheld across
                //◆ every attempt until the test itself releases it, never by an accidental second-call count.
                ports.HoldNextCloseOwed();
                ActivationRead established = read.ReadActivation(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                //◆ The probe's own scan already completed before its close was asked for, so this exact read is
                //◆ established; only its native custody is unobserved afterwards.
                Assert.Equal(RecordReadStatus.Read, established.Status);
                Assert.Equal("meaning-P", established.Activation.MeaningDigest);
                Assert.Equal(1L, established.Commands.LastSequence);

                //◆ Positively observe the retained duty: a second single-probe read's own Drain meets that still-held
                //◆ handle and refuses to acquire a new one, rather than silently reusing or ignoring it.
                ActivationRead blocked = read.ReadActivation(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Unavailable, blocked.Status);
                Assert.Equal(RecordFault.Unestablished, blocked.Fault);
                Assert.Null(blocked.Activation);

                //◆ Ordinary Commands progress is not blocked by an owed read probe: the Commands handle is this
                //◆ course's own and was never asked to close.
                Assert.Equal(FactWriteStatus.Committed, commands.Admit(arrangement.Admission("adm-40", 1L, "#user"),
                    arrangement.Cut(), CancellationToken.None).Write.Status);

                //◆ Release the acknowledgment and re-drive: the next attempt's own Drain observes the real end this
                //◆ time and proceeds, so healthy read progress resumes without a special later caller.
                ports.ReleaseHeldClose();
                ActivationRead recovered = read.ReadActivation(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, recovered.Status);
                Assert.Equal("meaning-P", recovered.Activation.MeaningDigest);
                Assert.Equal(2L, recovered.Commands.LastSequence);

                //◆ Close itself drains first; with the handle already retired by the re-drive above, it retires
                //◆ both streams normally.
                RecordCloseAnswer retired = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed);
                Assert.True(retired.EvidenceClosed);
                Assert.Equal(RecordFault.None, retired.Fault);

                //◆ A reopened course reads the accepted facts, so nothing was lost by the retained handle.
                IRecordControl reopened;
                IRecordCommands reopenedCommands;
                IRecordRead reopenedRead;
                arrangement.Course(out reopened, out reopenedCommands, out reopenedRead);
                RecordOpenAnswer again = reopened.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, again.Status);
                Assert.Equal(2L, again.Commands.LastSequence);
                Assert.Equal("meaning-P", again.Activation.MeaningDigest);
            }
        }

        //◆ Evidence is created by the first fact that actually needs it, never by Open, and from then on it is a real
        //◆ second append course: its own head, its own sequence space, its own source identity, convergence and
        //◆ conflict on its own keys, survival across close and reopen, and a bounded authenticated typed read that
        //◆ returns every observed quantity exactly as the sampler supplied it.
        //◇ Real files under this case's own root throughout: the absence before the first sample is the file genuinely
        //◇ not existing, and the roundtrip is bytes actually written, closed, reopened and authenticated.
        [Fact]
        public void RecordSample_EstablishesEvidenceLazilyAndRoundTripsEveryObservedQuantity()
        {
            using (var arrangement = new RecordCourseArrangement("evidence-lazy"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordRead read;
                arrangement.Course(out control, out commands, out capture, out read);
                RecordOpenAnswer opened = control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, opened.Status);
                //◆ Open established Commands and nothing else: no Evidence prefix, and no Evidence file on disk.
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

                //◆ The first Evidence fact creates the stream, writes its own head frame and lands at sequence one.
                FactWriteAnswer first = capture.RecordSample(arrangement.Sample("tick-1", 55.5), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, first.Status);
                Assert.Equal(RecordFault.None, first.Fault);
                Assert.Equal(RecordStream.Evidence, first.Prefix.Stream);
                Assert.Equal(1L, first.Prefix.LastSequence);
                Assert.True(File.Exists(arrangement.EvidencePath));
                Assert.Equal(first.Prefix.End, new FileInfo(arrangement.EvidencePath).Length);
                //◆ The distinct-stream guarantee, now that a real Evidence stream exists: the two streams have
                //◆ different head frames, so different source identities and different chains.
                Assert.NotEqual(opened.Commands.SourceId, first.Prefix.SourceId);
                Assert.NotEqual(opened.Commands.ChainDigest, first.Prefix.ChainDigest);

                //◆ The same convergence law as Commands, on Evidence's own keys.
                Assert.Equal(FactWriteStatus.Existing, capture.RecordSample(arrangement.Sample("tick-1", 55.5),
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, capture.RecordSample(arrangement.Sample("tick-1", 55.75),
                    arrangement.Cut(), CancellationToken.None).Status);

                //◆ A gap is the degradation half of the same course and takes the next Evidence sequence.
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

                //◆ An unassigned gap keeps its null reference: nothing invents an owner for it.
                Assert.Equal(FactWriteStatus.Committed, capture.RecordGap(arrangement.Gap("gap-2", GapKind.Unknown,
                    "the sampler's own standing was never observed", null), arrangement.Cut(),
                    CancellationToken.None).Status);

                //◆ A gap naming a command of a different execution is refused: the caller supplying a reference is
                //◆ not what makes the attribution lawful, and nothing is appended for it.
                long beforeForeign = new FileInfo(arrangement.EvidencePath).Length;
                FactWriteAnswer foreign = capture.RecordGap(arrangement.Gap("gap-3", GapKind.Missing, "elsewhere",
                    new CommandReference("exec-somewhere-else", "adm-50", 5L)), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, foreign.Status);
                Assert.Equal(RecordFault.ForeignBinding, foreign.Fault);
                Assert.Equal(beforeForeign, new FileInfo(arrangement.EvidencePath).Length);

                //◆ A lapsed original cut and a withdrawn caller each stop the next Evidence submission before any
                //◆ byte is written, exactly as they stop a Commands submission.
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

                //◆ Reopen is still lazy even though the Evidence file now exists, and the replay on first use
                //◆ restores the accepted Evidence rows: the exact retry converges and a new tick appends.
                IRecordControl reopened;
                IRecordCommands reopenedCommands;
                IRecordCapture reopenedCapture;
                IRecordRead reopenedRead;
                arrangement.Course(out reopened, out reopenedCommands, out reopenedCapture, out reopenedRead);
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

                //◆ The bounded authenticated typed read: four accepted facts over three pages of one, in order,
                //◆ then a clean end and no extra frame.
                SourceRead sources = reopenedRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(RecordFault.None, sources.Fault);
                Assert.Equal(4L, sources.Evidence.LastSequence);
                Assert.Equal(new FileInfo(arrangement.EvidencePath).Length, sources.Evidence.End);

                IEvidenceFactReader reader;
                Assert.Equal(RecordReadStatus.Read, reopenedRead.OpenEvidence(arrangement.Root, sources.Evidence,
                    out reader, out _, out _, arrangement.Cut(), CancellationToken.None));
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
                //◆ Busy and capacity stay two independently supplied quantities, neither derived from the other nor
                //◆ from the percentage beside them.
                Assert.Equal(TimeSpan.FromMilliseconds(8750), sample.ResourceSample.CpuBusyTime.Value);
                Assert.Equal(TimeSpan.FromMilliseconds(32000), sample.ResourceSample.CpuCapacityTime.Value);
                Assert.Equal(6442450944L, sample.ResourceSample.MemoryInUseBytes.Value);
                Assert.Equal(2147483648L, sample.ResourceSample.MemoryAvailableBytes.Value);
                //◆ An unavailable reading keeps its own disposition and the exact number supplied beside it, so a
                //◆ zero is never fabricated to stand for a missing quantity.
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
                //◆ The unassigned gap came back unassigned: no command was invented for it on the way through.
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

                //◆ A byte bound too small for the first frame refuses rather than returning a short healthy page.
                IEvidenceFactReader tight;
                Assert.Equal(RecordReadStatus.Read, reopenedRead.OpenEvidence(arrangement.Root, sources.Evidence,
                    out tight, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(tight);
                EvidencePage refused = tight.ReadNext(10, 8L, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Refused, refused.Status);
                Assert.Equal(RecordFault.Capacity, refused.Fault);
                Assert.Empty(refused.Facts);
                tight.Close(arrangement.Cut(), CancellationToken.None);
            }
        }

        //◆ An Evidence fault belongs to the Evidence operation that met it. A real obstruction at this execution's own
        //◆ Evidence file path refuses Evidence writes and nothing else: the course's Commands stream keeps committing,
        //◆ another execution in this same process records its Evidence normally, the obstruction is never rewritten,
        //◆ and a close still truthfully retires a course whose Evidence was never acquired.
        //◇ The stimulus is a real directory occupying the Evidence file's exact path, not a controlled port answer.
        //◇ Only that path is taken; the Commands file beside it in the same shared execution folder is untouched,
        //◇ which is what makes this about one stream rather than about the whole execution.
        [Fact]
        public void RecordSample_KeepsAnEvidenceOnlyPathFaultOutOfTheCommandsCourse()
        {
            using (var arrangement = new RecordCourseArrangement("evidence-fault"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordRead read;
                arrangement.Course(out control, out commands, out capture, out read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-R"), arrangement.Cut(), CancellationToken.None);
                arrangement.BlockThisExecutionsEvidenceFilePath();

                //◆ Establish the fault positively: the Evidence write cannot acquire its file, and says so as a
                //◆ genuine I/O failure rather than as a refusal of anything the caller named.
                FactWriteAnswer blocked = capture.RecordSample(arrangement.Sample("tick-R", 12.0),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Unavailable, blocked.Status);
                Assert.Equal(RecordFault.IoFailure, blocked.Fault);
                Assert.Null(blocked.Prefix);
                Assert.True(Directory.Exists(arrangement.EvidencePath));

                //◆ Ordinary Commands progress is untouched by it, both the facts already accepted and new ones.
                CommandAdmission admission = arrangement.Admission("adm-60", 1L, "#user");
                Assert.Equal(FactWriteStatus.Committed, commands.Admit(admission, arrangement.Cut(),
                    CancellationToken.None).Write.Status);
                Assert.Equal(IssueStatus.FreshIssued, commands.Issue(admission.Reference,
                    arrangement.Operation("#user"), "attempt-1", EffectReason.First, "first", arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, commands.RecordResult(admission.Reference, "attempt-1",
                    arrangement.Succeeded("provider-ok"), ContinuationKind.Continue, 0, null, arrangement.Cut(),
                    CancellationToken.None).Write.Status);

                //◆ The fault is this operation's own, so a later Evidence attempt is refused again on its own terms
                //◆ rather than from a latched whole-course standing.
                FactWriteAnswer stillBlocked = capture.RecordSample(arrangement.Sample("tick-R", 12.0),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Unavailable, stillBlocked.Status);
                Assert.Equal(RecordFault.IoFailure, stillBlocked.Fault);

                //◆ A different execution of this same process, beneath this same root, records its Evidence normally.
                ExecutionBinding sibling = arrangement.SiblingBinding();
                IRecordControl other;
                IRecordCommands otherCommands;
                IRecordCapture otherCapture;
                IRecordRead otherRead;
                arrangement.Course(out other, out otherCommands, out otherCapture, out otherRead);
                Assert.Equal(RecordOpenStatus.Opened, other.Open(sibling, RecordOpenPurpose.Live, arrangement.Cut(),
                    CancellationToken.None).Status);
                FactWriteAnswer healthy = otherCapture.RecordSample(arrangement.Sample("tick-S", 33.0),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, healthy.Status);
                Assert.Equal(1L, healthy.Prefix.LastSequence);
                Assert.True(other.Close(arrangement.Cut(), CancellationToken.None).EvidenceClosed);

                //◆ This course never acquired an Evidence handle, so there is nothing to close for it: closing
                //◆ reports both streams retired truthfully rather than hiding an obligation or inventing one.
                RecordCloseAnswer retired = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed);
                Assert.True(retired.EvidenceClosed);
                Assert.Equal(RecordFault.None, retired.Fault);
                //◆ Reading the course back keeps the usable Commands prefix and reports the Evidence source as
                //◆ unreachable, never as an empty healthy one.
                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.NotNull(sources.Commands);
                Assert.Equal(4L, sources.Commands.LastSequence);
                Assert.Null(sources.Evidence);
                Assert.NotEqual(RecordFault.None, sources.Fault);
            }
        }

        //◆ A close is not allowed to report retirement while any of this course's own native custody is unsettled:
        //◆ not while an Evidence operation of its own is in flight, not while a handle it asked to close is still
        //◆ owed, and not while another cleanup of its own owed handles is still acting. Once each actually ends, the
        //◆ same close retires both streams and healthy progress resumes.
        //◇ Every overlap is reached deterministically through this unit's own file port, reentrantly on one thread:
        //◇ no sleep, no clock ordinal and no hoped-for scheduling order. It is controlled evidence about this
        //◇ Protocol's ordering and join points, and establishes nothing about operating-system custody — no handle is
        //◇ actually stuck, and a true multithreaded race remains a separate obligation.
        [Fact]
        public void Close_IsRefusedWhileThisCoursesOwnEvidenceCustodyIsUnsettled()
        {
            using (var arrangement = new RecordCourseArrangement("evidence-custody"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordRead read;
                arrangement.InstrumentedCourse(ports, out control, out commands, out capture, out read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-T"), arrangement.Cut(), CancellationToken.None);

                //◆ Close asked from inside this course's own Evidence append, while that append is in flight: the
                //◆ Evidence slot is held, so nothing is released and nothing is reported retired.
                ports.CloseDuringNextAppend(control, RecordStream.Evidence);
                FactWriteAnswer sampled = capture.RecordSample(arrangement.Sample("tick-T", 44.0),
                    arrangement.Cut(), CancellationToken.None);
                RecordCloseAnswer duringAppend = ports.CloseDuringAppendAnswer;
                Assert.NotNull(duringAppend);
                Assert.False(duringAppend.CommandsClosed);
                Assert.False(duringAppend.EvidenceClosed);
                Assert.Equal(RecordFault.Busy, duringAppend.Fault);
                //◆ The in-flight Evidence work still completed on its own terms.
                Assert.Equal(FactWriteStatus.Committed, sampled.Status);
                Assert.Equal(1L, sampled.Prefix.LastSequence);
                RecordCloseAnswer settled = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(settled.CommandsClosed);
                Assert.True(settled.EvidenceClosed);

                //◆ Damage this course's Evidence bytes while it is closed, leaving Commands untouched.
                byte[] healthy = File.ReadAllBytes(arrangement.EvidencePath);
                byte[] damaged = new byte[healthy.Length];
                Array.Copy(healthy, damaged, healthy.Length);
                damaged[20] = (byte)(damaged[20] ^ 0x3C);
                File.WriteAllBytes(arrangement.EvidencePath, damaged);

                //◆ A fresh course opens normally: Commands does not read Evidence, so damaged Evidence cannot refuse
                //◆ an open at all.
                var second = new RecordFilePorts(arrangement.Clock);
                IRecordControl reopened;
                IRecordCommands reopenedCommands;
                IRecordCapture reopenedCapture;
                IRecordRead reopenedRead;
                arrangement.InstrumentedCourse(second, out reopened, out reopenedCommands, out reopenedCapture,
                    out reopenedRead);
                Assert.Equal(RecordOpenStatus.Opened, reopened.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);

                //◆ The first Evidence write acquires the file, fails to authenticate it and releases that handle.
                //◆ Its close acknowledgement is held, so the partially acquired handle stays this course's own owed
                //◆ custody, and the damaged bytes are left exactly as they are.
                second.HoldNextCloseOwed();
                FactWriteAnswer refused = reopenedCapture.RecordSample(arrangement.Sample("tick-U", 45.0),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, refused.Status);
                Assert.Equal(RecordFault.Corrupt, refused.Fault);
                Assert.Equal(damaged.Length, new FileInfo(arrangement.EvidencePath).Length);

                //◆ A close now would be reporting retirement over a handle whose end nobody has observed, so it is
                //◆ refused and releases nothing.
                RecordCloseAnswer owedClose = reopened.Close(arrangement.Cut(), CancellationToken.None);
                Assert.False(owedClose.CommandsClosed);
                Assert.False(owedClose.EvidenceClosed);

                //◆ Ordinary Commands progress is still unaffected by that owed Evidence handle.
                Assert.Equal(FactWriteStatus.Committed, reopenedCommands.Admit(arrangement.Admission("adm-70", 1L,
                    "#user"), arrangement.Cut(), CancellationToken.None).Write.Status);

                //◆ Positively reach the interleaving this cleanup has to survive: from inside the very handle close
                //◆ that the course's own cleanup is part-way through, a second operation of the same course arrives.
                //◆ It takes no stream slot of its own, so only the cleanup's own admission can stop it, and the
                //◆ cleanup has already emptied the owed set it is working through. It must therefore not read that
                //◆ emptied set as "nothing owed" and go on to acquire new native custody.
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
                Assert.False(stillOwed.CommandsClosed);
                Assert.False(stillOwed.EvidenceClosed);

                //◆ Once the acknowledgement is released, this course's own cleanup observes the real end and the same
                //◆ close retires both streams; a healthy successor then reads the undamaged Commands stream.
                second.ReleaseHeldClose();
                RecordCloseAnswer ended = reopened.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(ended.CommandsClosed);
                Assert.True(ended.EvidenceClosed);
                Assert.Equal(RecordFault.None, ended.Fault);

                IRecordControl successor;
                IRecordCommands successorCommands;
                IRecordRead successorRead;
                arrangement.Course(out successor, out successorCommands, out successorRead);
                RecordOpenAnswer again = successor.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, again.Status);
                Assert.Equal("meaning-T", again.Activation.MeaningDigest);
                Assert.Equal(2L, again.Commands.LastSequence);
            }
        }

        //◆ A window and a still are preserved whole: every promised frame field, both observed times, the content
        //◆ binding, the alternating representation, the clamped span, the mark, the profile digest, the trigger class,
        //◆ the obligation and the declared missing extents all come back exactly as the producer supplied them, in
        //◆ the producer's own frame order. The canonical retry converges and any changed field conflicts, and a
        //◆ command of another execution is refused rather than recorded.
        //◇ Record promises these facts; it forms no frame union, no second catalogue and no path registry, and it
        //◇ never opens or decodes the media behind a declared relative path. Those bytes are the caller's own flushed
        //◇ promise, so nothing here asserts anything about them.
        [Fact]
        public void RecordWindow_RoundTripsEveryPromisedFrameFieldAndConvergesOnItsOwnKey()
        {
            using (var arrangement = new RecordCourseArrangement("window-roundtrip"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordRead read;
                arrangement.Course(out control, out commands, out capture, out read);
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

                //◆ The canonical laws, unchanged on these keys: an exact retry converges and one changed field
                //◆ conflicts without replacing the accepted fact.
                Assert.Equal(FactWriteStatus.Existing, capture.RecordWindow(
                    arrangement.Window("window-1", admission.Reference, 3), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, capture.RecordWindow(
                    arrangement.Window("window-1", admission.Reference, 4), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Existing, capture.RecordStill(
                    arrangement.Still("still-1", admission.Reference), arrangement.Cut(),
                    CancellationToken.None).Status);

                //◆ A command of another execution is refused for both families and appends nothing, exactly as a gap
                //◆ naming a foreign execution is.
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

                IRecordControl reopened;
                IRecordCommands reopenedCommands;
                IRecordCapture reopenedCapture;
                IRecordRead reopenedRead;
                arrangement.Course(out reopened, out reopenedCommands, out reopenedCapture, out reopenedRead);
                Assert.Equal(RecordOpenStatus.Opened, reopened.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                //◆ The replay on first Evidence use restored both keys, so the exact retries still converge.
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
                IEvidenceFactReader reader;
                Assert.Equal(RecordReadStatus.Read, reopenedRead.OpenEvidence(arrangement.Root, sources.Evidence,
                    out reader, out _, out _, arrangement.Cut(), CancellationToken.None));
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

                //◆ Every frame field, in the producer's own order, including the alternating representation and the
                //◆ per-frame content binding and times, so a shared or dropped field would be caught.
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

        //◆ A capture closure binds exactly the window, still and gap identities its producer supplied, refuses to
        //◆ seal over a name this course never recorded, and once accepted is an immutable snapshot: new window and
        //◆ still promises and a second differing closure are refused Closed, while an exact retry of an already
        //◆ accepted key still converges. The seal is derived from the accepted row, so it survives close and reopen.
        //◆ It seals neither the resource series nor the generic gap family: both keep recording while this writer is
        //◆ live, and a later gap does not amend the closure's own GapIds snapshot. Ordinary Commands is untouched.
        //◇ The scope is read from the contract, not assumed. A GapFact is generic — its source is a plain string and
        //◇ its command and window are nullable — so it also carries a missing resource sample, which REQ-016/O75
        //◇ requires to stay an explicit gap; and CaptureClosure's fields name no sample at all. Record infers no
        //◇ global evidence completeness from a closure marker, and tells no gap apart by its source name.
        [Fact]
        public void CloseCapture_BindsTheSuppliedSetsAndSealsNewWindowAndStillPromisesOnly()
        {
            using (var arrangement = new RecordCourseArrangement("capture-seal"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordRead read;
                arrangement.Course(out control, out commands, out capture, out read);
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

                //◆ A closure may not name a window, still or gap this course never recorded: it is refused with the
                //◆ missing prerequisite and appends nothing, rather than sealing a set that was never established.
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

                //◆ New frame-producing promises are sealed: one more window or still is refused.
                Assert.Equal(RecordFault.Closed, capture.RecordWindow(
                    arrangement.Window("window-b", admission.Reference, 2), arrangement.Cut(),
                    CancellationToken.None).Fault);
                Assert.Equal(RecordFault.Closed, capture.RecordStill(
                    arrangement.Still("still-b", admission.Reference), arrangement.Cut(),
                    CancellationToken.None).Fault);
                //◆ A second, differing closure is refused too; the accepted one stays the capture's own closure.
                Assert.Equal(RecordFault.Closed, capture.CloseCapture(arrangement.Closure("capture-2",
                    ImmutableArray.Create("window-a"), ImmutableArray.Create("still-a"),
                    ImmutableArray.Create("gap-a")), arrangement.Cut(), CancellationToken.None).Fault);

                //◆ An exact retry of an already accepted key still converges across the seal, including the closure.
                Assert.Equal(FactWriteStatus.Existing, capture.RecordWindow(
                    arrangement.Window("window-a", admission.Reference, 2), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Existing, capture.CloseCapture(closure, arrangement.Cut(),
                    CancellationToken.None).Status);

                //◆ A generic gap is still recordable after the seal, with no command and no window of its own: this
                //◆ is the shape a missing resource sample takes, and REQ-016/O75 requires it to stay an explicit
                //◆ gap while this writer is live. It is accepted as its own fact and amends nothing already sealed.
                FactWriteAnswer lateGap = capture.RecordGap(arrangement.Gap("gap-late", GapKind.Unavailable,
                    "a resource sample was not taken in this interval", null), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, lateGap.Status);
                Assert.Equal(6L, lateGap.Prefix.LastSequence);

                //◆ The resource series is not part of what a closure bound either, so sampling continues: a Required
                //◆ per-run obligation stays recordable to the end of the execution.
                FactWriteAnswer afterSeal = capture.RecordSample(arrangement.Sample("tick-b", 19.0),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, afterSeal.Status);
                Assert.Equal(7L, afterSeal.Prefix.LastSequence);
                //◆ Ordinary Commands never depended on any of this.
                Assert.Equal(FactWriteStatus.Committed, commands.Admit(arrangement.Admission("adm-92", 2L, "#after"),
                    arrangement.Cut(), CancellationToken.None).Write.Status);
                control.Close(arrangement.Cut(), CancellationToken.None);

                //◆ The seal is derived from the accepted CaptureClosed row, so a replay restores it: a fresh course
                //◆ still refuses a new capture fact and still accepts a sample.
                IRecordControl reopened;
                IRecordCommands reopenedCommands;
                IRecordCapture reopenedCapture;
                IRecordRead reopenedRead;
                arrangement.Course(out reopened, out reopenedCommands, out reopenedCapture, out reopenedRead);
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

                //◆ The closure reads back with the exact sets supplied, in the order supplied: nothing was added,
                //◆ removed, sorted or deduplicated on the way through. The typed reader sees both that unchanged
                //◆ original closure and the later gap beside it, as two separate facts.
                SourceRead sources = reopenedRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                IEvidenceFactReader reader;
                Assert.Equal(RecordReadStatus.Read, reopenedRead.OpenEvidence(arrangement.Root, sources.Evidence,
                    out reader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                EvidencePage page = reader.ReadNext(20, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                //◆ Independently counted committed Evidence facts after the head: window-a(1), still-a(2), gap-a(3),
                //◆ tick-a(4), capture-1(5), gap-late(6), tick-b(7), tick-c(8). Every refused or converged call in
                //◆ between appends nothing.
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
                //◆ Still exactly the one gap its producer declared: the later gap did not amend this snapshot.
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

        //◆ One row holds one window, so a frame set beyond the declared row bound is answered Capacity explicitly and
        //◆ nothing is appended. A window at the capture policy's own per-window frame maximum fits that bound and
        //◆ roundtrips whole, which is the measurement that makes the refusal a real boundary rather than an
        //◆ arbitrary one. Splitting or re-cadencing an oversized window is the capture owner's decision.
        //◇ The bound is enforced while the payload is being written, so the refused window is never serialized past
        //◇ the row bound in order to discover that it does not fit.
        [Fact]
        public void RecordWindow_AnswersCapacityForAFrameSetBeyondTheDeclaredRowBound()
        {
            using (var arrangement = new RecordCourseArrangement("window-capacity"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordRead read;
                arrangement.Course(out control, out commands, out capture, out read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-Y"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admission = arrangement.Admission("adm-93", 1L, "#capture");
                commands.Admit(admission, arrangement.Cut(), CancellationToken.None);

                //◆ The arrangement's own policy terms declare 400 frames per window, so that is the dense case a
                //◆ current capture can actually produce. It commits in one row.
                FactWriteAnswer dense = capture.RecordWindow(
                    arrangement.Window("window-dense", admission.Reference, 400), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, dense.Status);
                Assert.Equal(1L, dense.Prefix.LastSequence);
                long grown = new FileInfo(arrangement.EvidencePath).Length;
                //◆ Independently derived bounds: 400 frames each carrying an identity, a relative path, a 58
                //◆ character content digest, a session and two observed times cannot cost less than 250 bytes, and
                //◆ the whole row committed so it must be inside the declared bound. A window whose frames were
                //◆ silently dropped would fall below the floor.
                Assert.True(grown > 400L * 250L, "the dense window did not carry its frames: " + grown.ToString());
                Assert.True(grown < arrangement.MaximumRowBytes,
                    "the dense window exceeded the row bound: " + grown.ToString());

                //◆ A frame set an order of magnitude larger cannot fit one row and is refused explicitly, with no
                //◆ byte appended and no partial window left behind.
                FactWriteAnswer oversize = capture.RecordWindow(
                    arrangement.Window("window-oversize", admission.Reference, 4096), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, oversize.Status);
                Assert.Equal(RecordFault.Capacity, oversize.Fault);
                Assert.Null(oversize.Prefix);
                Assert.Equal(grown, new FileInfo(arrangement.EvidencePath).Length);

                //◆ The refusal left the course healthy: the accepted dense window still converges, a smaller window
                //◆ still commits, and ordinary Commands is untouched.
                Assert.Equal(FactWriteStatus.Existing, capture.RecordWindow(
                    arrangement.Window("window-dense", admission.Reference, 400), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, capture.RecordWindow(
                    arrangement.Window("window-small", admission.Reference, 2), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, commands.Admit(arrangement.Admission("adm-94", 2L, "#after"),
                    arrangement.Cut(), CancellationToken.None).Write.Status);

                //◆ A page bound too small for the dense window's own row refuses explicitly rather than returning a
                //◆ short healthy page, and a sufficient bound then delivers it whole.
                control.Close(arrangement.Cut(), CancellationToken.None);
                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                IEvidenceFactReader tight;
                Assert.Equal(RecordReadStatus.Read, read.OpenEvidence(arrangement.Root, sources.Evidence, out tight, out _, out _,
                    arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(tight);
                EvidencePage refused = tight.ReadNext(10, 4096L, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Refused, refused.Status);
                Assert.Equal(RecordFault.Capacity, refused.Fault);
                Assert.Empty(refused.Facts);
                tight.Close(arrangement.Cut(), CancellationToken.None);

                IEvidenceFactReader whole;
                Assert.Equal(RecordReadStatus.Read, read.OpenEvidence(arrangement.Root, sources.Evidence, out whole, out _, out _,
                    arrangement.Cut(), CancellationToken.None));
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

        //◆ A job definition persists after the capture it unions has closed, keeps all six of its supplied fields
        //◆ verbatim through close and reopen, converges on its own key for an exact retry without adding a row, and
        //◆ conflicts on a changed payload. The persisted definition is the whole record of owed background video:
        private static void OpenRecovery(RecordCourseArrangement arrangement, ref IRecordControl control,
            out IRecordCommands commands, out IRecordCapture capture, out IRecordWork work, out IRecordRead read)
        {
            RecordCloseAnswer closed = control.Close(arrangement.Cut(), CancellationToken.None);
            Assert.True(closed.CommandsClosed && closed.EvidenceClosed);
            arrangement.Course(out control, out commands, out capture, out work, out read);
            Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                arrangement.Cut(), CancellationToken.None).Status);
        }

        //◆ no pending marker accompanies it.
        //◇ Every field is authored by this case, including the canonical identity and window set, because the pure
        //◇ window-union rule owns those and Record only preserves them. Nothing here expects Record to have
        //◇ regrouped the windows, recomputed the extent or formed an identity.
        [Fact]
        public void DefineRecoveredJob_PersistsTheCanonicalJobAfterClosureAndConvergesOnItsOwnKey()
        {
            using (var arrangement = new RecordCourseArrangement("define-job"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordWork work;
                IRecordRead read;
                arrangement.Course(out control, out commands, out capture, out work, out read);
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

                //◆ The definition follows the accepted closure and lands as one row of its own.
                OpenRecovery(arrangement, ref control, out commands, out capture, out work, out read);
                VideoJob job = arrangement.Job("job-1", windowIds, 880000000L, 880000900L);
                FactWriteAnswer defined = work.DefineRecoveredJob(job, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, defined.Status);
                Assert.Equal(RecordFault.None, defined.Fault);
                Assert.Equal(RecordStream.Evidence, defined.Prefix.Stream);
                //◆ Independently counted committed Evidence facts: window-j1(1), window-j2(2), capture-j(3),
                //◆ job-1(4), after the Evidence stream head at sequence 0.
                Assert.Equal(4L, defined.Prefix.LastSequence);

                //◆ An exact retry converges and adds no row: the accepted sequence does not move.
                FactWriteAnswer again = work.DefineRecoveredJob(arrangement.Job("job-1", windowIds, 880000000L,
                    880000900L), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, again.Status);
                Assert.Equal(4L, again.Prefix.LastSequence);
                //◆ Any changed consumed field conflicts without replacing the accepted definition.
                Assert.Equal(FactWriteStatus.Conflict, work.DefineRecoveredJob(arrangement.Job("job-1", windowIds,
                    880000000L, 880009999L), arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, work.DefineRecoveredJob(arrangement.Job("job-1",
                    ImmutableArray.Create("window-j2", "window-j1"), 880000000L, 880000900L), arrangement.Cut(),
                    CancellationToken.None).Status);
                //◆ A second, genuinely different job over the same closed windows is its own definition.
                Assert.Equal(FactWriteStatus.Committed, work.DefineRecoveredJob(arrangement.Job("job-2",
                    ImmutableArray.Create("window-j1"), 880000000L, 880000400L), arrangement.Cut(),
                    CancellationToken.None).Status);
                control.Close(arrangement.Cut(), CancellationToken.None);

                //◆ The replay on first Evidence use restores the job key, so the exact retry still converges after
                //◆ reopen and still adds no row.
                IRecordControl reopened;
                IRecordCommands reopenedCommands;
                IRecordCapture reopenedCapture;
                IRecordWork reopenedWork;
                IRecordRead reopenedRead;
                arrangement.Course(out reopened, out reopenedCommands, out reopenedCapture, out reopenedWork, out reopenedRead);
                Assert.Equal(RecordOpenStatus.Opened, reopened.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None).Status);
                FactWriteAnswer afterReopen = reopenedWork.DefineRecoveredJob(arrangement.Job("job-1", windowIds,
                    880000000L, 880000900L), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, afterReopen.Status);
                Assert.Equal(5L, afterReopen.Prefix.LastSequence);
                Assert.True(reopened.Close(arrangement.Cut(), CancellationToken.None).EvidenceClosed);

                //◆ Both definitions read back with all six fields exactly as supplied, in the order supplied.
                SourceRead sources = reopenedRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(RecordFault.None, sources.Fault);
                Assert.Equal(5L, sources.Evidence.LastSequence);
                IEvidenceFactReader reader;
                Assert.Equal(RecordReadStatus.Read, reopenedRead.OpenEvidence(arrangement.Root, sources.Evidence,
                    out reader, out _, out _, arrangement.Cut(), CancellationToken.None));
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

        //◆ A job definition is refused before the capture it unions has closed, and refused when a canonical window
        //◆ it names is not a window this record accepted — including one accepted by a different execution, which is
        //◆ how a foreign scope is refused. A missing identity and a window set that names nothing are refused on
        //◆ shape. Every refusal appends nothing and leaves the course healthy.
        //◇ A default window set and an empty one are both authored here, so neither can be silently read as the
        //◇ other, and neither becomes an empty healthy definition.
        [Fact]
        public void DefineRecoveredJob_RefusesABeforeClosureUnrecordedOrShapelessDefinition()
        {
            using (var arrangement = new RecordCourseArrangement("define-job-refusals"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordWork work;
                IRecordRead read;
                arrangement.Course(out control, out commands, out capture, out work, out read);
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

                //◆ The capture has not closed, so no definition may follow it yet.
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

                //◆ A canonical window this record never accepted cannot be unioned by a definition it holds.
                Assert.Equal(RecordFault.PrerequisiteMissing, work.DefineRecoveredJob(arrangement.Job("job-unrecorded",
                    ImmutableArray.Create("window-k1", "window-never"), 1L, 2L), arrangement.Cut(),
                    CancellationToken.None).Fault);

                //◆ A window identity accepted by a different execution in this same process is equally absent here.
                ExecutionBinding sibling = arrangement.SiblingBinding();
                IRecordControl other;
                IRecordCommands otherCommands;
                IRecordCapture otherCapture;
                IRecordRead otherRead;
                arrangement.Course(out other, out otherCommands, out otherCapture, out otherRead);
                Assert.Equal(RecordOpenStatus.Opened, other.Open(sibling, RecordOpenPurpose.Live, arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, otherCapture.RecordWindow(
                    arrangement.Window("window-elsewhere", null, 2), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.True(other.Close(arrangement.Cut(), CancellationToken.None).EvidenceClosed);
                Assert.Equal(RecordFault.PrerequisiteMissing, work.DefineRecoveredJob(arrangement.Job("job-foreign",
                    ImmutableArray.Create("window-elsewhere"), 1L, 2L), arrangement.Cut(),
                    CancellationToken.None).Fault);

                //◆ Shape refusals: no identity, an empty identity, a window set that names nothing by being empty,
                //◆ and one that names nothing by never having been supplied at all.
                Assert.Equal(RecordFault.Invalid, work.DefineRecoveredJob(null, arrangement.Cut(),
                    CancellationToken.None).Fault);
                Assert.Equal(RecordFault.Invalid, work.DefineRecoveredJob(arrangement.Job("", windowIds, 1L, 2L),
                    arrangement.Cut(), CancellationToken.None).Fault);
                Assert.Equal(RecordFault.Invalid, work.DefineRecoveredJob(arrangement.Job("job-empty",
                    ImmutableArray.Create(new string[0]), 1L, 2L), arrangement.Cut(),
                    CancellationToken.None).Fault);
                Assert.Equal(RecordFault.Invalid, work.DefineRecoveredJob(arrangement.Job("job-default",
                    default(ImmutableArray<string>), 1L, 2L), arrangement.Cut(), CancellationToken.None).Fault);

                //◆ Not one refusal appended a byte, and the course is still healthy: the lawful definition commits,
                //◆ the capture seal still blocks a new window, and ordinary Commands still commits.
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

                //◆ Reading the course back shows exactly the three accepted Evidence facts and no refused one.
                control.Close(arrangement.Cut(), CancellationToken.None);
                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(3L, sources.Evidence.LastSequence);
                IEvidenceFactReader reader;
                Assert.Equal(RecordReadStatus.Read, read.OpenEvidence(arrangement.Root, sources.Evidence, out reader, out _, out _,
                    arrangement.Cut(), CancellationToken.None));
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

        //◆ The actual ending order: close the recording first, then bind the handoff the closed recording exists to
        //◆ hand over, then close the course. The handoff must be appendable after the closure, both facts must read
        //◆ back typed, an exact retry of each must converge after reopen without a new row, and a new live recording
        //◆ fact must still be refused Closed. The release witness must then reach WriterExcluded with that handoff.
        //◇ This is the order the live ending pass writes in. Covering a closure and a handoff separately does not
        //◇ cover it: only their order establishes that the gate admits the fact the closure hands over.
        [Fact]
        public void CloseRecording_StillAdmitsTheHandoffItHandsOverWhileRefusingNewRecordingFacts()
        {
            using (var arrangement = new RecordCourseArrangement("closed-handoff"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordRead read;
                arrangement.Course(out control, out commands, out capture, out read);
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

                //◆ The recording closes first, exactly as the ending pass drives it.
                FactWriteAnswer closed = commands.CloseRecording(new RecordingClosure("closure-AB",
                    new TerminalBasis(BasisKind.Command, "adm-30"), arrangement.Observed(162345670L)),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, closed.Status);

                //◆ A new live recording fact of every reached family is now refused, and nothing is appended for it.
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

                //◆ Session diagnostics are an Evidence fact: the closed Commands recording does not seal it, since
                //◆ RecordingClosed is a Commands-only standing and WriteEvidenceRow never reads it. This is now
                //◆ the latest accepted Evidence prefix, and the handoff below must bind THIS one.
                FactWriteAnswer diagnosed = capture.RecordSessionDiagnostics(
                    arrangement.Unassigned("diag-AB", "after the closure"), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, diagnosed.Status);
                RecordPrefix evidence = diagnosed.Prefix;

                //◆ The handoff the closed recording hands over is still appendable: a closed recording that refused
                //◆ it would leave that key unappendable for the rest of the course.
                FactWriteAnswer bound = commands.BindHandoff(
                    arrangement.Handoff("handoff-AB", evidence, RecordFault.None), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, bound.Status);
                Assert.Equal(RecordFault.None, bound.Fault);
                Assert.Equal(RecordStream.Commands, bound.Prefix.Stream);
                //◆ Independently counted committed Commands rows after the stream head (seq0): Activate(1),
                //◆ Admit(2), CloseRecording(3), BindHandoff(4). Every refusal above appends nothing, and the
                //◆ committed RecordSample and RecordSessionDiagnostics belong to the Evidence stream's own
                //◆ sequence space.
                Assert.Equal(4L, bound.Prefix.LastSequence);

                //◆ An exact retry of each converges on its own accepted row, across the closed gate.
                Assert.Equal(FactWriteStatus.Existing, commands.BindHandoff(
                    arrangement.Handoff("handoff-AB", evidence, RecordFault.None), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Existing, commands.CloseRecording(new RecordingClosure("closure-AB",
                    new TerminalBasis(BasisKind.Command, "adm-30"), arrangement.Observed(162345670L)),
                    arrangement.Cut(), CancellationToken.None).Status);
                //◆ A changed handoff under the accepted identity still conflicts rather than replacing it.
                Assert.Equal(FactWriteStatus.Conflict, commands.BindHandoff(
                    arrangement.Handoff("handoff-AB", evidence, RecordFault.IoFailure), arrangement.Cut(),
                    CancellationToken.None).Status);

                RecordCloseAnswer retired = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed);
                Assert.True(retired.EvidenceClosed);
                Assert.Equal(RecordFault.None, retired.Fault);

                //◆ The real origin probe now witnesses the released writer and reads back the bound handoff, which
                //◆ is the healthy release the ending pass promises.
                ReleaseRead released = read.ReadReleasedHandoff(arrangement.Binding, bound.Prefix,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(ReleaseReadStatus.WriterExcluded, released.Status);
                Assert.Equal(RecordFault.None, released.Fault);
                Assert.Equal("handoff-AB", released.Handoff.Identity);
                Assert.Equal(evidence.SourceId, released.Handoff.Evidence.SourceId);

                //◆ A reopened course replays the closure and the handoff that follows it: both exact retries still
                //◆ converge, and a new live recording fact is still refused after the replayed closure.
                IRecordControl reopened;
                IRecordCommands reopenedCommands;
                IRecordRead reopenedRead;
                arrangement.Course(out reopened, out reopenedCommands, out reopenedRead);
                RecordOpenAnswer again = reopened.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, again.Status);
                Assert.Equal(4L, again.Commands.LastSequence);
                Assert.Equal(FactWriteStatus.Existing, reopenedCommands.BindHandoff(
                    arrangement.Handoff("handoff-AB", evidence, RecordFault.None), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(RecordFault.Closed, reopenedCommands.Admit(arrangement.Admission("adm-32", 3L,
                    "#later"), arrangement.Cut(), CancellationToken.None).Write.Fault);
                Assert.True(reopened.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                //◆ Both typed facts read back from the bounded forward pass, in the order they were written.
                SourceRead sources = reopenedRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(4L, sources.Commands.LastSequence);
                ICommandFactReader reader;
                Assert.Equal(RecordReadStatus.Read, reopenedRead.OpenCommands(arrangement.Root, sources.Commands,
                    out reader, arrangement.Cut(), CancellationToken.None));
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

        //◆ Every genuine observation of a job's work is kept, while exactly one terminal is accepted per job: two
        //◆ Processing facts sharing one observation clock both store, an exact retry adds no row, a differing
        //◆ terminal conflicts even from another attempt, and an earlier attempt's observation reads back verbatim
        //◆ after a later attempt progresses and after the job settles. The keys survive close and reopen, and the
        //◆ job identity carries punctuation and non-ASCII through write, reopen and key decode untouched.
        //◇ The arrangement gives every observation one fixed observation time, so nothing here can pass by
        //◇ accidental timestamp uniqueness.
        [Fact]
        public void RecordProgress_KeepsEveryObservationAndExactlyOneTerminalPerJob()
        {
            using (var arrangement = new RecordCourseArrangement("job-progress"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordWork work;
                IRecordRead read;
                arrangement.Course(out control, out commands, out capture, out work, out read);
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
                //◆ An opaque job identity carrying the key space's own separator and non-ASCII text, which Record
                //◆ must never split or normalise.
                const string JobId = "job|α/β ✓ 1";
                Assert.Equal(FactWriteStatus.Committed, work.DefineRecoveredJob(arrangement.Job(JobId, windowIds, 10L,
                    20L), arrangement.Cut(), CancellationToken.None).Status);

                //◆ Attempt A reports progress, then reports again with a different reason under the same observation
                //◆ clock: two genuine observations, so both are kept.
                QualifiedArtifact none = null;
                FactWriteAnswer firstA = work.RecordProgress(arrangement.Progress(JobId, "attempt-A",
                    JobStanding.Processing, "encoder started", none), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, firstA.Status);
                //◆ Independently counted: window-p(1), capture-p(2), the job definition(3), so this lands at 4.
                Assert.Equal(4L, firstA.Prefix.LastSequence);
                FactWriteAnswer secondA = work.RecordProgress(arrangement.Progress(JobId, "attempt-A",
                    JobStanding.Processing, "half the frames muxed", none), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, secondA.Status);
                Assert.Equal(5L, secondA.Prefix.LastSequence);

                //◆ An exact retry of either converges on its own row and appends nothing.
                FactWriteAnswer retried = work.RecordProgress(arrangement.Progress(JobId, "attempt-A",
                    JobStanding.Processing, "encoder started", none), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, retried.Status);
                Assert.Equal(5L, retried.Prefix.LastSequence);

                //◆ A later attempt progresses without touching what the earlier one said.
                Assert.Equal(FactWriteStatus.Committed, work.RecordProgress(arrangement.Progress(JobId,
                    "attempt-B", JobStanding.Processing, "encoder started", none), arrangement.Cut(),
                    CancellationToken.None).Status);

                //◆ Attempt B settles the job. The terminal slot belongs to the job, not the attempt.
                QualifiedArtifact output = arrangement.Artifact("art-p", JobId, admission.Reference);
                FactWriteAnswer settled = work.RecordProgress(arrangement.Progress(JobId, "attempt-B",
                    JobStanding.Completed, "muxed and qualified", output), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, settled.Status);
                Assert.Equal(7L, settled.Prefix.LastSequence);
                Assert.Equal(FactWriteStatus.Existing, work.RecordProgress(arrangement.Progress(JobId,
                    "attempt-B", JobStanding.Completed, "muxed and qualified", output), arrangement.Cut(),
                    CancellationToken.None).Status);
                //◆ A differing terminal conflicts, whether it changes the standing, the attempt or the reason.
                Assert.Equal(FactWriteStatus.Conflict, work.RecordProgress(arrangement.Progress(JobId,
                    "attempt-A", JobStanding.Irrecoverable, "gave up", none), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, work.RecordProgress(arrangement.Progress(JobId,
                    "attempt-A", JobStanding.Completed, "muxed and qualified", output), arrangement.Cut(),
                    CancellationToken.None).Status);
                //◆ A nonterminal observation is still accepted after the job settled: it states no outcome.
                Assert.Equal(FactWriteStatus.Committed, work.RecordProgress(arrangement.Progress(JobId,
                    "attempt-B", JobStanding.Processing, "cleaning up", none), arrangement.Cut(),
                    CancellationToken.None).Status);
                control.Close(arrangement.Cut(), CancellationToken.None);

                //◆ Reopen: the replay reproduces both key classes from the frame identity and digest alone, so the
                //◆ very first lookups after reopen converge and conflict exactly as before.
                IRecordControl reopened;
                IRecordCommands reopenedCommands;
                IRecordCapture reopenedCapture;
                IRecordWork reopenedWork;
                IRecordRead reopenedRead;
                arrangement.Course(out reopened, out reopenedCommands, out reopenedCapture, out reopenedWork,
                    out reopenedRead);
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

                //◆ Independently counted committed Evidence facts after the head: window-p(1), capture-p(2), the
                //◆ job definition(3), attempt A's two observations(4,5), attempt B's observation(6), the one
                //◆ terminal(7) and the post-settlement observation(8). Every retry and conflict above, and every
                //◆ call after the reopen, appends nothing.
                SourceRead sources = reopenedRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(8L, sources.Evidence.LastSequence);
                IEvidenceFactReader reader;
                Assert.Equal(RecordReadStatus.Read, reopenedRead.OpenEvidence(arrangement.Root, sources.Evidence,
                    out reader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                EvidencePage page = reader.ReadNext(20, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(8, page.Facts.Length);

                //◆ Attempt A's first observation is unchanged by everything that followed it, field by field,
                //◆ including both reported birth identities.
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
                //◆ No output was reported for a running attempt, and none is invented.
                Assert.Null(storedA.JobProgress.Output);
                Assert.Equal("half the frames muxed", page.Facts[4].JobProgress.Reason);
                Assert.Equal("attempt-B", page.Facts[5].JobProgress.AttemptId);

                //◆ The terminal carries the producer's own reported output verbatim.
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
                //◆ The observation recorded after the job settled is still its own nonterminal fact.
                Assert.Equal(JobStanding.Processing, page.Facts[7].JobProgress.Standing);
                Assert.Equal("cleaning up", page.Facts[7].JobProgress.Reason);

                Assert.Equal(RecordReadStatus.End, reader.ReadNext(20, arrangement.MaximumRowBytes * 8,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        //◆ An artifact is retained under its own identity with its reported provenance, needing a job only when it
        //◆ names one, so a still keeps a lawful absent job without one being invented. An absence needs the job it
        //◆ names to hold an accepted terminal of Completed: before any terminal, and for an irrecoverable job,
        //◆ there is no completed output to stand in for the frame. Unknown reported parts stay unknown, no refusal
        //◆ appends a byte, and the course stays healthy afterwards.
        //◇ Accepting either fact is a report kept, not a claim that Record verified media or permitted a deletion.
        [Fact]
        public void RecordArtifactAndAbsence_RequireOnlyTheirActualWithinRecordPrerequisites()
        {
            using (var arrangement = new RecordCourseArrangement("work-prerequisites"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordWork work;
                IRecordRead read;
                arrangement.Course(out control, out commands, out capture, out work, out read);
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

                //◆ A still's artifact names no video job, which is lawful, and Record invents none.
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
                //◆ A supplied job must be one this record defined; progress about an undefined job likewise.
                Assert.Equal(RecordFault.PrerequisiteMissing, work.RecordArtifact(arrangement.Artifact("art-never",
                    "job-never", admission.Reference), arrangement.Cut(), CancellationToken.None).Fault);
                Assert.Equal(RecordFault.PrerequisiteMissing, work.RecordProgress(arrangement.Progress("job-never",
                    "attempt-1", JobStanding.Processing, "running", null), arrangement.Cut(),
                    CancellationToken.None).Fault);
                //◆ Before any terminal there is no completed output to stand in for a frame.
                Assert.Equal(RecordFault.PrerequisiteMissing, work.RecordAbsence(arrangement.Absence("frame-1",
                    "job-done", Disposition.Absent, "removed after muxing"), arrangement.Cut(),
                    CancellationToken.None).Fault);
                //◆ Not one of those three refusals appended a byte.
                Assert.Equal(beforeRefusals, new FileInfo(arrangement.EvidencePath).Length);

                //◆ An irrecoverable job never produced that output, so its frames may not be reported absent
                //◆ against it even though it does hold an accepted terminal.
                Assert.Equal(FactWriteStatus.Committed, work.RecordProgress(arrangement.Progress("job-lost",
                    "attempt-1", JobStanding.Irrecoverable, "encoder never started", null), arrangement.Cut(),
                    CancellationToken.None).Status);
                long beforeIrrecoverable = new FileInfo(arrangement.EvidencePath).Length;
                Assert.Equal(RecordFault.PrerequisiteMissing, work.RecordAbsence(arrangement.Absence("frame-2",
                    "job-lost", Disposition.Absent, "removed after muxing"), arrangement.Cut(),
                    CancellationToken.None).Fault);
                Assert.Equal(beforeIrrecoverable, new FileInfo(arrangement.EvidencePath).Length);

                //◆ A completed job permits recording an established input absence.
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
                //◆ Ordinary Commands and the resource series are untouched by any of this.
                Assert.Equal(FactWriteStatus.Committed, commands.Admit(arrangement.Admission("adm-100", 2L,
                    "#after"), arrangement.Cut(), CancellationToken.None).Write.Status);
                Assert.Equal(FactWriteStatus.Committed, capture.RecordSample(arrangement.Sample("tick-q", 31.0),
                    arrangement.Cut(), CancellationToken.None).Status);
                control.Close(arrangement.Cut(), CancellationToken.None);

                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                IEvidenceFactReader reader;
                Assert.Equal(RecordReadStatus.Read, read.OpenEvidence(arrangement.Root, sources.Evidence,
                    out reader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                EvidencePage page = reader.ReadNext(30, arrangement.MaximumRowBytes * 16, arrangement.Cut(),
                    CancellationToken.None);
                //◆ Independently counted: window-q(1), capture-q(2), job-lost(3), job-done(4), still-1(5),
                //◆ art-q(6), job-lost terminal(7), job-done terminal(8), frame-3(9), tick-q(10).
                Assert.Equal(10, page.Facts.Length);

                //◆ The still's unknown reported parts stayed unknown, and no job was invented for it.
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

        //◆ A window carries either the command it belongs to or the lifecycle fact that caused it, both, or
        //◆ neither, and each reads back exactly as supplied. An omitted reference stays null: it is honestly
        //◆ unestablished and must never read as a match. A changed cause is a different fact under the same window
        //◆ identity and conflicts, and the window's own identity, mark and extents are untouched by either.
        //◇ The reference is the already-owned LifecycleFact.Identity. Nothing here mints an event, and Record
        //◇ neither resolves the reference nor checks that any lifecycle fact exists: that match is Review's.
        [Fact]
        public void RecordWindow_CarriesItsLifecycleCauseOrItsCommandWithoutInventingEither()
        {
            using (var arrangement = new RecordCourseArrangement("window-cause"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordRead read;
                arrangement.Course(out control, out commands, out capture, out read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AE"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admission = arrangement.Admission("adm-110", 1L, "#capture");
                commands.Admit(admission, arrangement.Cut(), CancellationToken.None);

                //◆ A boundary window names its lifecycle cause and no command: the case a command reference could
                //◆ not express without inventing one.
                const string Cause = "life|deadline α/β ✓";
                Assert.Equal(FactWriteStatus.Committed, capture.RecordWindow(
                    arrangement.Window("window-cause", null, 2, Cause), arrangement.Cut(),
                    CancellationToken.None).Status);
                //◆ A command window keeps its actual command and names no cause.
                Assert.Equal(FactWriteStatus.Committed, capture.RecordWindow(
                    arrangement.Window("window-command", admission.Reference, 2, null), arrangement.Cut(),
                    CancellationToken.None).Status);
                //◆ Neither reference is required: the window stays honestly unestablished for both.
                Assert.Equal(FactWriteStatus.Committed, capture.RecordWindow(
                    arrangement.Window("window-neither", null, 1, null), arrangement.Cut(),
                    CancellationToken.None).Status);
                //◆ Both may be present when a command window also has an established cause.
                Assert.Equal(FactWriteStatus.Committed, capture.RecordWindow(
                    arrangement.Window("window-both", admission.Reference, 1, Cause), arrangement.Cut(),
                    CancellationToken.None).Status);
                //◆ A window that declares no missing extents at all: the default array is distinct from an empty
                //◆ one and must stay default through the trailing-field read, which the populated legs above do
                //◆ not exercise.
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

                //◆ The canonical laws hold on the extended value: an exact retry converges with no new row, and a
                //◆ changed cause under the same window identity is a different fact and conflicts.
                long before = new FileInfo(arrangement.EvidencePath).Length;
                Assert.Equal(FactWriteStatus.Existing, capture.RecordWindow(
                    arrangement.Window("window-cause", null, 2, Cause), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, capture.RecordWindow(
                    arrangement.Window("window-cause", null, 2, "life|something-else"), arrangement.Cut(),
                    CancellationToken.None).Status);
                //◆ Dropping the cause from an accepted window is also a changed fact, never a silent match.
                Assert.Equal(FactWriteStatus.Conflict, capture.RecordWindow(
                    arrangement.Window("window-cause", null, 2, null), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(before, new FileInfo(arrangement.EvidencePath).Length);
                control.Close(arrangement.Cut(), CancellationToken.None);

                //◆ After reopen the replayed keys still converge, so the reference survived the round trip into the
                //◆ canonical payload the retry is judged against.
                IRecordControl reopened;
                IRecordCommands reopenedCommands;
                IRecordCapture reopenedCapture;
                IRecordRead reopenedRead;
                arrangement.Course(out reopened, out reopenedCommands, out reopenedCapture, out reopenedRead);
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
                IEvidenceFactReader reader;
                Assert.Equal(RecordReadStatus.Read, reopenedRead.OpenEvidence(arrangement.Root, sources.Evidence,
                    out reader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                EvidencePage page = reader.ReadNext(10, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(5, page.Facts.Length);

                //◆ The undeclared-extent window came back with its missing array still default, not an empty one.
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
                //◆ The window's own identity, mark and extents are preserved beside the new reference.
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

        //◆ A boundary window whose reply is unknown acknowledges nothing and hands back no fact, while its bytes
        //◆ occupy their place. The exact retry re-flushes that same prefix and converges on the ORIGINAL cause,
        //◆ appending no second copy, and a changed cause under that identity still conflicts. The original value is
        //◆ what reads back.
        //◇ The flush is refused at this unit's own file port, which is controlled evidence about this course's
        //◇ ordering. It is not proof that an operating-system flush stalled or failed.
        [Fact]
        public void RecordWindow_KeepsTheOriginalCauseWhenItsReplyIsUnknownAndRetried()
        {
            using (var arrangement = new RecordCourseArrangement("window-cause-uncertain"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordRead read;
                arrangement.InstrumentedCourse(ports, out control, out commands, out capture, out read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AF"), arrangement.Cut(), CancellationToken.None);
                //◆ Establish Evidence first, so the faulted flush below is the window's own and not the stream
                //◆ head's.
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

                //◆ The exact retry of the original cause settles that prefix and converges, appending nothing.
                FactWriteAnswer converged = capture.RecordWindow(
                    arrangement.Window("window-unknown", null, 2, Cause), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, converged.Status);
                Assert.Equal(appendsBefore + 1, ports.EvidenceAppends);
                //◆ A different cause under that identity is a different fact and is refused, not merged.
                Assert.Equal(FactWriteStatus.Conflict, capture.RecordWindow(
                    arrangement.Window("window-unknown", null, 2, "life|a-different-cause"), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(appendsBefore + 1, ports.EvidenceAppends);
                control.Close(arrangement.Cut(), CancellationToken.None);

                //◆ The original cause is what the record holds, after the unknown reply and the retry.
                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                IEvidenceFactReader reader;
                Assert.Equal(RecordReadStatus.Read, read.OpenEvidence(arrangement.Root, sources.Evidence,
                    out reader, out _, out _, arrangement.Cut(), CancellationToken.None));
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

        //◆ A VALID retained stream is a different answer from an unestablished one. A live course records onto the
        //◆ stream it opens, so it requires the format this cut writes and refuses a retained v3 Commands head --
        //◆ but that stream is intact, so the refusal touches none of its bytes, releases the exclusion the attempt
        //◆ took, and a recovery open of the SAME stream then succeeds and reads the activation those v3 rows hold.
        //◆ A version this cut establishes at all is what separates the two: a v2 head is refused for recovery too.
        //◇ The stream is built as an older build wrote one: its head states v3 and its row is an activation, whose
        //◇ own payload no format changes, so this is authentic retained content and not a current head relabelled
        //◇ over current rows. The chain is rebuilt from genesis for the same reason, because every later frame's
        //◇ digest depends on the head's own payload.
        [Fact]
        public void Open_RefusesAValidRetainedCommandsFormatForLive_PreservesItsBytes_AndLetsRecoveryReadIt()
        {
            using (var arrangement = new RecordCourseArrangement("format-retained-live"))
            {
                ActivationSnapshot activation = arrangement.Activation("meaning-V3");
                byte[] retained = RetainedCommandsStream(arrangement, activation, (byte)'3');
                //◇ The stream is placed where an older build left it, so this case opens onto retained content
                //◇ rather than onto a stream this cut created and then overwrote.
                Directory.CreateDirectory(Path.GetDirectoryName(arrangement.CommandsPath));
                File.WriteAllBytes(arrangement.CommandsPath, retained);

                //◆ Live refuses it for its stated format, naming that fact rather than damage, and appends nothing.
                IRecordControl live;
                arrangement.Course(out live, out _, out _);
                RecordOpenAnswer refused = live.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Refused, refused.Status);
                Assert.True(refused.UnsupportedFormat);
                Assert.Null(refused.Commands);
                Assert.Null(refused.Activation);
                Assert.Equal(retained, BytesAfter("the live refusal", arrangement.CommandsPath));

                //◆ The exclusion that refused attempt took is released, so recovery acquires the same stream and
                //◆ reads the activation the retained rows actually hold. A refusal that kept the handle would
                //◆ answer Busy or Unavailable here, and one that could not read v3 rows would answer no activation.
                //◇ An acquiring course holds the stream ReadWrite while it is open, which an ordinary whole-file
                //◇ read may not share, so this course's own bytes are compared only after its close is observed.
                IRecordControl recovery;
                arrangement.Course(out recovery, out _, out _);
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

                //◆ The discrimination: being a version this cut establishes AT ALL is why recovery could read the
                //◆ stream above. The same stream under a version it does not establish is refused for recovery
                //◆ too, so neither purpose is reading an unknown shape and the v3 read is not a blanket pass.
                byte[] unknown = RetainedCommandsStream(arrangement, activation, (byte)'2');
                Assert.Equal(retained.Length, unknown.Length);
                File.WriteAllBytes(arrangement.CommandsPath, unknown);
                IRecordControl unreadable;
                arrangement.Course(out unreadable, out _, out _);
                RecordOpenAnswer refusedRecovery = unreadable.Open(arrangement.Binding,
                    RecordOpenPurpose.Recovery, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Refused, refusedRecovery.Status);
                Assert.True(refusedRecovery.UnsupportedFormat);
                Assert.Null(refusedRecovery.Activation);
                Assert.Equal(unknown, BytesAfter("the recovery refusal", arrangement.CommandsPath));
            }
        }

        //◆ The pure read's own three new meanings are durable at the format that holds them, and no retained
        //◆ format is read as holding them. The current format round-trips the observing intent, the Attribute
        //◆ kind, the attribute name and the frozen single-observation rule through the public course. The same
        //◆ authentic payloads under a head stating the retained format are reported as damage at that format's own
        //◆ codes, so a retained stream is never read as carrying a field or an intent its bytes never had.
        //◇ Relabelling the head is the only way to state an older format over command payloads in this cut, which
        //◇ writes exactly one layout; it discriminates the reinterpretation mutant. Genuine older-layout command
        //◇ rows are not authorable here, because that would need a second writer this cut deliberately has not.
        [Fact]
        public void Admit_RoundTripsThePureReadsOwnFields_AndARetainedFormatHeadRefusesTheirCodes()
        {
            using (var arrangement = new RecordCourseArrangement("format-observe-read"))
            {
                CommandAdmission observing = arrangement.ObservingAdmission("adm-obs", 1L, "#cell", "data-testid");
                ActivationSnapshot activation = arrangement.Activation("meaning-OBS");
                IRecordControl control;
                IRecordCommands commands;
                IRecordRead read;
                arrangement.Course(out control, out commands, out read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(activation, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed,
                    commands.Admit(observing, arrangement.Cut(), CancellationToken.None).Write.Status);
                control.Close(arrangement.Cut(), CancellationToken.None);

                IRecordRead reopened;
                arrangement.Course(out _, out _, out reopened);
                SourceRead sources = reopened.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                ICommandFactReader reader;
                Assert.Equal(RecordReadStatus.Read, reopened.OpenCommands(arrangement.Root, sources.Commands,
                    out reader, arrangement.Cut(), CancellationToken.None));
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
                //◆ The budget and its winning source are the row's own finite values beside that rule, never
                //◆ replaced by it.
                Assert.Equal(TimeSpan.FromSeconds(30), meaning.EffectiveTimeout);
                Assert.Equal("authored", meaning.TimeoutSource);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);

                byte[] relabelled = RelabelledCommandsStream(arrangement, activation, observing, (byte)'4');
                File.WriteAllBytes(arrangement.CommandsPath, relabelled);
                IRecordRead retainedRead;
                arrangement.Course(out _, out _, out retainedRead);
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
                //◆ The activation row before it still decodes, so the refusal is that one row's own codes and not
                //◆ a blanket refusal of the stated format.
                Assert.Equal(CommandFactKind.Activation, Assert.Single(refused.Facts).Kind);
                Assert.Equal(ReaderCloseStatus.Retired,
                    retainedReader.Close(arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(relabelled, BytesAfter("the retained read", arrangement.CommandsPath));
            }
        }

        //◆ One admission row exactly as a build writing the retained V4 layout emitted it, byte by byte, written
        //◆ out here rather than produced by this cut's own writer: that is what makes it evidence about the older
        //◆ layout instead of a restatement of the current one. Its fields, in the format's own order:
        //◆  code 2 (Admission+1); identity "a"; no terminal;
        //◆  fact present; admission present; reference present, execution "e", admission "a", sequence 1;
        //◆  meaning present: authored "1", row 2, intent 9 (VerifyProperty), command "c", target "#t", no group,
        //◆   session "s", digest "d", wait 0, no page, fields absent (-1), no collection row key,
        //◆   timeout 100000000 ticks (10 s), source "t",
        //◆   selection present, kind 1 (TextContent), no key column, no row key, zero columns -- AND NOTHING
        //◆   MORE: the retained layout has no attribute name, no single-observation rule, no comparison and no
        //◆   polarity, so this payload ends the meaning there;
        //◆  classification 1, no start reading, revision 4; stage 0; no issuance; no result; uncertainty 0; no
        //◆  observations; continuation 0; soft failures 0; revision 4. 160 bytes.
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

        //◆ The same kind of evidence for the layout this step retires. Hand-written V5 bytes, in that format's
        //◆ own order, carrying every field V5 holds at a NONDEFAULT value so none of them could be mistaken for a
        //◆ derived default: selection kind 5 (Attribute) with attribute name "v", then the meaning's own
        //◆ single-observation true, Contains (1) and negated true -- and NOTHING MORE, because the V5 layout has
        //◆ no place for a probe text. Its fields, in order: code 2 (Admission+1); identity "a"; no terminal;
        //◆  fact present; admission present; reference present, execution "e", admission "a", sequence 1;
        //◆  meaning present: authored "1", row 2, intent 9 (VerifyProperty), command "c", target "#t", no group,
        //◆   session "s", digest "d", wait 0, no page, fields absent (-1), no collection row key,
        //◆   timeout 100000000 ticks (10 s), source "t", selection present, kind 5, no key column, no row key,
        //◆   zero columns, attribute name "v"; then single true, Match 1, negated true;
        //◆  classification 1, no start reading, revision 4; stage 0; no issuance; no result; uncertainty 0; no
        //◆  observations; continuation 0; soft failures 0; revision 4. 173 bytes.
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

        //◆ A genuine V6 production admission payload: sequence 2 of a passing M2 login run, extracted by
        //◆  Root from that run's retained commands record and chain-authenticated from genesis through
        //◆  that frame using the frozen frame geometry. This is a complete real row, not a header and not
        //◆  this writer's own bytes under an older name.
        //◆  origin  C:/MW/t/q05-m2-login-native2/5e84fc2f/440cf0c31111051c6724b84228d6b7be718a3f3
        //◆          00ef1a8879ab1f2619023ace1/commands.mrf
        //◆  record  267967 bytes, sha256 b71161a87aa45643ef877053e7cddd4a5d4ff409bce0046553bb962109141c8a
        //◆  payload 1254 bytes at offset 2000, sha256
        //◆          76f48a75756b4e5953c035cb63af4b9e925a85ee4854541a1c6903f15b600809
        //◆  source  f1661f9f423960587d60fd6eb6ff193e804401b2 (P30C-RETAINED-V6/provenance.json)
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

        //◆ The first 72 bytes of a real deployed pre-change commands record, copied exactly from a passed M2
        //◆  login run's retained artifact:
        //◆  C:/MW/t/q05-m2-login-native2/5e84fc2f/440cf0c31111051c6724b84228d6b7be718a3f3
        //◆  00ef1a8879ab1f2619023ace1/commands.mrf
        //◆  267967 bytes, sha256 b71161a87aa45643ef877053e7cddd4a5d4ff409bce0046553bb962109141c8a.
        //◆  Its stream-head payload begins at offset 16 with the int32 head code, then the stated version as a
        //◆  present length-framed UTF-16LE text. Only that text is read here.
        private static readonly byte[] RetainedV6StreamHead =
        {
            0x4d, 0x52, 0x46, 0x31, 0xda, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x01, 0x15, 0x00, 0x00,
            0x00, 0x6d, 0x00, 0x65, 0x00, 0x67, 0x00, 0x61, 0x00, 0x2d, 0x00, 0x72,
            0x00, 0x65, 0x00, 0x63, 0x00, 0x6f, 0x00, 0x72, 0x00, 0x64, 0x00, 0x2d,
            0x00, 0x66, 0x00, 0x72, 0x00, 0x61, 0x00, 0x6d, 0x00, 0x65, 0x00, 0x73,
            0x00, 0x2f, 0x00, 0x76, 0x00, 0x36, 0x00, 0x00, 0x00, 0x00, 0x00, 0x01,
        };

        //◆ Those same retained meaning bytes with a V7 pattern vector inserted immediately after the meaning's
        //◆  last field: one presence byte, the vector's own int32 length, then that many true flags. The
        //◆  meaning's negated flag is the payload's index 132, so the vector begins at 133 by construction.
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

        //◆ The stated version text of that head, read by this format's own stated layout: the int32 head code at
        //◆  offset 16, then a presence byte, an int32 code-unit count and that many UTF-16LE units.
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

        //◆ The selection kind int32's offset in that payload, so a control may put a code the V5 layout cannot
        //◆  hold where its kind is and watch the read refuse it instead of inventing a probe.
        private const int RetainedV5SelectionKindOffset = 110;

        //◆ The meaning's intent int32's own offset in that same payload, so a control may put an intent code the
        //◆  V5 layout cannot hold where its intent is.
        private const int RetainedV5IntentOffset = 49;

        //◆ A retained V4 Commands stream reads back the meaning its own bytes carry, and derives exactly the
        //◆ defaults the V4 layout was written under for the three fields it has no room for: ordinary ordinal
        //◆ equality, not negated and not single. Nothing in it is reinterpreted and nothing is migrated.
        //◆ A retained V5 stream then reads back ITS own four fields at nondefault values and still derives no
        //◆ probe, because that layout has no place for one; and a probe kind code put where its selection kind is
        //◆ refuses the row as damage rather than reading two of its later bytes as probe texts.
        //◆ The same course finally writes and reads a current row carrying all three verification fields and both
        //◆ probe texts, so every field is durable where its format holds it and derived where it does not.
        //◇ Each retained admission row is an independent hand-written payload above -- not this cut's own bytes
        //◇ under an older head -- which is the only way a read of an older layout can be evidence at all. Each
        //◇ activation row is this cut's own, because an activation payload is the same under every format and is
        //◇ not what this case claims.
        [Fact]
        public void OpenCommands_DerivesTheOldDefaultsFromGenuineRetainedBytes_AndKeepsTheNewFieldsAtV6()
        {
            using (var arrangement = new RecordCourseArrangement("format-retained-verification"))
            {
                byte[] retained = RetainedStreamWithPayload(arrangement,
                    arrangement.Activation("meaning-V4-retained"), RetainedV4AdmissionPayload, (byte)'4');
                Directory.CreateDirectory(Path.GetDirectoryName(arrangement.CommandsPath));
                File.WriteAllBytes(arrangement.CommandsPath, retained);

                IRecordRead read;
                arrangement.Course(out _, out _, out read);
                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                ICommandFactReader reader;
                Assert.Equal(RecordReadStatus.Read, read.OpenCommands(arrangement.Root, sources.Commands,
                    out reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(8, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Equal(2, page.Facts.Length);
                Assert.Equal(CommandFactKind.Admission, page.Facts[1].Kind);
                ProtectedCommandMeaning old = page.Facts[1].Command.Admission.Meaning;
                //◆ What those bytes actually carry.
                Assert.Equal("1", old.AuthoredId);
                Assert.Equal(2, old.Row);
                Assert.Equal(CommandIntent.VerifyProperty, old.Intent);
                Assert.Equal("#t", old.OriginalTarget);
                Assert.Equal("s", old.SessionId);
                Assert.Equal(TimeSpan.FromSeconds(10), old.EffectiveTimeout);
                Assert.Equal("t", old.TimeoutSource);
                Assert.Equal(BrowserReadKind.TextContent, old.ReadSelection.Kind);
                Assert.Empty(old.ReadSelection.Columns);
                //◆ And the exact old defaults for every field the retained layout has no room for.
                Assert.Null(old.ReadSelection.AttributeName);
                Assert.False(old.SingleObservation);
                Assert.Equal(MatchRule.OrdinalEquals, old.Match);
                Assert.False(old.Negated);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
                //◆ The retained bytes are left exactly as they were.
                Assert.Equal(retained, BytesAfter("the retained read", arrangement.CommandsPath));
            }

            //◆ The layout this step retires, proved the same way: its own four fields read back as written, and
            //◆ no probe is derived, because the format states there is none rather than that there is an absent one.
            using (var arrangement = new RecordCourseArrangement("format-retained-v5"))
            {
                byte[] retained = RetainedStreamWithPayload(arrangement,
                    arrangement.Activation("meaning-V5-retained"), RetainedV5AdmissionPayload, (byte)'5');
                Directory.CreateDirectory(Path.GetDirectoryName(arrangement.CommandsPath));
                File.WriteAllBytes(arrangement.CommandsPath, retained);

                IRecordRead read;
                arrangement.Course(out _, out _, out read);
                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                ICommandFactReader reader;
                Assert.Equal(RecordReadStatus.Read, read.OpenCommands(arrangement.Root, sources.Commands,
                    out reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(8, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Equal(2, page.Facts.Length);
                ProtectedCommandMeaning five = page.Facts[1].Command.Admission.Meaning;
                //◆ Every field the V5 layout does hold, at the nondefault value its own bytes carry.
                Assert.Equal(BrowserReadKind.Attribute, five.ReadSelection.Kind);
                Assert.Equal("v", five.ReadSelection.AttributeName);
                Assert.True(five.SingleObservation);
                Assert.Equal(MatchRule.Contains, five.Match);
                Assert.True(five.Negated);
                //◆ And no probe, because that layout has no place for one.
                Assert.Null(five.ReadSelection.ProbeValue);
                Assert.Null(five.ReadSelection.ProbeText);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(retained, BytesAfter("the retained V5 read", arrangement.CommandsPath));
            }

            //◆ The same bytes decoded at the exact seam that owns the format rule, so each outcome is
            //◆ attributable to the stated format alone: as V5 they are a valid row with no probe, and a probe
            //◆ kind code in the same place makes them NO row rather than a kind that layout cannot hold whose
            //◆ two following bytes would be read as probe texts. The same code is admitted under V6, so the
            //◆ refusal is the format's doing and not a rejection of the code itself.
            ImmutableArray<byte> fiveBytes = ImmutableArray.Create(RetainedV5AdmissionPayload);
            RecordedCommandDecode asFive = RecordFactPayloads.DecodeCommand(fiveBytes, 1L, RecordFormat.V5);
            Assert.True(asFive.Valid);
            Assert.Null(asFive.Fact.Command.Admission.Meaning.ReadSelection.ProbeText);
            byte[] probeCoded = (byte[])RetainedV5AdmissionPayload.Clone();
            probeCoded[RetainedV5SelectionKindOffset] = (byte)BrowserReadKind.TextProbeFull;
            Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(probeCoded), 1L,
                RecordFormat.V5).Valid);
            //◆ Nor are those bytes a V6 row: there a probe-coded selection must state both its sides, and these
            //◆ bytes state only what followed a V5 selection, so the row is refused rather than assembled from
            //◆ whatever the next fields happened to hold.
            Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(probeCoded), 1L,
                RecordFormat.V6).Valid);

            //◆ The retained V6 layout, proved from bytes this cut did not write under a newer head. For a
            //◆ non-probe selection V6 adds nothing a V5 row does not already carry, so these exact hand-written
            //◆ bytes ARE a genuine V6 admission row: read as V6 they are a valid row that states no pattern,
            //◆ and read as V7 they are no row at all, because V7's own pattern presence flag is not there.
            //◇ Corroborated against a real deployed stream below, whose own head states v6; nothing here is this
            //◇ writer's own output read back under an older name.
            RecordedCommandDecode asSix = RecordFactPayloads.DecodeCommand(fiveBytes, 1L, RecordFormat.V6);
            Assert.True(asSix.Valid);
            ProtectedCommandMeaning six = asSix.Fact.Command.Admission.Meaning;
            Assert.Equal(BrowserReadKind.Attribute, six.ReadSelection.Kind);
            Assert.Equal("v", six.ReadSelection.AttributeName);
            Assert.True(six.SingleObservation);
            Assert.Equal(MatchRule.Contains, six.Match);
            Assert.True(six.Negated);
            //◆ All literal, because that layout has no place to say otherwise -- not defaulted silently, but
            //◆ derived from a format that never carried the field.
            Assert.True(six.ExpectedPatternFlags.IsDefault);
            Assert.False(RecordFactPayloads.DecodeCommand(fiveBytes, 1L, RecordFormat.V7).Valid);

            //◆ A real deployed pre-change stream's own head states exactly that retained version, and this cut
            //◆ establishes it as V6 rather than refusing or reinterpreting it.
            //◇ These are the first 72 bytes of a passed M2 login run's retained commands record, copied exactly:
            //◇   C:/MW/t/q05-m2-login-native2/5e84fc2f/440cf0c31111051c6724b84228d6b7be718a3f3
            //◇   00ef1a8879ab1f2619023ace1/commands.mrf
            //◇   267967 bytes, sha256 b71161a87aa45643ef877053e7cddd4a5d4ff409bce0046553bb962109141c8a
            //◇ Only the head's own stated-format text is taken, which is all that can be read from a prefix
            //◇ without assuming this format's frame geometry; the artifact itself stays where it is.
            Assert.Equal("mega-record-frames/v6", StatedFormat(RetainedV6StreamHead));
            Assert.Equal(RecordFactPayloads.RetainedFormatId, StatedFormat(RetainedV6StreamHead));

            //◆ And that same run's own sequence-2 admission row, complete: a real V6 command payload this cut
            //◆ never wrote, decoded as the V6 row it is. Its whole meaning reads back, which is what shows the
            //◆ retained layout is read exactly as written rather than merely accepted at its head.
            RecordedCommandDecode deployed = RecordFactPayloads.DecodeCommand(
                ImmutableArray.Create(RetainedV6AdmissionPayload), 2L, RecordFormat.V6);
            Assert.True(deployed.Valid);
            Assert.Equal(CommandFactKind.Admission, deployed.Fact.Kind);
            ProtectedCommandMeaning real = deployed.Fact.Command.Admission.Meaning;
            Assert.NotNull(real.OriginalCommand);
            Assert.NotNull(real.ReadSelection);
            //◆ All literal, because that layout carries no pattern vector at all -- derived from the format,
            //◆ not defaulted by this reader.
            Assert.True(real.ExpectedPatternFlags.IsDefault);
            //◆ Its raw authored cells outnumber any one expected value, which is exactly the shape that made a
            //◆ vector sized from them impossible to write.
            Assert.False(real.OriginalFields.IsDefault);
            Assert.True(real.OriginalFields.Length > 1);

            //◆ The appended selector-count kind is bounded the same way: its code is a V6 row's own, and the
            //◆ same code in a V5 stream is damage rather than a counted read, so a count is never derived from a
            //◆ layout written before it existed. It adds no field, so a counting V6 row carries exactly the
            //◆ bytes any other non-probe kind does and reads back with neither attribute name nor probe side.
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
            //◆ And a code above even the V6 bound is damage in every format.
            byte[] beyondCoded = (byte[])RetainedV5AdmissionPayload.Clone();
            beyondCoded[RetainedV5SelectionKindOffset] = 0xFF;
            foreach (RecordFormat format in new[] { RecordFormat.V5, RecordFormat.V6 })
                Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(beyondCoded), 1L,
                    format).Valid);

            //◆ One claim stated over the format the writer ACTUALLY uses, rather than over a version literal:
            //◆ whatever that format is, it reaches this unit's own newest selection bound and keeps the probe
            //◆ rule that goes with it. A bound that named the current formats instead of the retained ones
            //◆ would hand the newest stream the oldest bound -- reading a counted or probing row as damage in a
            //◆ stream that must hold it -- and would still compile, which is why the claim is made here.
            byte[] countedCurrent = WithPatternVector(countCoded, 1);
            RecordedCommandDecode currentCount = RecordFactPayloads.DecodeCommand(
                ImmutableArray.Create(countedCurrent), 1L, RecordFactPayloads.WriteFormat);
            Assert.True(currentCount.Valid);
            ProtectedCommandMeaning counting = currentCount.Fact.Command.Admission.Meaning;
            Assert.Equal(BrowserReadKind.SelectorMatchCount, counting.ReadSelection.Kind);
            Assert.Equal(new[] { true }, counting.ExpectedPatternFlags);
            //◆ A code above that bound stays damage under the write format: it is no more permissive than V6.
            //◇ The probe rule under this same format is proved by rows this cut's own writer wrote, below,
            //◇ rather than by recoding a V5 payload: changing a kind code there shifts every field after the
            //◇ selection, so a refusal would not be attributable to the probe rule alone.
            Assert.False(RecordFactPayloads.DecodeCommand(
                ImmutableArray.Create(WithPatternVector(beyondCoded, 1)), 1L,
                RecordFactPayloads.WriteFormat).Valid);

            //◆ The replacing intent is bounded the same way, at the same seam: its code is a V6 row's own and is
            //◆ damage in a V5 stream, so a replacement is never derived from a layout written before it existed.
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
                IRecordControl control;
                IRecordCommands commands;
                IRecordRead read;
                arrangement.Course(out control, out commands, out read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-CMP"), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed,
                    commands.Admit(verifying, arrangement.Cut(), CancellationToken.None).Write.Status);
                control.Close(arrangement.Cut(), CancellationToken.None);

                IRecordRead reopened;
                arrangement.Course(out _, out _, out reopened);
                SourceRead sources = reopened.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                ICommandFactReader reader;
                Assert.Equal(RecordReadStatus.Read, reopened.OpenCommands(arrangement.Root, sources.Commands,
                    out reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(8, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                ProtectedCommandMeaning now = page.Facts[1].Command.Admission.Meaning;
                Assert.Equal(MatchRule.Contains, now.Match);
                Assert.True(now.Negated);
                Assert.True(now.SingleObservation);
                Assert.Equal("value", now.ReadSelection.AttributeName);
                //◆ A current attribute row still carries no probe, so the two fields are conditional in the
                //◆ record as well and not merely unwritten.
                Assert.Null(now.ReadSelection.ProbeValue);
                Assert.Null(now.ReadSelection.ProbeText);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }

            //◆ A real scalar pattern row through this cut's own writer and reader: FIVE raw authored cells and
            //◆ exactly ONE flag, because there is one expected value. A vector sized from the raw cells could
            //◆ not have been written at all, and one sized from them on the read would have taken five bytes
            //◆ where one was written and then mis-parsed every field after it.
            using (var arrangement = new RecordCourseArrangement("format-current-pattern"))
            {
                CommandAdmission patterning = arrangement.PatterningAdmission("adm-pat", 1L, "#code",
                    "data-value", "^OT-[0-9]+$");
                Assert.Equal(5, patterning.Meaning.OriginalFields.Length);
                Assert.Equal(1, patterning.Meaning.ExpectedPatternFlags.Length);
                IRecordControl control;
                IRecordCommands commands;
                IRecordRead read;
                arrangement.Course(out control, out commands, out read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-PAT"), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed,
                    commands.Admit(patterning, arrangement.Cut(), CancellationToken.None).Write.Status);
                control.Close(arrangement.Cut(), CancellationToken.None);

                IRecordRead reopened;
                arrangement.Course(out _, out _, out reopened);
                SourceRead sources = reopened.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                ICommandFactReader reader;
                Assert.Equal(RecordReadStatus.Read, reopened.OpenCommands(arrangement.Root, sources.Commands,
                    out reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(8, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                ProtectedCommandMeaning back = page.Facts[1].Command.Admission.Meaning;
                Assert.Equal(new[] { true }, back.ExpectedPatternFlags);
                //◆ Every field of the row still reads back, which is what shows the vector consumed exactly its
                //◆ own bytes and left the rest of the payload where it was.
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

            //◆ The V7 vector's own malformed shapes, at the seam that owns the format: a present vector whose
            //◆ stated length is impossible, and one truncated inside its own flags, are each damage rather than
            //◆ a short or defaulted vector.
            //◇ Hand-built, not corrupted at a computed offset: the retained payload's meaning tail ends with
            //◇ negated at index 132, so inserting the V7 vector immediately after it puts its presence byte at
            //◇ 133 and its own length at 134 by construction, with no offset guessed from an encoder's output.
            byte[] patternedBytes = WithPatternVector(RetainedV5AdmissionPayload, 1);
            Assert.Equal(0x01, patternedBytes[133]);
            Assert.Equal(1, BitConverter.ToInt32(patternedBytes, 134));
            RecordedCommandDecode asSeven = RecordFactPayloads.DecodeCommand(
                ImmutableArray.Create(patternedBytes), 1L, RecordFormat.V7);
            Assert.True(asSeven.Valid);
            Assert.Equal(new[] { true },
                asSeven.Fact.Command.Admission.Meaning.ExpectedPatternFlags);

            //◆ An impossible stated length is damage: zero, negative, and one beyond the payload. Zero belongs
            //◆ here because this layout's presence byte is what tells a V7 row from the retained row it extends:
            //◆ admitting a present vector of no positions would read an older row's next field as a vector
            //◆ stating nothing. The producing codec refuses that shape too, so the two agree.
            foreach (int impossible in new[] { 0, -1, int.MaxValue, 64 })
            {
                byte[] bad = (byte[])patternedBytes.Clone();
                BitConverter.GetBytes(impossible).CopyTo(bad, 134);
                Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(bad), 1L,
                    RecordFormat.V7).Valid);
            }
            //◆ A noncanonical flag byte is damage too. The framework's own boolean read would have taken 2 as
            //◆ true and handed back a plausible DIFFERENT vector, so this seam reads the byte itself.
            byte[] noncanonical = (byte[])patternedBytes.Clone();
            Assert.Equal(0x01, noncanonical[138]);
            noncanonical[138] = 2;
            Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(noncanonical), 1L,
                RecordFormat.V7).Valid);
            //◆ A noncanonical PRESENCE byte is damage by the same rule, at the one byte before the length.
            byte[] noncanonicalPresence = (byte[])patternedBytes.Clone();
            noncanonicalPresence[133] = 2;
            Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(noncanonicalPresence), 1L,
                RecordFormat.V7).Valid);

            //◆ A WELL-FRAMED vector the rules owner will refuse is a different thing, and this record keeps it:
            //◆ an admission is written before that rule runs, so the vector of a refused line has already been
            //◆ recorded by then, and reading it back is how the record says what was asked for and refused --
            //◆ exactly as a refused timeout's requested number is kept. Here that is an all-literal vector,
            //◆ which marks no pattern and so cannot be executed, yet reads back verbatim with the whole row.
            //◇ The refusal itself is asserted where shapes are judged (AuthoredCommandRulesTest); this leg
            //◇ asserts only the half that is this unit's: it survives the round trip rather than being damage.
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
            //◆ And the same bytes are no V6 row: V6 has no place for this vector, so its presence byte and what
            //◆ follows are read as the fields that come after a meaning and refused.
            Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(patternedBytes), 1L,
                RecordFormat.V6).Valid);

            //◆ And the fields this step adds, written and read by this cut's own current format: both probe
            //◆ sides, each distinct and each carrying a character no normalization may touch, under both probe
            //◆ kinds. A row that swapped the sides, trimmed either, folded either or dropped one could not read
            //◆ back as the one written.
            foreach (BrowserReadKind kind in new[] { BrowserReadKind.TextProbeFull, BrowserReadKind.TextProbePartial })
            {
                using (var arrangement = new RecordCourseArrangement("format-current-probe-" + (int)kind))
                {
                    CommandAdmission probing = arrangement.ProbingAdmission("adm-prb", 1L, "xpath=//*[@id='t']",
                        kind, "it's", "a b ");
                    IRecordControl control;
                    IRecordCommands commands;
                    IRecordRead read;
                    arrangement.Course(out control, out commands, out read);
                    Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                        arrangement.Cut(), CancellationToken.None).Status);
                    commands.Activate(arrangement.Activation("meaning-PRB"), arrangement.Cut(),
                        CancellationToken.None);
                    Assert.Equal(FactWriteStatus.Committed,
                        commands.Admit(probing, arrangement.Cut(), CancellationToken.None).Write.Status);
                    control.Close(arrangement.Cut(), CancellationToken.None);

                    IRecordRead reopened;
                    arrangement.Course(out _, out _, out reopened);
                    SourceRead sources = reopened.ReadSources(arrangement.Root, arrangement.Binding,
                        arrangement.Cut(), CancellationToken.None);
                    ICommandFactReader reader;
                    Assert.Equal(RecordReadStatus.Read, reopened.OpenCommands(arrangement.Root, sources.Commands,
                        out reader, arrangement.Cut(), CancellationToken.None));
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

        //◆ One Commands stream whose head states that version over this cut's own activation payload and one
        //◆ supplied row payload, each framed and chained from genesis so every digest is its own bytes'.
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

        //◆ One Commands stream whose head states that version over this cut's own authentic activation and
        //◆ admission payloads, each framed and chained from genesis so every digest is its own bytes'.
        private static byte[] RelabelledCommandsStream(RecordCourseArrangement arrangement,
            ActivationSnapshot activation, CommandAdmission admission, byte version)
        {
            ImmutableArray<byte> head = RecordFactPayloads.BuildStreamHead(arrangement.Binding,
                RecordStream.Commands);
            var stated = new byte[head.Length];
            for (int i = 0; i < head.Length; i++) stated[i] = head[i];
            stated[9 + (RecordFactPayloads.FormatId.Length - 1) * 2] = version;
            //◆ Exactly the fact an admission row holds, so these are the payload bytes the live course itself
            //◆ wrote and only the head's stated version differs.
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

        //◆ Appending to a RETAINED Evidence stream extends it in the shape it already has. A recovery course opens
        //◆ a v3 pair, appends one gap, closes, and the stream is then read back from its own genesis: the original
        //◆ bytes are still its exact prefix, the appended frame continues that same digest chain, and every row
        //◆ decodes to the meanings it was written with. The new row carries a producer's stated origin, and that
        //◆ origin does NOT appear in the v3 bytes: it reads back unestablished, which is the decided law for a
        //◆ stream whose format has no field for it.
        //◆ The same append onto a fresh stream, which this cut writes as v6, keeps that origin. That contrast is
        //◆ what shows the retained-shape append is the format's own doing and not a lost value everywhere.
        //◇ The retained rows are this format's own v3 payloads, not current payloads relabelled, and the chain is
        //◇ built from genesis because every frame's digest depends on the one before it.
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
                IRecordControl control;
                IRecordCapture capture;
                arrangement.Course(out control, out _, out capture, out _);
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

                //◆ The retained bytes are untouched and the append only extended them.
                byte[] extended = BytesAfter("the retained append", arrangement.EvidencePath);
                Assert.True(extended.Length > retainedEvidence.Length, "nothing was appended");
                for (int i = 0; i < retainedEvidence.Length; i++)
                    Assert.Equal(retainedEvidence[i], extended[i]);

                //◆ A fresh course reopens it and walks from genesis, so the appended frame's own digest had to
                //◆ continue the retained chain for this read to reach End at all.
                IRecordRead reopened;
                arrangement.Course(out _, out _, out _, out reopened);
                ImmutableArray<RecordedEvidence> rows = EvidenceRows(arrangement, reopened, arrangement.Binding);
                Assert.Equal(2, rows.Length);
                GapFact first = rows[0].Gap;
                Assert.Equal("gap-retained", first.Identity);
                Assert.Equal(GapKind.Missing, first.Kind);
                Assert.Equal("the series did not run", first.Reason);
                Assert.Equal("ResourceSeries", first.Source);
                Assert.Equal("window-3", first.WindowId);
                Assert.Equal(EvidenceRequirement.Required, first.Obligation.Requirement);
                //◆ The retained row never carried an origin field, so it reads unestablished.
                Assert.Null(first.Origin);

                GapFact second = rows[1].Gap;
                Assert.Equal("gap-appended", second.Identity);
                Assert.Equal(GapKind.Unknown, second.Kind);
                Assert.Equal("the source was not read", second.Reason);
                Assert.Equal("ResourceSeries", second.Source);
                //◆ The producer stated BrowserFrames, but this stream has no field for it: the append kept the
                //◆ retained shape and the origin reads unestablished rather than appearing in v3 bytes.
                Assert.Null(second.Origin);

                //◆ The same stated origin survives on a stream this cut created, which it writes as v4, so the
                //◆ loss above belongs to the retained format and not to the append or the producer.
                using (var fresh = new RecordCourseArrangement("format-fresh-append"))
                {
                    GapFact onFresh = fresh.Gap("gap-fresh", GapKind.Unknown, "the source was not read", null,
                        EvidenceSourceKind.BrowserFrames);
                    IRecordControl freshControl;
                    IRecordCapture freshCapture;
                    fresh.Course(out freshControl, out _, out freshCapture, out _);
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
                    IRecordRead freshReopened;
                    fresh.Course(out _, out _, out _, out freshReopened);
                    ImmutableArray<RecordedEvidence> freshRows = EvidenceRows(fresh, freshReopened, fresh.Binding);
                    Assert.Equal(EvidenceSourceKind.BrowserFrames, Assert.Single(freshRows).Gap.Origin);
                }
            }
        }

        //◆ Every Evidence row of a closed stream, read by a course that opens it fresh and walks it from genesis,
        //◆  so each frame had to authenticate against the one before it for this to reach End at all.
        private static ImmutableArray<RecordedEvidence> EvidenceRows(RecordCourseArrangement arrangement,
            IRecordRead source, ExecutionBinding binding)
        {
            SourceRead sources = source.ReadSources(arrangement.Root, binding, arrangement.Cut(),
                CancellationToken.None);
            Assert.Equal(RecordReadStatus.Read, sources.Status);
            IEvidenceFactReader reader;
            Assert.Equal(RecordReadStatus.Read, source.OpenEvidence(arrangement.Root, sources.Evidence,
                out reader, out _, out _, arrangement.Cut(), CancellationToken.None));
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
            //◆ End is witnessed, not merely allowed to end the loop: these rows are the whole stream only because
            //◆  the read reached End, so a bound spent on pages that never ended is a failure and not a short read.
            Assert.True(ended, "the read never reached End, so these rows are not the whole chain");
            Assert.Equal(ReaderCloseStatus.Retired,
                reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            return ImmutableArray.Create(rows.ToArray());
        }

        //◆ One Evidence stream exactly as a build stating v3 wrote it: that head, then this gap as the v3 payload
        //◆  of its own family, each frame chained from genesis.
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

        //◆ One record stream's own bytes at a named stage, for whichever stream a reading asks about. A course
        //◆  that is open holds the stream ReadWrite, which an ordinary whole-file read may not share, so a sharing
        //◆  failure here means a handle on THAT stream is still held at that stage; the stream and the stage are
        //◆  named so such a failure is attributable instead of reading as damaged bytes.
        private static byte[] BytesAfter(string stage, string path)
        {
            try { return File.ReadAllBytes(path); }
            catch (IOException error)
            {
                throw new IOException("the record stream " + path + " was still held after " + stage + ": "
                    + error.Message, error);
            }
        }

        //◆ One Commands stream exactly as a build stating that version wrote it: the head payload with its version
        //◆ character set, then this execution's own activation row, each framed and chained from genesis.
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

        //◆ The frame format states its own version in the authenticated stream head. This cut reads the three it
        //◆ establishes and refuses every other outright, rather than reading one with a newer field defaulted from
        //◆ bytes that never carried it, and the refused source is left exactly as it is while a fresh execution
        //◆ records normally. The refusal is reported as the format it was, not as damaged bytes.
        //◇ The version gate is asserted directly on the head payload, so each outcome is attributable to the
        //◇ stated version alone and not to the chain digest; the public port case then shows the whole course refuse.
        [Fact]
        public void Open_RefusesAStreamHeadNamingAnUnestablishedFormatAndKeepsHealthyProgress()
        {
            using (var arrangement = new RecordCourseArrangement("format-version"))
            {
                //◆ The current head payload, from the format's own writer.
                ImmutableArray<byte> current = RecordFactPayloads.BuildStreamHead(arrangement.Binding,
                    RecordStream.Commands);
                Assert.True(RecordFactPayloads.DecodeStreamHead(current).Valid);

                //◆ The format's own layout: an int32 kind code, a presence flag, an int32 code-unit count, then the
                //◆ version text as raw UTF-16LE. The last character of "mega-record-frames/vN" therefore begins at
                //◆ 4 + 1 + 4 + (FormatId.Length - 1) * 2, which this test computes rather than hard-codes.
                int lastCharAt = 9 + (RecordFactPayloads.FormatId.Length - 1) * 2;
                byte[] older = new byte[current.Length];
                for (int i = 0; i < current.Length; i++) older[i] = current[i];
                //◆ The head the writer just wrote states the WRITE format, so that is what this byte must be.
                //◇ Taken from the constant rather than written out, because a hard-coded character here is a
                //◇ claim about which version is current and it goes stale silently on the next bump -- which is
                //◇ exactly what happened: it said '6' after the write format became v7.
                Assert.Equal((byte)RecordFactPayloads.FormatId[RecordFactPayloads.FormatId.Length - 1],
                    older[lastCharAt]);
                //◆ Each retained version is read, and is read AS that version: these are the heads older builds
                //◆ wrote, so each establishes its stream rather than refusing it. The set comes from this unit's
                //◆ own retained constants, so a version that becomes retained joins this leg instead of being
                //◆ left untested -- V6 was left untested that way.
                foreach (string retained in new[] { RecordFactPayloads.RetainedFormatId,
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
                //◆ Fail closed on the stated version alone: no field is defaulted, and a version this cut does not
                //◆ establish is never read as the nearer of the two it does.
                Assert.False(RecordFactPayloads.DecodeStreamHead(ImmutableArray.Create(older)).Valid);
                Assert.True(RecordFactPayloads.DecodeStreamHead(ImmutableArray.Create(older)).UnsupportedFormat);
                older[lastCharAt] = (byte)'x';
                Assert.False(RecordFactPayloads.DecodeStreamHead(ImmutableArray.Create(older)).UnsupportedFormat);
                older[lastCharAt] = (byte)'2';

                //◆ At the public port the same substitution refuses the whole course and touches no byte.
                IRecordControl control;
                IRecordCommands commands;
                IRecordRead read;
                arrangement.Course(out control, out commands, out read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AG"), arrangement.Cut(), CancellationToken.None);
                control.Close(arrangement.Cut(), CancellationToken.None);

                BuiltFrame framed = RecordFraming.Build(RecordFraming.GenesisChainDigest, 0L,
                    ImmutableArray.Create(older));
                var onDisk = new byte[framed.Bytes.Length];
                framed.Bytes.CopyTo(onDisk);
                File.WriteAllBytes(arrangement.CommandsPath, onDisk);

                IRecordControl stale;
                IRecordCommands olderCommands;
                IRecordRead olderRead;
                arrangement.Course(out stale, out olderCommands, out olderRead);
                RecordOpenAnswer refused = stale.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Refused, refused.Status);
                Assert.Null(refused.Commands);
                Assert.Null(refused.Activation);
                //◆ The open states the actual reason: the stream's stated format, which is what lets its caller
                //◆ explain an incompatible record instead of reporting damage it did not observe.
                Assert.True(refused.UnsupportedFormat);
                Assert.Equal(onDisk, File.ReadAllBytes(arrangement.CommandsPath));
                //◆ Reading it is equally truthful: no activation is invented from a head this cut cannot read.
                ActivationRead unread = olderRead.ReadActivation(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Unavailable, unread.Status);
                Assert.Equal(RecordFault.Corrupt, unread.Fault);
                Assert.True(unread.UnsupportedFormat);
                Assert.Null(unread.Activation);

                //◆ A fresh execution under the same root records and reads normally, so the refusal is scoped to
                //◆ the source it names.
                ExecutionBinding fresh = arrangement.SiblingBinding();
                IRecordControl healthy;
                IRecordCommands healthyCommands;
                IRecordCapture healthyCapture;
                IRecordRead healthyRead;
                arrangement.Course(out healthy, out healthyCommands, out healthyCapture, out healthyRead);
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

        //◆ A staged copy is byte-identical over exactly the accepted prefix, proved from the copy itself: the answer
        //◆ carries the original Binding, SourceId, End, LastSequence and ChainDigest while the read root is the
        //◆ stage, a newer origin tail is not copied, the staged bytes equal the origin's own first End bytes, the
        //◆ copy reads back through the ordinary public reader, and copying the same prefix again changes nothing.
        //◇ Real files under this case's own owned root throughout. This proves the raw pair only; it certifies no
        //◇ configured publication and copies no retained payload.
        [Fact]
        public void CopyStablePrefixes_WritesTheExactPrefixPairAndProvesItFromTheCopy()
        {
            using (var arrangement = new RecordCourseArrangement("source-copy"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordWork work;
                IRecordRead read;
                arrangement.Course(out control, out commands, out capture, out work, out read);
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

                //◆ The origin then grows past the accepted prefix. A legitimately older accepted prefix must still
                //◆ copy, and the newer tail must not be copied.
                IRecordControl grown;
                IRecordCommands grownCommands;
                IRecordCapture grownCapture;
                IRecordRead grownRead;
                arrangement.Course(out grown, out grownCommands, out grownCapture, out grownRead);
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

                //◆ The answer is the copy's own validation, and it preserves every part of the original identity.
                Assert.Equal(acceptedCommands.SourceId, copied.Commands.SourceId);
                Assert.Equal(acceptedCommands.ChainDigest, copied.Commands.ChainDigest);
                Assert.Equal(acceptedCommands.End, copied.Commands.End);
                Assert.Equal(acceptedCommands.LastSequence, copied.Commands.LastSequence);
                Assert.Equal(RecordStream.Commands, copied.Commands.Stream);
                //◆ The Binding still names the origin root the prefix was accepted under, not the stage.
                Assert.Equal(arrangement.RootPath, copied.Commands.Binding.Root.Identity);
                Assert.Equal(arrangement.ExecutionId, copied.Commands.Binding.ExecutionId);
                Assert.Equal(acceptedEvidence.SourceId, copied.Evidence.SourceId);
                Assert.Equal(acceptedEvidence.ChainDigest, copied.Evidence.ChainDigest);
                Assert.Equal(acceptedEvidence.End, copied.Evidence.End);
                //◇ No finalized fact is invented from a copy; finalization is owed.
                Assert.Null(copied.Finalized);
                Assert.Null(copied.FinalizedCommands);

                //◆ Byte identity over exactly [0,End): the staged files equal the origin's own first End bytes and
                //◆ stop there, so the grown tail was never copied.
                byte[] stagedCommands = File.ReadAllBytes(arrangement.StagedPath(stage, "commands.mrf"));
                byte[] stagedEvidence = File.ReadAllBytes(arrangement.StagedPath(stage, "evidence.mrf"));
                Assert.Equal((int)acceptedCommands.End, stagedCommands.Length);
                Assert.Equal((int)acceptedEvidence.End, stagedEvidence.Length);
                for (int i = 0; i < stagedCommands.Length; i++)
                    Assert.Equal(originCommands[i], stagedCommands[i]);
                for (int i = 0; i < stagedEvidence.Length; i++)
                    Assert.Equal(originEvidence[i], stagedEvidence[i]);

                //◆ The copy is an ordinary readable source at its own root, through the existing public reader.
                ICommandFactReader reader;
                Assert.Equal(RecordReadStatus.Read, read.OpenCommands(stage, copied.Commands, out reader,
                    arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(20, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Equal(2, page.Facts.Length);
                Assert.Equal("meaning-AJ", page.Facts[0].Activation.MeaningDigest);
                Assert.Equal("adm-120", page.Facts[1].Command.Admission.Reference.AdmissionId);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);

                //◆ Copying the same prefix into the same stage again is idempotent: the same answer and not one
                //◆ byte rewritten or appended.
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

        //◆ Absent Evidence stays absent: no empty stream file is staged for an execution that never had one. A
        //◆ prefix this origin cannot prove, a changed chain, a stage already holding different bytes, and a lapsed
        //◆ cut are each refused truthfully, none of them adopts or replaces anything, and a healthy copy still
        //◆ succeeds afterwards.
        [Fact]
        public void CopyStablePrefixes_KeepsAbsentEvidenceAbsentAndRefusesWhatItCannotProve()
        {
            using (var arrangement = new RecordCourseArrangement("source-copy-refusals"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordWork work;
                IRecordRead read;
                arrangement.Course(out control, out commands, out capture, out work, out read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AL"), arrangement.Cut(), CancellationToken.None);
                commands.Admit(arrangement.Admission("adm-122", 1L, "#user"), arrangement.Cut(),
                    CancellationToken.None);
                control.Close(arrangement.Cut(), CancellationToken.None);

                SourceRead accepted = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                //◆ This course recorded no Evidence at all, so the accepted pair has none.
                Assert.Equal(RecordFault.Missing, accepted.Fault);
                Assert.Null(accepted.Evidence);

                StorageRoot absent = arrangement.StageRoot("absent");
                SourceRead copied = work.CopyStablePrefixes(accepted.Commands, null, absent, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, copied.Status);
                Assert.Equal(RecordFault.Missing, copied.Fault);
                Assert.Null(copied.Evidence);
                Assert.True(File.Exists(arrangement.StagedPath(absent, "commands.mrf")));
                //◆ No fake empty Evidence file: a later reader must find absence, not an empty healthy stream.
                Assert.False(File.Exists(arrangement.StagedPath(absent, "evidence.mrf")));

                //◆ A prefix bound to an execution this root does not hold cannot be proved, so nothing is staged.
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

                //◆ A changed chain digest over the same extent is refused as changed, never copied on trust.
                StorageRoot changed = arrangement.StageRoot("changed");
                SourceRead wrongChain = work.CopyStablePrefixes(
                    new RecordPrefix(arrangement.Binding, RecordStream.Commands, accepted.Commands.SourceId,
                        accepted.Commands.End, accepted.Commands.LastSequence,
                        "0000000000000000000000000000000000000000000000000000000000000000"),
                    null, changed, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Changed, wrongChain.Status);
                Assert.Equal(RecordFault.ForeignBinding, wrongChain.Fault);
                Assert.False(File.Exists(arrangement.StagedPath(changed, "commands.mrf")));

                //◆ A stage already holding different bytes is a conflict, not something to extend or replace.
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

                //◆ A cut that has already lapsed submits nothing, so the stage stays empty of this binding.
                StorageRoot expired = arrangement.StageRoot("expired");
                SourceRead lapsed = work.CopyStablePrefixes(accepted.Commands, null, expired, arrangement.Lapsed(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Expired, lapsed.Status);
                Assert.Null(lapsed.Commands);
                Assert.False(File.Exists(arrangement.StagedPath(expired, "commands.mrf")));

                //◆ A stage that is the origin root itself is refused outright: a copy may not overwrite its source.
                SourceRead ontoItself = work.CopyStablePrefixes(accepted.Commands, null, arrangement.Root,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Refused, ontoItself.Status);
                Assert.Equal(RecordFault.Invalid, ontoItself.Fault);

                //◆ Healthy progress after every refusal: a fresh stage still receives the exact pair.
                StorageRoot healthy = arrangement.StageRoot("healthy");
                SourceRead good = work.CopyStablePrefixes(accepted.Commands, null, healthy, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, good.Status);
                Assert.Equal(accepted.Commands.ChainDigest, good.Commands.ChainDigest);
                Assert.Equal((int)accepted.Commands.End,
                    (int)new FileInfo(arrangement.StagedPath(healthy, "commands.mrf")).Length);
            }
        }

        //◆ A copy is this course's own acting native work: a close asked while it runs is refused and releases
        //◆ nothing, the copy still completes, another execution's course is untouched throughout, and an ordinary
        //◆ close afterwards retires both streams.
        //◇ The close is made from inside the copy's own append through this unit's file port, so the work really is
        //◇ in flight. It is controlled evidence about this Protocol's ordering, not a genuine operating-system
        //◇ stall: no handle is actually stuck.
        [Fact]
        public void CopyStablePrefixes_HoldsThisCourseWhileItActsAndLeavesAnotherExecutionAlone()
        {
            using (var arrangement = new RecordCourseArrangement("source-copy-custody"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordWork work;
                IRecordRead read;
                arrangement.InstrumentedCourse(ports, out control, out commands, out capture, out work, out read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AM"), arrangement.Cut(), CancellationToken.None);
                commands.Admit(arrangement.Admission("adm-123", 1L, "#user"), arrangement.Cut(),
                    CancellationToken.None);

                SourceRead accepted = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, accepted.Status);

                //◆ Another execution in this same process, open and recording across the copy below.
                ExecutionBinding sibling = arrangement.SiblingBinding();
                IRecordControl other;
                IRecordCommands otherCommands;
                IRecordRead otherRead;
                arrangement.Course(out other, out otherCommands, out otherRead);
                Assert.Equal(RecordOpenStatus.Opened, other.Open(sibling, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);

                //◆ Ask this course to close from inside the copy's own first append.
                ports.CloseDuringNextAppend(control, RecordStream.Commands);
                StorageRoot stage = arrangement.StageRoot("custody");
                SourceRead copied = work.CopyStablePrefixes(accepted.Commands, null, stage, arrangement.Cut(),
                    CancellationToken.None);
                RecordCloseAnswer duringCopy = ports.CloseDuringAppendAnswer;
                Assert.NotNull(duringCopy);
                Assert.False(duringCopy.CommandsClosed);
                Assert.False(duringCopy.EvidenceClosed);
                Assert.Equal(RecordFault.Busy, duringCopy.Fault);
                //◆ The in-flight copy still completed on its own terms.
                Assert.Equal(RecordReadStatus.Read, copied.Status);
                Assert.Equal((int)accepted.Commands.End,
                    (int)new FileInfo(arrangement.StagedPath(stage, "commands.mrf")).Length);

                //◆ The other execution was never blocked and still progresses.
                Assert.Equal(FactWriteStatus.Committed, otherCommands.Activate(arrangement.Activation("meaning-AN"),
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.True(other.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                //◆ Once the copy has returned, an ordinary close retires both streams.
                RecordCloseAnswer retired = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed);
                Assert.True(retired.EvidenceClosed);
                Assert.Equal(RecordFault.None, retired.Fault);
            }
        }

        //◆ A cut lapsing between two frames of the same copy leaves the stage holding exactly the frames already
        //◆ written: the answer is honestly Expired, never a false success, and no prefix is handed back for the
        //◆ partial work. A retry against that same stage without clearing it refuses, exactly as an unrelated
        //◆ stage file would. Once the owning caller clears its own known stage, a fresh cut copies the whole prefix
        //◆ byte for byte, and the course still closes and cleans up normally.
        //◇ The lapse is a neutral semantic hook on this unit's own file adapter, armed to fire on the native
        //◇ submission right after the copy's first successful Append, so the SAME original cut meets an honest
        //◇ Expired mid-copy with no clock read, no sleep and no ordinal.
        [Fact]
        public void CopyStablePrefixes_LeavesAnHonestPartialStageOnMidCopyExpiryThenRecoversAfterTheCallerClearsIt()
        {
            using (var arrangement = new RecordCourseArrangement("source-copy-midlapse"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordWork work;
                IRecordRead read;
                arrangement.InstrumentedCourse(ports, out control, out commands, out capture, out work, out read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AO"), arrangement.Cut(), CancellationToken.None);
                commands.Admit(arrangement.Admission("adm-130", 1L, "#user"), arrangement.Cut(),
                    CancellationToken.None);

                SourceRead accepted = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, accepted.Status);
                //◆ At least two frames beyond the stream head, so interrupting after the head still leaves genuine
                //◆ frames unwritten.
                Assert.True(accepted.Commands.LastSequence >= 2L);
                //◇ The origin file is not opened here: this course's own writer still holds it, and a plain
                //◇  File.ReadAllBytes requests no write-sharing, so it would meet that live writer as a genuine
                //◇  sharing denial. The accepted End already states the full length, which is enough to judge
                //◇  partiality now; the actual bytes are compared only after this course's own Close confirms the
                //◇  writer released.

                StorageRoot stage = arrangement.StageRoot("midlapse");
                ports.ExpireAfterNextAppend(RecordStream.Commands);
                SourceRead interrupted = work.CopyStablePrefixes(accepted.Commands, null, stage, arrangement.Cut(),
                    CancellationToken.None);
                //◆ Honest Expired, not a false success, and no prefix is handed back for the partial work.
                Assert.Equal(RecordReadStatus.Expired, interrupted.Status);
                Assert.Null(interrupted.Commands);

                //◆ The physical partial stage holds some but not all of the accepted extent; its bytes are
                //◆ retained and checked against the origin once the writer has actually released it.
                string stagedPath = arrangement.StagedPath(stage, "commands.mrf");
                byte[] partial = File.ReadAllBytes(stagedPath);
                Assert.True(partial.Length > 0);
                Assert.True(partial.Length < accepted.Commands.End);

                //◆ A retry against the same stage, without clearing it, refuses: Record never adopts or extends it.
                SourceRead retriedWithoutClear = work.CopyStablePrefixes(accepted.Commands, null, stage,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Changed, retriedWithoutClear.Status);
                Assert.Equal(RecordFault.ForeignBinding, retriedWithoutClear.Fault);
                Assert.Equal(partial.Length, (int)new FileInfo(stagedPath).Length);

                //◆ The owning caller clears only its own known stage root: ordinary caller work, never a Record
                //◆ delete port and never a private RecordNames path.
                Directory.Delete(stage.Identity, true);

                //◆ A fresh cut then copies the whole prefix; the retained bytes are checked against the origin
                //◆ once the writer has actually released it, below.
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

                //◆ Only now, with the writer actually released, is the origin read: the retained partial and
                //◆ restaged bytes are each exactly what the origin held at their respective extents.
                byte[] origin = File.ReadAllBytes(arrangement.CommandsPath);
                Assert.Equal(accepted.Commands.End, (long)origin.Length);
                for (int i = 0; i < partial.Length; i++) Assert.Equal(origin[i], partial[i]);
                Assert.Equal(origin.Length, restaged.Length);
                for (int i = 0; i < origin.Length; i++) Assert.Equal(origin[i], restaged[i]);
            }
        }

        //◆ A proven torn tail is dropped by the exclusive recovery handle and by nothing else: a live writer's handle
        //◆ refuses the same call, a stale observed length refuses it, an empty range refuses it, and each refusal
        //◆ leaves the file at the length it already had. The accepted repair keeps every retained byte exactly as the
        //◆ healthy stream held it, so a complete committed frame is never dropped, an ordinary live course then
        //◆ reopens the repaired record and replays its activation, new facts commit on it, and a public read returns
        //◆ the really persisted facts. Another execution records normally throughout, and cleanup is confirmed.
        //◇ Every handle here is a real file handle from this unit's own Mechanism and every answer is the native one:
        //◇ no port substitute stands in the middle. The tear itself is a byte-level injection at a boundary this test
        //◇ computes from the frame format, and the production parser is what classifies it as a torn tail.
        [Fact]
        public void TruncateIncomplete_DropsOnlyTheProvenTornTailAndLetsTheRecordReopen()
        {
            using (var arrangement = new RecordCourseArrangement("tail-repair"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordRead read;
                arrangement.Course(out control, out commands, out read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AP"), arrangement.Cut(), CancellationToken.None);
                commands.Admit(arrangement.Admission("adm-140", 1L, "#user"), arrangement.Cut(),
                    CancellationToken.None);
                Assert.True(control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                byte[] healthy = File.ReadAllBytes(arrangement.CommandsPath);
                int[] starts = FrameStarts(healthy);
                Assert.Equal(3, starts.Length);
                //◆ Keep the stream head and the activation frame whole, and tear six bytes into the admission frame's
                //◆ fixed head, so the retained end is a real frame boundary and the dropped range is a real fragment.
                long retainedEnd = starts[2];
                int torn = starts[2] + 6;
                var tornBytes = new byte[torn];
                Array.Copy(healthy, tornBytes, torn);
                File.WriteAllBytes(arrangement.CommandsPath, tornBytes);

                //◆ The production parser, not this test's arithmetic, is what establishes that the tail is torn.
                IRecordControl afterTear;
                IRecordCommands tearCommands;
                IRecordRead tearRead;
                arrangement.Course(out afterTear, out tearCommands, out tearRead);
                RecordOpenAnswer tornOpen = afterTear.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Refused, tornOpen.Status);
                Assert.Equal(RecordFault.IncompleteTail, tornOpen.Fault);
                Assert.Equal((long)torn, new FileInfo(arrangement.CommandsPath).Length);

                //◆ A live writer's own handle is refused the repair, which is the whole point of the purpose it was
                //◆ opened under: an ordinary writer may never shorten the stream it appends to.
                var files = new RecordFiles(arrangement.Clock);
                IRecordFile live;
                FileOpenAnswer liveOpen = files.Open(arrangement.Binding, RecordStream.Commands,
                    RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None, out live);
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

                IRecordFile repairing;
                FileOpenAnswer recoveryOpen = files.Open(arrangement.Binding, RecordStream.Commands,
                    RecordOpenPurpose.Recovery, arrangement.Cut(), CancellationToken.None, out repairing);
                Assert.Equal(FileIoStanding.Completed, recoveryOpen.Standing);

                //◆ A different execution of this same process records normally while this one's torn file is held for
                //◆ repair: the repair handle gates no other execution's I/O.
                ExecutionBinding sibling = arrangement.SiblingBinding();
                IRecordControl other;
                IRecordCommands otherCommands;
                IRecordRead otherRead;
                arrangement.Course(out other, out otherCommands, out otherRead);
                Assert.Equal(RecordOpenStatus.Opened, other.Open(sibling, RecordOpenPurpose.Live, arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, otherCommands.Activate(
                    arrangement.Activation("meaning-AP-other"), arrangement.Cut(), CancellationToken.None).Status);
                CommandWriteAnswer siblingWrite = otherCommands.Admit(arrangement.Admission("adm-141", 1L, "#other"),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, siblingWrite.Write.Status);
                Assert.Equal(2L, siblingWrite.Write.Prefix.LastSequence);
                Assert.True(other.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                //◆ A length that is not this file's actual current length is not the tail the caller authenticated,
                //◆ and an empty or inverted range is no proven tail at all. Neither touches a byte.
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

                //◆ The accepted repair answers only after the actual truncate and its through-flush returned, and the
                //◆ end it reports is the length it then observed.
                FileWriteAnswer repaired = repairing.TruncateIncomplete(torn, retainedEnd, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FileIoStanding.Completed, repaired.Standing);
                Assert.Equal(RecordFault.None, repaired.Fault);
                Assert.True(repaired.Flushed);
                Assert.Equal(retainedEnd, repaired.ObservedEnd);

                //◆ The repair is not replayed through this member: with the tail gone there is no proven torn tail
                //◆ left to drop, so asking again is refused rather than answered as a second success.
                FileWriteAnswer again = repairing.TruncateIncomplete(retainedEnd, retainedEnd, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FileIoStanding.Failed, again.Standing);
                Assert.Equal(RecordFault.Invalid, again.Fault);
                Assert.Equal(ReaderCloseStatus.Retired,
                    repairing.Close(arrangement.Cut(), CancellationToken.None).Status);

                //◆ Every retained byte is exactly what the healthy stream held, so the two complete committed frames
                //◆ before the tear were kept rather than rewritten.
                byte[] shortened = File.ReadAllBytes(arrangement.CommandsPath);
                Assert.Equal(retainedEnd, (long)shortened.Length);
                for (int i = 0; i < shortened.Length; i++) Assert.Equal(healthy[i], shortened[i]);

                //◆ An ordinary live course now reopens the repaired record, replays the activation it kept, and
                //◆ commits new facts on it.
                IRecordControl resumed;
                IRecordCommands resumedCommands;
                IRecordRead resumedRead;
                arrangement.Course(out resumed, out resumedCommands, out resumedRead);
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

                //◆ The public read returns the facts actually persisted: the kept activation and the new admission,
                //◆ and nothing from the dropped fragment.
                SourceRead sources = resumedRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(2L, sources.Commands.LastSequence);
                ICommandFactReader reader;
                Assert.Equal(RecordReadStatus.Read, resumedRead.OpenCommands(arrangement.Root, sources.Commands,
                    out reader, arrangement.Cut(), CancellationToken.None));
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

        //◆ All five recovered facts are refused on an ordinary live course and appendable on a course whose own open
        //◆ actually took exclusive custody under the recovery purpose. On that course they obey the accepted laws
        //◆ exactly: a reconstructed job is refused until the recovered capture closure lands, an exact retry answers
        //◆ Existing with no new row, a changed meaning under an accepted identity conflicts, and the terminal the
        //◆ previous tenure latched stays the accepted one while the recovered proposal is kept as that fact's own.
        //◆ The public read then returns every really persisted fact, and a later live course converges on the
        //◆ recovered lifecycle row under the same key, because a recovered fact is an ordinary fact of its family.
        //◇ Exclusivity here is the real one: the recovery open is only granted because the previous course actually
        //◇ released the file, which the operating system enforces. Nothing in this case infers an owner's end from a
        //◇ timeout, a heartbeat or a missing reply, and no repair is performed on this path.
        [Fact]
        public void RecoveredFacts_NeedTheExclusiveRecoveryCourseAndNeverReplaceAnAcceptedTerminal()
        {
            using (var arrangement = new RecordCourseArrangement("recovered-writes"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordWork work;
                IRecordRead read;
                arrangement.Course(out control, out commands, out capture, out work, out read);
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

                //◆ The values every recovered call below uses, built once so an exact retry rebuilds the identical
                //◆ payload rather than an equal-looking one.
                LifecycleFact ended = arrangement.Lifecycle("life-AQ", LifecycleFactKind.LiveOwnershipEnded, null);
                var proposed = new TerminalProposal(TerminalOutcome.Interrupted, 1L,
                    arrangement.Observed(202345680L), new TerminalBasis(BasisKind.Lifecycle, "life-AQ"));
                CaptureClosure captureClosure = arrangement.Closure("capture-AQ",
                    ImmutableArray.Create("window-AQ"), ImmutableArray.Create(new string[0]),
                    ImmutableArray.Create(new string[0]));
                VideoJob job = arrangement.Job("job-AQ", ImmutableArray.Create("window-AQ"), 142345670L, 142345680L);
                var recordingClosure = new RecordingClosure("closure-AQ",
                    new TerminalBasis(BasisKind.Command, "adm-150"), arrangement.Observed(202345690L));

                //◆ The live course holds the very same work port and is refused every one of the five: an ordinary
                //◆ writer, however sure it is about its own owner, may not propose a recovered closure or terminal.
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

                //◆ The recovery open is granted only because that writer actually released the file, and it replays
                //◆ the whole accepted course before anything new is judged.
                IRecordControl recovery;
                IRecordCommands recoveryCommands;
                IRecordCapture recoveryCapture;
                IRecordWork recoveryWork;
                IRecordRead recoveryRead;
                arrangement.Course(out recovery, out recoveryCommands, out recoveryCapture, out recoveryWork,
                    out recoveryRead);
                RecordOpenAnswer opened = recovery.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, opened.Status);
                Assert.Equal("meaning-AQ", opened.Activation.MeaningDigest);
                Assert.Equal(3L, opened.Commands.LastSequence);

                //◆ A reconstructed job is owed its capture closure first, exactly as a live definition is.
                FactWriteAnswer early = recoveryWork.DefineRecoveredJob(job, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, early.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, early.Fault);

                FactWriteAnswer recovered = recoveryWork.RecordRecoveredLifecycle(ended, proposed, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, recovered.Status);
                Assert.Equal(4L, recovered.Prefix.LastSequence);

                //◆ The terminal the previous tenure latched is still the accepted one: an exact retry of its own
                //◆ admission answers Existing and carries that terminal, not the recovered proposal.
                CommandWriteAnswer converged = recoveryCommands.Admit(admission, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, converged.Write.Status);
                Assert.Equal(TerminalOutcome.Succeeded, converged.Terminal.Outcome);
                Assert.Equal("adm-150", converged.Terminal.Basis.FactId);

                //◆ An exact retry adds no row; a changed meaning under that accepted identity conflicts instead of
                //◆ overwriting what the first attempt established.
                long afterRecovered = new FileInfo(arrangement.CommandsPath).Length;
                Assert.Equal(FactWriteStatus.Existing, recoveryWork.RecordRecoveredLifecycle(ended, proposed,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, recoveryWork.RecordRecoveredLifecycle(
                    arrangement.Lifecycle("life-AQ", LifecycleFactKind.BoundaryObservation, null), proposed,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(afterRecovered, new FileInfo(arrangement.CommandsPath).Length);

                //◆ The recovered closure seals the capture this record actually recorded, and only then does the
                //◆ supplied canonical job land: Record validates its window membership and derives no union.
                FactWriteAnswer closedCapture = recoveryWork.CloseRecoveredCapture(captureClosure, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, closedCapture.Status);
                FactWriteAnswer defined = recoveryWork.DefineRecoveredJob(job, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, defined.Status);
                Assert.Equal(3L, defined.Prefix.LastSequence);

                //◆ Then the recording closes and the handoff it hands over binds the Evidence prefix this recovery
                //◆ course itself accepted.
                Assert.Equal(FactWriteStatus.Committed, recoveryWork.CloseRecoveredRecording(recordingClosure,
                    arrangement.Cut(), CancellationToken.None).Status);
                FactWriteAnswer handed = recoveryWork.BindRecoveredHandoff(
                    arrangement.Handoff("handoff-AQ", defined.Prefix, RecordFault.None), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, handed.Status);
                Assert.Equal(6L, handed.Prefix.LastSequence);
                //◆ A new live recording fact is still refused after that closure, on this course like any other.
                Assert.Equal(RecordFault.Closed, recoveryCommands.Admit(arrangement.Admission("adm-151", 2L,
                    "#late"), arrangement.Cut(), CancellationToken.None).Write.Fault);

                RecordCloseAnswer retired = recovery.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed);
                Assert.True(retired.EvidenceClosed);

                //◆ Every recovered fact is really persisted and reads back typed through the public ports.
                SourceRead sources = recoveryRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(6L, sources.Commands.LastSequence);
                Assert.Equal(3L, sources.Evidence.LastSequence);
                ICommandFactReader reader;
                Assert.Equal(RecordReadStatus.Read, recoveryRead.OpenCommands(arrangement.Root, sources.Commands,
                    out reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(20, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Equal(6, page.Facts.Length);
                Assert.Equal(TerminalOutcome.Succeeded, page.Facts[2].Terminal.Outcome);
                Assert.Equal(CommandFactKind.Lifecycle, page.Facts[3].Kind);
                Assert.Equal("life-AQ", page.Facts[3].Lifecycle.Identity);
                Assert.Equal(LifecycleFactKind.LiveOwnershipEnded, page.Facts[3].Lifecycle.Kind);
                //◆ The recovered proposal is preserved as this fact's own, beside the terminal that stayed accepted.
                Assert.Equal(TerminalOutcome.Interrupted, page.Facts[3].Terminal.Outcome);
                Assert.Equal("life-AQ", page.Facts[3].Terminal.Basis.FactId);
                Assert.Equal(CommandFactKind.RecordingClosed, page.Facts[4].Kind);
                Assert.Equal("closure-AQ", page.Facts[4].RecordingClosed.Identity);
                Assert.Equal(CommandFactKind.Handoff, page.Facts[5].Kind);
                Assert.Equal("handoff-AQ", page.Facts[5].Handoff.Identity);
                Assert.Equal(3L, page.Facts[5].Handoff.Evidence.LastSequence);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);

                IEvidenceFactReader evidenceReader;
                Assert.Equal(RecordReadStatus.Read, recoveryRead.OpenEvidence(arrangement.Root, sources.Evidence,
                    out evidenceReader, out _, out _, arrangement.Cut(), CancellationToken.None));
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

                //◆ A later ordinary course converges on that same lifecycle row under the same key: the recovered
                //◆ fact is an ordinary fact of its family, written under a different authority and nothing more.
                IRecordControl later;
                IRecordCommands laterCommands;
                IRecordRead laterRead;
                arrangement.Course(out later, out laterCommands, out laterRead);
                Assert.Equal(RecordOpenStatus.Opened, later.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Existing, laterCommands.RecordLifecycle(ended, proposed,
                    arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        //◆ The fourth post-closure exception, exactly as narrow as it is stated: on a real recovery course over a
        //◆ record whose own writer already closed and handed it over, each inert Participant observation commits and
        //◆ reads back whole, an exact retry converges with no second row, a changed payload under an accepted
        //◆ identity conflicts, and every other lifecycle shape -- including each single forged field of an otherwise
        //◆ inert Participant -- is still refused Closed with nothing appended. The same observation through the live
        //◆ RecordLifecycle entry on the same closed course is refused, and after finalization even the recovery
        //◆ entry is refused. The admission, result, latched terminal, closure, handoff and Evidence stream the
        //◆ original tenure established are untouched throughout.
        //◇ The decisive controls are paired, so no answer here can pass for the wrong reason. The live refusal and
        //◇ the recovery acceptance use the SAME fact object on the SAME closed course one call apart, so only the
        //◇ entry point explains the different answers. Each forged fact differs from the accepted observation in
        //◇ exactly one field. The absence finding commits with no source at all and is refused with any source,
        //◇ whether its tick is known or only its UTC bracket is, so what is refused is the claimed occurrence and
        //◇ not the finding or the host.
        //◇ Record policy over supplied file I/O is all this proves: no host or worker process dies here, and no
        //◇ assertion below claims a physical death or a successor's work.
        [Fact]
        public void RecordRecoveredLifecycle_AppendsInertParticipantsAfterClosureAndRefusesEveryOtherShapeOrEntry()
        {
            using (var arrangement = new RecordCourseArrangement("operational-participant"))
            {
                //◆ The original tenure runs its whole live course, closes the recording, binds the handoff the
                //◆ closure hands over and actually releases both files: this is the state a later operational
                //◆ observation really arrives in.
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordWork work;
                IRecordRead read;
                arrangement.Course(out control, out commands, out capture, out work, out read);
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
                    evidence, RecordFault.None), arrangement.Cut(), CancellationToken.None).Status);
                RecordCloseAnswer released = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(released.CommandsClosed);
                Assert.True(released.EvidenceClosed);
                long evidenceBytes = new FileInfo(arrangement.EvidencePath).Length;
                Assert.Equal(evidenceBytes, evidence.End);

                //◆ The recovery course's authority is the real one: its open is granted only because that writer
                //◆ released the files, and it replays the accepted closure and handoff before anything new is judged.
                IRecordControl recovery;
                IRecordCommands recoveryCommands;
                IRecordCapture recoveryCapture;
                IRecordWork recoveryWork;
                IRecordRead recoveryRead;
                arrangement.Course(out recovery, out recoveryCommands, out recoveryCapture, out recoveryWork,
                    out recoveryRead);
                RecordOpenAnswer opened = recovery.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, opened.Status);
                Assert.Equal(5L, opened.Commands.LastSequence);

                //◆ The one observation this exception exists for: the shared video worker this course actually
                //◆ identified, with that process's own positive identity and birth, and no other claim at all.
                var worker = new ParticipantIdentity(9312, arrangement.Moment(13), "shared-video-worker");
                ObservationTime seen = arrangement.Observed(322345680L);
                ObservationTime found = arrangement.Observed(322345679L);
                var present = new LifecycleFact("participant-OP", LifecycleFactKind.Participant,
                    BoundaryKind.SharedVideoWorker, BoundaryObservationKind.ProcessIdentityObserved,
                    ObservedEffect.None, TerminalDeliveryStanding.None, "worker-OP", worker, null, seen, found,
                    null, OwnClosureScope.None, null, null, 0L);

                //◆ That same fact through the live entry, on this same closed course, is refused Closed and appends
                //◆ nothing: a live writer may not record a lifecycle fact of any kind after the closure.
                long afterReplay = new FileInfo(arrangement.CommandsPath).Length;
                FactWriteAnswer liveEntry = recoveryCommands.RecordLifecycle(present, null, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, liveEntry.Status);
                Assert.Equal(RecordFault.Closed, liveEntry.Fault);
                Assert.Equal(afterReplay, new FileInfo(arrangement.CommandsPath).Length);

                //◆ The recovery entry accepts it one call later, so the entry point is what carries the permission.
                FactWriteAnswer appended = recoveryWork.RecordRecoveredLifecycle(present, null, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, appended.Status);
                Assert.Equal(RecordFault.None, appended.Fault);
                Assert.Equal(6L, appended.Prefix.LastSequence);

                //◆ An exact retry converges on that row with no second append, and a changed payload under the same
                //◆ identity conflicts instead of replacing it.
                long afterParticipant = new FileInfo(arrangement.CommandsPath).Length;
                FactWriteAnswer retried = recoveryWork.RecordRecoveredLifecycle(present, null, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, retried.Status);
                Assert.Equal(6L, retried.Prefix.LastSequence);
                //◆ A second, different process claimed under that accepted identity conflicts: the established row
                //◆ is not replaced and no row is added for the new claim.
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

                //◆ An ordinary recovered lifecycle fact with the terminal it proposes is still refused after the
                //◆ closure, exactly as before this exception existed.
                RefusesAfterClosure(arrangement, recoveryWork, arrangement.Lifecycle("life-OP",
                    LifecycleFactKind.LiveOwnershipEnded, null), new TerminalProposal(TerminalOutcome.Interrupted,
                    1L, arrangement.Observed(322345681L), new TerminalBasis(BasisKind.Lifecycle, "life-OP")),
                    afterParticipant);

                //◆ One forged field at a time, each otherwise the accepted observation: the kind tag, a proposed
                //◆ terminal, the boundary, the finding, the process identity, its pid, its birth, a command
                //◆ attribution, an effect, a terminal delivery, an own-closure instant, an own-closure scope, a
                //◆ closure target and a session. Every one is refused Closed and appends nothing.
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

                //◆ A process this course did not find has no occurrence instant, so an absence carrying a known
                //◆ source time is refused like any other forged field.
                RefusesAfterClosure(arrangement, recoveryWork, new LifecycleFact("forged-absence-instant",
                    LifecycleFactKind.Participant, BoundaryKind.RuntimeHost,
                    BoundaryObservationKind.ProcessNotPresent, ObservedEffect.None, TerminalDeliveryStanding.None,
                    "host-OP", new ParticipantIdentity(7731, arrangement.Moment(9), "runtime-host"), null, seen,
                    found, null, OwnClosureScope.None, null, null, 0L), null, afterParticipant);
                //◆ An unknown source TICK is not an absent source: this authored time disclaims the tick while its
                //◆ Observed UtcDisposition still brackets when the process went, so a not-present finding must
                //◆ carry no source at all. The course's own reading time stays in Observed, which it keeps.
                RefusesAfterClosure(arrangement, recoveryWork, new LifecycleFact("forged-absence-bracket",
                    LifecycleFactKind.Participant, BoundaryKind.RuntimeHost,
                    BoundaryObservationKind.ProcessNotPresent, ObservedEffect.None, TerminalDeliveryStanding.None,
                    "host-OP", new ParticipantIdentity(7731, arrangement.Moment(9), "runtime-host"), null, seen,
                    new ObservationTime("clock-domain-1", false, 0L, 322345690L, Disposition.Observed,
                        arrangement.Moment(21), arrangement.Moment(22), TimeShape.Point,
                        TimeSpan.FromMilliseconds(1)),
                    null, OwnClosureScope.None, null, null, 0L), null, afterParticipant);

                //◆ The exit finding is the second observation this exception admits, and it keeps its own known
                //◆ source instant, because an exit really did occur at one.
                var exited = new LifecycleFact("participant-OP-exit", LifecycleFactKind.Participant,
                    BoundaryKind.SharedVideoWorker, BoundaryObservationKind.ProcessExitObserved,
                    ObservedEffect.None, TerminalDeliveryStanding.None, "worker-OP", worker, null, seen, found,
                    null, OwnClosureScope.None, null, null, 0L);
                FactWriteAnswer ended = recoveryWork.RecordRecoveredLifecycle(exited, null, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, ended.Status);
                Assert.Equal(7L, ended.Prefix.LastSequence);

                //◆ The same absence carrying no source at all is accepted: the third admitted finding, on this
                //◆ exception's second admitted boundary, so the two refusals above are the claimed occurrence and
                //◆ not the finding or the host.
                var absent = new LifecycleFact("participant-OP-absent", LifecycleFactKind.Participant,
                    BoundaryKind.RuntimeHost, BoundaryObservationKind.ProcessNotPresent, ObservedEffect.None,
                    TerminalDeliveryStanding.None, "host-OP",
                    new ParticipantIdentity(7731, arrangement.Moment(9), "runtime-host"), null, seen, null, null,
                    OwnClosureScope.None, null, null, 0L);
                FactWriteAnswer missing = recoveryWork.RecordRecoveredLifecycle(absent, null, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, missing.Status);
                Assert.Equal(8L, missing.Prefix.LastSequence);

                //◆ Nothing the original tenure established moved: its admission still converges on its own row and
                //◆ still carries the terminal that tenure latched, and no Evidence byte was written.
                CommandWriteAnswer converged = recoveryCommands.Admit(admission, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, converged.Write.Status);
                Assert.Equal(TerminalOutcome.Succeeded, converged.Terminal.Outcome);
                Assert.Equal("adm-OP", converged.Terminal.Basis.FactId);
                Assert.Equal(evidenceBytes, new FileInfo(arrangement.EvidencePath).Length);

                //◆ Finalization then binds the stable end, and after it even the recovery entry is refused: the
                //◆ exception stops at the finalized boundary like every other new row.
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
                //◆ An already accepted observation still converges across that boundary, as every accepted key
                //◆ does: finalization refuses a new fact, never an established one.
                Assert.Equal(FactWriteStatus.Existing, recoveryWork.RecordRecoveredLifecycle(present, null,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(afterFinalized, new FileInfo(arrangement.CommandsPath).Length);
                Assert.Equal(evidenceBytes, new FileInfo(arrangement.EvidencePath).Length);
                RecordCloseAnswer retired = recovery.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed);

                //◆ All three observations really persisted and read back whole through the public ports, beside the
                //◆ original facts, with no terminal of their own and no field invented for them.
                SourceRead sources = recoveryRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(9L, sources.Commands.LastSequence);
                Assert.Equal(settled.Prefix.End, sources.FinalizedCommands.End);
                ICommandFactReader reader;
                Assert.Equal(RecordReadStatus.Read, recoveryRead.OpenCommands(arrangement.Root, sources.Commands,
                    out reader, arrangement.Cut(), CancellationToken.None));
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
                //◆ The row proposes no terminal of its own, so the accepted outcome cannot have come from it.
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
                //◆ The absence kept no occurrence instant, which is the whole reason it was admitted.
                Assert.Null(page.Facts[7].Lifecycle.Source);
                Assert.Null(page.Facts[7].Terminal);
                Assert.Equal(CommandFactKind.Finalized, page.Facts[8].Kind);
                Assert.Equal("final-OP", page.Facts[8].Finalized.Identity);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        //◆ One forged shape submitted through the recovery entry after the closure: refused Closed, with the
        //◆ Commands stream exactly the length it was. Each caller supplies its own identity, so a refusal here can
        //◆ never be an already accepted key quietly converging.
        private static void RefusesAfterClosure(RecordCourseArrangement arrangement, IRecordWork work,
            LifecycleFact forged, TerminalProposal terminal, long commandsBytes)
        {
            FactWriteAnswer refused = work.RecordRecoveredLifecycle(forged, terminal, arrangement.Cut(),
                CancellationToken.None);
            Assert.Equal(FactWriteStatus.Refused, refused.Status);
            Assert.Equal(RecordFault.Closed, refused.Fault);
            Assert.Equal(commandsBytes, new FileInfo(arrangement.CommandsPath).Length);
        }

        //◆ Finalization binds the exact Evidence prefix this course accepted and returns its own post-append Commands
        //◆ prefix, which no field of the row it just wrote could have carried. A boundary that is not the accepted
        //◆ one conflicts, a basis that is not the accepted terminal's is refused, and neither appends a byte. Once
        //◆ accepted, no new Evidence row of any family may land, while an exact retry of an already accepted Evidence
        //◆ key still converges. The accepted automation terminal is untouched by a Degraded completeness, and a
        //◆ reader bound to the finalized boundary reads exactly the rows up to it.
        [Fact]
        public void Finalize_BindsTheAcceptedEvidencePrefixAndSealsEveryLaterEvidenceAppend()
        {
            using (var arrangement = new RecordCourseArrangement("finalize"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordWork work;
                IRecordRead read;
                arrangement.Course(out control, out commands, out capture, out work, out read);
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

                //◆ Three refusals that append nothing: no fact at all, a basis this record's accepted terminal does
                //◆ not name, and an Evidence boundary that is a real earlier extent of this very stream but not the
                //◆ accepted one.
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

                //◆ The accepted finalization returns the Commands prefix as it stands AFTER its own row landed. No
                //◆ field of that row could have carried this digest, which is why none does.
                FinalizedFact finalized = arrangement.Finalized("final-AR",
                    new TerminalBasis(BasisKind.Command, "adm-160"), sealedCapture.Prefix,
                    EvidenceCompleteness.Degraded);
                FactWriteAnswer settled = work.Finalize(finalized, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, settled.Status);
                Assert.Equal(RecordStream.Commands, settled.Prefix.Stream);
                Assert.Equal(5L, settled.Prefix.LastSequence);
                Assert.Equal(new FileInfo(arrangement.CommandsPath).Length, settled.Prefix.End);

                //◆ A Degraded evidence completeness is not an automation failure: the terminal this execution's own
                //◆ facts elected is still the accepted one.
                CommandWriteAnswer converged = commands.Admit(admission, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, converged.Write.Status);
                Assert.Equal(TerminalOutcome.Succeeded, converged.Terminal.Outcome);
                Assert.Equal("adm-160", converged.Terminal.Basis.FactId);

                //◆ The bound Evidence prefix is now this stream's end for good: every family is refused and not one
                //◆ byte is appended, while an exact retry of an already accepted Evidence key still converges.
                long sealedEvidence = new FileInfo(arrangement.EvidencePath).Length;
                Assert.Equal(sealedCapture.Prefix.End, sealedEvidence);
                Assert.Equal(RecordFault.Closed, capture.RecordSample(arrangement.Sample("tick-AR-late", 20.5),
                    arrangement.Cut(), CancellationToken.None).Fault);
                //◇ The sample and the gap are the discriminating two: the accepted capture closure deliberately
                //◇ leaves both writable, so their refusal here is the finalized seal and nothing else.
                Assert.Equal(RecordFault.Closed, capture.RecordGap(arrangement.Gap("gap-AR", GapKind.Missing,
                    "after finalization", null), arrangement.Cut(), CancellationToken.None).Fault);
                Assert.Equal(FactWriteStatus.Existing, capture.RecordSample(arrangement.Sample("tick-AR", 19.5),
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(sealedEvidence, new FileInfo(arrangement.EvidencePath).Length);

                //◆ An exact retry of the finalization converges on its own row; a changed meaning under that
                //◆ accepted identity conflicts rather than moving the boundary a reader was already given.
                Assert.Equal(FactWriteStatus.Existing, work.Finalize(finalized, arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, work.Finalize(arrangement.Finalized("final-AR",
                    new TerminalBasis(BasisKind.Command, "adm-160"), sealedCapture.Prefix,
                    EvidenceCompleteness.Owed), arrangement.Cut(), CancellationToken.None).Status);
                //◆ A second finalization under its own new identity is refused rather than appended: this record
                //◆ has one stable boundary, and a second would leave a reader two answers about where it ends.
                Assert.Equal(RecordFault.Closed, work.Finalize(arrangement.Finalized("final-AR-second",
                    new TerminalBasis(BasisKind.Command, "adm-160"), sealedCapture.Prefix,
                    EvidenceCompleteness.Degraded), arrangement.Cut(), CancellationToken.None).Fault);
                Assert.Equal(settled.Prefix.End, new FileInfo(arrangement.CommandsPath).Length);

                RecordCloseAnswer retired = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed);
                Assert.True(retired.EvidenceClosed);

                //◆ The read answers with the finalized fact and its own stable boundary, both derived from the one
                //◆ forward walk. With no operational tail yet, that boundary is this stream's current end.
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

                //◆ That boundary is a real bindable prefix: a reader opened on it reads exactly the rows up to and
                //◆ including the finalized one, then ends.
                ICommandFactReader reader;
                Assert.Equal(RecordReadStatus.Read, read.OpenCommands(arrangement.Root, sources.FinalizedCommands,
                    out reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(20, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Equal(5, page.Facts.Length);
                Assert.Equal(CommandFactKind.Finalized, page.Facts[4].Kind);
                Assert.Equal("final-AR", page.Facts[4].Finalized.Identity);
                Assert.Equal(EvidenceCompleteness.Degraded, page.Facts[4].Finalized.Completeness);
                Assert.Equal(sealedCapture.Prefix.SourceId, page.Facts[4].Finalized.Evidence.SourceId);
                //◆ The finalized row proposes no terminal of its own: finalizing cannot elect an outcome.
                Assert.Null(page.Facts[4].Terminal);
                Assert.Equal(RecordReadStatus.End, reader.ReadNext(20, arrangement.MaximumRowBytes,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        //◆ Local readiness and a configured copy's outcome are two separate accepted facts. A later failed
        //◆ configured copy is its own row and erases nothing about the verified local one: the local row still
        //◆ converges and still reads back Verified. Every publication names the stable finalized boundary, not the
        //◆ growing end its own rows produce, so the current Commands prefix moves while FinalizedCommands does not.
        //◇ Record performs no copy and reads no destination here. These are reports of a copy, and accepting one is
        //◇ never a claim that the named destination holds anything.
        [Fact]
        public void RecordPublication_KeepsVerifiedLocalReadinessApartFromAFailedConfiguredCopy()
        {
            using (var arrangement = new RecordCourseArrangement("publication"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordWork work;
                IRecordRead read;
                arrangement.Course(out control, out commands, out capture, out work, out read);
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

                //◆ Nothing may be published before this record is finalized: the extent a publication names would
                //◆ otherwise still be growing.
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

                //◆ A publication naming a real earlier extent of this stream, but not the finalized boundary, is a
                //◆ conflict rather than a second boundary.
                FactWriteAnswer wrongExtent = work.RecordPublication(arrangement.Publication("pub-local",
                    closedRecording.Prefix, closedCapture.Prefix, PublicationScope.Local,
                    PublicationStanding.Verified, null), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, wrongExtent.Status);
                Assert.Equal(RecordFault.ForeignBinding, wrongExtent.Fault);

                PublicationFact local = arrangement.Publication("pub-local", boundary, closedCapture.Prefix,
                    PublicationScope.Local, PublicationStanding.Verified, null);
                Assert.Equal(FactWriteStatus.Committed, work.RecordPublication(local, arrangement.Cut(),
                    CancellationToken.None).Status);

                //◆ The configured copy then fails. It is its own row with its own raw reason, and it leaves the
                //◆ verified local readiness exactly as it was: that row still converges on an exact retry.
                FactWriteAnswer configured = work.RecordPublication(arrangement.Publication("pub-configured",
                    boundary, closedCapture.Prefix, PublicationScope.Configured, PublicationStanding.Failed,
                    "the share rejected the copy"), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, configured.Status);
                Assert.Equal(7L, configured.Prefix.LastSequence);
                Assert.Equal(FactWriteStatus.Existing, work.RecordPublication(local, arrangement.Cut(),
                    CancellationToken.None).Status);

                //◆ A changed meaning under the accepted local identity conflicts and appends nothing.
                long afterPublications = new FileInfo(arrangement.CommandsPath).Length;
                Assert.Equal(FactWriteStatus.Conflict, work.RecordPublication(arrangement.Publication("pub-local",
                    boundary, closedCapture.Prefix, PublicationScope.Local, PublicationStanding.Failed,
                    "a changed story"), arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(afterPublications, new FileInfo(arrangement.CommandsPath).Length);
                Assert.True(control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                //◆ The operational tail grew the current prefix while the finalized boundary stayed exactly where it
                //◆ was, which is the whole point of answering with both.
                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(7L, sources.Commands.LastSequence);
                Assert.Equal(5L, sources.FinalizedCommands.LastSequence);
                Assert.Equal(boundary.End, sources.FinalizedCommands.End);
                Assert.Equal(boundary.ChainDigest, sources.FinalizedCommands.ChainDigest);
                Assert.True(sources.Commands.End > sources.FinalizedCommands.End);
                Assert.Equal(EvidenceCompleteness.Complete, sources.Finalized.Completeness);

                //◆ Both reports read back typed, each keeping its own scope, standing, destination and reason.
                ICommandFactReader reader;
                Assert.Equal(RecordReadStatus.Read, read.OpenCommands(arrangement.Root, sources.Commands, out reader,
                    arrangement.Cut(), CancellationToken.None));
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
                //◆ The failed configured report did not touch the verified local one beside it.
                Assert.Equal(PublicationStanding.Verified, page.Facts[5].Publication.Standing);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        //◆ Finalization is refused for everything this record cannot actually prove: before the recording closes,
        //◆ with no accepted terminal at all, and — the control that matters most — a Complete claim over an
        //◆ execution that has no Evidence source and no sealed capture. An execution that genuinely recorded no
        //◆ Evidence still finalizes honestly, binding no Evidence boundary and saying its evidence is Owed, and the
        //◆ publication that follows names no Evidence prefix either.
        //◇ This is not the completeness rule: which obligations a policy required is decided by its own pure owner.
        //◇ What is refused here is only the claim this record's own bytes contradict.
        [Fact]
        public void Finalize_RefusesACompleteClaimOverAnEmptySourceAndStillFinalizesItHonestly()
        {
            using (var arrangement = new RecordCourseArrangement("finalize-empty"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordWork work;
                IRecordRead read;
                arrangement.Course(out control, out commands, out capture, out work, out read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AT"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admission = arrangement.Admission("adm-180", 1L, "#user");
                commands.Admit(admission, arrangement.Cut(), CancellationToken.None);
                var basis = new TerminalBasis(BasisKind.Command, "adm-180");

                //◆ No accepted terminal and no closed recording yet: finalization is owed, not available.
                FactWriteAnswer unterminated = work.Finalize(arrangement.Finalized("final-AT", basis, null,
                    EvidenceCompleteness.Owed), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, unterminated.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, unterminated.Fault);

                commands.RecordResult(admission.Reference, null, arrangement.Succeeded("provider-ok"),
                    ContinuationKind.Continue, 0,
                    new TerminalProposal(TerminalOutcome.Succeeded, 1L, arrangement.Observed(202345672L), basis),
                    arrangement.Cut(), CancellationToken.None);
                //◆ The terminal is accepted now, but the live recording is still open.
                Assert.Equal(RecordFault.PrerequisiteMissing, work.Finalize(arrangement.Finalized("final-AT", basis,
                    null, EvidenceCompleteness.Owed), arrangement.Cut(), CancellationToken.None).Fault);
                Assert.Equal(FactWriteStatus.Committed, commands.CloseRecording(new RecordingClosure("closure-AT",
                    basis, arrangement.Observed(202345682L)), arrangement.Cut(), CancellationToken.None).Status);

                //◆ This execution recorded no Evidence at all, so a Complete claim is exactly the fake readiness a
                //◆ record must refuse: there is no Evidence source and no sealed capture to support it.
                long beforeFinalizing = new FileInfo(arrangement.CommandsPath).Length;
                FactWriteAnswer overclaimed = work.Finalize(arrangement.Finalized("final-AT", basis, null,
                    EvidenceCompleteness.Complete), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, overclaimed.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, overclaimed.Fault);
                Assert.False(File.Exists(arrangement.EvidencePath));
                Assert.Equal(beforeFinalizing, new FileInfo(arrangement.CommandsPath).Length);

                //◆ The honest finalization of the same execution is accepted: no Evidence boundary is bound, and
                //◆ the completeness says the evidence is owed rather than claiming an empty source is whole.
                FactWriteAnswer settled = work.Finalize(arrangement.Finalized("final-AT", basis, null,
                    EvidenceCompleteness.Owed), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, settled.Status);
                //◆ Independently counted committed Commands rows after the head: Activate(1), Admit(2), Result(3),
                //◆ CloseRecording(4), Finalize(5). Every refusal above appended nothing.
                Assert.Equal(5L, settled.Prefix.LastSequence);
                //◆ Finalizing opened no Evidence stream to find out whether one existed.
                Assert.False(File.Exists(arrangement.EvidencePath));

                //◆ The seal still holds for a stream that never existed: no Evidence row may now contradict the
                //◆ finalized answer by bringing one into being.
                Assert.Equal(RecordFault.Closed, capture.RecordSample(arrangement.Sample("tick-AT", 12.0),
                    arrangement.Cut(), CancellationToken.None).Fault);
                Assert.False(File.Exists(arrangement.EvidencePath));

                //◆ The publication of that record names no Evidence prefix either, because there is none to name.
                Assert.Equal(FactWriteStatus.Committed, work.RecordPublication(arrangement.Publication("pub-AT",
                    settled.Prefix, null, PublicationScope.Local, PublicationStanding.Verified, null),
                    arrangement.Cut(), CancellationToken.None).Status);
                //◆ A publication claiming an Evidence prefix this record does not have is a conflict.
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

        //◆ An exclusive recovery open drops the torn unacknowledged tail its own walk proved, keeps every trusted
        //◆ byte, replays the facts it retained and goes on recording. A live open of the same file still refuses and
        //◆ still repairs nothing. Complete committed damage inside a whole frame is never truncated, and a stream
        //◆ whose head names another activation is refused before any repair is even considered.
        //◇ The repair runs through the production open, not through the port directly: the stimulus is a byte-level
        //◇ tear at a boundary this test computes from the frame format, and the production parser is what decides
        //◇ which of these three stimuli is a torn tail.
        [Fact]
        public void Open_RepairsOnlyTheRecoveryCoursesOwnTornTailAndNeverCommittedDamage()
        {
            using (var arrangement = new RecordCourseArrangement("recovery-open"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordRead read;
                arrangement.Course(out control, out commands, out read);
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
                //◆ Keep the head, the activation and the first admission whole, and tear nine bytes into the second
                //◆ admission's fixed head: fewer bytes than a head declares is an append that never finished.
                long trustedEnd = starts[3];
                int torn = starts[3] + 9;
                var tornBytes = new byte[torn];
                Array.Copy(healthy, tornBytes, torn);
                File.WriteAllBytes(arrangement.CommandsPath, tornBytes);

                //◆ The live course refuses and repairs nothing, exactly as it always has.
                IRecordControl live;
                IRecordCommands liveCommands;
                IRecordRead liveRead;
                arrangement.Course(out live, out liveCommands, out liveRead);
                RecordOpenAnswer refused = live.Open(arrangement.Binding, RecordOpenPurpose.Live, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Refused, refused.Status);
                Assert.Equal(RecordFault.IncompleteTail, refused.Fault);
                Assert.Equal((long)torn, new FileInfo(arrangement.CommandsPath).Length);

                //◆ The exclusive recovery open drops exactly that tail and accepts the extent its own walk proved,
                //◆ with the activation and the rows it retained already replayed.
                IRecordControl recovery;
                IRecordCommands recoveryCommands;
                IRecordRead recoveryRead;
                arrangement.Course(out recovery, out recoveryCommands, out recoveryRead);
                RecordOpenAnswer repaired = recovery.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, repaired.Status);
                Assert.Equal(RecordFault.None, repaired.Fault);
                Assert.Equal(trustedEnd, repaired.Commands.End);
                Assert.Equal(2L, repaired.Commands.LastSequence);
                Assert.Equal("meaning-AU", repaired.Activation.MeaningDigest);
                Assert.Equal(trustedEnd, new FileInfo(arrangement.CommandsPath).Length);

                //◆ The retained rows are genuinely replayed, and the repaired record keeps recording.
                Assert.Equal(FactWriteStatus.Existing, recoveryCommands.Admit(arrangement.Admission("adm-190", 1L,
                    "#one"), arrangement.Cut(), CancellationToken.None).Write.Status);
                CommandWriteAnswer resumed = recoveryCommands.Admit(arrangement.Admission("adm-192", 3L, "#three"),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, resumed.Write.Status);
                Assert.Equal(3L, resumed.Write.Prefix.LastSequence);
                Assert.True(recovery.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                //◆ Every trusted byte is exactly what the healthy stream held: the repair dropped the fragment and
                //◆ rewrote nothing before it.
                byte[] afterRepair = File.ReadAllBytes(arrangement.CommandsPath);
                Assert.True(afterRepair.Length > trustedEnd);
                for (int i = 0; i < trustedEnd; i++) Assert.Equal(healthy[i], afterRepair[i]);

                //◆ The public read returns the retained facts and the new one, and nothing from the dropped frame.
                SourceRead sources = recoveryRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(3L, sources.Commands.LastSequence);
                ICommandFactReader reader;
                Assert.Equal(RecordReadStatus.Read, recoveryRead.OpenCommands(arrangement.Root, sources.Commands,
                    out reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                CommandPage page = reader.ReadNext(20, arrangement.MaximumRowBytes * 8, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(3, page.Facts.Length);
                Assert.Equal("adm-190", page.Facts[1].Command.Admission.Reference.AdmissionId);
                Assert.Equal("adm-192", page.Facts[2].Command.Admission.Reference.AdmissionId);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);

                //◆ Complete committed damage is never truncated, not even by the recovery course: every byte the
                //◆ frame declared is present and its chain still does not hold, so nothing here was unacknowledged.
                byte[] damaged = new byte[healthy.Length];
                Array.Copy(healthy, damaged, healthy.Length);
                int inside = starts[1] + 20;
                damaged[inside] = (byte)(damaged[inside] ^ 0x5A);
                File.WriteAllBytes(arrangement.CommandsPath, damaged);
                IRecordControl overDamage;
                IRecordCommands damageCommands;
                IRecordRead damageRead;
                arrangement.Course(out overDamage, out damageCommands, out damageRead);
                RecordOpenAnswer corrupt = overDamage.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Refused, corrupt.Status);
                Assert.Equal(RecordFault.Corrupt, corrupt.Fault);
                Assert.Equal(healthy.Length, (int)new FileInfo(arrangement.CommandsPath).Length);

                //◆ A torn tail under a head frame naming another activation is refused on that identity, before any
                //◆ repair is considered, and nothing is dropped.
                File.WriteAllBytes(arrangement.CommandsPath, tornBytes);
                IRecordControl foreign;
                IRecordCommands foreignCommands;
                IRecordRead foreignRead;
                arrangement.Course(out foreign, out foreignCommands, out foreignRead);
                RecordOpenAnswer mismatched = foreign.Open(arrangement.ForeignActivationBinding(),
                    RecordOpenPurpose.Recovery, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Refused, mismatched.Status);
                Assert.Equal(RecordFault.ForeignBinding, mismatched.Fault);
                Assert.Equal((long)torn, new FileInfo(arrangement.CommandsPath).Length);
            }
        }

        //◆ The lazy Evidence acquisition takes the same repair as the Commands open and under the same authority: a
        //◆ live course meeting a torn Evidence tail is refused with that stream's own fault while its Commands
        //◆ course keeps committing, and the exclusive recovery course drops exactly the proven tail, replays the
        //◆ Evidence rows it retained and appends the next one.
        [Fact]
        public void RecordSample_RepairsATornEvidenceTailOnlyForTheRecoveryCourse()
        {
            using (var arrangement = new RecordCourseArrangement("recovery-evidence"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordRead read;
                arrangement.Course(out control, out commands, out capture, out read);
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

                //◆ The live course opens on its healthy Commands stream, is refused by the torn Evidence stream with
                //◆ that stream's own fault, and keeps committing Commands facts regardless.
                IRecordControl live;
                IRecordCommands liveCommands;
                IRecordCapture liveCapture;
                IRecordRead liveRead;
                arrangement.Course(out live, out liveCommands, out liveCapture, out liveRead);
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

                //◆ The recovery course's first Evidence operation drops exactly that tail and appends the next row
                //◆ on the extent its own walk proved.
                IRecordControl recovery;
                IRecordCommands recoveryCommands;
                IRecordCapture recoveryCapture;
                IRecordRead recoveryRead;
                arrangement.Course(out recovery, out recoveryCommands, out recoveryCapture, out recoveryRead);
                Assert.Equal(RecordOpenStatus.Opened, recovery.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None).Status);
                FactWriteAnswer appended = recoveryCapture.RecordSample(arrangement.Sample("tick-AV3", 33.0),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, appended.Status);
                Assert.Equal(2L, appended.Prefix.LastSequence);
                //◆ The row the repair retained is genuinely replayed: an exact retry converges on it.
                Assert.Equal(FactWriteStatus.Existing, recoveryCapture.RecordSample(
                    arrangement.Sample("tick-AV1", 11.0), arrangement.Cut(), CancellationToken.None).Status);
                Assert.True(recovery.Close(arrangement.Cut(), CancellationToken.None).EvidenceClosed);

                byte[] afterRepair = File.ReadAllBytes(arrangement.EvidencePath);
                for (int i = 0; i < trustedEnd; i++) Assert.Equal(healthy[i], afterRepair[i]);

                SourceRead sources = recoveryRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(2L, sources.Evidence.LastSequence);
                IEvidenceFactReader evidenceReader;
                Assert.Equal(RecordReadStatus.Read, recoveryRead.OpenEvidence(arrangement.Root, sources.Evidence,
                    out evidenceReader, out _, out _, arrangement.Cut(), CancellationToken.None));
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

        //◆ Session diagnostics establish Evidence lazily like every other first Evidence fact, round-trip a
        //◆ non-ASCII identity and raw message text, read back the exact session and observation time this
        //◆ arrangement gave them, carry no command field at all, converge on an exact retry and conflict on a
        //◆ changed message under the same identity.
        //◇ Real files under this case's own root throughout; the roundtrip is bytes actually written, closed,
        //◇ reopened and authenticated, not a scripted answer.
        [Fact]
        public void RecordSessionDiagnostics_EstablishesEvidenceLazilyAndRoundTripsNonAsciiIdentityAndExactSession()
        {
            using (var arrangement = new RecordCourseArrangement("session-diagnostics"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordRead read;
                arrangement.Course(out control, out commands, out capture, out read);
                RecordOpenAnswer opened = control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, opened.Status);
                Assert.Null(opened.Evidence);
                Assert.False(File.Exists(arrangement.EvidencePath));
                commands.Activate(arrangement.Activation("meaning-AW"), arrangement.Cut(), CancellationToken.None);

                //◆ A non-ASCII identity, carried through write, reopen and key decode untouched, like every other
                //◆ Evidence identity this unit already proves that for.
                const string Identity = "sesión-診断-1";
                UnassignedDiagnostics authored = arrangement.Unassigned(Identity, "consola: línea 日本語");
                FactWriteAnswer first = capture.RecordSessionDiagnostics(authored, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, first.Status);
                Assert.Equal(RecordStream.Evidence, first.Prefix.Stream);
                Assert.Equal(1L, first.Prefix.LastSequence);
                Assert.True(File.Exists(arrangement.EvidencePath));

                //◆ The same convergence law as every other Evidence family, on this family's own key.
                Assert.Equal(FactWriteStatus.Existing, capture.RecordSessionDiagnostics(
                    arrangement.Unassigned(Identity, "consola: línea 日本語"), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Conflict, capture.RecordSessionDiagnostics(
                    arrangement.Unassigned(Identity, "a different line"), arrangement.Cut(),
                    CancellationToken.None).Status);
                //◆ ROOT-DIAGNOSTIC-COVERAGE-RULING30: the SAME message under the SAME identity still conflicts
                //◆ when only the observer's own coverage reading differs, proving those five fields are part
                //◆ of this row's own canonical payload, not a decoration a retry's convergence ignores.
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
                IEvidenceFactReader reader;
                Assert.Equal(RecordReadStatus.Read, read.OpenEvidence(arrangement.Root, sources.Evidence,
                    out reader, out _, out _, arrangement.Cut(), CancellationToken.None));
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
                //◆ ROOT-DIAGNOSTIC-COVERAGE-RULING30's five scalars, read back exactly through a bounded
                //◆ authenticated page, not merely held in memory: the observer's own cumulative execution-wide
                //◆ totals and its exactness flag survive the real write/close/reopen/decode round trip.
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
        public void CloseCapture_AcceptsTheOriginalGapAfterItsUncertainAppendIsReflushed()
        {
            using (var arrangement = new RecordCourseArrangement("capture-gap-uncertain"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordRead read;
                arrangement.InstrumentedCourse(ports, out control, out commands, out capture, out read);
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

        //◆ A session diagnostics append whose reply is unknown acknowledges nothing and hands back no fact, while
        //◆ its bytes occupy their place. The exact retry re-flushes that same prefix and converges on the ORIGINAL
        //◆ batch, appending no second copy, and a changed message under that identity still conflicts.
        //◇ The flush is refused at this unit's own file port, which is controlled evidence about this course's
        //◇ ordering. It is not proof that an operating-system flush stalled.
        [Fact]
        public void RecordSessionDiagnostics_KeepsTheOriginalBatchWhenItsReplyIsUnknownAndRetried()
        {
            using (var arrangement = new RecordCourseArrangement("session-diagnostics-uncertain"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordRead read;
                arrangement.InstrumentedCourse(ports, out control, out commands, out capture, out read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AX"), arrangement.Cut(), CancellationToken.None);
                //◆ Establish Evidence first, so the faulted flush below is this fact's own, not the stream head's.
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

                //◆ The exact retry of the original batch settles that prefix and converges, appending nothing.
                FactWriteAnswer converged = capture.RecordSessionDiagnostics(batch, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, converged.Status);
                Assert.Equal(appendsBefore + 1, ports.EvidenceAppends);
                //◆ A different message under that identity is a different fact and is refused, not merged.
                Assert.Equal(FactWriteStatus.Conflict, capture.RecordSessionDiagnostics(
                    arrangement.Unassigned("diag-unknown", "a different line"), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(appendsBefore + 1, ports.EvidenceAppends);
                control.Close(arrangement.Cut(), CancellationToken.None);

                //◆ The original batch is what the record holds, after the unknown reply and the retry.
                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                IEvidenceFactReader reader;
                Assert.Equal(RecordReadStatus.Read, read.OpenEvidence(arrangement.Root, sources.Evidence,
                    out reader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                EvidencePage page = reader.ReadNext(10, arrangement.MaximumRowBytes * 4, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(2, page.Facts.Length);
                Assert.Equal(EvidenceFactKind.SessionDiagnostics, page.Facts[1].Kind);
                Assert.Equal("an unacknowledged line", page.Facts[1].SessionDiagnostics.Diagnostics[0].Message);
                //◆ The exact retry's own convergence held the ORIGINAL batch's coverage reading too, not just
                //◆ its message: an uncertain append is never a licence to quietly accept a changed reading on
                //◆ its own retry.
                Assert.Equal(57L, page.Facts[1].SessionDiagnostics.Received);
                Assert.Equal(3L, page.Facts[1].SessionDiagnostics.Dropped);
                Assert.Equal(1536L, page.Facts[1].SessionDiagnostics.DroppedBytes);
                Assert.True(page.Facts[1].SessionDiagnostics.CountsExact);
                Assert.Equal(2, page.Facts[1].SessionDiagnostics.CallbacksActing);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        //◆ Session diagnostics stay writable after an accepted capture closure, exactly like the resource series and
        //◆ the generic gap, because none of the three is a frame-producing promise the closure seals. Finalizing then
        //◆ seals every Evidence family alike, including this one, and the stable finalized boundary a reader binds
        //◆ to is unaffected by that later refusal.
        [Fact]
        public void RecordSessionDiagnostics_StaysWritableAfterCaptureClosedButSealedAfterFinalization()
        {
            using (var arrangement = new RecordCourseArrangement("session-diagnostics-boundaries"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordWork work;
                IRecordRead read;
                arrangement.Course(out control, out commands, out capture, out work, out read);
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

                //◆ Writable after capture closed, unlike Window/Still/CaptureClosed which the seal refuses. This
                //◆ append is now the latest accepted Evidence prefix, and Finalize below must bind THIS one.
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

                //◆ Refused after finalization, exactly like every other Evidence family, and not one byte lands.
                long sealedLength = new FileInfo(arrangement.EvidencePath).Length;
                Assert.Equal(RecordFault.Closed, capture.RecordSessionDiagnostics(
                    arrangement.Unassigned("diag-AY-after", "too late"), arrangement.Cut(),
                    CancellationToken.None).Fault);
                Assert.Equal(sealedLength, new FileInfo(arrangement.EvidencePath).Length);
                //◆ An exact retry of the pre-finalization batch still converges across that same seal.
                Assert.Equal(FactWriteStatus.Existing, capture.RecordSessionDiagnostics(
                    arrangement.Unassigned("diag-AY-before", "still open for business"), arrangement.Cut(),
                    CancellationToken.None).Status);

                Assert.True(control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);
                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal("final-AY", sources.Finalized.Identity);
                //◆ The stable boundary names only what was accepted before finalization: the one session diagnostics
                //◆ row admitted beforehand, never the refused one after it.
                Assert.Equal(settled.Prefix.End, sources.FinalizedCommands.End);
            }
        }

        //◆ Review14's chosen challenge, pinned: Finalize's own answer is this stream's acknowledgement of the
        //◆ submission, not the stable boundary. An exact retry after a Publication row has grown Commands answers
        //◆ Existing carrying that GROWN current extent, while the stable finalized boundary stays exactly what
        //◆ ReadSources().FinalizedCommands always was. No behaviour changed here: this pins the ack-prefix meaning
        //◆ the fixed comment now states.
        [Fact]
        public void Finalize_ExactRetryAfterPublicationAcksTheCurrentPrefixNotTheStableBoundary()
        {
            using (var arrangement = new RecordCourseArrangement("finalize-retry-after-publication"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordWork work;
                IRecordRead read;
                arrangement.Course(out control, out commands, out capture, out work, out read);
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

                //◆ A Publication row grows Commands past the stable boundary Finalize just answered with.
                FactWriteAnswer published = work.RecordPublication(arrangement.Publication("pub-AZ",
                    stableBoundary, closedCapture.Prefix, PublicationScope.Local, PublicationStanding.Verified,
                    null), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, published.Status);
                Assert.True(published.Prefix.LastSequence > stableBoundary.LastSequence);

                //◆ The exact retry of the SAME finalization converges Existing, but its ack prefix is the CURRENT
                //◆ extent -- the grown one, past the Publication row -- never the stable boundary.
                FactWriteAnswer retried = work.Finalize(finalized, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, retried.Status);
                Assert.Equal(published.Prefix.LastSequence, retried.Prefix.LastSequence);
                Assert.Equal(published.Prefix.End, retried.Prefix.End);
                Assert.NotEqual(stableBoundary.LastSequence, retried.Prefix.LastSequence);

                Assert.True(control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                //◆ The stable boundary a reader actually binds to is unaffected by that retry's ack prefix: it is
                //◆ exactly the extent Finalize's first acceptance landed at, never the grown current one.
                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(stableBoundary.End, sources.FinalizedCommands.End);
                Assert.Equal(stableBoundary.LastSequence, sources.FinalizedCommands.LastSequence);
                Assert.Equal(stableBoundary.ChainDigest, sources.FinalizedCommands.ChainDigest);
                Assert.NotEqual(sources.Commands.End, sources.FinalizedCommands.End);
            }
        }

        //◆ ROOT-DIAGNOSTIC-COVERAGE-RULING30: a reading with zero observed console lines and no recorded
        //◆ session still carries real, durable observer-wide coverage -- an empty batch is not an empty
        //◆ reading. The row commits, round-trips its five scalars exactly, and a later reading under the same
        //◆ identity that changes only one of those five scalars still conflicts rather than silently updating.
        [Fact]
        public void RecordSessionDiagnostics_PersistsDurableCoverageOnAZeroEventNullSessionReading()
        {
            using (var arrangement = new RecordCourseArrangement("session-diagnostics-coverage-only"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordRead read;
                arrangement.Course(out control, out commands, out capture, out read);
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

                //◆ An exact retry of the zero-event reading still converges.
                Assert.Equal(FactWriteStatus.Existing, capture.RecordSessionDiagnostics(
                    arrangement.UnassignedCoverageOnly("diag-coverage-only", 1200L, 17L, 4096L, false, 3),
                    arrangement.Cut(), CancellationToken.None).Status);
                //◆ A later reading under the SAME identity that changed only CountsExact -- the saturation flag
                //◆ a producer would flip once it starts dropping counts it can no longer prove exact -- still
                //◆ conflicts: Record never quietly accepts a changed reading as if it were the first one.
                Assert.Equal(FactWriteStatus.Conflict, capture.RecordSessionDiagnostics(
                    arrangement.UnassignedCoverageOnly("diag-coverage-only", 1200L, 17L, 4096L, true, 3),
                    arrangement.Cut(), CancellationToken.None).Status);

                Assert.True(control.Close(arrangement.Cut(), CancellationToken.None).EvidenceClosed);

                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                IEvidenceFactReader reader;
                Assert.Equal(RecordReadStatus.Read, read.OpenEvidence(arrangement.Root, sources.Evidence,
                    out reader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                EvidencePage page = reader.ReadNext(10, arrangement.MaximumRowBytes, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Single(page.Facts);
                UnassignedDiagnostics stored = page.Facts[0].SessionDiagnostics;
                Assert.Equal("diag-coverage-only", stored.Identity);
                //◆ The empty batch and the absent session read back exactly as empty/absent, never fabricated.
                Assert.True(stored.Diagnostics.IsDefault);
                Assert.Null(stored.Session);
                Assert.Equal(DiagnosticsCollection.Observed, stored.Collection);
                //◆ The durable coverage itself is what actually persisted, including the inexact flag.
                Assert.Equal(1200L, stored.Received);
                Assert.Equal(17L, stored.Dropped);
                Assert.Equal(4096L, stored.DroppedBytes);
                Assert.False(stored.CountsExact);
                Assert.Equal(3, stored.CallbacksActing);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        //◆ Nonnegative counters are the ruling's own invariant, not an aspiration: each of Received, Dropped,
        //◆ DroppedBytes and CallbacksActing refuses the whole reading on its own, before anything is appended,
        //◆ and a healthy nonnegative reading under the same identity right after still commits as the row's
        //◆ first version -- none of the refused attempts left a trace to retry against.
        [Fact]
        public void RecordSessionDiagnostics_RefusesEveryNegativeCoverageScalarThenAcceptsTheHealthyFollowUp()
        {
            using (var arrangement = new RecordCourseArrangement("session-diagnostics-negative"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordRead read;
                arrangement.Course(out control, out commands, out capture, out read);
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
                IEvidenceFactReader reader;
                Assert.Equal(RecordReadStatus.Read, read.OpenEvidence(arrangement.Root, sources.Evidence,
                    out reader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                EvidencePage page = reader.ReadNext(10, arrangement.MaximumRowBytes, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                //◆ Exactly the one healthy row: every refused attempt left no trace to retry against.
                Assert.Single(page.Facts);
                Assert.Equal(57L, page.Facts[0].SessionDiagnostics.Received);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            }
        }

        //◆ The decoder's own boundary, exercised directly through this unit's codec: a frame missing the schema
        //◆ tag -- exactly the prior shape, whose next byte there is Identity's own presence flag, 0 or 1, never
        //◆ 2 -- fails outright, and a frame carrying a negative stored scalar fails just as deterministically,
        //◆ matching the same refusal the write side already applies before appending.
        [Fact]
        public void DecodeEvidence_FailsClosed_OnASessionDiagnosticsFrameMissingItsTagOrCarryingANegativeScalar()
        {
            using (var arrangement = new RecordCourseArrangement("session-diagnostics-decode-boundary"))
            {
                UnassignedDiagnostics healthy = arrangement.Unassigned("diag-decode-boundary", "console line",
                    57L, 3L, 1536L, true, 2);
                ImmutableArray<byte> current = RecordFactPayloads.BuildSessionDiagnostics(healthy);
                Assert.True(RecordFactPayloads.DecodeEvidence(current, 1, RecordFactPayloads.WriteFormat).Valid);

                //◆ The format's own layout: an int32 kind code, then Identity's own presence+length+UTF16LE
                //◆ preamble text, then this body's own present flag, then the schema tag -- so the tag sits at
                //◆ 4 + 1 + 4 + 2 * Identity.Length + 1, computed here rather than hard-coded.
                int tagAt = 4 + 1 + 4 + healthy.Identity.Length * 2 + 1;
                byte[] bytes = new byte[current.Length];
                for (int i = 0; i < current.Length; i++) bytes[i] = current[i];
                Assert.Equal((byte)2, bytes[tagAt]);

                //◆ The prior, untagged shape: remove exactly that one byte, so every later field shifts left by
                //◆ one, exactly as the prior codec actually wrote it. The byte now standing where the tag was
                //◆ is Identity's own presence flag (1), never 2, so this one fixed old-shape frame is refused.
                byte[] untagged = new byte[bytes.Length - 1];
                Array.Copy(bytes, 0, untagged, 0, tagAt);
                Array.Copy(bytes, tagAt + 1, untagged, tagAt, bytes.Length - tagAt - 1);
                Assert.False(RecordFactPayloads.DecodeEvidence(ImmutableArray.Create(untagged), 1, RecordFactPayloads.WriteFormat).Valid);

                //◆ A negative stored scalar, reached directly through the codec rather than through the write
                //◆ gate, fails just as deterministically as the untagged frame above.
                UnassignedDiagnostics tainted = arrangement.Unassigned("diag-decode-boundary", "console line",
                    57L, 3L, 1536L, true, -2);
                ImmutableArray<byte> malformed = RecordFactPayloads.BuildSessionDiagnostics(tainted);
                Assert.False(RecordFactPayloads.DecodeEvidence(malformed, 1, RecordFactPayloads.WriteFormat).Valid);
            }
        }

        //◆ A gap row's typed origin crosses the format in each direction: a stated source returns as that exact
        //◆ value, and an explicitly unestablished one returns unestablished rather than as any source. The retained
        //◆ format has no field for it, so a row appended there is byte-identical to the shape it always had and
        //◆ reads back unestablished; the newer format's presence field is what makes the two tellable apart, so a
        //◆ retained-shape body offered as a newer row runs off its own end and is damage, never a defaulted origin.
        //◇ Exercised directly through this unit's codec, so each outcome is attributable to the gap payload alone
        //◇ rather than to a stream head, a chain digest or a write gate.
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
                //◆ The raw producer text beside it is unchanged, so the typed value is not derived from it.
                Assert.Equal("ResourceSeries", read.Fact.Gap.Source);

                GapFact unestablished = arrangement.Gap("gap-origin-unknown", GapKind.Unknown, "source unknown",
                    null, null);
                ImmutableArray<byte> explicitly = RecordFactPayloads.BuildGap(unestablished, RecordFormat.V4);
                RecordedEvidenceDecode unknown = RecordFactPayloads.DecodeEvidence(explicitly, 1, RecordFormat.V4);
                Assert.True(unknown.Valid);
                Assert.Null(unknown.Fact.Gap.Origin);

                //◆ The retained shape of the SAME row is the newer row minus exactly that field: one byte for an
                //◆ explicitly unestablished origin, five for a stated one, and every earlier byte identical. The
                //◆ old stream therefore holds exactly the bytes it always did.
                ImmutableArray<byte> retainedUnknown = RecordFactPayloads.BuildGap(unestablished, RecordFormat.V3);
                Assert.Equal(retainedUnknown.Length + 1, explicitly.Length);
                for (int i = 0; i < retainedUnknown.Length; i++) Assert.Equal(retainedUnknown[i], explicitly[i]);
                ImmutableArray<byte> retainedStated = RecordFactPayloads.BuildGap(browserFrames, RecordFormat.V3);
                Assert.Equal(retainedStated.Length + 5, stated.Length);
                for (int i = 0; i < retainedStated.Length; i++) Assert.Equal(retainedStated[i], stated[i]);

                //◆ A row appended to a retained stream keeps a stated origin out of its bytes and reads back
                //◆ unestablished: the old stream cannot hold it, and nothing fabricates one from its Source text.
                RecordedEvidenceDecode old = RecordFactPayloads.DecodeEvidence(retainedStated, 1, RecordFormat.V3);
                Assert.True(old.Valid);
                Assert.Null(old.Fact.Gap.Origin);
                Assert.Equal("ResourceSeries", old.Fact.Gap.Source);

                //◆ The mechanical distinction: either retained body read as a newer row is damage.
                Assert.False(RecordFactPayloads.DecodeEvidence(retainedStated, 1, RecordFormat.V4).Valid);
                Assert.False(RecordFactPayloads.DecodeEvidence(retainedUnknown, 1, RecordFormat.V4).Valid);
            }
        }

        //◆ One retired original tenure: the previous owner recorded its Evidence, optionally sealed its capture, and
        //◆ actually released both files. It leaves the recording OPEN, because closing it is the fresh course's own
        //◆ work, and returns that owner's accepted Evidence prefix, which is also the stream's whole physical extent
        //◆ once it is released.
        private static RecordPrefix StagedOriginal(RecordCourseArrangement arrangement, string mark,
            bool closeCapture, out TerminalBasis basis)
        {
            IRecordControl control;
            IRecordCommands commands;
            IRecordCapture capture;
            IRecordWork work;
            IRecordRead read;
            arrangement.Course(out control, out commands, out capture, out work, out read);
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

        //◆ The real join this exists for: the previous owner recorded every Evidence fact, sealed its capture and
        //◆ released, so a fresh course has no reason to append any Evidence of its own. It must still be able to
        //◆ finalize over that existing stream, and it does so by READING the supplied boundary: not one Evidence byte
        //◆ is written, the stream is never acquired for writing, and Complete is admitted only because the capture
        //◆ closure the scan actually read is there.
        //◇ That the course still holds no Evidence write handle is observed through its own law rather than asserted
        //◇ about a field: a finalized record with no acquired Evidence stream refuses to acquire one, which is also
        //◇ what proves the folded locators cannot be dereferenced through an absent handle.
        [Fact]
        public void Finalize_SealsAnExistingEvidenceStreamThisCourseNeverWrote()
        {
            using (var arrangement = new RecordCourseArrangement("finalize-existing-evidence"))
            {
                TerminalBasis basis;
                RecordPrefix evidence = StagedOriginal(arrangement, "BA", true, out basis);
                long evidenceBytes = new FileInfo(arrangement.EvidencePath).Length;
                Assert.Equal(evidenceBytes, evidence.End);

                IRecordControl fresh;
                IRecordCommands freshCommands;
                IRecordCapture freshCapture;
                IRecordWork freshWork;
                IRecordRead freshRead;
                arrangement.Course(out fresh, out freshCommands, out freshCapture, out freshWork, out freshRead);
                Assert.Equal(RecordOpenStatus.Opened, fresh.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, freshWork.CloseRecoveredRecording(
                    new RecordingClosure("closure-BA", basis, arrangement.Observed(252345690L)), arrangement.Cut(),
                    CancellationToken.None).Status);

                FactWriteAnswer settled = freshWork.Finalize(arrangement.Finalized("final-BA", basis, evidence,
                    EvidenceCompleteness.Complete), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, settled.Status);
                //◆ The seal read the stream and appended nothing to it.
                Assert.Equal(evidenceBytes, new FileInfo(arrangement.EvidencePath).Length);

                //◆ No Evidence write handle was taken: the finalized record refuses to acquire one now, which is the
                //◆ existing law for a course that holds none, and the locators the scan folded are never read
                //◆ through an absent handle. The sample is the discriminating family, because the accepted capture
                //◆ closure deliberately leaves it writable, so this refusal is the finalized seal and nothing else.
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

        //◆ Complete is the one completeness claim this record's own bytes can contradict, and the capture closure
        //◆ that admits it must come from the existing stream the seal actually read. The same fresh course over the
        //◆ same unsealed capture is refused Complete and accepts Degraded, so the claim is never what carries it.
        [Fact]
        public void Finalize_RefusesCompleteOverAnExistingEvidenceStreamWhoseCaptureWasNeverSealed()
        {
            using (var arrangement = new RecordCourseArrangement("finalize-existing-unsealed"))
            {
                TerminalBasis basis;
                RecordPrefix evidence = StagedOriginal(arrangement, "BB", false, out basis);
                long evidenceBytes = new FileInfo(arrangement.EvidencePath).Length;

                IRecordControl fresh;
                IRecordCommands freshCommands;
                IRecordCapture freshCapture;
                IRecordWork freshWork;
                IRecordRead freshRead;
                arrangement.Course(out fresh, out freshCommands, out freshCapture, out freshWork, out freshRead);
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

                //◆ The very same boundary is accepted as Degraded: only the Complete claim was refused, and the
                //◆ refusal came from the read stream's own missing closure rather than from the supplied extent.
                FactWriteAnswer disclosed = freshWork.Finalize(arrangement.Finalized("final-BB", basis, evidence,
                    EvidenceCompleteness.Degraded), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, disclosed.Status);
                Assert.Equal(evidenceBytes, new FileInfo(arrangement.EvidencePath).Length);
            }
        }

        //◆ A fresh seal binds the stream's LATEST boundary, so the supplied extent must be its whole current physical
        //◆ one. An OLDER authentic prefix with later complete bytes beyond it is refused rather than sealed, which is
        //◆ what stops a bounded scan from sealing an extent the stream has already grown past. A read handle whose
        //◆ close did not retire blocks the seal too, and the next attempt's own drain must observe that end first.
        //◇ The close hold is controlled evidence about this Protocol's join ordering; no handle is actually stuck.
        [Fact]
        public void Finalize_RefusesAnEvidenceExtentThatIsNotTheStreamsWholeCurrentOneOrWhoseReadStaysOwed()
        {
            using (var arrangement = new RecordCourseArrangement("finalize-existing-extent"))
            {
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordWork work;
                IRecordRead read;
                arrangement.Course(out control, out commands, out capture, out work, out read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-BC"), arrangement.Cut(), CancellationToken.None);
                CommandAdmission admission = arrangement.Admission("adm-BC", 1L, "#user");
                commands.Admit(admission, arrangement.Cut(), CancellationToken.None);
                var basis = new TerminalBasis(BasisKind.Command, "adm-BC");
                commands.RecordResult(admission.Reference, null, arrangement.Succeeded("provider-ok"),
                    ContinuationKind.Continue, 0, new TerminalProposal(TerminalOutcome.Succeeded, 1L,
                        arrangement.Observed(262345670L), basis), arrangement.Cut(), CancellationToken.None);
                //◆ The older authentic boundary, and then the later complete bytes that grew past it.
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
                IRecordControl fresh;
                IRecordCommands freshCommands;
                IRecordCapture freshCapture;
                IRecordWork freshWork;
                IRecordRead freshRead;
                arrangement.InstrumentedCourse(ports, out fresh, out freshCommands, out freshCapture, out freshWork,
                    out freshRead);
                Assert.Equal(RecordOpenStatus.Opened, fresh.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, freshWork.CloseRecoveredRecording(
                    new RecordingClosure("closure-BC", basis, arrangement.Observed(262345690L)), arrangement.Cut(),
                    CancellationToken.None).Status);
                long commandsBytes = new FileInfo(arrangement.CommandsPath).Length;

                //◆ The older authentic prefix is refused: its own bytes authenticate, but the stream has grown.
                FactWriteAnswer stale = freshWork.Finalize(arrangement.Finalized("final-BC", basis, olderAuthentic,
                    EvidenceCompleteness.Degraded), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, stale.Status);
                Assert.Equal(RecordFault.ForeignBinding, stale.Fault);
                Assert.Equal(commandsBytes, new FileInfo(arrangement.CommandsPath).Length);
                Assert.Equal(evidenceBytes, new FileInfo(arrangement.EvidencePath).Length);

                //◆ A close that did not retire leaves the seal's own handle owed, so the answer is unavailable and
                //◆ nothing is bound; the retained handle is this course's, not an assumed cleanup.
                ports.HoldNextCloseOwed();
                FactWriteAnswer owed = freshWork.Finalize(arrangement.Finalized("final-BC", basis, current,
                    EvidenceCompleteness.Degraded), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Unavailable, owed.Status);
                Assert.Equal(RecordFault.Unestablished, owed.Fault);
                Assert.Equal(commandsBytes, new FileInfo(arrangement.CommandsPath).Length);

                //◆ Once the close answers for real, the next attempt's own drain observes that end and the exact
                //◆ current boundary seals.
                ports.ReleaseHeldClose();
                FactWriteAnswer settled = freshWork.Finalize(arrangement.Finalized("final-BC", basis, current,
                    EvidenceCompleteness.Degraded), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, settled.Status);
                Assert.Equal(evidenceBytes, new FileInfo(arrangement.EvidencePath).Length);
            }
        }

        //◆ An absent origin Evidence stream is this answer's own refusal, never an invented empty source and never a
        //◆ created file: a supplied boundary names bytes that must already be there. An ended cut reads nothing at
        //◆ all, which is measured as zero actual Evidence crossings rather than inferred from the answer.
        [Fact]
        public void Finalize_CreatesNothingForAnAbsentOriginEvidenceOrAnEndedCut()
        {
            using (var arrangement = new RecordCourseArrangement("finalize-existing-absent"))
            {
                TerminalBasis basis;
                RecordPrefix evidence = StagedOriginal(arrangement, "BD", true, out basis);

                var ports = new RecordFilePorts(arrangement.Clock);
                IRecordControl fresh;
                IRecordCommands freshCommands;
                IRecordCapture freshCapture;
                IRecordWork freshWork;
                IRecordRead freshRead;
                arrangement.InstrumentedCourse(ports, out fresh, out freshCommands, out freshCapture, out freshWork,
                    out freshRead);
                Assert.Equal(RecordOpenStatus.Opened, fresh.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, freshWork.CloseRecoveredRecording(
                    new RecordingClosure("closure-BD", basis, arrangement.Observed(272345690L)), arrangement.Cut(),
                    CancellationToken.None).Status);
                long commandsBytes = new FileInfo(arrangement.CommandsPath).Length;

                //◆ The ended cut answers before any native crossing of the Evidence stream happens.
                ports.ForgetReads();
                FactWriteAnswer lapsed = freshWork.Finalize(arrangement.Finalized("final-BD", basis, evidence,
                    EvidenceCompleteness.Degraded), arrangement.Lapsed(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Expired, lapsed.Status);
                Assert.Equal(0, ports.EvidenceReads.Count);
                Assert.Equal(commandsBytes, new FileInfo(arrangement.CommandsPath).Length);

                //◆ Then the origin Evidence is gone: the seal refuses it as missing and creates no file in its place.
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

        //◆ A lost reply to an accepted finalization is answered from its own accepted row, before any prerequisite is
        //◆ judged again, so the exact retry converges even though the origin Evidence stream it once read is gone. A
        //◆ seal that re-read its prerequisites here would answer missing instead and never converge.
        [Fact]
        public void Finalize_ConvergesOnItsAcceptedRowWhenTheOriginEvidenceIsGoneBeforeTheRetry()
        {
            using (var arrangement = new RecordCourseArrangement("finalize-existing-lost-ack"))
            {
                TerminalBasis basis;
                RecordPrefix evidence = StagedOriginal(arrangement, "BE", true, out basis);

                IRecordControl fresh;
                IRecordCommands freshCommands;
                IRecordCapture freshCapture;
                IRecordWork freshWork;
                IRecordRead freshRead;
                arrangement.Course(out fresh, out freshCommands, out freshCapture, out freshWork, out freshRead);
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

                //◆ The reply was lost and the origin Evidence has since been removed. The accepted row still answers.
                File.Delete(arrangement.EvidencePath);
                FactWriteAnswer retried = freshWork.Finalize(finalized, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, retried.Status);
                Assert.False(File.Exists(arrangement.EvidencePath));
                Assert.Equal(commandsBytes, new FileInfo(arrangement.CommandsPath).Length);

                //◆ A second, DIFFERING finalization is still refused by the one-boundary law, not re-litigated.
                FactWriteAnswer second = freshWork.Finalize(arrangement.Finalized("final-BE-second", basis, evidence,
                    EvidenceCompleteness.Degraded), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, second.Status);
                Assert.Equal(RecordFault.Closed, second.Fault);
                Assert.False(File.Exists(arrangement.EvidencePath));
            }
        }

        //◆ The branch the seal's own "a read-only handle may not truncate, a torn tail stays torn" claim rests on:
        //◆ the physical length EQUALS the supplied End, so the extent gate passes, and the walk itself is what must
        //◆ refuse. One byte of the last frame's payload is flipped in place, which keeps every declared length and
        //◆ the whole file size identical while that frame's own chain digest no longer authenticates.
        //◇ Expected independently from the current contract, not from the walk's code: complete committed damage
        //◇ under a reader's fixed bound is Corrupt, and Corrupt is a rejection, so the answer is Refused/Corrupt and
        //◇ no extent is retained for repair. Nothing may be truncated, rewritten or finalized on that path.
        [Fact]
        public void Finalize_RefusesASuppliedExtentWhoseOwnLastFrameNoLongerAuthenticates()
        {
            using (var arrangement = new RecordCourseArrangement("finalize-existing-torn"))
            {
                TerminalBasis basis;
                RecordPrefix evidence = StagedOriginal(arrangement, "BF", true, out basis);
                byte[] healthy = File.ReadAllBytes(arrangement.EvidencePath);
                Assert.Equal(evidence.End, (long)healthy.Length);

                //◆ The last committed frame's own payload, flipped in place: the head still declares exactly the
                //◆ same payload length and the file is exactly as long as before.
                int[] starts = FrameStarts(healthy);
                int last = starts[starts.Length - 1];
                int payloadLength = BitConverter.ToInt32(healthy, last + 4);
                Assert.True(payloadLength > 0);
                var torn = new byte[healthy.Length];
                Array.Copy(healthy, torn, healthy.Length);
                torn[last + 16] = (byte)(torn[last + 16] ^ 0xFF);
                File.WriteAllBytes(arrangement.EvidencePath, torn);
                Assert.Equal(evidence.End, new FileInfo(arrangement.EvidencePath).Length);

                IRecordControl fresh;
                IRecordCommands freshCommands;
                IRecordCapture freshCapture;
                IRecordWork freshWork;
                IRecordRead freshRead;
                arrangement.Course(out fresh, out freshCommands, out freshCapture, out freshWork, out freshRead);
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

                //◆ No finalized row landed, and the damaged stream was neither repaired nor rewritten: every byte
                //◆ is still exactly the torn one this case wrote.
                Assert.Equal(commandsBytes, new FileInfo(arrangement.CommandsPath).Length);
                byte[] afterRefusal = File.ReadAllBytes(arrangement.EvidencePath);
                Assert.Equal(torn.Length, afterRefusal.Length);
                for (int i = 0; i < torn.Length; i++) Assert.Equal(torn[i], afterRefusal[i]);
            }
        }

        //◆ The post-seal state is new: this course holds an accepted Evidence prefix while holding no Evidence write
        //◆ handle at all. Two EXISTING consumers read that prefix and were authored when a fresh course's was always
        //◆ null — the handoff's own prefix law and the publication's Evidence prerequisite. Both must now bind the
        //◆ real sealed extent rather than conflict against null, and neither may assume a writable file.
        //◇ Discriminating rather than vacuous: the same handoff, with the same supplied prefix, conflicts BEFORE the
        //◇ seal on this very course, so what changes the answer is the sealed prefix and nothing else.
        [Fact]
        public void HandoffAndPublication_BindTheSealedEvidenceExtentOnACourseHoldingNoEvidenceHandle()
        {
            using (var arrangement = new RecordCourseArrangement("finalize-existing-consumers"))
            {
                TerminalBasis basis;
                RecordPrefix evidence = StagedOriginal(arrangement, "BG", true, out basis);

                IRecordControl fresh;
                IRecordCommands freshCommands;
                IRecordCapture freshCapture;
                IRecordWork freshWork;
                IRecordRead freshRead;
                arrangement.Course(out fresh, out freshCommands, out freshCapture, out freshWork, out freshRead);
                Assert.Equal(RecordOpenStatus.Opened, fresh.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, freshWork.CloseRecoveredRecording(
                    new RecordingClosure("closure-BG", basis, arrangement.Observed(302345690L)), arrangement.Cut(),
                    CancellationToken.None).Status);

                //◆ Before the seal this course has accepted no Evidence prefix, so the handoff that names the real
                //◆ extent conflicts -- the pre-existing law, unchanged, and nothing is appended for it.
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

                //◆ The same handoff now binds, because the prefix it names is the one the read-only seal accepted.
                FactWriteAnswer handed = freshWork.BindRecoveredHandoff(
                    arrangement.Handoff("handoff-BG", evidence, RecordFault.None), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, handed.Status);

                //◆ And the publication binds that same sealed Evidence extent beside the stable finalized boundary,
                //◆ which the handoff row appended after it does not move. This is the fresh-course step that could
                //◆ not be reached before the seal existed.
                FactWriteAnswer published = freshWork.RecordPublication(arrangement.Publication("pub-BG",
                    settled.Prefix, evidence, PublicationScope.Local, PublicationStanding.Verified, null),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, published.Status);
                //◆ Neither consumer wrote an Evidence byte: no writable Evidence file was ever assumed.
                Assert.Equal(evidenceBytes, new FileInfo(arrangement.EvidencePath).Length);
                Assert.True(fresh.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                //◆ Both rows really persisted, naming the sealed extent rather than an absent one.
                SourceRead sources = freshRead.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(settled.Prefix.End, sources.FinalizedCommands.End);
                ICommandFactReader reader;
                Assert.Equal(RecordReadStatus.Read, freshRead.OpenCommands(arrangement.Root, sources.Commands,
                    out reader, arrangement.Cut(), CancellationToken.None));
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

        //◆ A refusal at the next frame's offset retains authenticated Commands and the exact resume position.
        //◇ Port standings are controlled; the prior native bytes and caller's unchanged cut are real.
        [Fact]
        public void ReadNext_PreservesTheAcceptedCommandsPageAcrossANamedReadFaultThenResumesExactlyOnAHealthyRetry()
        {
            using (var arrangement = new RecordCourseArrangement("read-fault-commands"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                IRecordControl control;
                IRecordCommands commands;
                IRecordRead read;
                arrangement.InstrumentedCourse(ports, out control, out commands, out read);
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

                ICommandFactReader expiring;
                Assert.Equal(RecordReadStatus.Read, read.OpenCommands(arrangement.Root, accepted.Commands,
                    out expiring, cut, CancellationToken.None));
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

                ICommandFactReader cancelling;
                Assert.Equal(RecordReadStatus.Read, read.OpenCommands(arrangement.Root, accepted.Commands,
                    out cancelling, cut, CancellationToken.None));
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

        //◆ The Evidence cursor retains prior samples and resumes exactly after a named file-port refusal.
        //◇ Each independent cursor receives its own one-shot fault at the first accepted prefix's end.
        [Fact]
        public void ReadNext_PreservesTheAcceptedEvidencePageAcrossANamedReadFaultThenResumesExactlyOnAHealthyRetry()
        {
            using (var arrangement = new RecordCourseArrangement("read-fault-evidence"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordRead read;
                arrangement.InstrumentedCourse(ports, out control, out commands, out capture, out read);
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

                IEvidenceFactReader expiring;
                Assert.Equal(RecordReadStatus.Read, read.OpenEvidence(arrangement.Root, accepted.Evidence,
                    out expiring, out _, out _, cut, CancellationToken.None));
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

                IEvidenceFactReader cancelling;
                Assert.Equal(RecordReadStatus.Read, read.OpenEvidence(arrangement.Root, accepted.Evidence,
                    out cancelling, out _, out _, cut, CancellationToken.None));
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

        //◆ Walk the frame boundaries from the format's own fixed head, so a damage case's expected offsets come from
        //◆ this test rather than from the implementation under test.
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
