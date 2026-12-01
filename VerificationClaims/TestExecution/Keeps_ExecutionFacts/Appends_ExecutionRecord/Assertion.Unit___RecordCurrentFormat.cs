//◆ Scope: Checks the meaning fields and codes the current record layout admits, and refusal of any other version.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Keeps_ExecutionFacts.Appends_ExecutionRecord;
using Xunit;

namespace Mega.Tests.TestExecution.Keeps_ExecutionFacts.Appends_ExecutionRecord
{
    public sealed partial class RecordCourseTest
    {
        //◆ Scope:        Round-trip an observed read's own typed fields through the real writer and reader.
        [Fact]
        public void Admit_RoundTripsAnObservedReadsOwnTypedFields()
        {
            var arrangement = new RecordCourseArrangement("format-observe-read");
            arrangement.Run(() =>
            {
                CommandAdmission observing = arrangement.ObservingAdmission("adm-obs", 1L, "#cell", "data-testid");
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-OBS"), arrangement.Cut(), CancellationToken.None);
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
            });
        }

        //◆ Scope:        Round-trip the stored comparison polarity and attribute through the real writer and reader,
        //◆               against independently authored values.
        [Fact]
        public void Admit_RoundTripsTheStoredComparisonRuleAndItsNegation()
        {
            var arrangement = new RecordCourseArrangement("format-current-verification");
            arrangement.Run(() =>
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
            });
        }

        //◆ Scope:        Round-trip a scalar pattern through the real writer and reader with five raw authored cells.
        [Fact]
        public void Admit_RoundTripsAScalarPatternVectorBesideItsRawAuthoredCells()
        {
            var arrangement = new RecordCourseArrangement("format-current-pattern");
            arrangement.Run(() =>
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
            });
        }

        //◆ Scope:        Round-trip both text-probe kinds, including a probe text whose characters would be lost by
        //◆               trimming or escaping.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Write the probe text's no-break space as the escape \u00A0, in the stimulus and in the
        //◇               expected value.
        //◇   Because:    It is the discriminator: the payload codec stores length-framed raw UTF-16 without
        //◇               transcoding, so a reader that normalised this character, or an author who retyped the
        //◇               literal, would weaken the claim invisibly. The trailing ASCII space is a second such
        //◇               character and is deliberate.
        [Fact]
        public void Admit_RoundTripsBothTextProbeKindsWithTheirTwoExactSides()
        {
            foreach (BrowserReadKind kind in new[] { BrowserReadKind.TextProbeFull, BrowserReadKind.TextProbePartial })
            {
                var arrangement = new RecordCourseArrangement("format-current-probe-" + (int)kind);
                arrangement.Run(() =>
                {
                    CommandAdmission probing = arrangement.ProbingAdmission("adm-prb", 1L, "xpath=//*[@id='t']",
                        kind, "it's", "a\u00A0b ");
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
                    Assert.Equal("a\u00A0b ", back.ProbeText);
                    Assert.Null(back.AttributeName);
                    Assert.Equal(ReaderCloseStatus.Retired,
                        reader.Close(arrangement.Cut(), CancellationToken.None).Status);
                });
            }
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     Hand-authored admission bytes for this layout, carrying no pattern vector.
        //◇   Fact:       Attribute v, single-observation true, Contains and negated true, with no probe texts. Those
        //◇               nondefault stored fields distinguish decoded meaning from independently derived defaults.
        //◇               WithPatternVector completes these bytes into a payload this layout accepts; on their own
        //◇               they are a body missing its required vector.
        private static readonly byte[] AdmissionBytesWithoutPatternVector =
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

        //◆ Scope:
        //◆   Covers:     The pattern vector's presence byte, declared length and flag bytes at the codec seam, with
        //◆               a well-framed but rule-invalid vector kept exactly as recorded.
        //◆   Excludes:   Whether the vector agrees with the authored expected values, which is the rules owner's.
        [Fact]
        public void DecodeCommand_RefusesAMalformedPatternVectorAndKeepsAWellFramedOne()
        {
            byte[] patternedBytes = WithPatternVector(AdmissionBytesWithoutPatternVector, 1);
            Assert.Equal(0x01, patternedBytes[HandAuthoredPatternVectorOffset]);
            Assert.Equal(1, BitConverter.ToInt32(patternedBytes, HandAuthoredPatternVectorOffset + 1));
            RecordedCommandDecode framed = RecordFactPayloads.DecodeCommand(
                ImmutableArray.Create(patternedBytes), 1L);
            Assert.True(framed.Valid);
            Assert.Equal(new[] { true }, framed.Fact.Command.Admission.Meaning.ExpectedPatternFlags);

            //◆ Invariant:    A body whose required vector is absent is damage, not an all-literal meaning.
            Assert.False(RecordFactPayloads.DecodeCommand(
                ImmutableArray.Create(AdmissionBytesWithoutPatternVector), 1L).Valid);

            foreach (int impossible in new[] { 0, -1, int.MaxValue, 64 })
            {
                byte[] bad = (byte[])patternedBytes.Clone();
                BitConverter.GetBytes(impossible).CopyTo(bad, HandAuthoredPatternVectorOffset + 1);
                Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(bad), 1L).Valid);
            }
            byte[] noncanonical = (byte[])patternedBytes.Clone();
            Assert.Equal(0x01, noncanonical[HandAuthoredPatternVectorOffset + 5]);
            noncanonical[HandAuthoredPatternVectorOffset + 5] = 2;
            Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(noncanonical), 1L).Valid);
            byte[] noncanonicalPresence = (byte[])patternedBytes.Clone();
            noncanonicalPresence[HandAuthoredPatternVectorOffset] = 2;
            Assert.False(RecordFactPayloads.DecodeCommand(ImmutableArray.Create(noncanonicalPresence), 1L).Valid);

            //◆ BoundInference:
            //◆   From:       A well-framed but rule-invalid vector.
            //◆   Warrants:   Record keeps its exact value for the rule owner to judge.
            byte[] allLiteral = (byte[])patternedBytes.Clone();
            allLiteral[HandAuthoredPatternVectorOffset + 5] = 0;
            RecordedCommandDecode refusedShape = RecordFactPayloads.DecodeCommand(
                ImmutableArray.Create(allLiteral), 1L);
            Assert.True(refusedShape.Valid);
            ProtectedCommandMeaning kept = refusedShape.Fact.Command.Admission.Meaning;
            Assert.Equal(new[] { false }, kept.ExpectedPatternFlags);
            Assert.Equal(CommandIntent.VerifyProperty, kept.Intent);
            Assert.Equal(MatchRule.Contains, kept.Match);
            Assert.True(kept.Negated);
            Assert.Equal("v", kept.ReadSelection.AttributeName);
        }

        //◆ Scope:
        //◆   Covers:     Refuse an unsupported head and its damaged-authentication twin without changing their
        //◆               bytes. Only the authenticated head is named unsupported; a healthy course progresses.
        //◆   Excludes:   Migrating, re-encoding or reading a single row of such a stream.
        [Fact]
        public void Open_RefusesAStreamHeadNamingAnyOtherVersionAndKeepsHealthyProgress()
        {
            var arrangement = new RecordCourseArrangement("format-version");
            arrangement.Run(() =>
            {
                Assert.Equal("mega-record-frames/v10", RecordFactPayloads.FormatId);
                ImmutableArray<byte> current = RecordFactPayloads.BuildStreamHead(arrangement.Binding,
                    RecordStream.Commands);
                Assert.True(RecordFactPayloads.DecodeStreamHead(current).Valid);

                //◆ Invariant:    The fixture calculates the version-text offset from the head's own fixed code,
                //◆               presence and length layout.
                int lastCharAt = 9 + (RecordFactPayloads.FormatId.Length - 1) * 2;
                byte[] other = new byte[current.Length];
                for (int i = 0; i < current.Length; i++) other[i] = current[i];
                Assert.Equal((byte)RecordFactPayloads.FormatId[RecordFactPayloads.FormatId.Length - 1],
                    other[lastCharAt]);

                //◆ BoundInference:
                //◆   From:       Every other last digit of the current two-digit version.
                //◆   Warrants:   No other version of this family decodes, and each is reported as a recognized
                //◆               family at an unsupported version rather than as unreadable bytes.
                foreach (char version in new[] { '1', '2', '3', '4', '5', '6', '7', '8', '9' })
                {
                    other[lastCharAt] = (byte)version;
                    StreamHeadDecode stated = RecordFactPayloads.DecodeStreamHead(ImmutableArray.Create(other));
                    Assert.False(stated.Valid, "version 1" + version + " was decoded");
                    Assert.True(stated.UnsupportedFormat, "version 1" + version + " was not named unsupported");
                }
                other[lastCharAt] = (byte)'x';
                Assert.False(RecordFactPayloads.DecodeStreamHead(ImmutableArray.Create(other)).Valid);
                Assert.False(RecordFactPayloads.DecodeStreamHead(ImmutableArray.Create(other)).UnsupportedFormat);

                //◆ BoundInference:
                //◆   From:       The previous single-digit version, framed by dropping one UTF-16 unit and its count.
                //◆   Warrants:   A V9 head is a recognized family at an unsupported version, and it is the head the
                //◆               course below must refuse unchanged.
                other = new byte[current.Length - 2];
                for (int i = 0, from = 0; from < current.Length; from++)
                    if (from != lastCharAt - 2 && from != lastCharAt - 1) other[i++] = current[from];
                other[lastCharAt - 2] = (byte)'9';
                BitConverter.GetBytes(RecordFactPayloads.FormatId.Length - 1).CopyTo(other, 5);
                StreamHeadDecode previous = RecordFactPayloads.DecodeStreamHead(ImmutableArray.Create(other));
                Assert.False(previous.Valid, "version 9 was decoded");
                Assert.True(previous.UnsupportedFormat, "version 9 was not named unsupported");

                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-AG"), arrangement.Cut(), CancellationToken.None);
                control.Close(arrangement.Cut(), CancellationToken.None);

                BuiltFrame framed = RecordFraming.Build(RecordFraming.GenesisChainDigest, 0L,
                    ImmutableArray.Create(other));
                var onDisk = new byte[framed.Bytes.Length];
                framed.Bytes.CopyTo(onDisk);
                foreach (bool authenticated in new[] { true, false })
                {
                    if (!authenticated) onDisk[onDisk.Length - 1] ^= 1;
                    File.WriteAllBytes(arrangement.CommandsPath, onDisk);

                    //◆ Invariant:    Recovery could repair a torn tail; it refuses these heads unchanged instead.
                    foreach (RecordOpenPurpose purpose in
                        new[] { RecordOpenPurpose.Live, RecordOpenPurpose.Recovery })
                    {
                        arrangement.Course(out IRecordControl stale, out _, out _);
                        RecordOpenAnswer refused = stale.Open(arrangement.Binding, purpose, arrangement.Cut(),
                            CancellationToken.None);
                        Assert.Equal(RecordOpenStatus.Refused, refused.Status);
                        Assert.Equal(RecordFault.Corrupt, refused.Fault);
                        Assert.Null(refused.Commands);
                        Assert.Null(refused.Activation);
                        Assert.Equal(authenticated, refused.UnsupportedFormat);
                        Assert.True(stale.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);
                        Assert.Equal(onDisk, File.ReadAllBytes(arrangement.CommandsPath));
                    }

                    arrangement.Course(out _, out _, out IRecordRead olderRead);
                    ActivationRead unread = olderRead.ReadActivation(arrangement.Root, arrangement.Binding,
                        arrangement.Cut(), CancellationToken.None);
                    Assert.Equal(RecordReadStatus.Unavailable, unread.Status);
                    Assert.Equal(RecordFault.Corrupt, unread.Fault);
                    Assert.Equal(authenticated, unread.UnsupportedFormat);
                    Assert.Null(unread.Activation);
                    Assert.Equal(onDisk, File.ReadAllBytes(arrangement.CommandsPath));
                }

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
