// ◆ Cases for ReviewBundleFormat: hand-written byte vectors for each file kind, field-by-field lossless round trips,
//   and refusal of truncated, trailing, versioned, mislabelled and out-of-range input.
using System;
using System.Linq;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Text;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    public sealed class ReviewBundleFormatUnitTest
    {
        [Fact]
        public void Foundation_ReadSelectionIsExplicitEvenForAZeroObservationExpiry_AndKeepsAllDescriptorFields()
        {
            var choices = new[] { null, BrowserReadSelection.None,
                new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty),
                new BrowserReadSelection(BrowserReadKind.ControlValue, null, null, ImmutableArray<string>.Empty),
                new BrowserReadSelection(BrowserReadKind.Visibility, null, null, ImmutableArray<string>.Empty),
                new BrowserReadSelection(BrowserReadKind.TableRow, "Key \uD800", "", ImmutableArray.Create("Second", "First")),
                new BrowserReadSelection(BrowserReadKind.TableRow, "", null, default(ImmutableArray<string>)) };
            foreach (BrowserReadSelection choice in choices)
            {
                ReviewFoundation f = SealedSourceValues.Foundation("manifest", null, ImmutableArray<IndexEntry>.Empty);
                CommandFact original = f.Timeline[0].Command;
                ProtectedCommandMeaning m = original.Admission.Meaning;
                var meaning = new ProtectedCommandMeaning(m.AuthoredId, m.Row, m.Intent, m.OriginalCommand, m.OriginalTarget, m.Group, m.SessionId, m.ProtectedInputDigest,
                    m.WaitIntent, m.Page, m.OriginalFields, m.CollectionRowKey, m.EffectiveTimeout, m.TimeoutSource, choice);
                var admission = new CommandAdmission(original.Admission.Reference, meaning, original.Admission.Classification, original.Admission.Started, original.Admission.Revision);
                var empty = new CommandObservations(null, ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty,
                    DiagnosticsCollection.NotCollected, ImmutableArray<ResultPoll>.Empty, null, null, false, false, TimeSpan.FromSeconds(1), null);
                var fact = new CommandFact(admission, CommandStage.Completed, null, new ObjectiveResult(ObjectiveResultKind.WaitExpired, empty), UncertaintyKind.None, null, ContinuationKind.Continue, 1, original.Revision);
                var selected = new ReviewFoundation(f.Content, f.Spine, ImmutableArray.Create(new TimelineEntry(TimelineEntryKind.Command, fact, null)), f.Index, f.Jobs, f.Triggers, f.Gaps, f.SourceManifestDigest);
                byte[] bytes = ReviewBundleFormat.EncodeFoundation(selected);
                ReviewFoundation found = ReviewBundleFormat.DecodeFoundation(bytes);
                SameFoundation(selected, found);
                Assert.Empty(found.Timeline[0].Command.Result.Observations.Details);
                Assert.Empty(found.Timeline[0].Command.Result.Observations.Polls);
                Assert.Equal(bytes, ReviewBundleFormat.EncodeFoundation(found));
                if (choice != null && choice.KeyColumn == "Key \uD800")
                {
                    int kind = TextOffset(bytes, choice.KeyColumn) - 4;
                    int count = kind + 4 + 5 + choice.KeyColumn.Length * 2 + 5 + choice.RowKey.Length * 2 + 1;
                    foreach (Tuple<int, byte[]> change in new[] { Tuple.Create(kind - 1, new byte[] { 2 }), Tuple.Create(kind, BitConverter.GetBytes(5)), Tuple.Create(count, BitConverter.GetBytes(int.MaxValue)) })
                    {
                        byte[] damaged = (byte[])bytes.Clone();
                        Array.Copy(change.Item2, 0, damaged, change.Item1, change.Item2.Length);
                        Assert.Null(ReviewBundleFormat.DecodeFoundation(damaged));
                    }
                }
            }
        }

        // [Constraint] Locate a literal UTF-16 text field in this case's output, independently of the decoder.
        private static int TextOffset(byte[] bytes, string text)
        {
            var pattern = new byte[5 + text.Length * 2];
            pattern[0] = 1;
            Array.Copy(BitConverter.GetBytes(text.Length), 0, pattern, 1, 4);
            for (int i = 0; i < text.Length; i++) { pattern[5 + i * 2] = (byte)text[i]; pattern[6 + i * 2] = (byte)(text[i] >> 8); }
            int found = -1;
            for (int i = 0; i + pattern.Length <= bytes.Length; i++)
            {
                int at = 0;
                while (at < pattern.Length && bytes[i + at] == pattern[at]) at++;
                if (at != pattern.Length) continue;
                Assert.Equal(-1, found);
                found = i;
            }
            Assert.True(found >= 0);
            return found;
        }
        [Fact]
        public void PriorVersion1Foundation_ReadsActualOldBytes_WithUnestablishedSelectors()
        {
            byte[] bytes = PriorReadSelectionBytes.Foundation();
            Assert.Equal("45b69c5d404d6e94dbbc579c11c8a8e3f6fc9b139a5c334a663f1420a50fa225", ReviewBundleFormat.Sha256(bytes));
            ReviewFoundation foundation = ReviewBundleFormat.DecodeFoundation(bytes);
            Assert.NotNull(foundation);
            Assert.Equal("c5ba6b7b18b3e82dbde0be2d5d7fe84b996ab35627dbd9154b7578c2509fb3e8", foundation.SourceManifestDigest);
            int commands = 0;
            foreach (TimelineEntry entry in foundation.Timeline)
            {
                if (entry.Kind != TimelineEntryKind.Command) continue;
                Assert.Null(entry.Command.Admission.Meaning.ReadSelection);
                commands++;
            }
            Assert.Equal(4, commands);
            // [Constraint] these real Version 1 bytes carry no attempt summary, so every sealed job in them reads it
            //   unavailable; a decode that invented a zero summary would fail here, and the bytes are never rewritten.
            Assert.All(foundation.Jobs, job => Assert.True(job == null || job.Attempts == null));
            Assert.Equal(2, ReviewBundleFormat.DecodeSeries(PriorReadSelectionBytes.Series()).Length);
            Assert.Equal(bytes, PriorReadSelectionBytes.Foundation());
        }
        // [Constraint] header "MBND", kind 3, version 1; present; reason SourcePayloadMismatch; one item; digest "d".
        private const string FailureVector =
            "4D 42 4E 44 03 01 00 00 00 " +
            "01 01 00 00 00 " +
            "01 01 00 00 00 " +
            "01 01 01 00 00 00 65 00 01 01 00 00 00 69 00 03 00 00 00 00 00 00 00 01 01 00 00 00 67 00 05 00 00 00 00 00 00 00 01 02 00 00 00 61 00 62 00 " +
            "01 01 00 00 00 64 00";

        // [Constraint] header kind 2; one present sample: CpuPercent Observed 12.5, CpuBusyTime Unavailable 0,
        //   CpuCapacityTime Absent 10 ticks, MemoryInUse Observed 256, MemoryAvailable Unavailable 0, FreeDisk
        //   Observed 1, Own present and empty, Observed: domain "c", source known, ticks 1 and 2, UTC Observed,
        //   2000-01-01 at +01:00 and at +00:00, Interval, precision 10 ticks.
        private const string SeriesVector =
            "4D 42 4E 44 02 01 00 00 00 " +
            "01 01 00 00 00 01 " +
            "00 00 00 00 00 00 00 00 00 00 29 40 " +
            "02 00 00 00 00 00 00 00 00 00 00 00 " +
            "01 00 00 00 0A 00 00 00 00 00 00 00 " +
            "00 00 00 00 00 01 00 00 00 00 00 00 " +
            "02 00 00 00 00 00 00 00 00 00 00 00 " +
            "00 00 00 00 01 00 00 00 00 00 00 00 " +
            "01 00 00 00 00 " +
            "01 01 01 00 00 00 63 00 01 01 00 00 00 00 00 00 00 02 00 00 00 00 00 00 00 00 00 00 00 " +
            "00 40 E4 47 02 22 C1 08 00 68 C4 61 08 00 00 00 " +
            "00 40 E4 47 02 22 C1 08 00 00 00 00 00 00 00 00 " +
            "01 00 00 00 0A 00 00 00 00 00 00 00";

        // [Constraint] header kind 1; present; Success; spine "x" with no references or terminal, series (2, "s", 7),
        //   policy NoConfiguredCoverage without digest or terms, reason None, completeness Unknown, limits ["L"];
        //   timeline, index and triggers present and empty, jobs missing, gaps present and empty, digest "d".
        private const string FoundationVector =
            "4D 42 4E 44 01 01 00 00 00 " +
            "01 00 00 00 00 " +
            "01 01 01 00 00 00 78 00 00 00 " +
            "01 02 00 00 00 00 00 00 00 01 01 00 00 00 73 00 07 00 00 00 00 00 00 00 " +
            "01 01 00 00 00 00 00 00 00 00 00 " +
            "02 00 00 00 01 01 00 00 00 01 01 00 00 00 4C 00 " +
            "01 00 00 00 00 01 00 00 00 00 00 01 00 00 00 00 01 00 00 00 00 " +
            "01 01 00 00 00 64 00";

        [Fact]
        public void EncodeFailure_WritesTheLiteralVector_AndDecodesItBack()
        {
            var failure = new PublicationFailure(PublicationFailureReason.SourcePayloadMismatch,
                ImmutableArray.Create(new EvidenceReference("e", "i", 3, "g", 5, "ab")), "d");

            byte[] encoded = ReviewBundleFormat.EncodeFailure(failure);
            PublicationFailure decoded = ReviewBundleFormat.DecodeFailure(Bytes(FailureVector));

            Assert.Equal(CurrentVersionVector(FailureVector), encoded);
            Assert.Equal(PublicationFailureReason.SourcePayloadMismatch, decoded.Reason);
            Assert.Equal("d", decoded.ManifestDigest);
            SameReference(failure.Items[0], Assert.Single(decoded.Items));
        }

        [Fact]
        public void EncodeSeries_WritesTheLiteralVector_AndDecodesItBack()
        {
            var observed = new ObservationTime("c", true, 1, 2, Disposition.Observed, new DateTimeOffset(630822816000000000, TimeSpan.FromHours(1)),
                new DateTimeOffset(630822816000000000, TimeSpan.Zero), TimeShape.Interval, TimeSpan.FromTicks(10));
            var sample = new MachineSample(new Measured<double>(Disposition.Observed, 12.5), new Measured<TimeSpan>(Disposition.Unavailable, TimeSpan.Zero),
                new Measured<TimeSpan>(Disposition.Absent, TimeSpan.FromTicks(10)), new Measured<long>(Disposition.Observed, 256), new Measured<long>(Disposition.Unavailable, 0),
                new Measured<long>(Disposition.Observed, 1), ImmutableArray<OwnProcessSample>.Empty, observed);

            byte[] encoded = ReviewBundleFormat.EncodeSeries(ImmutableArray.Create(sample));
            ImmutableArray<MachineSample> decoded = ReviewBundleFormat.DecodeSeries(Bytes(SeriesVector));

            Assert.Equal(CurrentVersionVector(SeriesVector), encoded);
            SameSample(sample, Assert.Single(decoded));
        }

        [Fact]
        public void EncodeFoundation_WritesTheLiteralVector_AndDecodesItBack()
        {
            var spine = new ExecutionSpine("x", null, null, new SampleSeriesReference(2, "s", 7),
                new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, null, null, InvalidSettingsReason.None), Completeness.Unknown, ImmutableArray.Create("L"));
            var foundation = new ReviewFoundation(ContentKind.Success, spine, ImmutableArray<TimelineEntry>.Empty, ImmutableArray<IndexEntry>.Empty,
                default(ImmutableArray<SealedJob>), ImmutableArray<TriggerFact>.Empty, ImmutableArray<EvidenceGap>.Empty, "d");

            byte[] encoded = ReviewBundleFormat.EncodeFoundation(foundation);
            ReviewFoundation decoded = ReviewBundleFormat.DecodeFoundation(Bytes(FoundationVector));

            Assert.Equal(CurrentVersionVector(FoundationVector), encoded);
            SameFoundation(foundation, decoded);
            Assert.True(decoded.Jobs.IsDefault);
            Assert.False(decoded.Triggers.IsDefault);
        }

        // [Constraint] a sealed job whose Windows array is missing (not set) or present and empty still writes every
        //   later field, so the reader stays aligned: each of those jobs round-trips with a present summary and with
        //   none, missing stays distinguishable from empty, and the triggers row after the jobs survives intact. A
        //   writer that skipped the summary for such a job would desynchronise the whole foundation, which is what
        //   this case discriminates.
        [Fact]
        public void Foundation_RoundTripsAJobWithMissingOrEmptyWindows_WithAndWithoutAnAttemptSummary()
        {
            var job = new JobRef(SealedSourceValues.ExecutionId, "job-w", "trigger-w", 13);
            var producer = new ProducerRef(SealedSourceValues.ExecutionId, "producer-w", EvidenceSourceKind.FailureVideo, 6);
            var shapes = new[]
            {
                new SealedJob(job, producer, TriggerClass.BlockingFailure, JobDisposition.Pending, null, null, default(ImmutableArray<JobWindow>), SealedSourceValues.Attempts()),
                new SealedJob(job, producer, TriggerClass.BlockingFailure, JobDisposition.Pending, null, null, default(ImmutableArray<JobWindow>), null),
                new SealedJob(job, producer, TriggerClass.BlockingFailure, JobDisposition.Completed, null, null, ImmutableArray<JobWindow>.Empty, SealedSourceValues.Attempts()),
                new SealedJob(job, producer, TriggerClass.BlockingFailure, JobDisposition.Completed, null, null, ImmutableArray<JobWindow>.Empty, null),
            };
            foreach (SealedJob shape in shapes)
            {
                ReviewFoundation source = SealedSourceValues.Foundation("manifest-w", null, ImmutableArray<IndexEntry>.Empty);
                var one = new ReviewFoundation(source.Content, source.Spine, source.Timeline, source.Index, ImmutableArray.Create(shape), source.Triggers, source.Gaps, source.SourceManifestDigest);

                byte[] encoded = ReviewBundleFormat.EncodeFoundation(one);
                ReviewFoundation decoded = ReviewBundleFormat.DecodeFoundation(encoded);

                Assert.NotNull(decoded);
                SameFoundation(one, decoded);
                Assert.Equal(shape.Windows.IsDefault, decoded.Jobs[0].Windows.IsDefault);
                Assert.Equal(shape.Attempts == null, decoded.Jobs[0].Attempts == null);
                Assert.Equal(source.Triggers.Length, decoded.Triggers.Length);
                Assert.Equal(encoded, ReviewBundleFormat.EncodeFoundation(decoded));
            }
        }

        // [Constraint] every field of every shape the foundation carries is set apart from its neighbours, so a field
        //   dropped or swapped by either direction fails its own comparison.
        [Fact]
        public void Foundation_RoundTripsEveryFieldExactly()
        {
            var index = ImmutableArray.Create(SealedSourceValues.Entry(SealedSourceValues.Item("item-1", new byte[] { 1 }), SealedPayload.Present, true), null);
            ReviewFoundation foundation = SealedSourceValues.Foundation("digest", new SampleSeriesReference(3, "series", 4), index);

            byte[] encoded = ReviewBundleFormat.EncodeFoundation(foundation);
            ReviewFoundation decoded = ReviewBundleFormat.DecodeFoundation(encoded);

            SameFoundation(foundation, decoded);
            Assert.Equal(encoded, ReviewBundleFormat.EncodeFoundation(decoded));
        }

        [Fact]
        public void Foundation_KeepsTheKnownBoundaryProcess_InThePublishedTimeline()
        {
            var birth = new DateTimeOffset(2026, 10, 26, 12, 34, 56, TimeSpan.FromMinutes(330)).AddTicks(17);
            var known = new LifecycleFact("loss:1", LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome,
                BoundaryObservationKind.StopObserved, ObservedEffect.None, TerminalDeliveryStanding.None, null,
                new ParticipantIdentity(7002, birth, "BrowserMember"), null, SealedSourceValues.Time(20),
                SealedSourceValues.Time(7), null, OwnClosureScope.None, null, new ObservedSession("session-1", 3), null, 2);
            var unknown = new LifecycleFact("loss:2", LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome,
                BoundaryObservationKind.Disconnected, ObservedEffect.None, TerminalDeliveryStanding.None, null, null,
                null, SealedSourceValues.Time(21), null, null, OwnClosureScope.None, null, null, null, 3);
            ReviewFoundation basis = SealedSourceValues.Foundation("retained-source-digest", null, ImmutableArray<IndexEntry>.Empty);
            var timeline = ImmutableArray.Create(new TimelineEntry(TimelineEntryKind.Lifecycle, null, known),
                new TimelineEntry(TimelineEntryKind.Lifecycle, null, unknown));
            var foundation = new ReviewFoundation(basis.Content, basis.Spine, timeline, basis.Index, basis.Jobs,
                basis.Triggers, basis.Gaps, basis.SourceManifestDigest);

            ReviewFoundation found = ReviewBundleFormat.DecodeFoundation(ReviewBundleFormat.EncodeFoundation(foundation));

            Assert.NotNull(found);
            Assert.Equal("retained-source-digest", found.SourceManifestDigest);
            Assert.Equal(7002, found.Timeline[0].Lifecycle.Participant.Pid);
            Assert.Equal(birth.Ticks, found.Timeline[0].Lifecycle.Participant.StartTime.Ticks);
            Assert.Equal(birth.Offset, found.Timeline[0].Lifecycle.Participant.StartTime.Offset);
            Assert.Equal("BrowserMember", found.Timeline[0].Lifecycle.Participant.Role);
            Assert.Null(found.Timeline[1].Lifecycle.Participant);
            SameFoundation(foundation, found);
        }

        [Fact]
        public void Series_RoundTripsEveryFieldExactly()
        {
            ImmutableArray<MachineSample> samples = SealedSourceValues.Samples(5);

            byte[] encoded = ReviewBundleFormat.EncodeSeries(samples);
            ImmutableArray<MachineSample> decoded = ReviewBundleFormat.DecodeSeries(encoded);

            Assert.Equal(samples.Length, decoded.Length);
            for (int i = 0; i < samples.Length; i++) SameSample(samples[i], decoded[i]);
            Assert.True(double.IsNaN(decoded[2].Own[0].CpuPercentOfMachine.Value));
            Assert.Equal(encoded, ReviewBundleFormat.EncodeSeries(decoded));
            Assert.Empty(ReviewBundleFormat.DecodeSeries(ReviewBundleFormat.EncodeSeries(ImmutableArray<MachineSample>.Empty)));
            Assert.True(ReviewBundleFormat.DecodeSeries(ReviewBundleFormat.EncodeSeries(default(ImmutableArray<MachineSample>))).IsDefault);
        }

        // [Constraint] each prefix of a valid file and each single trailing byte is refused, never partially decoded.
        [Fact]
        public void Decode_RefusesEveryTruncationAndATrailingByte()
        {
            foreach (string vector in new[] { FailureVector, SeriesVector, FoundationVector })
            {
                byte[] whole = Bytes(vector);
                for (int length = 0; length < whole.Length; length++)
                {
                    var prefix = new byte[length];
                    Array.Copy(whole, prefix, length);
                    AssertRefused(prefix);
                }
                var longer = new byte[whole.Length + 1];
                Array.Copy(whole, longer, whole.Length);
                AssertRefused(longer);
            }
            AssertRefused(null);
        }

        [Fact]
        public void Decode_RefusesAnotherMagicKindOrVersion()
        {
            byte[] magic = Bytes(FailureVector);
            magic[3] = (byte)'E';
            // [Constraint] one past the highest written version, so this refusal names whatever is actually
            //   unsupported and cannot become a successful decode when the writer advances.
            byte[] version = Bytes(FailureVector);
            version[5] = (byte)(ReviewBundleFormat.Version + 1);

            Assert.Null(ReviewBundleFormat.DecodeFailure(magic));
            Assert.Null(ReviewBundleFormat.DecodeFailure(version));
            Assert.Null(ReviewBundleFormat.DecodeFoundation(Bytes(FailureVector)));
            Assert.True(ReviewBundleFormat.DecodeSeries(Bytes(FoundationVector)).IsDefault);
            Assert.Null(ReviewBundleFormat.DecodeFailure(Bytes(SeriesVector)));
        }

        // [Constraint] the byte offsets name fields of the literal vectors above: the failure's reason (10) and its
        //   presence byte (9), the sample's first disposition (15), its observed SourceKnown bool (100), the observed
        //   UTC-before offset (129: 1 hour, made one tick more), and the foundation's content kind (10). A bool byte 2
        //   would otherwise read as false and decode without any other error.
        [Fact]
        public void Decode_RefusesOutOfRangeEnumsPresenceBytesAndDateTimeOffsets()
        {
            byte[] reason = Bytes(FailureVector);
            reason[10] = 4;
            byte[] presence = Bytes(FailureVector);
            presence[9] = 2;
            byte[] known = Bytes(SeriesVector);
            known[100] = 2;
            byte[] disposition = Bytes(SeriesVector);
            disposition[15] = 3;
            byte[] offset = Bytes(SeriesVector);
            offset[129] = 1;
            byte[] content = Bytes(FoundationVector);
            content[10] = 2;

            Assert.Null(ReviewBundleFormat.DecodeFailure(reason));
            Assert.Null(ReviewBundleFormat.DecodeFailure(presence));
            Assert.True(ReviewBundleFormat.DecodeSeries(known).IsDefault);
            Assert.Equal(1, Bytes(SeriesVector)[100]);
            Assert.True(ReviewBundleFormat.DecodeSeries(disposition).IsDefault);
            Assert.True(ReviewBundleFormat.DecodeSeries(offset).IsDefault);
            Assert.Null(ReviewBundleFormat.DecodeFoundation(content));
            Assert.Equal(0x68, Bytes(SeriesVector)[130]);
        }

        [Fact]
        public void Encode_RefusesAnEnumValueTheVersionDoesNotDefine()
        {
            var failure = new PublicationFailure((PublicationFailureReason)4, ImmutableArray<EvidenceReference>.Empty, "d");
            var negative = new PublicationFailure((PublicationFailureReason)(-1), ImmutableArray<EvidenceReference>.Empty, "d");

            Assert.Throws<ArgumentException>(() => ReviewBundleFormat.EncodeFailure(failure));
            Assert.Throws<ArgumentException>(() => ReviewBundleFormat.EncodeFailure(negative));
        }

        // [Constraint] Version 1 carries exactly the four declared reasons as 0 to 3 (byte 10 of the failure vector):
        //   each round-trips as itself, and the unknown discriminators 4 and -1 are refused.
        [Fact]
        public void Failure_RoundTripsEachDeclaredReason_AndRefusesAnUnknownDiscriminator()
        {
            var reasons = new[] { PublicationFailureReason.SourcePayloadLost, PublicationFailureReason.SourcePayloadMismatch, PublicationFailureReason.SeriesUnreadable, PublicationFailureReason.SeriesMismatch };
            for (int i = 0; i < reasons.Length; i++)
            {
                byte[] encoded = ReviewBundleFormat.EncodeFailure(new PublicationFailure(reasons[i], ImmutableArray<EvidenceReference>.Empty, "d"));
                Assert.Equal(i, encoded[10]);
                Assert.Equal(reasons[i], ReviewBundleFormat.DecodeFailure(encoded).Reason);
            }
            byte[] mismatch = Bytes(FailureVector);
            mismatch[10] = 3;
            byte[] four = Bytes(FailureVector);
            four[10] = 4;
            byte[] minusOne = Bytes(FailureVector);
            for (int i = 10; i < 14; i++) minusOne[i] = 0xFF;

            Assert.Equal(PublicationFailureReason.SeriesMismatch, ReviewBundleFormat.DecodeFailure(mismatch).Reason);
            Assert.Null(ReviewBundleFormat.DecodeFailure(four));
            Assert.Null(ReviewBundleFormat.DecodeFailure(minusOne));
        }

        // [Constraint] each encoded enum's declared values are exactly 0 to the format's member count - 1, so a member
        //   added, removed or renumbered upstream fails here and forces a new Version.
        [Fact]
        public void MemberCounts_MatchEveryEncodedEnum()
        {
            Members(typeof(PublicationFailureReason), ReviewBundleFormat.PublicationFailureReasonMembers, "PublicationFailureReason");
            Members(typeof(ContentKind), ReviewBundleFormat.ContentKindMembers, "ContentKind");
            Members(typeof(Completeness), ReviewBundleFormat.CompletenessMembers, "Completeness");
            Members(typeof(TerminalOutcome), ReviewBundleFormat.TerminalOutcomeMembers, "TerminalOutcome");
            Members(typeof(BasisKind), ReviewBundleFormat.BasisKindMembers, "BasisKind");
            Members(typeof(FrozenPolicyKind), ReviewBundleFormat.FrozenPolicyKindMembers, "FrozenPolicyKind");
            Members(typeof(InvalidSettingsReason), ReviewBundleFormat.InvalidSettingsReasonMembers, "InvalidSettingsReason");
            Members(typeof(EvidenceSourceKind), ReviewBundleFormat.EvidenceSourceKindMembers, "EvidenceSourceKind");
            Members(typeof(EvidenceRequirement), ReviewBundleFormat.EvidenceRequirementMembers, "EvidenceRequirement");
            Members(typeof(TriggerClass), ReviewBundleFormat.TriggerClassMembers, "TriggerClass");
            Members(typeof(TimelineEntryKind), ReviewBundleFormat.TimelineEntryKindMembers, "TimelineEntryKind");
            Members(typeof(EffectiveClassification), ReviewBundleFormat.EffectiveClassificationMembers, "EffectiveClassification");
            Members(typeof(CommandStage), ReviewBundleFormat.CommandStageMembers, "CommandStage");
            Members(typeof(EffectReason), ReviewBundleFormat.EffectReasonMembers, "EffectReason");
            Members(typeof(ObjectiveResultKind), ReviewBundleFormat.ObjectiveResultKindMembers, "ObjectiveResultKind");
            Members(typeof(UncertaintyKind), ReviewBundleFormat.UncertaintyKindMembers, "UncertaintyKind");
            Members(typeof(ContinuationKind), ReviewBundleFormat.ContinuationKindMembers, "ContinuationKind");
            Members(typeof(CommandIntent), ReviewBundleFormat.CommandIntentMembers, "CommandIntent");
            Members(typeof(BrowserReadKind), ReviewBundleFormat.BrowserReadKindMembers, "BrowserReadKind");
            Members(typeof(WaitIntent), ReviewBundleFormat.WaitIntentMembers, "WaitIntent");
            Members(typeof(DiagnosticsCollection), ReviewBundleFormat.DiagnosticsCollectionMembers, "DiagnosticsCollection");
            Members(typeof(Disposition), ReviewBundleFormat.DispositionMembers, "Disposition");
            Members(typeof(LifecycleFactKind), ReviewBundleFormat.LifecycleFactKindMembers, "LifecycleFactKind");
            Members(typeof(BoundaryKind), ReviewBundleFormat.BoundaryKindMembers, "BoundaryKind");
            Members(typeof(BoundaryObservationKind), ReviewBundleFormat.BoundaryObservationKindMembers, "BoundaryObservationKind");
            Members(typeof(ObservedEffect), ReviewBundleFormat.ObservedEffectMembers, "ObservedEffect");
            Members(typeof(TerminalDeliveryStanding), ReviewBundleFormat.TerminalDeliveryStandingMembers, "TerminalDeliveryStanding");
            Members(typeof(OwnClosureScope), ReviewBundleFormat.OwnClosureScopeMembers, "OwnClosureScope");
            Members(typeof(ItemRole), ReviewBundleFormat.ItemRoleMembers, "ItemRole");
            Members(typeof(SealedPayload), ReviewBundleFormat.SealedPayloadMembers, "SealedPayload");
            Members(typeof(JobDisposition), ReviewBundleFormat.JobDispositionMembers, "JobDisposition");
            Members(typeof(TriggerSourceKind), ReviewBundleFormat.TriggerSourceKindMembers, "TriggerSourceKind");
            Members(typeof(GapKind), ReviewBundleFormat.GapKindMembers, "GapKind");
            Members(typeof(OwnedScopeKind), ReviewBundleFormat.OwnedScopeKindMembers, "OwnedScopeKind");
            Members(typeof(TimeShape), ReviewBundleFormat.TimeShapeMembers, "TimeShape");
            Members(typeof(AttemptState), ReviewBundleFormat.AttemptStateMembers, "AttemptState");
        }

        // [Constraint] the path digests the item id, inventory revision, generation and sealed digest: another
        //   execution or length shares the path (the namespace is the execution's, the length is verified on read),
        //   another revision, generation or digest does not.
        [Fact]
        public void PayloadPath_IsAStableDigestPathPerSealedIdentity_AndSha256IsTheStandardDigest()
        {
            var item = new EvidenceReference("e", "item/../../x", 1, "g", 3, "aa");
            string path = ReviewBundleFormat.PayloadPath(item);

            Assert.StartsWith("payloads/", path);
            Assert.Equal(9 + 64, path.Length);
            for (int i = 9; i < path.Length; i++) Assert.True(path[i] >= '0' && path[i] <= '9' || path[i] >= 'a' && path[i] <= 'f');
            Assert.Equal(path, ReviewBundleFormat.PayloadPath(new EvidenceReference("other", "item/../../x", 1, "g", 4, "aa")));
            Assert.NotEqual(path, ReviewBundleFormat.PayloadPath(new EvidenceReference("e", "item/../../x", 2, "g", 3, "aa")));
            Assert.NotEqual(path, ReviewBundleFormat.PayloadPath(new EvidenceReference("e", "item/../../x", 1, "h", 3, "aa")));
            Assert.NotEqual(path, ReviewBundleFormat.PayloadPath(new EvidenceReference("e", "item/../../x", 1, "g", 3, "ab")));
            Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", ReviewBundleFormat.Sha256(Encoding.ASCII.GetBytes("abc")));
        }

        // [Constraint] the immutable-array digest equals the byte-array one (empty, one byte, and larger arrays) and
        //   refuses a default array.
        [Fact]
        public void Sha256_OfAnImmutableArray_EqualsTheByteArrayDigest()
        {
            foreach (int length in new[] { 0, 1, 81920, 2 * 81920 + 13 })
            {
                var bytes = new byte[length];
                for (int i = 0; i < length; i++) bytes[i] = (byte)(i * 7 + i / 251);
                Assert.Equal(ReviewBundleFormat.Sha256(bytes), ReviewBundleFormat.Sha256(ImmutableArray.Create(bytes)));
            }
            Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", ReviewBundleFormat.Sha256(ImmutableArray.Create(Encoding.ASCII.GetBytes("abc"))));
            Assert.Throws<ArgumentException>(() => ReviewBundleFormat.Sha256(default(ImmutableArray<byte>)));
        }

        private static void Members(Type type, int count, string name)
        {
            var values = new List<int>();
            foreach (object value in Enum.GetValues(type)) values.Add(Convert.ToInt32(value));
            values.Sort();
            Assert.True(values.Count == count, name + " declares " + values.Count + " members; the format counts " + count + ".");
            for (int i = 0; i < values.Count; i++) Assert.True(values[i] == i, name + " is not numbered 0 to " + (count - 1) + ".");
        }

        private static void AssertRefused(byte[] bytes)
        {
            Assert.Null(ReviewBundleFormat.DecodeFailure(bytes));
            Assert.True(ReviewBundleFormat.DecodeSeries(bytes).IsDefault);
            Assert.Null(ReviewBundleFormat.DecodeFoundation(bytes));
        }

        // [Constraint] These three vectors have no command meaning and no sealed job, so Versions 2 and 3 changed only
        //   their declared header. The current version is pinned here as a literal, not taken from the encoder's own
        //   constant, so a later version must be written here deliberately; the original literal Version 1 vectors
        //   above remain independent read controls.
        private static byte[] CurrentVersionVector(string hex)
        {
            byte[] bytes = Bytes(hex);
            Assert.Equal(1, bytes[5]);
            bytes[5] = 3;
            return bytes;
        }

        private static byte[] Bytes(string hex)
        {
            string[] parts = hex.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var bytes = new byte[parts.Length];
            for (int i = 0; i < parts.Length; i++) bytes[i] = Convert.ToByte(parts[i], 16);
            return bytes;
        }

        internal static void SameFoundation(ReviewFoundation e, ReviewFoundation a)
        {
            if (Nulls(e, a)) return;
            Assert.Equal(e.Content, a.Content);
            SameSpine(e.Spine, a.Spine);
            Each(e.Timeline, a.Timeline, SameTimeline);
            Each(e.Index, a.Index, SameIndex);
            Each(e.Jobs, a.Jobs, SameJob);
            Each(e.Triggers, a.Triggers, SameTrigger);
            Each(e.Gaps, a.Gaps, SameGap);
            Assert.Equal(e.SourceManifestDigest, a.SourceManifestDigest);
        }

        private static void SameSpine(ExecutionSpine e, ExecutionSpine a)
        {
            if (Nulls(e, a)) return;
            Assert.Equal(e.ExecutionId, a.ExecutionId);
            if (!Nulls(e.ExternalReferences, a.ExternalReferences))
            {
                Assert.Equal(e.ExternalReferences.Run, a.ExternalReferences.Run);
                Assert.Equal(e.ExternalReferences.Test, a.ExternalReferences.Test);
                Assert.Equal(e.ExternalReferences.Attempt, a.ExternalReferences.Attempt);
            }
            if (!Nulls(e.Terminal, a.Terminal))
            {
                Assert.Equal(e.Terminal.Identity, a.Terminal.Identity);
                Assert.Equal(e.Terminal.Outcome, a.Terminal.Outcome);
                Assert.Equal(e.Terminal.AdmittedThroughSequence, a.Terminal.AdmittedThroughSequence);
                Assert.Equal(e.Terminal.Revision, a.Terminal.Revision);
                SameTime(e.Terminal.Observed, a.Terminal.Observed);
                if (!Nulls(e.Terminal.Basis, a.Terminal.Basis))
                {
                    Assert.Equal(e.Terminal.Basis.Kind, a.Terminal.Basis.Kind);
                    Assert.Equal(e.Terminal.Basis.FactId, a.Terminal.Basis.FactId);
                }
            }
            if (!Nulls(e.Series, a.Series))
            {
                Assert.Equal(e.Series.Count, a.Series.Count);
                Assert.Equal(e.Series.Sha256, a.Series.Sha256);
                Assert.Equal(e.Series.Revision, a.Series.Revision);
            }
            SamePolicy(e.Policy, a.Policy);
            Assert.Equal(e.Completeness, a.Completeness);
            Each(e.CoverageLimits, a.CoverageLimits, (x, y) => Assert.Equal(x, y));
        }

        private static void SamePolicy(FrozenPolicyResolution e, FrozenPolicyResolution a)
        {
            if (Nulls(e, a)) return;
            Assert.Equal(e.Kind, a.Kind);
            Assert.Equal(e.Digest, a.Digest);
            Assert.Equal(e.InvalidReason, a.InvalidReason);
            if (Nulls(e.Terms, a.Terms)) return;
            Assert.Equal(e.Terms.SchemaVersion, a.Terms.SchemaVersion);
            Each(e.Terms.Obligations, a.Terms.Obligations, SameObligation);
            CaptureTerms c = e.Terms.Capture, d = a.Terms.Capture;
            if (!Nulls(c, d))
            {
                Assert.Equal(new object[] { c.FrameCadence, c.FrameWidth, c.FrameHeight, c.JpegQuality, c.MaxJpegBytes, c.LeadIn, c.ActiveProtectionMaximum, c.MaxFramesPerWindow, c.MaxWindows, c.MaxExecutionFrames, c.EvidenceByteBound, c.RequiredReserveBytes, c.SampleCadence, c.MaxOwedRecords },
                    new object[] { d.FrameCadence, d.FrameWidth, d.FrameHeight, d.JpegQuality, d.MaxJpegBytes, d.LeadIn, d.ActiveProtectionMaximum, d.MaxFramesPerWindow, d.MaxWindows, d.MaxExecutionFrames, d.EvidenceByteBound, d.RequiredReserveBytes, d.SampleCadence, d.MaxOwedRecords });
            }
            VideoSpecification v = e.Terms.Video, w = a.Terms.Video;
            if (!Nulls(v, w))
            {
                Assert.Equal(new object[] { v.Width, v.Height, v.FramesPerSecond, v.TargetBitsPerSecond, v.MaxVideoBytes, v.QueueFrames, v.QueueBytes, v.MaxVideoJobs },
                    new object[] { w.Width, w.Height, w.FramesPerSecond, w.TargetBitsPerSecond, w.MaxVideoBytes, w.QueueFrames, w.QueueBytes, w.MaxVideoJobs });
            }
            AdmissionTerms m = e.Terms.Admission, n = a.Terms.Admission;
            if (!Nulls(m, n))
            {
                Assert.Equal(new object[] { m.StartBelowCpuPercent, m.PauseAtCpuPercent, m.ExclusionScope, m.WorkerIdleBound }, new object[] { n.StartBelowCpuPercent, n.PauseAtCpuPercent, n.ExclusionScope, n.WorkerIdleBound });
            }
        }

        private static void SameObligation(EvidenceObligation e, EvidenceObligation a)
        {
            if (Nulls(e, a)) return;
            Assert.Equal(e.Source, a.Source);
            Assert.Equal(e.Requirement, a.Requirement);
            Assert.Equal(e.TriggerClass, a.TriggerClass);
        }

        private static void SameTimeline(TimelineEntry e, TimelineEntry a)
        {
            if (Nulls(e, a)) return;
            Assert.Equal(e.Kind, a.Kind);
            SameCommand(e.Command, a.Command);
            SameLifecycle(e.Lifecycle, a.Lifecycle);
        }

        private static void SameCommand(CommandFact e, CommandFact a)
        {
            if (Nulls(e, a)) return;
            if (!Nulls(e.Admission, a.Admission))
            {
                SameCommandRef(e.Admission.Reference, a.Admission.Reference);
                ProtectedCommandMeaning m = e.Admission.Meaning, n = a.Admission.Meaning;
                if (!Nulls(m, n))
                {
                    Assert.Equal(new object[] { m.AuthoredId, m.Row, m.Intent, m.OriginalCommand, m.OriginalTarget, m.Group, m.SessionId, m.ProtectedInputDigest, m.WaitIntent, m.Page, m.CollectionRowKey, m.EffectiveTimeout, m.TimeoutSource },
                        new object[] { n.AuthoredId, n.Row, n.Intent, n.OriginalCommand, n.OriginalTarget, n.Group, n.SessionId, n.ProtectedInputDigest, n.WaitIntent, n.Page, n.CollectionRowKey, n.EffectiveTimeout, n.TimeoutSource });
                    if (m.ReadSelection == null) Assert.Null(n.ReadSelection);
                    else
                    {
                        Assert.NotNull(n.ReadSelection);
                        Assert.Equal(m.ReadSelection.Kind, n.ReadSelection.Kind);
                        Assert.Equal(m.ReadSelection.KeyColumn, n.ReadSelection.KeyColumn);
                        Assert.Equal(m.ReadSelection.RowKey, n.ReadSelection.RowKey);
                        Assert.Equal(m.ReadSelection.Columns.IsDefault, n.ReadSelection.Columns.IsDefault);
                        if (!m.ReadSelection.Columns.IsDefault) Assert.Equal(m.ReadSelection.Columns.ToArray(), n.ReadSelection.Columns.ToArray());
                    }
                    Each(m.OriginalFields, n.OriginalFields, (x, y) => Assert.Equal(x, y));
                }
                Assert.Equal(e.Admission.Classification, a.Admission.Classification);
                SameTime(e.Admission.Started, a.Admission.Started);
                Assert.Equal(e.Admission.Revision, a.Admission.Revision);
            }
            Assert.Equal(e.Stage, a.Stage);
            if (!Nulls(e.Issuance, a.Issuance))
            {
                Assert.Equal(new object[] { e.Issuance.AttemptId, e.Issuance.Reason, e.Issuance.Justification, e.Issuance.IssuedRevision },
                    new object[] { a.Issuance.AttemptId, a.Issuance.Reason, a.Issuance.Justification, a.Issuance.IssuedRevision });
            }
            if (!Nulls(e.Result, a.Result))
            {
                Assert.Equal(e.Result.Kind, a.Result.Kind);
                SameObservations(e.Result.Observations, a.Result.Observations);
            }
            Assert.Equal(e.Uncertainty, a.Uncertainty);
            SameObservations(e.Observations, a.Observations);
            Assert.Equal(e.Continuation, a.Continuation);
            Assert.Equal(e.SoftFailureCount, a.SoftFailureCount);
            Assert.Equal(e.Revision, a.Revision);
        }

        private static void SameObservations(CommandObservations e, CommandObservations a)
        {
            if (Nulls(e, a)) return;
            Assert.Equal(e.ProviderCode, a.ProviderCode);
            Each(e.Details, a.Details, (x, y) =>
            {
                if (Nulls(x, y)) return;
                Assert.Equal(new object[] { x.Identity, x.ParentIdentity, x.Stage, x.Observation }, new object[] { y.Identity, y.ParentIdentity, y.Stage, y.Observation });
                SameTime(x.Observed, y.Observed);
                Each(x.Cells, y.Cells, (c, d) =>
                {
                    if (Nulls(c, d)) return;
                    Assert.Equal(new object[] { c.Row, c.Column, c.ProtectedExpected, c.Observation, c.ProtectedObserved, c.Matcher, c.Matched },
                        new object[] { d.Row, d.Column, d.ProtectedExpected, d.Observation, d.ProtectedObserved, d.Matcher, d.Matched });
                });
            });
            Each(e.Diagnostics, a.Diagnostics, (x, y) =>
            {
                if (Nulls(x, y)) return;
                Assert.Equal(new object[] { x.Kind, x.Message, x.OmittedBytes }, new object[] { y.Kind, y.Message, y.OmittedBytes });
                SameTime(x.Observed, y.Observed);
            });
            Assert.Equal(e.DiagnosticsCollection, a.DiagnosticsCollection);
            Each(e.Polls, a.Polls, (x, y) =>
            {
                if (Nulls(x, y)) return;
                Assert.Equal(new object[] { x.Index, x.Satisfied }, new object[] { y.Index, y.Satisfied });
                SameTime(x.Observed, y.Observed);
            });
            SameSession(e.Session, a.Session);
            SameTime(e.EffectStarted, a.EffectStarted);
            Assert.Equal(e.EffectObserved, a.EffectObserved);
            Assert.Equal(e.CompletionObserved, a.CompletionObserved);
            Assert.Equal(e.Elapsed, a.Elapsed);
            SameTime(e.Observed, a.Observed);
        }

        private static void SameLifecycle(LifecycleFact e, LifecycleFact a)
        {
            if (Nulls(e, a)) return;
            Assert.Equal(new object[] { e.Identity, e.Kind, e.Boundary, e.Observation, e.Effect, e.Delivery, e.ParticipantId, e.ClosureScope, e.Revision },
                new object[] { a.Identity, a.Kind, a.Boundary, a.Observation, a.Effect, a.Delivery, a.ParticipantId, a.ClosureScope, a.Revision });
            if (!Nulls(e.Participant, a.Participant))
            {
                Assert.Equal(new object[] { e.Participant.Pid, e.Participant.StartTime, e.Participant.StartTime.Offset, e.Participant.Role },
                    new object[] { a.Participant.Pid, a.Participant.StartTime, a.Participant.StartTime.Offset, a.Participant.Role });
            }
            SameCommandRef(e.Command, a.Command);
            SameTime(e.Observed, a.Observed);
            SameTime(e.Source, a.Source);
            SameTime(e.OwnClosureBegan, a.OwnClosureBegan);
            SameSession(e.ClosureTarget, a.ClosureTarget);
            SameSession(e.Session, a.Session);
            if (!Nulls(e.AuthorityEnd, a.AuthorityEnd))
            {
                Assert.Equal(e.AuthorityEnd.OriginalEpoch, a.AuthorityEnd.OriginalEpoch);
                Assert.Equal(e.AuthorityEnd.SupersedingEpoch, a.AuthorityEnd.SupersedingEpoch);
            }
        }

        internal static void SameIndex(IndexEntry e, IndexEntry a)
        {
            if (Nulls(e, a)) return;
            SameReference(e.Item, a.Item);
            SameProducer(e.Producer, a.Producer);
            SameOccurrence(e.Occurrence, a.Occurrence);
            Each(e.Uses, a.Uses, (x, y) =>
            {
                if (Nulls(x, y)) return;
                Assert.Equal(new object[] { x.Role, x.Requirement, x.WindowId, x.TriggerClass }, new object[] { y.Role, y.Requirement, y.WindowId, y.TriggerClass });
                SameCommandRef(x.Command, y.Command);
            });
            Assert.Equal(e.Payload, a.Payload);
            Assert.Equal(e.ReviewCopy, a.ReviewCopy);
        }

        private static void SameJob(SealedJob e, SealedJob a)
        {
            if (Nulls(e, a)) return;
            SameJobRef(e.Job, a.Job);
            SameProducer(e.Producer, a.Producer);
            Assert.Equal(e.TriggerClass, a.TriggerClass);
            Assert.Equal(e.Disposition, a.Disposition);
            SameReference(e.VerifiedOutput, a.VerifiedOutput);
            if (!Nulls(e.Failure, a.Failure))
            {
                Assert.Equal(e.Failure.Reason, a.Failure.Reason);
                Assert.Equal(e.Failure.OmittedBytes, a.Failure.OmittedBytes);
                SameTime(e.Failure.Observed, a.Failure.Observed);
            }
            Each(e.Windows, a.Windows, (x, y) =>
            {
                if (Nulls(x, y)) return;
                Assert.Equal(x.WindowId, y.WindowId);
                SameTime(x.From, y.From);
                SameTime(x.To, y.To);
                Assert.Equal(x.Clamped, y.Clamped);
                Each(x.Frames, y.Frames, (f, g) =>
                {
                    if (Nulls(f, g)) return;
                    SameReference(f.Item, g.Item);
                    SameOccurrence(f.Occurrence, g.Occurrence);
                });
                Each(x.Missing, y.Missing, SameGap);
            });
            SameAttempts(e.Attempts, a.Attempts);
        }

        // [Constraint] a null summary and a present one stay distinct, and each attempt's counts, identity, opening
        //   process pid and birth, state and both instants compare on their own.
        private static void SameAttempts(AttemptSummary e, AttemptSummary a)
        {
            if (Nulls(e, a)) return;
            Assert.Equal(new[] { e.AttemptsOpened, e.FoundUnclosedCount, e.DeferralsBeforeFirstAttempt },
                new[] { a.AttemptsOpened, a.FoundUnclosedCount, a.DeferralsBeforeFirstAttempt });
            SameAttempt(e.Latest, a.Latest);
            SameAttempt(e.LastFoundUnclosed, a.LastFoundUnclosed);
        }

        private static void SameAttempt(AttemptFact e, AttemptFact a)
        {
            if (Nulls(e, a)) return;
            Assert.Equal(new object[] { e.Number, e.AttemptId, e.ProcessId, e.ProcessStart, e.State },
                new object[] { a.Number, a.AttemptId, a.ProcessId, a.ProcessStart, a.State });
            SameTime(e.Opened, a.Opened);
            SameTime(e.FoundAt, a.FoundAt);
        }

        private static void SameTrigger(TriggerFact e, TriggerFact a)
        {
            if (Nulls(e, a)) return;
            Assert.Equal(new object[] { e.TriggerId, e.TriggerClass, e.Continuation, e.Terminal, e.Requirement, e.FootageGapId, e.CoverageGapId },
                new object[] { a.TriggerId, a.TriggerClass, a.Continuation, a.Terminal, a.Requirement, a.FootageGapId, a.CoverageGapId });
            if (!Nulls(e.Source, a.Source))
            {
                Assert.Equal(e.Source.Kind, a.Source.Kind);
                Assert.Equal(e.Source.SourceId, a.Source.SourceId);
            }
            SameCommandRef(e.Command, a.Command);
            SameTime(e.Observed, a.Observed);
            Each(e.Jobs, a.Jobs, SameJobRef);
        }

        private static void SameGap(EvidenceGap e, EvidenceGap a)
        {
            if (Nulls(e, a)) return;
            Assert.Equal(new object[] { e.GapId, e.Requirement, e.Kind, e.Stage, e.Diagnostics }, new object[] { a.GapId, a.Requirement, a.Kind, a.Stage, a.Diagnostics });
            SameObligation(e.Obligation, a.Obligation);
            SameTime(e.From, a.From);
            SameTime(e.To, a.To);
        }

        internal static void SameReference(EvidenceReference e, EvidenceReference a)
        {
            if (Nulls(e, a)) return;
            Assert.Equal(new object[] { e.ExecutionId, e.ItemId, e.InventoryRevision, e.Generation, e.Length, e.Sha256 },
                new object[] { a.ExecutionId, a.ItemId, a.InventoryRevision, a.Generation, a.Length, a.Sha256 });
        }

        private static void SameProducer(ProducerRef e, ProducerRef a)
        {
            if (Nulls(e, a)) return;
            Assert.Equal(new object[] { e.ExecutionId, e.ProducerId, e.Source, e.Generation }, new object[] { a.ExecutionId, a.ProducerId, a.Source, a.Generation });
        }

        private static void SameJobRef(JobRef e, JobRef a)
        {
            if (Nulls(e, a)) return;
            Assert.Equal(new object[] { e.ExecutionId, e.JobId, e.TriggerId, e.AcceptedRevision }, new object[] { a.ExecutionId, a.JobId, a.TriggerId, a.AcceptedRevision });
        }

        private static void SameOccurrence(SourceOccurrence e, SourceOccurrence a)
        {
            if (Nulls(e, a)) return;
            Assert.Equal(e.OccurrenceId, a.OccurrenceId);
            SameSession(e.Session, a.Session);
            SameTime(e.Captured, a.Captured);
            Assert.Equal(e.Held, a.Held);
            if (!Nulls(e.Binding, a.Binding))
            {
                Assert.Equal(e.Binding.Length, a.Binding.Length);
                Assert.Equal(e.Binding.Sha256, a.Binding.Sha256);
            }
        }

        private static void SameCommandRef(CommandReference e, CommandReference a)
        {
            if (Nulls(e, a)) return;
            Assert.Equal(new object[] { e.ExecutionId, e.AdmissionId, e.Sequence }, new object[] { a.ExecutionId, a.AdmissionId, a.Sequence });
        }

        private static void SameSession(ObservedSession e, ObservedSession a)
        {
            if (Nulls(e, a)) return;
            Assert.Equal(e.SessionId, a.SessionId);
            Assert.Equal(e.Occurrence, a.Occurrence);
        }

        internal static void SameSample(MachineSample e, MachineSample a)
        {
            if (Nulls(e, a)) return;
            SameMeasured(e.CpuPercent, a.CpuPercent);
            Assert.Equal(new object[] { e.CpuBusyTime.Disposition, e.CpuBusyTime.Value, e.CpuCapacityTime.Disposition, e.CpuCapacityTime.Value },
                new object[] { a.CpuBusyTime.Disposition, a.CpuBusyTime.Value, a.CpuCapacityTime.Disposition, a.CpuCapacityTime.Value });
            Assert.Equal(new object[] { e.MemoryInUseBytes.Disposition, e.MemoryInUseBytes.Value, e.MemoryAvailableBytes.Disposition, e.MemoryAvailableBytes.Value, e.FreeDiskBytes.Disposition, e.FreeDiskBytes.Value },
                new object[] { a.MemoryInUseBytes.Disposition, a.MemoryInUseBytes.Value, a.MemoryAvailableBytes.Disposition, a.MemoryAvailableBytes.Value, a.FreeDiskBytes.Disposition, a.FreeDiskBytes.Value });
            Each(e.Own, a.Own, (x, y) =>
            {
                if (Nulls(x, y)) return;
                if (!Nulls(x.Process, y.Process))
                {
                    Assert.Equal(new object[] { x.Process.Pid, x.Process.StartTime, x.Process.StartTime.Offset }, new object[] { y.Process.Pid, y.Process.StartTime, y.Process.StartTime.Offset });
                    if (!Nulls(x.Process.Scope, y.Process.Scope))
                    {
                        Assert.Equal(x.Process.Scope.ScopeId, y.Process.Scope.ScopeId);
                        Assert.Equal(x.Process.Scope.Kind, y.Process.Scope.Kind);
                    }
                }
                SameMeasured(x.CpuPercentOfMachine, y.CpuPercentOfMachine);
                Assert.Equal(new object[] { x.ProcessorTime.Disposition, x.ProcessorTime.Value, x.PrivateBytes.Disposition, x.PrivateBytes.Value, x.IoReadBytes.Disposition, x.IoReadBytes.Value, x.IoWriteBytes.Disposition, x.IoWriteBytes.Value },
                    new object[] { y.ProcessorTime.Disposition, y.ProcessorTime.Value, y.PrivateBytes.Disposition, y.PrivateBytes.Value, y.IoReadBytes.Disposition, y.IoReadBytes.Value, y.IoWriteBytes.Disposition, y.IoWriteBytes.Value });
            });
            SameTime(e.Observed, a.Observed);
        }

        private static void SameMeasured(Measured<double> e, Measured<double> a)
        {
            Assert.Equal(e.Disposition, a.Disposition);
            Assert.Equal(BitConverter.DoubleToInt64Bits(e.Value), BitConverter.DoubleToInt64Bits(a.Value));
        }

        private static void SameTime(ObservationTime e, ObservationTime a)
        {
            if (Nulls(e, a)) return;
            Assert.Equal(new object[] { e.ClockDomain, e.SourceKnown, e.SourceTick, e.ReceiptTick, e.UtcDisposition, e.UtcBefore, e.UtcBefore.Offset, e.UtcAfter, e.UtcAfter.Offset, e.Shape, e.Precision },
                new object[] { a.ClockDomain, a.SourceKnown, a.SourceTick, a.ReceiptTick, a.UtcDisposition, a.UtcBefore, a.UtcBefore.Offset, a.UtcAfter, a.UtcAfter.Offset, a.Shape, a.Precision });
        }

        private static void Each<T>(ImmutableArray<T> e, ImmutableArray<T> a, Action<T, T> same)
        {
            Assert.Equal(e.IsDefault, a.IsDefault);
            if (e.IsDefault) return;
            Assert.Equal(e.Length, a.Length);
            for (int i = 0; i < e.Length; i++) same(e[i], a[i]);
        }

        private static bool Nulls(object e, object a)
        {
            Assert.Equal(e == null, a == null);
            return e == null;
        }
    }
}
