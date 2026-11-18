//◆ Scope: Checks how real Record courses open, read and preserve retained or unrecognized formats.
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
    public sealed partial class RecordCourseTest
    {

        //◆ Scope:
        //◆   Covers:     Refuse live open of retained V3 Commands, recover its activation, and refuse recovery of an
        //◆               unsupported version of the same stream.
        //◆   Excludes:   An authored command write on a retained recovery course.
        [Fact]
        public void Open_RefusesAValidRetainedCommandsFormatForLive_PreservesItsBytes_AndLetsRecoveryReadIt()
        {
            var arrangement = new RecordCourseArrangement("format-retained-live");
            arrangement.Run(() =>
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
            });
        }

        //◆ Scope:        Round-trip current meaning fields and reject their codes under a retained-format head.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Relabel the head over a current payload.
        //◇   Because:    This catches reinterpretation of current codes as retained ones. Genuine retained V4
        //◇               payloads have their own hand-authored fixture.
        [Fact]
        public void Admit_RoundTripsThePureReadsOwnFields_AndARetainedFormatHeadRefusesTheirCodes()
        {
            var arrangement = new RecordCourseArrangement("format-observe-read");
            arrangement.Run(() =>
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
            });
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
            var arrangement = new RecordCourseArrangement("format-retained-admit");
            arrangement.Run(() =>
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
            });

            //◆ Invariant:    The same authored admission shape commits on an ordinary current live course, so the
            //◆               refusal follows the stream's stated format and not the request.
            var currentCourse = new RecordCourseArrangement("format-current-admit");
            currentCourse.Run(() =>
            {
                currentCourse.Course(out IRecordControl current, out IRecordCommands currentCommands,
                    out IRecordRead currentRead);
                Assert.Equal(RecordOpenStatus.Opened, current.Open(currentCourse.Binding, RecordOpenPurpose.Live,
                    currentCourse.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, currentCommands.Activate(
                    currentCourse.Activation("meaning-V7-admit"), currentCourse.Cut(), CancellationToken.None).Status);
                CommandWriteAnswer committed = currentCommands.Admit(currentCourse.Admission("adm-v6-new", 3L,
                    "#new"), currentCourse.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, committed.Write.Status);
                Assert.Equal(RecordFault.None, committed.Write.Fault);
                Assert.NotNull(committed.Command);
                Assert.Equal("adm-v6-new", committed.Command.Admission.Reference.AdmissionId);
                Assert.True(current.Close(currentCourse.Cut(), CancellationToken.None).CommandsClosed);

                SourceRead written = currentRead.ReadSources(currentCourse.Root, currentCourse.Binding,
                    currentCourse.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, written.Status);
                Assert.Equal(RecordReadStatus.Read, currentRead.OpenCommands(currentCourse.Root, written.Commands,
                    out ICommandFactReader reader, currentCourse.Cut(), CancellationToken.None));
                currentCourse.Retain(reader);
                CommandPage page = reader.ReadNext(8, currentCourse.MaximumRowBytes * 8, currentCourse.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Equal(2, page.Facts.Length);
                Assert.Equal("adm-v6-new", page.Facts[1].Command.Admission.Reference.AdmissionId);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(currentCourse.Cut(), CancellationToken.None).Status);
            });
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
            var arrangement = new RecordCourseArrangement("format-retained-verification");
            arrangement.Run(() =>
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
            });

            var retainedFive = new RecordCourseArrangement("format-retained-v5");
            retainedFive.Run(() =>
            {
                byte[] retained = RetainedStreamWithPayload(retainedFive,
                    retainedFive.Activation("meaning-V5-retained"), RetainedV5AdmissionPayload, (byte)'5');
                Directory.CreateDirectory(Path.GetDirectoryName(retainedFive.CommandsPath));
                File.WriteAllBytes(retainedFive.CommandsPath, retained);

                retainedFive.Course(out _, out _, out IRecordRead read);
                SourceRead sources = read.ReadSources(retainedFive.Root, retainedFive.Binding, retainedFive.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(RecordReadStatus.Read, read.OpenCommands(retainedFive.Root, sources.Commands,
                    out ICommandFactReader reader, retainedFive.Cut(), CancellationToken.None));
                retainedFive.Retain(reader);
                CommandPage page = reader.ReadNext(8, retainedFive.MaximumRowBytes * 8, retainedFive.Cut(),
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
                    reader.Close(retainedFive.Cut(), CancellationToken.None).Status);
                Assert.Equal(retained, BytesAfter("the retained V5 read", retainedFive.CommandsPath));
            });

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

            var currentVerifying = new RecordCourseArrangement("format-current-verification");
            currentVerifying.Run(() =>
            {
                CommandAdmission verifying = currentVerifying.VerifyingAdmission("adm-cmp", 1L, "#combo", "value",
                    MatchRule.Contains, true);
                currentVerifying.Course(out IRecordControl control, out IRecordCommands commands, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(currentVerifying.Binding, RecordOpenPurpose.Live,
                    currentVerifying.Cut(), CancellationToken.None).Status);
                commands.Activate(currentVerifying.Activation("meaning-CMP"), currentVerifying.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed,
                    commands.Admit(verifying, currentVerifying.Cut(), CancellationToken.None).Write.Status);
                control.Close(currentVerifying.Cut(), CancellationToken.None);

                currentVerifying.Course(out _, out _, out IRecordRead reopened);
                SourceRead sources = reopened.ReadSources(currentVerifying.Root, currentVerifying.Binding,
                    currentVerifying.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, reopened.OpenCommands(currentVerifying.Root, sources.Commands,
                    out ICommandFactReader reader, currentVerifying.Cut(), CancellationToken.None));
                currentVerifying.Retain(reader);
                CommandPage page = reader.ReadNext(8, currentVerifying.MaximumRowBytes * 8, currentVerifying.Cut(),
                    CancellationToken.None);
                ProtectedCommandMeaning now = page.Facts[1].Command.Admission.Meaning;
                Assert.Equal(MatchRule.Contains, now.Match);
                Assert.True(now.Negated);
                Assert.True(now.SingleObservation);
                Assert.Equal("value", now.ReadSelection.AttributeName);
                Assert.Null(now.ReadSelection.ProbeValue);
                Assert.Null(now.ReadSelection.ProbeText);
                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(currentVerifying.Cut(), CancellationToken.None).Status);
            });

            //◆ Scope:        Round-trip a scalar pattern through the real current writer and reader with five raw
            //◆               authored cells.
            var currentPattern = new RecordCourseArrangement("format-current-pattern");
            currentPattern.Run(() =>
            {
                CommandAdmission patterning = currentPattern.PatterningAdmission("adm-pat", 1L, "#code",
                    "data-value", "^OT-[0-9]+$");
                Assert.Equal(5, patterning.Meaning.OriginalFields.Length);
                Assert.Equal(1, patterning.Meaning.ExpectedPatternFlags.Length);
                currentPattern.Course(out IRecordControl control, out IRecordCommands commands, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(currentPattern.Binding, RecordOpenPurpose.Live,
                    currentPattern.Cut(), CancellationToken.None).Status);
                commands.Activate(currentPattern.Activation("meaning-PAT"), currentPattern.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed,
                    commands.Admit(patterning, currentPattern.Cut(), CancellationToken.None).Write.Status);
                control.Close(currentPattern.Cut(), CancellationToken.None);

                currentPattern.Course(out _, out _, out IRecordRead reopened);
                SourceRead sources = reopened.ReadSources(currentPattern.Root, currentPattern.Binding,
                    currentPattern.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, reopened.OpenCommands(currentPattern.Root, sources.Commands,
                    out ICommandFactReader reader, currentPattern.Cut(), CancellationToken.None));
                currentPattern.Retain(reader);
                CommandPage page = reader.ReadNext(8, currentPattern.MaximumRowBytes * 8, currentPattern.Cut(),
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
                    reader.Close(currentPattern.Cut(), CancellationToken.None).Status);
            });

            //◆ Scope:        Exercise malformed pattern presence, count and flag framing at the codec seam.
            byte[] patternedBytes = WithPatternVector(RetainedV5AdmissionPayload, 1);
            Assert.Equal(0x01, patternedBytes[HandAuthoredPatternVectorOffset]);
            Assert.Equal(1, BitConverter.ToInt32(patternedBytes, HandAuthoredPatternVectorOffset + 1));
            RecordedCommandDecode asSeven = RecordFactPayloads.DecodeCommand(
                ImmutableArray.Create(patternedBytes), 1L, RecordFormat.V7);
            Assert.True(asSeven.Valid);
            Assert.Equal(new[] { true },
                asSeven.Fact.Command.Admission.Meaning.ExpectedPatternFlags);

            foreach (int impossible in new[] { 0, -1, int.MaxValue, 64 })
            {
                byte[] bad = (byte[])patternedBytes.Clone();
                BitConverter.GetBytes(impossible).CopyTo(bad, HandAuthoredPatternVectorOffset + 1);
                Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(bad), 1L,
                    RecordFormat.V7).Valid);
            }
            byte[] noncanonical = (byte[])patternedBytes.Clone();
            Assert.Equal(0x01, noncanonical[HandAuthoredPatternVectorOffset + 5]);
            noncanonical[HandAuthoredPatternVectorOffset + 5] = 2;
            Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(noncanonical), 1L,
                RecordFormat.V7).Valid);
            byte[] noncanonicalPresence = (byte[])patternedBytes.Clone();
            noncanonicalPresence[HandAuthoredPatternVectorOffset] = 2;
            Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(noncanonicalPresence), 1L,
                RecordFormat.V7).Valid);

            //◆ BoundInference:
            //◆   From:       A well-framed but rule-invalid vector.
            //◆   Warrants:   Record keeps its exact value for the rule owner to judge.
            byte[] allLiteral = (byte[])patternedBytes.Clone();
            allLiteral[HandAuthoredPatternVectorOffset + 5] = 0;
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
                var currentProbe = new RecordCourseArrangement("format-current-probe-" + (int)kind);
                currentProbe.Run(() =>
                {
                    CommandAdmission probing = currentProbe.ProbingAdmission("adm-prb", 1L, "xpath=//*[@id='t']",
                        kind, "it's", "a b ");
                    currentProbe.Course(out IRecordControl control, out IRecordCommands commands, out IRecordRead read);
                    Assert.Equal(RecordOpenStatus.Opened, control.Open(currentProbe.Binding, RecordOpenPurpose.Live,
                        currentProbe.Cut(), CancellationToken.None).Status);
                    commands.Activate(currentProbe.Activation("meaning-PRB"), currentProbe.Cut(),
                        CancellationToken.None);
                    Assert.Equal(FactWriteStatus.Committed,
                        commands.Admit(probing, currentProbe.Cut(), CancellationToken.None).Write.Status);
                    control.Close(currentProbe.Cut(), CancellationToken.None);

                    currentProbe.Course(out _, out _, out IRecordRead reopened);
                    SourceRead sources = reopened.ReadSources(currentProbe.Root, currentProbe.Binding,
                        currentProbe.Cut(), CancellationToken.None);
                    Assert.Equal(RecordReadStatus.Read, reopened.OpenCommands(currentProbe.Root, sources.Commands,
                        out ICommandFactReader reader, currentProbe.Cut(), CancellationToken.None));
                    currentProbe.Retain(reader);
                    CommandPage page = reader.ReadNext(8, currentProbe.MaximumRowBytes * 8, currentProbe.Cut(),
                        CancellationToken.None);
                    BrowserReadSelection back = page.Facts[1].Command.Admission.Meaning.ReadSelection;
                    Assert.Equal(kind, back.Kind);
                    Assert.Equal("it's", back.ProbeValue);
                    Assert.Equal("a b ", back.ProbeText);
                    Assert.Null(back.AttributeName);
                    Assert.Equal(ReaderCloseStatus.Retired,
                        reader.Close(currentProbe.Cut(), CancellationToken.None).Status);
                });
            }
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
            var arrangement = new RecordCourseArrangement("format-retained-append");
            arrangement.Run(() =>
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
                var fresh = new RecordCourseArrangement("format-fresh-append");
                fresh.Run(() =>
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
                });
            });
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
            var arrangement = new RecordCourseArrangement("format-version");
            arrangement.Run(() =>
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
            });
        }
    }
}
