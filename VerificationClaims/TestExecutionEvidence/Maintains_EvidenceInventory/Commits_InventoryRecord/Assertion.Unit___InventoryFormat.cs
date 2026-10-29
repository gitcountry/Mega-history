// ◆ Unit cases for the inventory log codec: lossless revision frames and fold, the head, damage, version and binding
//   refusals, and lengths admitted before allocation.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Security.Cryptography;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] the frame layout (header of 56 bytes, then the binding's flags and texts) is named only here, in
    //   the unit's own cases, to place damage; it changes with the format. Expectations come from InventoryFormat,
    //   InventoryDelta and InventoryHead Constraints; the expected record is written out in InventorySpecimen.
    public sealed class InventoryFormatUnitTest
    {
        // [Constraint] opaque provider fields use the real codec; fixed historical specimens remain unchanged.
        [Fact]
        public void ProviderDiagnostics_RoundTripOpaquely_WithoutChangingHistoricalSpecimens()
        {
            SourceManifest basis = SealSpecimen.Manifest();
            CommandFact command = basis.Execution.Commands[0];
            CommandObservations old = command.Result.Observations;
            var diagnostics = ImmutableArray.Create<ResultDiagnostic>(null,
                new ResultDiagnostic("mega.http.response.v1", "{\"version\":1,\"status\":500}", 0, InventorySpecimen.Time(17)),
                new ResultDiagnostic("mega.http.collection.v1", "{\"version\":1,\"phase\":\"end\"}", 0, null),
                new ResultDiagnostic("mega.http.response.v999", null, 13, InventorySpecimen.Time(17)));
            var observations = new CommandObservations(old.ProviderCode, old.Details, diagnostics, old.DiagnosticsCollection, old.Polls, old.Session, old.EffectStarted, old.EffectObserved, old.CompletionObserved, old.Elapsed, old.Observed);
            CommandFact changed = Shaped(command, command.Stage, new ObjectiveResult(command.Result.Kind, observations), command.Observations);
            SourceManifest expected = WithFirstCommand(basis, changed);
            InventoryFold folded = FoldAll(Frames(Binding, SealSequence(expected)));
            Assert.Equal(InventoryFrameStatus.Valid, folded.Status);
            Assert.Equal(SealFieldView.Of(expected), SealFieldView.Of(folded.Record.Seal));
        }

        private const string Root = "D:\\owned-root";
        private const int FrameHeader = 56;
        // [Constraint] the Version 3 digest of the canonical SealSpecimen.Manifest(session-9, occurrence 4), pinned
        //   from this writer's output after Version 3 gained its Elapsed presence flag and its stage-governed command
        //   shape: a regression pin for the new version, not evidence of its correctness. The independent placement
        //   oracle is AVersion3SealFrame_IsDerivedFromTheVersion2FrameBytes_..., beside it.
        private const string V3Golden = "b1866d31a74a6680e39b8a835aa891a6a3515523779fbe515bd77ba3bd32f8bf";
        private static readonly ExecutionBinding Binding = InventorySpecimen.Binding(Root);
        private static readonly InventoryHead Genesis = new InventoryHead(0, 0, InventoryFormat.GenesisDigest);

        [Fact]
        public void Seal_ReadSelectionKeepsPresenceKindKeyAndOrderedColumns_WithNoObservedResultPayload()
        {
            var choices = new[] { null, BrowserReadSelection.None,
                new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty),
                new BrowserReadSelection(BrowserReadKind.ControlValue, null, null, ImmutableArray<string>.Empty),
                new BrowserReadSelection(BrowserReadKind.Visibility, null, null, ImmutableArray<string>.Empty),
                new BrowserReadSelection(BrowserReadKind.TableRow, "Key \uD800", "", ImmutableArray.Create("Second", "First")),
                new BrowserReadSelection(BrowserReadKind.TableRow, "", null, default(ImmutableArray<string>)) };
            foreach (BrowserReadSelection choice in choices)
            {
                SourceManifest manifest = SealSpecimen.Manifest();
                CommandFact original = manifest.Execution.Commands[0];
                ProtectedCommandMeaning m = original.Admission.Meaning;
                var meaning = new ProtectedCommandMeaning(m.AuthoredId, m.Row, m.Intent, m.OriginalCommand, m.OriginalTarget, m.Group, m.SessionId, m.ProtectedInputDigest,
                    m.WaitIntent, m.Page, m.OriginalFields, m.CollectionRowKey, m.EffectiveTimeout, m.TimeoutSource, choice);
                var admission = new CommandAdmission(original.Admission.Reference, meaning, original.Admission.Classification, original.Admission.Started, original.Admission.Revision);
                var empty = new CommandObservations(null, ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty,
                    DiagnosticsCollection.NotCollected, ImmutableArray<ResultPoll>.Empty, null, null, false, false, TimeSpan.FromSeconds(1), null);
                var fact = new CommandFact(admission, CommandStage.Completed, null, new ObjectiveResult(ObjectiveResultKind.WaitExpired, empty), UncertaintyKind.None, null, ContinuationKind.Continue, 1, original.Revision);
                SourceManifest selected = WithFirstCommand(manifest, fact);
                InventoryFold fold = FoldOne(SealFrame(selected));
                Assert.Equal(InventoryFrameStatus.Valid, fold.Status);
                Assert.Equal(SealFieldView.Of(selected), SealFieldView.Of(fold.Record.Seal));
                Assert.Empty(fold.Record.Seal.Execution.Commands[0].Result.Observations.Details);
                Assert.Empty(fold.Record.Seal.Execution.Commands[0].Result.Observations.Polls);
                Assert.Equal(InventoryFormat.ManifestDigestOf(selected), InventoryFormat.ManifestDigestOf(fold.Record.Seal));
                if (choice != null && choice.KeyColumn == "Key \uD800")
                {
                    byte[] frame = SealFrame(selected);
                    int kind = OnlyIndex(frame, Text(choice.KeyColumn)) - 4;
                    int count = kind + 4 + Text(choice.KeyColumn).Length + Text(choice.RowKey).Length + 1;
                    foreach (Tuple<int, byte[]> change in new[] { Tuple.Create(kind - 1, new byte[] { 2 }), Tuple.Create(kind, Int32Bytes(5)), Tuple.Create(count, Int32Bytes(int.MaxValue)) })
                    {
                        byte[] damaged = (byte[])frame.Clone();
                        Array.Copy(change.Item2, 0, damaged, change.Item1, change.Item2.Length);
                        Assert.Equal(InventoryFrameStatus.Corrupt, FoldOne(Redigest(damaged)).Status);
                    }
                }
            }
        }

        // [Constraint] a sealed job's bounded attempt summary survives a Version 6 frame field by field (the nested
        //   field view above compares every one, instants and the opening process's pid and birth included), and a job
        //   that carried no summary stays null rather than becoming a zero summary. Manifest encodings 1 to 4 write no
        //   summary at all: changing only the attempts leaves each of their digests exactly as it was, while encoding
        //   5's digest does change, so an earlier seal keeps the digest it was stored with.
        [Fact]
        public void SealedJobAttempts_SurviveAVersion6Frame_WhileEarlierEncodingsNeitherWriteNorInventThem()
        {
            SourceManifest carried = SealSpecimen.Manifest();
            SourceManifest stripped = WithoutAttempts(carried);
            InventoryFold folded = FoldAll(Frames(Binding, SealSequence(carried)));

            Assert.Equal(InventoryFrameStatus.Valid, folded.Status);
            Assert.Equal(SealFieldView.Of(carried), SealFieldView.Of(folded.Record.Seal));
            SealedJob first = folded.Record.Seal.Jobs[0];
            Assert.Equal(SealSpecimen.Attempts().AttemptsOpened, first.Attempts.AttemptsOpened);
            Assert.Equal(SealSpecimen.Attempts().LastFoundUnclosed.ProcessId, first.Attempts.LastFoundUnclosed.ProcessId);
            Assert.Equal(SealSpecimen.Attempts().LastFoundUnclosed.ProcessStart, first.Attempts.LastFoundUnclosed.ProcessStart);
            Assert.Equal(AttemptState.Open, first.Attempts.Latest.State);
            Assert.Null(first.Attempts.Latest.FoundAt);
            Assert.Null(folded.Record.Seal.Jobs[1].Attempts);

            // The v6 layout is unchanged: retain its own read control, separately from the current v7 writer.
            byte[] legacy = SealFrame(carried);
            PutInt32(legacy, 8, 6);
            legacy = Redigest(legacy);
            InventoryFold legacyFold = FoldOne(legacy);
            Assert.Equal(InventoryFrameStatus.Valid, legacyFold.Status);
            Assert.Equal(SealFieldView.Of(carried), SealFieldView.Of(legacyFold.Record.Seal));

            InventoryFold strippedFold = FoldAll(Frames(Binding, SealSequence(stripped)));
            Assert.Equal(InventoryFrameStatus.Valid, strippedFold.Status);
            Assert.All(strippedFold.Record.Seal.Jobs, job => Assert.True(job == null || job.Attempts == null));

            for (int encoding = 1; encoding <= 4; encoding++)
            {
                if (encoding == 3) continue;
                Assert.Equal(InventoryFormat.ManifestDigestOf(stripped, encoding), InventoryFormat.ManifestDigestOf(carried, encoding));
            }
            // [Constraint] the subject here is the current encoding, so it is named rather than written as the literal
            //   that happens to be current: a later bump must not silently turn this into a prior-encoding claim.
            Assert.NotEqual(InventoryFormat.ManifestDigestOf(stripped, InventoryFormat.ManifestVersion), InventoryFormat.ManifestDigestOf(carried, InventoryFormat.ManifestVersion));
            Assert.Equal(6, InventoryFormat.ManifestEncodingOf(7));
            Assert.Equal(5, InventoryFormat.ManifestEncodingOf(6));
            Assert.Equal(4, InventoryFormat.ManifestEncodingOf(5));
            Assert.Equal(3, InventoryFormat.ManifestEncodingOf(4));
        }

        // [Constraint] the new observations survive v7/manifest6 without field changes; v6 keeps its old domain,
        //   positively accepting the old stop value, and rejects neutral/unsupported values with the same layout.
        [Fact]
        public void NeutralProcessObservations_RoundTripAtVersion7_AndRespectTheLegacyDomain()
        {
            foreach (BoundaryObservationKind observation in new[] { BoundaryObservationKind.StopObserved, BoundaryObservationKind.ProcessIdentityObserved, BoundaryObservationKind.ProcessExitObserved, BoundaryObservationKind.ProcessNotPresent })
            {
                SourceManifest basis = SealSpecimen.Manifest();
                DateTimeOffset utc = new DateTimeOffset(2026, 10, 28, 9, 0, 0, TimeSpan.Zero);
                var observed = new ObservationTime("process-clock", true, 20, 20, Disposition.Observed, utc, utc, TimeShape.Point, TimeSpan.FromTicks(3));
                bool known = observation == BoundaryObservationKind.ProcessExitObserved || observation == BoundaryObservationKind.StopObserved;
                var source = new ObservationTime(observed.ClockDomain, known, known ? 7 : 0, observed.ReceiptTick, known ? Disposition.Observed : Disposition.Unavailable,
                    known ? utc.AddSeconds(-1) : default(DateTimeOffset), known ? utc.AddSeconds(-1) : default(DateTimeOffset), TimeShape.Interval, TimeSpan.FromTicks(5));
                var fact = new LifecycleFact("process-domain", LifecycleFactKind.BoundaryObservation, BoundaryKind.RuntimeHost, observation, ObservedEffect.None, TerminalDeliveryStanding.None, null,
                    new ParticipantIdentity(7002, new DateTimeOffset(2026, 10, 28, 9, 0, 0, TimeSpan.Zero), "RuntimeHost"), null,
                    observed, source, null, OwnClosureScope.None, null, null, null, 2);
                SealedExecution old = basis.Execution;
                var execution = new SealedExecution(old.HistoryRevision, old.ExternalReferences, old.Terminal, old.Commands, ImmutableArray.Create(fact));
                var manifest = new SourceManifest(basis.ExecutionId, basis.ManifestDigest, basis.InventoryRevision, basis.Entries, basis.Jobs, basis.Triggers, basis.Policy, basis.Series, basis.Completeness, basis.Gaps, execution);
                byte[] frame = SealFrame(manifest);
                Assert.Equal(7, BitConverter.ToInt32(frame, 8));
                InventoryFold folded = FoldOne(frame);
                Assert.Equal(InventoryFrameStatus.Valid, folded.Status);
                Assert.Equal(SealFieldView.Of(manifest), SealFieldView.Of(folded.Record.Seal));
                byte[] prior = (byte[])frame.Clone();
                PutInt32(prior, 8, 6);
                Assert.Equal(observation == BoundaryObservationKind.StopObserved ? InventoryFrameStatus.Valid : InventoryFrameStatus.Corrupt, FoldOne(Redigest(prior)).Status);
                int at = OnlyIndex(frame, Text(fact.Identity)) + Text(fact.Identity).Length + 8;
                Assert.Equal((int)observation, BitConverter.ToInt32(frame, at));
                byte[] beyond = (byte[])frame.Clone();
                PutInt32(beyond, at, 9);
                Assert.Equal(InventoryFrameStatus.Corrupt, FoldOne(Redigest(beyond)).Status);
            }
        }

        // [Constraint] SealSpecimen's second sealed job exactly as the format writes it, every byte a declared value
        //   of that sparse job: present, with no JobRef, producer, verified output or failure, its own class and
        //   disposition, and a missing window array (one flag, no window).
        private static byte[] SparseSealedJob()
        {
            return Concat(Flag(true), Flag(false), Flag(false), Int32Bytes((int)Mega.TestExecutionEvidence.Resolves_EvidenceSettings.TriggerClass.ContinuedFailure),
                Int32Bytes((int)JobDisposition.Pending), Flag(false), Flag(false), Flag(false));
        }

        // [Constraint] the one offset where SealSpecimen's sealed jobs end: its sparse job, that job's own absent
        //   attempt-summary flag when the body is at manifest encoding 5 (withAttemptSummaryField) and not before it,
        //   the null job's absent flag, then the trigger array of three with the first trigger's own declared id and
        //   class. A short run of zero bytes recurs in a body, so the boundary is pinned by this whole distinctive
        //   sequence through OnlyIndex, never by a first match.
        private static int SparseSealedJobAt(byte[] body, bool withAttemptSummaryField)
        {
            byte[] afterSparse = withAttemptSummaryField ? Concat(Flag(false), Flag(false)) : Flag(false);
            return OnlyIndex(body, Concat(SparseSealedJob(), afterSparse, Flag(true), Int32Bytes(3), Flag(true), Text("trig-1"),
                Int32Bytes((int)Mega.TestExecutionEvidence.Resolves_EvidenceSettings.TriggerClass.EvidenceDegradation)));
        }

        // [Constraint] where manifest encoding 5 puts the new field: each present sealed job carries its attempt
        //   summary immediately after its windows. The full job's present block and the same job's absent flag sit at
        //   the identical offset, everything before them is byte-identical, every byte from the sparse job onward
        //   (its own absent flag, the null job and all the triggers) is unmoved, and the whole body grows by exactly
        //   that one block. The block's own fields are pinned by the exact round trip and the field view, not restated
        //   here.
        [Fact]
        public void SealedJobAttempts_AreInsertedInsideTheSealedJobs_LeavingEveryLaterByteWhereItWas()
        {
            SourceManifest carrying = SealSpecimen.Manifest();
            byte[] bare = SealBody(SealFrame(WithoutAttempts(carrying)));
            byte[] carried = SealBody(SealFrame(carrying));
            int bareAt = SparseSealedJobAt(bare, true), carriedAt = SparseSealedJobAt(carried, true);
            int field = bareAt - 1;

            Assert.True(carriedAt > bareAt, "the present summary is longer than the one absent flag it replaces");
            Assert.Equal(Slice(bare, 0, field), Slice(carried, 0, field));
            Assert.Equal(Flag(false), Slice(bare, field, bareAt));
            Assert.Equal(Flag(true), Slice(carried, field, field + 1));
            Assert.Equal(Slice(bare, bareAt, bare.Length), Slice(carried, carriedAt, carried.Length));
            Assert.Equal(carried.Length - bare.Length, carriedAt - bareAt);
            Assert.Equal(InventoryFrameStatus.Valid, FoldOne(SealFrame(carrying)).Status);
        }

        private static SourceManifest WithoutAttempts(SourceManifest m)
        {
            var jobs = new SealedJob[m.Jobs.Length];
            for (int i = 0; i < jobs.Length; i++)
            {
                SealedJob j = m.Jobs[i];
                jobs[i] = j == null ? null : new SealedJob(j.Job, j.Producer, j.TriggerClass, j.Disposition, j.VerifiedOutput, j.Failure, j.Windows, null);
            }
            return new SourceManifest(m.ExecutionId, m.ManifestDigest, m.InventoryRevision, m.Entries, ImmutableArray.Create(jobs), m.Triggers, m.Policy, m.Series, m.Completeness, m.Gaps, m.Execution);
        }

        [Fact]
        public void PriorVersion4Seal_StaysInItsOriginalBytesAndDigest_WhenVersion5AppendsCleanup()
        {
            var binding = new ExecutionBinding(new StorageRoot(@"C:\MW\t\n26\s\mega-sr-8b64c34e47134efe9776db4fe5229578\data"),
                "c989df3fac31e8104bbc03e27db3d546fc065d772adcc1fc6c2c0becd368034e", "6278497a594323712298cff89336aea044da42bbf459b26e5989ec2a8208fef1");
            byte[] old = PriorReadSelectionBytes.Log();
            HeadDecoding oldHead = InventoryFormat.DecodeHead(PriorReadSelectionBytes.Head(), binding);
            InventoryFold prior = InventoryFormat.Fold(null, Genesis, old, oldHead.Head, binding);
            Assert.Equal(InventoryFrameStatus.Valid, oldHead.Status);
            Assert.Equal(InventoryFrameStatus.Valid, prior.Status);
            Assert.Equal(4, BitConverter.ToInt32(old, 8));
            Assert.Equal("c5ba6b7b18b3e82dbde0be2d5d7fe84b996ab35627dbd9154b7578c2509fb3e8", prior.Record.Seal.ManifestDigest);
            Assert.Equal(prior.Record.Seal.ManifestDigest, InventoryFormat.ManifestDigestOf(prior.Record.Seal, 3));
            Assert.NotEqual(prior.Record.Seal.ManifestDigest, InventoryFormat.ManifestDigestOf(prior.Record.Seal, 4));
            Assert.All(prior.Record.Seal.Execution.Commands, command => Assert.Null(command.Admission.Meaning.ReadSelection));
            var delta = InventorySpecimen.Delta(cleanup: ImmutableArray.Create(InventorySpecimen.Duty(true)));
            byte[] added = InventoryFormat.EncodeFrame(binding, oldHead.Head.Revision + 1, delta, oldHead.Head.TailDigest);
            Assert.Equal(InventoryFormat.Version, BitConverter.ToInt32(added, 8));
            var nextHead = new InventoryHead(oldHead.Head.Revision + 1, old.Length + added.Length, InventoryFormat.FrameDigest(added));
            InventoryFold continued = InventoryFormat.Fold(prior.Record, oldHead.Head, added, nextHead, binding);
            byte[] all = Join(new[] { old, added });
            InventoryFold whole = InventoryFormat.Fold(null, Genesis, all, nextHead, binding);
            Assert.Equal(InventoryFrameStatus.Valid, continued.Status);
            Assert.Equal(InventoryFrameStatus.Valid, whole.Status);
            Assert.Equal(SealFieldView.Of(prior.Record.Seal), SealFieldView.Of(whole.Record.Seal));
            Assert.Same(prior.Record.Seal, continued.Record.Seal);
            Assert.Equal(old, all.Take(old.Length).ToArray());
            Assert.Equal(old, PriorReadSelectionBytes.Log());
        }

        private static List<byte[]> Frames(ExecutionBinding binding, InventoryDelta[] deltas)
        {
            var frames = new List<byte[]>();
            string previous = InventoryFormat.GenesisDigest;
            for (int i = 0; i < deltas.Length; i++)
            {
                byte[] frame = InventoryFormat.EncodeFrame(binding, i + 1, deltas[i], previous);
                frames.Add(frame);
                previous = InventoryFormat.FrameDigest(frame);
            }
            return frames;
        }

        private static byte[] Join(IList<byte[]> frames)
        {
            int length = 0;
            foreach (byte[] f in frames) length += f.Length;
            byte[] region = new byte[length];
            int at = 0;
            foreach (byte[] f in frames) { Array.Copy(f, 0, region, at, f.Length); at += f.Length; }
            return region;
        }

        private static InventoryHead HeadOf(IList<byte[]> frames)
        {
            return new InventoryHead(frames.Count, Join(frames).Length, InventoryFormat.FrameDigest(frames[frames.Count - 1]));
        }

        private static byte[] Redigest(byte[] frame)
        {
            byte[] copy = (byte[])frame.Clone();
            byte[] hash;
            using (var sha = new SHA256Managed()) { hash = sha.ComputeHash(copy, 0, copy.Length - 32); }
            Array.Copy(hash, 0, copy, copy.Length - 32, 32);
            return copy;
        }

        private static void PutInt32(byte[] bytes, int at, int value)
        {
            bytes[at] = (byte)value; bytes[at + 1] = (byte)(value >> 8); bytes[at + 2] = (byte)(value >> 16); bytes[at + 3] = (byte)(value >> 24);
        }

        // [Constraint] where the producers' count sits in a frame of Binding: after the header, the binding's two
        //   flags, its three texts (flag, length, UTF-16 units each) and the producers' presence flag.
        private static int ProducersCountOffset()
        {
            return FrameHeader + 2 + (5 + 2 * Root.Length) + (5 + 2 * Binding.ExecutionId.Length) + (5 + 2 * Binding.ActivationId.Length) + 1;
        }

        private static InventoryFold FoldAll(IList<byte[]> frames) { return InventoryFormat.Fold(null, Genesis, Join(frames), HeadOf(frames), Binding); }

        [Fact]
        public void DescribeFrame_UsesOnlyTheHeader_AdmitsLengthBeforeBodyAllocation_AndDoesNotValidateTheFrame()
        {
            byte[] frame = OldSealFrame.Bytes();
            byte[] header = new byte[InventoryFormat.FrameHeaderLength];
            Array.Copy(frame, header, header.Length);
            InventoryFrameMetadata metadata = InventoryFormat.DescribeFrame(header, frame.Length);
            Assert.NotNull(metadata);
            Assert.Equal(1, metadata.Version);
            Assert.Equal(1, metadata.Revision);
            Assert.Equal(InventoryFormat.GenesisDigest, metadata.PreviousDigest);
            Assert.Equal(frame.Length - header.Length - 32, metadata.BodyLength);
            Assert.Equal(frame.Length, metadata.FrameLength);
            Assert.Null(InventoryFormat.DescribeFrame(header, frame.Length - 1));
            Assert.Null(InventoryFormat.DescribeFrame(new byte[header.Length - 1], frame.Length));

            header[52] = 255; header[53] = 255; header[54] = 255; header[55] = 127;
            long large = (long)int.MaxValue + header.Length + 32;
            Assert.Equal(large, InventoryFormat.DescribeFrame(header, large).FrameLength);
            Assert.Null(InventoryFormat.DescribeFrame(header, large - 1));
            header[55] = 128;
            Assert.Null(InventoryFormat.DescribeFrame(header, large));
        }

        [Fact]
        public void Fold_OfEncodedFrames_ReproducesEveryFieldExactly()
        {
            InventoryFold fold = FoldAll(Frames(Binding, InventorySpecimen.Sequence()));

            Assert.Equal(InventoryFrameStatus.Valid, fold.Status);
            Assert.Equal(InventoryFieldView.Of(InventorySpecimen.Expected(Binding)), InventoryFieldView.Of(fold.Record));
        }

        [Fact]
        public void Fold_FromAFoldedPrefix_EqualsTheFoldFromGenesis()
        {
            List<byte[]> frames = Frames(Binding, InventorySpecimen.Sequence());
            List<byte[]> prefix = frames.GetRange(0, 2);
            InventoryFold first = InventoryFormat.Fold(null, Genesis, Join(prefix), HeadOf(prefix), Binding);

            InventoryFold rest = InventoryFormat.Fold(first.Record, HeadOf(prefix), frames[2], HeadOf(frames), Binding);

            Assert.Equal(InventoryFrameStatus.Valid, rest.Status);
            Assert.Equal(InventoryFieldView.Of(FoldAll(frames).Record), InventoryFieldView.Of(rest.Record));
        }

        [Fact]
        public void Fold_OfNoFrames_IsTheGenesisState_AndAPriorThatDisagreesWithItsStartIsCorrupt()
        {
            InventoryFold empty = InventoryFormat.Fold(null, Genesis, new byte[0], Genesis, Binding);
            List<byte[]> frames = Frames(Binding, InventorySpecimen.Sequence());

            Assert.Equal(InventoryFrameStatus.Valid, empty.Status);
            Assert.Null(empty.Record);
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.Fold(null, HeadOf(frames.GetRange(0, 1)), Join(frames.GetRange(1, 2)), HeadOf(frames), Binding).Status);
        }

        [Fact]
        public void Fold_RefusesCorrupt_ForAFlippedByteATruncationOrTrailingBytes_AndAcceptsTheIntactRegion()
        {
            List<byte[]> frames = Frames(Binding, InventorySpecimen.Sequence());
            byte[] region = Join(frames);
            InventoryHead head = HeadOf(frames);
            byte[] flipped = (byte[])region.Clone();
            flipped[FrameHeader + 3] ^= 0x01;
            byte[] truncated = new byte[region.Length - 1];
            Array.Copy(region, truncated, truncated.Length);
            byte[] trailing = new byte[region.Length + 1];
            Array.Copy(region, trailing, region.Length);

            Assert.Equal(InventoryFrameStatus.Valid, InventoryFormat.Fold(null, Genesis, region, head, Binding).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.Fold(null, Genesis, flipped, head, Binding).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.Fold(null, Genesis, truncated, new InventoryHead(3, truncated.Length, head.TailDigest), Binding).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.Fold(null, Genesis, trailing, new InventoryHead(3, trailing.Length, head.TailDigest), Binding).Status);
        }

        [Fact]
        public void Fold_RefusesCorrupt_WhenTheHeadNamesAnotherRevisionOrTailThanTheFrames()
        {
            List<byte[]> frames = Frames(Binding, InventorySpecimen.Sequence());
            InventoryHead head = HeadOf(frames);

            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.Fold(null, Genesis, Join(frames), new InventoryHead(4, head.EndOffset, head.TailDigest), Binding).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.Fold(null, Genesis, Join(frames), new InventoryHead(3, head.EndOffset, InventoryFormat.FrameDigest(frames[1])), Binding).Status);
        }

        [Fact]
        public void Fold_RefusesCorrupt_ForABrokenChainLinkOrARevisionStep_AndAcceptsTheChainedSequence()
        {
            InventoryDelta[] deltas = InventorySpecimen.Sequence();
            byte[] first = InventoryFormat.EncodeFrame(Binding, 1, deltas[0], InventoryFormat.GenesisDigest);
            byte[] unlinked = InventoryFormat.EncodeFrame(Binding, 2, deltas[1], InventoryFormat.GenesisDigest);
            byte[] skipped = InventoryFormat.EncodeFrame(Binding, 3, deltas[1], InventoryFormat.FrameDigest(first));
            byte[] linked = InventoryFormat.EncodeFrame(Binding, 2, deltas[1], InventoryFormat.FrameDigest(first));

            Assert.Equal(InventoryFrameStatus.Valid, FoldAll(new[] { first, linked }).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.Fold(null, Genesis, Join(new[] { first, unlinked }), new InventoryHead(2, first.Length + unlinked.Length, InventoryFormat.FrameDigest(unlinked)), Binding).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.Fold(null, Genesis, Join(new[] { first, skipped }), new InventoryHead(3, first.Length + skipped.Length, InventoryFormat.FrameDigest(skipped)), Binding).Status);
        }

        [Fact]
        public void Fold_RefusesIncompatible_ForAnIntactFrameOfAnotherVersion()
        {
            byte[] frame = InventoryFormat.EncodeFrame(Binding, 1, InventorySpecimen.Sequence()[0], InventoryFormat.GenesisDigest);
            byte[] other = (byte[])frame.Clone();
            PutInt32(other, 8, InventoryFormat.Version + 1);
            other = Redigest(other);

            Assert.Equal(InventoryFrameStatus.Incompatible, InventoryFormat.Fold(null, Genesis, other, new InventoryHead(1, other.Length, InventoryFormat.FrameDigest(other)), Binding).Status);
        }

        [Fact]
        public void Fold_RefusesForeign_ForIntactFramesOfAnotherBinding()
        {
            List<byte[]> frames = Frames(InventorySpecimen.Binding(Root, activation: "act-2"), InventorySpecimen.Sequence());

            Assert.Equal(InventoryFrameStatus.Foreign, FoldAll(frames).Status);
        }

        [Fact]
        public void Fold_RefusesCorrupt_ForACountOrTextLengthBeyondTheRemainingBytes_BeforeAllocating()
        {
            byte[] frame = InventoryFormat.EncodeFrame(Binding, 1, InventorySpecimen.Sequence()[0], InventoryFormat.GenesisDigest);
            byte[] count = (byte[])frame.Clone();
            PutInt32(count, ProducersCountOffset(), int.MaxValue);
            count = Redigest(count);
            byte[] text = (byte[])frame.Clone();
            PutInt32(text, FrameHeader + 3, int.MaxValue);
            text = Redigest(text);

            Assert.Equal(InventoryFrameStatus.Valid, InventoryFormat.Fold(null, Genesis, frame, new InventoryHead(1, frame.Length, InventoryFormat.FrameDigest(frame)), Binding).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.Fold(null, Genesis, count, new InventoryHead(1, count.Length, InventoryFormat.FrameDigest(count)), Binding).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.Fold(null, Genesis, text, new InventoryHead(1, text.Length, InventoryFormat.FrameDigest(text)), Binding).Status);
        }

        [Fact]
        public void Fold_RefusesCorrupt_WhenADeltaBreaksAFoldRule_AndAcceptsItsLegalTwin()
        {
            InventoryDelta first = InventorySpecimen.Delta(gaps: ImmutableArray.Create(InventorySpecimen.Gap("gap-1")), samples: int.MaxValue, series: InventorySpecimen.Step(1));
            InventoryDelta repeatedGap = InventorySpecimen.Delta(gaps: ImmutableArray.Create(InventorySpecimen.Gap("gap-1")));
            InventoryDelta newGap = InventorySpecimen.Delta(gaps: ImmutableArray.Create(InventorySpecimen.Gap("gap-3")));
            InventoryDelta overflow = InventorySpecimen.Delta(samples: 1, series: InventorySpecimen.Step(2));
            InventoryDelta negative = InventorySpecimen.Delta(samples: -1);
            InventoryDelta missing = new InventoryDelta(default(ImmutableArray<ProducerSummary>), InventorySpecimen.None<ItemSummary>(), InventorySpecimen.None<ItemQualification>(),
                InventorySpecimen.None<EvidenceGap>(), 0, InventorySpecimen.None<JobSummary>(), null, null, InventorySpecimen.None<CleanupDuty>());
            InventoryDelta qualified = InventorySpecimen.Delta(qualifications: ImmutableArray.Create(new ItemQualification("item-1", CandidateKind.Jpeg, "r")));

            Assert.Equal(InventoryFrameStatus.Valid, FoldAll(Frames(Binding, new[] { first, newGap })).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, FoldAll(Frames(Binding, new[] { first, repeatedGap })).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, FoldAll(Frames(Binding, new[] { first, overflow })).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, FoldAll(Frames(Binding, new[] { negative })).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, FoldAll(Frames(Binding, new[] { missing })).Status);
            Assert.Equal(InventoryFrameStatus.Valid, FoldAll(Frames(Binding, new[] { qualified })).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, FoldAll(Frames(Binding, new[] { qualified, qualified })).Status);
        }

        [Fact]
        public void Fold_ReachesTheSampleCountExactlyAtTheIntegerBound()
        {
            InventoryFold fold = FoldAll(Frames(Binding, new[] { InventorySpecimen.Delta(samples: int.MaxValue - 1, series: InventorySpecimen.Step(1)), InventorySpecimen.Delta(samples: 1, series: InventorySpecimen.Step(2)) }));

            Assert.Equal(InventoryFrameStatus.Valid, fold.Status);
            Assert.Equal(int.MaxValue, fold.Record.Samples);
        }

        [Fact]
        public void Head_RoundTrips_AndTheGenesisHeadIsValid()
        {
            var head = new InventoryHead(3, 4242, InventoryFormat.FrameDigest(Frames(Binding, InventorySpecimen.Sequence())[2]));

            HeadDecoding decoded = InventoryFormat.DecodeHead(InventoryFormat.EncodeHead(Binding, head), Binding);
            HeadDecoding genesis = InventoryFormat.DecodeHead(InventoryFormat.EncodeHead(Binding, Genesis), Binding);

            Assert.Equal(InventoryFrameStatus.Valid, decoded.Status);
            Assert.True(InventoryFormat.SameHead(head, decoded.Head));
            Assert.Equal(InventoryFrameStatus.Valid, genesis.Status);
            Assert.True(InventoryFormat.SameHead(Genesis, genesis.Head));
        }

        [Fact]
        public void Head_RefusesCorrupt_ForAnInconsistentGenesisOrEmptyLaterHeadOrDamage()
        {
            string tail = InventoryFormat.FrameDigest(Frames(Binding, InventorySpecimen.Sequence())[0]);
            byte[] damaged = InventoryFormat.EncodeHead(Binding, new InventoryHead(1, 10, tail));
            damaged[14] ^= 0x01;

            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.DecodeHead(InventoryFormat.EncodeHead(Binding, new InventoryHead(0, 5, InventoryFormat.GenesisDigest)), Binding).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.DecodeHead(InventoryFormat.EncodeHead(Binding, new InventoryHead(0, 0, tail)), Binding).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.DecodeHead(InventoryFormat.EncodeHead(Binding, new InventoryHead(1, 0, tail)), Binding).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.DecodeHead(damaged, Binding).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.DecodeHead(new byte[InventoryFormat.MaxHeadBytes + 1], Binding).Status);
        }

        [Fact]
        public void Head_RefusesForeignForAnotherBinding_AndIncompatibleForAnotherVersion()
        {
            byte[] head = InventoryFormat.EncodeHead(Binding, Genesis);
            byte[] other = (byte[])head.Clone();
            PutInt32(other, 8, InventoryFormat.Version + 1);
            other = Redigest(other);

            Assert.Equal(InventoryFrameStatus.Foreign, InventoryFormat.DecodeHead(head, InventorySpecimen.Binding(Root, "exec-2")).Status);
            Assert.Equal(InventoryFrameStatus.Incompatible, InventoryFormat.DecodeHead(other, Binding).Status);
        }

        private static byte[] EmptyFrame() { return InventoryFormat.EncodeFrame(Binding, 1, InventorySpecimen.Delta(), InventoryFormat.GenesisDigest); }

        private static InventoryFold FoldOne(byte[] frame, ExecutionBinding binding = null)
        {
            return InventoryFormat.Fold(null, Genesis, frame, new InventoryHead(1, frame.Length, InventoryFormat.FrameDigest(frame)), binding ?? Binding);
        }

        private static InventoryDelta[] SealSequence(SourceManifest seal)
        {
            return new[] { Sections(jobs: SealSpecimen.Jobs()), Sections(handoff: SealSpecimen.Handoff()), Sections(seal: seal), InventorySpecimen.Delta(cleanup: ImmutableArray.Create(InventorySpecimen.Duty(true))) };
        }

        [Fact]
        public void Fold_OfFramesCarryingJobsAHandoffAndASeal_ReproducesEveryNestedFieldExactly()
        {
            InventoryFold full = FoldAll(Frames(Binding, SealSequence(SealSpecimen.Manifest())));
            InventoryFold sparse = FoldAll(Frames(Binding, SealSequence(SealSpecimen.SparseManifest())));

            Assert.Equal(InventoryFrameStatus.Valid, full.Status);
            Assert.Equal(SealFieldView.Of(SealSpecimen.Jobs()), SealFieldView.Of(full.Record.Jobs));
            Assert.Equal(SealFieldView.Of(SealSpecimen.Handoff()), SealFieldView.Of(full.Record.Handoff));
            Assert.Equal(SealFieldView.Of(SealSpecimen.Manifest()), SealFieldView.Of(full.Record.Seal));
            Assert.Contains("l.authorityEnd=4|5", SealFieldView.Of(full.Record.Seal));
            Assert.Equal(InventoryFrameStatus.Valid, sparse.Status);
            Assert.Equal(SealFieldView.Of(SealSpecimen.SparseManifest()), SealFieldView.Of(sparse.Record.Seal));
        }

        [Fact]
        public void Fold_KeepsASealedBoundaryProcessAssociation_AndKeepsAnUnknownOneAbsent()
        {
            var birth = new DateTimeOffset(2026, 10, 26, 12, 34, 56, TimeSpan.FromMinutes(330)).AddTicks(17);
            var known = new LifecycleFact("loss:1", LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome,
                BoundaryObservationKind.StopObserved, ObservedEffect.None, TerminalDeliveryStanding.None, null,
                new ParticipantIdentity(7002, birth, "BrowserMember"), null, InventorySpecimen.Time(20),
                InventorySpecimen.Time(7), null, OwnClosureScope.None, null, new ObservedSession("session-1", 3), null, 2);
            var unknown = new LifecycleFact("loss:2", LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome,
                BoundaryObservationKind.Disconnected, ObservedEffect.None, TerminalDeliveryStanding.None, null, null,
                null, InventorySpecimen.Time(21), null, null, OwnClosureScope.None, null, null, null, 3);
            SourceManifest empty = SealSpecimen.SparseManifest();
            var execution = new SealedExecution(3, null, null, ImmutableArray<CommandFact>.Empty, ImmutableArray.Create(known, unknown));
            var manifest = new SourceManifest("exec-1", "retained-manifest-digest", 1, ImmutableArray<ManifestEntry>.Empty,
                ImmutableArray<SealedJob>.Empty, ImmutableArray<TriggerFact>.Empty, empty.Policy, null, Completeness.Complete,
                ImmutableArray<EvidenceGap>.Empty, execution);

            InventoryFold missingHandoff = FoldAll(Frames(Binding, new[] { Sections(seal: manifest) }));
            Assert.Equal(InventoryFrameStatus.Corrupt, missingHandoff.Status);
            InventoryFold fold = FoldAll(Frames(Binding, SealSequence(manifest)));

            Assert.Equal(InventoryFrameStatus.Valid, fold.Status);
            Assert.Equal("retained-manifest-digest", fold.Record.Seal.ManifestDigest);
            LifecycleFact found = fold.Record.Seal.Execution.Events[0];
            Assert.Equal(LifecycleFactKind.BoundaryObservation, found.Kind);
            Assert.Equal(7002, found.Participant.Pid);
            Assert.Equal(birth.Ticks, found.Participant.StartTime.Ticks);
            Assert.Equal(birth.Offset, found.Participant.StartTime.Offset);
            Assert.Equal("BrowserMember", found.Participant.Role);
            Assert.Null(fold.Record.Seal.Execution.Events[1].Participant);
            Assert.Equal(SealFieldView.Of(manifest), SealFieldView.Of(fold.Record.Seal));
        }

        // [Constraint] the body length sits in the frame header just before the body.
        [Fact]
        public void Fold_RefusesCorruptWithoutThrowing_ForEveryProperPrefixOfABodyCarryingTheSeal()
        {
            byte[] frame = InventoryFormat.EncodeFrame(Binding, 1, Sections(handoff: SealSpecimen.Handoff(), seal: SealSpecimen.Manifest()), InventoryFormat.GenesisDigest);
            int body = frame.Length - FrameHeader - 32;
            var statuses = new HashSet<InventoryFrameStatus>();

            for (int cut = 1; cut < body; cut++)
            {
                byte[] shorter = new byte[frame.Length - cut];
                Array.Copy(frame, 0, shorter, 0, FrameHeader + body - cut);
                PutInt32(shorter, FrameHeader - 4, body - cut);
                statuses.Add(FoldOne(Redigest(shorter)).Status);
            }

            Assert.Equal(new[] { InventoryFrameStatus.Corrupt }, statuses);
            Assert.Equal(InventoryFrameStatus.Valid, FoldOne(frame).Status);
        }

        [Fact]
        public void ManifestDigest_CoversEveryFieldButItself()
        {
            string digest = InventoryFormat.ManifestDigestOf(SealSpecimen.Manifest());

            Assert.Matches("^[0-9a-f]{64}$", digest);
            Assert.Equal(digest, InventoryFormat.ManifestDigestOf(SealSpecimen.Manifest(digest: "another")));
            Assert.NotEqual(digest, InventoryFormat.ManifestDigestOf(SealSpecimen.Manifest(inventoryRevision: 12)));
            Assert.NotEqual(digest, InventoryFormat.ManifestDigestOf(SealSpecimen.Manifest(historyRevision: 22)));
            Assert.NotEqual(digest, InventoryFormat.ManifestDigestOf(SealSpecimen.Manifest(reviewCopy: false)));
            Assert.NotEqual(digest, InventoryFormat.ManifestDigestOf(SealSpecimen.Manifest(lifecycleRevision: 32)));
            Assert.NotEqual(digest, InventoryFormat.ManifestDigestOf(SealSpecimen.SparseManifest()));
            Assert.NotEqual(digest, InventoryFormat.ManifestDigestOf(SealSpecimen.Manifest(executionId: "exec-2")));
        }

        // [Constraint] the specimens' digests written out, one per format version: they pin each version's canonical
        //   bytes, the codec version and the ExecutionId written beside the shared body, so any change to them is a
        //   reviewed format change. The Version 1 value is the one FREEZE 6b recorded and the Version 2 value the one
        //   the Version 2 writer gave, both of the manifest those writers were given (PreVersion3Manifest), unchanged
        //   and blind to the command facts' own observations; that manifest's Uncertain-with-result tuple is no
        //   Version 3 input. The Version 3 value is this writer's, of the canonical manifest, the first to cover them.
        [Fact]
        public void ManifestDigest_OfTheSpecimen_IsItsGoldenValue_UnderEachFormatVersion()
        {
            SourceManifest plain = SealSpecimen.Manifest();
            SourceManifest withSession = SealSpecimen.Manifest(session: new ObservedSession("session-9", 4));
            SourceManifest withoutObservations = SealSpecimen.Manifest(session: new ObservedSession("session-9", 4), factObservations: false);
            SourceManifest old = SealSpecimen.PreVersion3Manifest();
            SourceManifest oldWithSession = SealSpecimen.PreVersion3Manifest(session: new ObservedSession("session-9", 4));

            Assert.Equal("f875418115f5dd24b1048f25f4fd5931f487d906ed5f3c17af4f212f28d6a4df", InventoryFormat.ManifestDigestOf(old, 1));
            Assert.Equal("f875418115f5dd24b1048f25f4fd5931f487d906ed5f3c17af4f212f28d6a4df", InventoryFormat.ManifestDigestOf(oldWithSession, 1));
            Assert.Equal("88e1012315b52f1cc35b86e060c860d81c03692bb72ba7adacb96a3415715832", InventoryFormat.ManifestDigestOf(oldWithSession, 2));
            Assert.Throws<ArgumentException>(() => InventoryFormat.ManifestDigestOf(oldWithSession, 3));
            Assert.Equal(InventoryFormat.ManifestDigestOf(withSession, 2), InventoryFormat.ManifestDigestOf(withoutObservations, 2));
            Assert.Equal(V3Golden, InventoryFormat.ManifestDigestOf(withSession, 3));
            Assert.NotEqual(InventoryFormat.ManifestDigestOf(withSession), InventoryFormat.ManifestDigestOf(withoutObservations));
            Assert.NotEqual(InventoryFormat.ManifestDigestOf(plain), InventoryFormat.ManifestDigestOf(withSession));
            Assert.NotEqual(InventoryFormat.ManifestDigestOf(plain, 1), InventoryFormat.ManifestDigestOf(plain));
            Assert.NotEqual(InventoryFormat.ManifestDigestOf(plain, 2), InventoryFormat.ManifestDigestOf(plain));
        }

        [Fact]
        public void ARealVersion1SealFrame_FoldsAsWritten_WithEverySessionNull_AndItsStoredDigestStillMeasuresTheSame()
        {
            byte[] old = OldSealFrame.Bytes();
            InventoryFold fold = FoldOne(old);
            SourceManifest seal = fold.Record.Seal;
            var cleanup = new InventoryDelta(InventorySpecimen.None<ProducerSummary>(), InventorySpecimen.None<ItemSummary>(), InventorySpecimen.None<ItemQualification>(),
                InventorySpecimen.None<EvidenceGap>(), 0, InventorySpecimen.None<JobSummary>(), null, null, ImmutableArray.Create(InventorySpecimen.Duty(true)));
            byte[] next = InventoryFormat.EncodeFrame(Binding, 2, cleanup, InventoryFormat.FrameDigest(old));
            var both = new List<byte[]> { old, next };

            Assert.Equal(OldSealFrame.Length, old.Length);
            Assert.Equal(1, BitConverter.ToInt32(old, 8));
            Assert.Equal(InventoryFrameStatus.Valid, fold.Status);
            Assert.Equal(OldSealFrame.ManifestDigest, seal.ManifestDigest);
            Assert.Equal(seal.ManifestDigest, InventoryFormat.ManifestDigestOf(seal, 1));
            Assert.NotEqual(seal.ManifestDigest, InventoryFormat.ManifestDigestOf(seal, 2));
            Assert.Equal(SealFieldView.Of(WithoutAttempts(SealSpecimen.PreVersion3Manifest(digest: OldSealFrame.ManifestDigest, inventoryRevision: 1))), SealFieldView.Of(seal));
            Assert.All(seal.Execution.Events.Where(e => e != null), e => Assert.Null(e.Session));
            Assert.Equal(InventoryFormat.Version, BitConverter.ToInt32(next, 8));
            Assert.Equal(InventoryFrameStatus.Valid, FoldAll(both).Status);
            Assert.Equal(OldSealFrame.ManifestDigest, FoldAll(both).Record.Seal.ManifestDigest);
        }

        // [Constraint] the real Version 2 frame (Version2SealFrame, the Version 2 writer's bytes, not this writer's)
        //   keeps its non-null Session exactly, reads every sealed command fact's own Observations as null (absent)
        //   while the results keep every observation, and its stored digest still measures the same under Version 2.
        //   Version 3 refuses to digest it: its Uncertain command with a result is no Version 3 input.
        [Fact]
        public void AVersion2SealFrame_KeepsANonNullSessionExactly_AndItsDigestMeasuresTheSame()
        {
            byte[] frame = Version2SealFrame.Bytes();

            InventoryFold fold = FoldOne(frame);
            SourceManifest seal = fold.Record.Seal;
            ObservedSession kept = seal.Execution.Events[0].Session;

            Assert.Equal(Version2SealFrame.Length, frame.Length);
            Assert.Equal(2, BitConverter.ToInt32(frame, 8));
            Assert.Equal(Version2SealFrame.FrameDigest, InventoryFormat.FrameDigest(frame));
            Assert.Equal(InventoryFrameStatus.Valid, fold.Status);
            Assert.Equal(SealFieldView.Of(WithoutAttempts(SealSpecimen.PreVersion3Manifest(digest: Version2SealFrame.ManifestDigest, inventoryRevision: 1, session: new ObservedSession("session-9", 4)))), SealFieldView.Of(seal));
            Assert.Equal("session-9", kept.SessionId);
            Assert.Equal(4, kept.Occurrence);
            Assert.Null(seal.Execution.Events[1].Session);
            Assert.All(seal.Execution.Commands.Where(c => c != null), c => Assert.Null(c.Observations));
            Assert.Equal(Version2SealFrame.ManifestDigest, seal.ManifestDigest);
            Assert.Equal(seal.ManifestDigest, InventoryFormat.ManifestDigestOf(seal, 2));
            Assert.Throws<ArgumentException>(() => InventoryFormat.ManifestDigestOf(seal, 3));
        }

        // [Constraint] a Version 3 frame keeps every sealed command fact's own observations exactly (null, a missing
        //   array, an observed empty one and a null element all distinct), appends after the real Version 2 frame
        //   without touching it, and its digest measures the same under the version it was sealed with.
        [Fact]
        public void AVersion3SealFrame_KeepsSealedCommandObservationsExactly_AndFollowsAVersion2Frame()
        {
            SourceManifest seal = InventoryFormat.Finalized(SealSpecimen.Manifest(digest: null, inventoryRevision: 0, session: new ObservedSession("session-9", 4)), 1);
            var delta = new InventoryDelta(InventorySpecimen.None<ProducerSummary>(), InventorySpecimen.None<ItemSummary>(), InventorySpecimen.None<ItemQualification>(),
                InventorySpecimen.None<EvidenceGap>(), 0, InventorySpecimen.None<JobSummary>(), SealSpecimen.Handoff(), seal, InventorySpecimen.None<CleanupDuty>());
            byte[] frame = InventoryFormat.EncodeFrame(Binding, 1, delta, InventoryFormat.GenesisDigest);
            byte[] old = Version2SealFrame.Bytes();
            var cleanup = new InventoryDelta(InventorySpecimen.None<ProducerSummary>(), InventorySpecimen.None<ItemSummary>(), InventorySpecimen.None<ItemQualification>(),
                InventorySpecimen.None<EvidenceGap>(), 0, InventorySpecimen.None<JobSummary>(), null, null, ImmutableArray.Create(InventorySpecimen.Duty(true)));
            byte[] next = InventoryFormat.EncodeFrame(Binding, 2, cleanup, InventoryFormat.FrameDigest(old));

            InventoryFold fold = FoldOne(frame);
            InventoryFold mixed = FoldAll(new List<byte[]> { old, next });

            Assert.Equal(InventoryFormat.Version, BitConverter.ToInt32(frame, 8));
            Assert.Equal(InventoryFrameStatus.Valid, fold.Status);
            Assert.Equal(SealFieldView.Of(seal), SealFieldView.Of(fold.Record.Seal));
            Assert.Null(fold.Record.Seal.Execution.Commands[0].Observations);
            Assert.Equal(TimeSpan.FromTicks(123456789), fold.Record.Seal.Execution.Commands[0].Result.Observations.Elapsed);
            Assert.NotNull(fold.Record.Seal.Execution.Commands[1].Observations);
            Assert.Null(fold.Record.Seal.Execution.Commands[1].Result);
            Assert.True(fold.Record.Seal.Execution.Commands[1].Observations.Diagnostics.IsDefault);
            Assert.Null(fold.Record.Seal.Execution.Commands[1].Observations.Elapsed);
            Assert.False(fold.Record.Seal.Execution.Commands[1].Observations.Details.IsDefault);
            Assert.Null(fold.Record.Seal.Execution.Commands[2].Observations);
            // [Constraint] this seal was written by this writer, so "the version it was sealed with" is the current
            //   manifest encoding, not the literal that was current when the case was written.
            Assert.Equal(seal.ManifestDigest, InventoryFormat.ManifestDigestOf(fold.Record.Seal, InventoryFormat.ManifestVersion));
            Assert.Equal(InventoryFrameStatus.Valid, mixed.Status);
            Assert.Equal(Version2SealFrame.ManifestDigest, mixed.Record.Seal.ManifestDigest);
        }

        [Fact]
        public void Finalized_ResolvesTheCommitRevisionBeforeDigesting()
        {
            SourceManifest proposal = SealSpecimen.Manifest(digest: null, inventoryRevision: 0);

            SourceManifest atSeven = InventoryFormat.Finalized(proposal, 7);
            SourceManifest atEight = InventoryFormat.Finalized(proposal, 8);

            Assert.Equal(7, atSeven.InventoryRevision);
            Assert.Equal(InventoryFormat.ManifestDigestOf(atSeven), atSeven.ManifestDigest);
            Assert.NotEqual(InventoryFormat.ManifestDigestOf(proposal), atSeven.ManifestDigest);
            Assert.NotEqual(atSeven.ManifestDigest, atEight.ManifestDigest);
            Assert.Equal(SealFieldView.Of(SealSpecimen.Manifest(digest: atSeven.ManifestDigest, inventoryRevision: 7)), SealFieldView.Of(atSeven));
        }

        [Fact]
        public void Apply_KeepsTheSealedManifestUnchangedThroughALaterCleanupRevision()
        {
            InventoryFold folded = FoldAll(Frames(Binding, SealSequence(SealSpecimen.Manifest())));

            Assert.Equal(4, folded.Record.Revision);
            Assert.True(folded.Record.Cleanup[0].Done);
            Assert.Equal(SealFieldView.Of(SealSpecimen.Manifest()), SealFieldView.Of(folded.Record.Seal));
        }

        [Fact]
        public void Apply_RefusesASealBeforeAHandoff_AndAcceptsItWithOrAfterTheHandoff()
        {
            SourceManifest seal = SealSpecimen.Manifest();

            Assert.Null(InventoryRevision.Apply(null, Binding, 1, Sections(seal: seal)));
            Assert.Same(seal, InventoryRevision.Apply(null, Binding, 1, Sections(handoff: SealSpecimen.Handoff(), seal: seal)).Seal);
            InventoryRecord bound = InventoryRevision.Apply(null, Binding, 1, Sections(handoff: SealSpecimen.Handoff()));
            Assert.Same(seal, InventoryRevision.Apply(bound, Binding, 2, Sections(seal: seal)).Seal);
        }

        [Fact]
        public void Fold_RefusesCorrupt_ForAnEnumBeyondItsLastMember_AndAcceptsTheLastMember()
        {
            byte[] frame = InventoryFormat.EncodeFrame(Binding, 1, InventorySpecimen.Delta(producers: ImmutableArray.Create(new ProducerSummary(InventorySpecimen.Producer(), ProducerStanding.Registered, null))), InventoryFormat.GenesisDigest);
            int standing = ProducersCountOffset() + 4 + 1 + 1 + (5 + 2 * "exec-1".Length) + (5 + 2 * "capture".Length) + 4 + 8;
            byte[] beyond = (byte[])frame.Clone();
            PutInt32(beyond, standing, (int)ProducerStanding.Retired + 1);
            byte[] last = (byte[])frame.Clone();
            PutInt32(last, standing, (int)ProducerStanding.Retired);

            Assert.Equal(InventoryFrameStatus.Corrupt, FoldOne(Redigest(beyond)).Status);
            InventoryFold kept = FoldOne(Redigest(last));
            Assert.Equal(InventoryFrameStatus.Valid, kept.Status);
            Assert.Equal(ProducerStanding.Retired, kept.Record.Producers[0].Standing);
        }

        [Fact]
        public void Fold_RefusesCorrupt_ForTrailingBytesInsideAFrameBody()
        {
            byte[] frame = EmptyFrame();
            byte[] longer = new byte[frame.Length + 1];
            Array.Copy(frame, 0, longer, 0, frame.Length - 32);
            longer[frame.Length - 32] = 7;
            PutInt32(longer, FrameHeader - 4, BitConverter.ToInt32(frame, FrameHeader - 4) + 1);

            Assert.Equal(InventoryFrameStatus.Corrupt, FoldOne(Redigest(longer)).Status);
        }

        [Fact]
        public void Fold_RefusesForeign_ForIntactFramesOfAnotherStorageRoot()
        {
            Assert.Equal(InventoryFrameStatus.Foreign, FoldOne(EmptyFrame(), InventorySpecimen.Binding("D:\\other-root")).Status);
        }

        [Fact]
        public void TheRootIdentity_StaysExact_SoARootDifferingOnlyInCaseIsForeign()
        {
            ExecutionBinding upper = InventorySpecimen.Binding("D:\\OWNED-ROOT");
            byte[] head = InventoryFormat.EncodeHead(Binding, new InventoryHead(0, 0, InventoryFormat.GenesisDigest));

            Assert.Equal(InventoryFrameStatus.Foreign, FoldOne(EmptyFrame(), upper).Status);
            Assert.Equal(InventoryFrameStatus.Foreign, InventoryFormat.DecodeHead(head, upper).Status);
            Assert.Equal(InventoryFrameStatus.Valid, InventoryFormat.DecodeHead(head, Binding).Status);
            Assert.False(InventoryFormat.SameBinding(Binding, upper));
        }

        [Fact]
        public void Fold_RefusesCorruptNotIncompatible_WhenTheVersionBytesAreDamagedUnderTheOldDigest()
        {
            byte[] damaged = EmptyFrame();
            PutInt32(damaged, 8, InventoryFormat.Version + 1);

            Assert.Equal(InventoryFrameStatus.Corrupt, FoldOne(damaged).Status);
        }

        [Fact]
        public void Head_RefusesCorrupt_WhenTheLastByteOfItsOwnDigestIsDamaged()
        {
            byte[] head = InventoryFormat.EncodeHead(Binding, Genesis);
            head[head.Length - 1] ^= 0x01;

            Assert.Equal(InventoryFrameStatus.Corrupt, InventoryFormat.DecodeHead(head, Binding).Status);
        }

        [Fact]
        public void Apply_KeepsTwoGenerationsOfOneProducerApart_AndReplacesTheSameGeneration()
        {
            var g1 = new ProducerSummary(InventorySpecimen.Producer(1), ProducerStanding.Registered, null);
            var g2 = new ProducerSummary(InventorySpecimen.Producer(2), ProducerStanding.Registered, null);
            var g1Retired = new ProducerSummary(InventorySpecimen.Producer(1), ProducerStanding.Retired, GrantPurpose.Live);

            InventoryRecord first = InventoryRevision.Apply(null, Binding, 1, InventorySpecimen.Delta(producers: ImmutableArray.Create(g1)));
            InventoryRecord second = InventoryRevision.Apply(first, Binding, 2, InventorySpecimen.Delta(producers: ImmutableArray.Create(g2)));
            InventoryRecord third = InventoryRevision.Apply(second, Binding, 3, InventorySpecimen.Delta(producers: ImmutableArray.Create(g1Retired)));

            Assert.Equal(2, second.Producers.Length);
            Assert.Equal(2, third.Producers.Length);
            Assert.Equal(ProducerStanding.Retired, third.Producers[0].Standing);
            Assert.Equal(ProducerStanding.Registered, third.Producers[1].Standing);
        }

        private static InventoryDelta Sections(Handoff handoff = null, SourceManifest seal = null, ImmutableArray<JobSummary> jobs = default(ImmutableArray<JobSummary>))
        {
            return new InventoryDelta(InventorySpecimen.None<ProducerSummary>(), InventorySpecimen.None<ItemSummary>(), InventorySpecimen.None<ItemQualification>(),
                InventorySpecimen.None<EvidenceGap>(), 0, jobs.IsDefault ? InventorySpecimen.None<JobSummary>() : jobs, handoff, seal, InventorySpecimen.None<CleanupDuty>());
        }

        private static JobSummary Job(string jobId, JobDisposition disposition)
        {
            return new JobSummary(new JobRef("exec-1", jobId, "trig-1", 1), InventorySpecimen.Producer(), Mega.TestExecutionEvidence.Resolves_EvidenceSettings.TriggerClass.BlockingFailure,
                disposition, PendingReason.None, null, null, ImmutableArray<JobWindow>.Empty, null, null);
        }

        [Fact]
        public void Apply_SetsTheHandoffAndTheSealOnceEach_AndRefusesASecondSetting()
        {
            var handoff = new Handoff("terminal-1", 0, ImmutableArray<OwedWork>.Empty, 1, 3);
            var seal = new SourceManifest("exec-1", "digest-1", 2, ImmutableArray<ManifestEntry>.Empty, ImmutableArray<SealedJob>.Empty, ImmutableArray<TriggerFact>.Empty,
                null, null, Completeness.Complete, ImmutableArray<EvidenceGap>.Empty, null);

            InventoryRecord bound = InventoryRevision.Apply(null, Binding, 1, Sections(handoff: handoff));
            InventoryRecord sealedRecord = InventoryRevision.Apply(bound, Binding, 2, Sections(seal: seal));

            Assert.Same(handoff, sealedRecord.Handoff);
            Assert.Same(seal, sealedRecord.Seal);
            Assert.Null(InventoryRevision.Apply(bound, Binding, 2, Sections(handoff: handoff)));
            Assert.Null(InventoryRevision.Apply(sealedRecord, Binding, 3, Sections(seal: seal)));
        }

        [Fact]
        public void Apply_ReplacesAJobByItsJobId_AndAppendsAJobOfAnotherId()
        {
            InventoryRecord first = InventoryRevision.Apply(null, Binding, 1, Sections(jobs: ImmutableArray.Create(Job("job-1", JobDisposition.Pending))));
            InventoryRecord replaced = InventoryRevision.Apply(first, Binding, 2, Sections(jobs: ImmutableArray.Create(Job("job-1", JobDisposition.Completed))));
            InventoryRecord appended = InventoryRevision.Apply(replaced, Binding, 3, Sections(jobs: ImmutableArray.Create(Job("job-2", JobDisposition.Pending))));

            Assert.Single(replaced.Jobs);
            Assert.Equal(JobDisposition.Completed, replaced.Jobs[0].Disposition);
            Assert.Equal(2, appended.Jobs.Length);
            Assert.Equal("job-2", appended.Jobs[1].Job.JobId);
        }

        private static byte[] Hex(string hex)
        {
            hex = hex.Replace(" ", "");
            byte[] bytes = new byte[hex.Length / 2];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = Convert.ToByte(hex.Substring(2 * i, 2), 16);
            return bytes;
        }

        private static byte[] WithDigest(byte[] content)
        {
            byte[] hash;
            using (var sha = new SHA256Managed()) { hash = sha.ComputeHash(content); }
            byte[] all = new byte[content.Length + 32];
            Array.Copy(content, all, content.Length);
            Array.Copy(hash, 0, all, content.Length, 32);
            return all;
        }

        // [Constraint] version 1's layout written out byte by byte for the binding (R:, e, a): a changed accepted
        //   layout must change the version, so an old log reads Incompatible rather than Corrupt.
        private const string BindingBytes = "01 01 01 02000000 5200 3A00 01 01000000 6500 01 01000000 6100";

        [Fact]
        public void TheVersion1FrameOfAnEmptyDelta_StillFoldsFromItsLiteralBytes_AndTheWriterEmitsTheSameBodyAtEachLaterVersion()
        {
            var binding = new ExecutionBinding(new StorageRoot("R:"), "e", "a");
            string body = BindingBytes + " 01 00000000 01 00000000 01 00000000 01 00000000 00000000 01 00000000 00 00 01 00000000";
            byte[] literal = WithDigest(Hex("454E56494E46524D 01000000 0100000000000000 " + new string('0', 64) + " 3D000000 " + body));
            byte[] literal2 = WithDigest(Hex("454E56494E46524D 02000000 0100000000000000 " + new string('0', 64) + " 3D000000 " + body));
            byte[] literal3 = WithDigest(Hex("454E56494E46524D 03000000 0100000000000000 " + new string('0', 64) + " 3D000000 " + body));
            byte[] literal4 = WithDigest(Hex("454E56494E46524D 04000000 0100000000000000 " + new string('0', 64) + " 3D000000 " + body));

            byte[] literal5 = WithDigest(Hex("454E56494E46524D 05000000 0100000000000000 " + new string('0', 64) + " 3D000000 " + body));
            // [Constraint] the writer's own current bytes, pinned as a literal rather than derived from the production
            //   constant, so a version change must be written here deliberately. Versions 1 to 6 stay valid reads of
            //   the identical body.
            byte[] literal6 = WithDigest(Hex("454E56494E46524D 06000000 0100000000000000 " + new string('0', 64) + " 3D000000 " + body));
            byte[] literal7 = WithDigest(Hex("454E56494E46524D 07000000 0100000000000000 " + new string('0', 64) + " 3D000000 " + body));
            byte[] encoded = InventoryFormat.EncodeFrame(binding, 1, InventorySpecimen.Delta(), InventoryFormat.GenesisDigest);

            Assert.Equal(literal7, encoded);
            foreach (byte[] prior in new[] { literal, literal2, literal3, literal4, literal5, literal6 })
                Assert.Equal(InventoryFrameStatus.Valid, InventoryFormat.Fold(null, Genesis, prior, new InventoryHead(1, prior.Length, InventoryFormat.FrameDigest(prior)), binding).Status);
        }

        [Fact]
        public void TheVersion1Head_StillDecodesFromItsLiteralBytes_AndTheWriterEmitsTheSameHeadAtEachLaterVersion()
        {
            var binding = new ExecutionBinding(new StorageRoot("R:"), "e", "a");
            string tail = "00112233445566778899aabbccddeeff00112233445566778899aabbccddeeff";
            byte[] literal = WithDigest(Hex("454E564948454144 01000000 " + BindingBytes + " 0200000000000000 3412000000000000 " + tail));
            byte[] literal2 = WithDigest(Hex("454E564948454144 02000000 " + BindingBytes + " 0200000000000000 3412000000000000 " + tail));
            byte[] literal3 = WithDigest(Hex("454E564948454144 03000000 " + BindingBytes + " 0200000000000000 3412000000000000 " + tail));
            byte[] literal4 = WithDigest(Hex("454E564948454144 04000000 " + BindingBytes + " 0200000000000000 3412000000000000 " + tail));

            byte[] literal5 = WithDigest(Hex("454E564948454144 05000000 " + BindingBytes + " 0200000000000000 3412000000000000 " + tail));
            // [Constraint] the writer's own current head bytes, pinned as a literal rather than derived from the
            //   production constant. Versions 1 to 6 stay valid reads of the identical body.
            byte[] literal6 = WithDigest(Hex("454E564948454144 06000000 " + BindingBytes + " 0200000000000000 3412000000000000 " + tail));
            byte[] literal7 = WithDigest(Hex("454E564948454144 07000000 " + BindingBytes + " 0200000000000000 3412000000000000 " + tail));
            byte[] beyond = Hex("454E564948454144 00000000 " + BindingBytes + " 0200000000000000 3412000000000000 " + tail);
            PutInt32(beyond, 8, InventoryFormat.Version + 1);
            byte[] encoded = InventoryFormat.EncodeHead(binding, new InventoryHead(2, 0x1234, tail));
            HeadDecoding decoded = InventoryFormat.DecodeHead(literal, binding);

            Assert.Equal(literal7, encoded);
            Assert.Equal(InventoryFrameStatus.Valid, decoded.Status);
            Assert.True(InventoryFormat.SameHead(new InventoryHead(2, 0x1234, tail), decoded.Head));
            foreach (byte[] prior in new[] { literal2, literal3, literal4, literal5, literal6 })
                Assert.Equal(InventoryFrameStatus.Valid, InventoryFormat.DecodeHead(prior, binding).Status);
            // [Constraint] one past the highest written version is unsupported whatever that version is, so this
            //   control cannot go stale into a Valid read when the writer advances.
            Assert.Equal(InventoryFrameStatus.Incompatible, InventoryFormat.DecodeHead(WithDigest(beyond), binding).Status);
        }

        [Fact]
        public void Fold_ReadsTheSameExecutionUnderAnyAsciiCaseOfItsId_EvenFramesWrittenUnderEach_ButNotAnotherActivationCase()
        {
            List<byte[]> frames = Frames(Binding, InventorySpecimen.Sequence());
            ExecutionBinding alias = InventorySpecimen.Binding(Root, "EXEC-1");
            ExecutionBinding activationCase = InventorySpecimen.Binding(Root, "exec-1", "ACT-1");
            InventoryDelta[] sequence = InventorySpecimen.Sequence();
            byte[] first = InventoryFormat.EncodeFrame(Binding, 1, sequence[0], InventoryFormat.GenesisDigest);
            byte[] second = InventoryFormat.EncodeFrame(alias, 2, sequence[1], InventoryFormat.FrameDigest(first));
            var mixed = new List<byte[]> { first, second };

            InventoryFold underAlias = InventoryFormat.Fold(null, Genesis, Join(frames), HeadOf(frames), alias);
            InventoryFold mixedFrames = InventoryFormat.Fold(null, Genesis, Join(mixed), HeadOf(mixed), Binding);
            InventoryFold otherActivation = InventoryFormat.Fold(null, Genesis, Join(frames), HeadOf(frames), activationCase);

            Assert.Equal(InventoryFrameStatus.Valid, underAlias.Status);
            Assert.Equal(InventoryFieldView.Of(FoldAll(frames).Record), InventoryFieldView.Of(underAlias.Record));
            Assert.Equal(InventoryFrameStatus.Valid, mixedFrames.Status);
            Assert.Equal(InventoryFrameStatus.Foreign, otherActivation.Status);
        }
        [Fact]
        public void Fold_TakesASeriesStepOnlyWithPositiveSamples_AndAnEndPastTheAcceptedOne_AndCountsTheBatches()
        {
            InventoryDelta first = InventorySpecimen.Delta(samples: 3, series: InventorySpecimen.Step(100));
            InventoryDelta later = InventorySpecimen.Delta(samples: 1, series: InventorySpecimen.Step(140));
            InventoryDelta noStep = InventorySpecimen.Delta(samples: 1);
            InventoryDelta stepWithoutSamples = InventorySpecimen.Delta(series: InventorySpecimen.Step(140));
            InventoryDelta sameEnd = InventorySpecimen.Delta(samples: 1, series: InventorySpecimen.Step(100));
            InventoryDelta badDigest = InventorySpecimen.Delta(samples: 1, series: new SeriesStep(140, "ABC"));
            InventoryRecord once = InventoryRevision.Apply(null, Binding, 1, first);

            InventoryFold fold = FoldAll(Frames(Binding, new[] { first, InventorySpecimen.Delta(), later }));

            Assert.Equal(InventoryFrameStatus.Valid, fold.Status);
            Assert.Equal(4, fold.Record.Samples);
            Assert.Equal(140, fold.Record.Series.End);
            Assert.Equal(2, fold.Record.Series.Batches);
            Assert.Equal(3, fold.Record.Series.Revision);
            Assert.Equal(InventorySpecimen.Step(140).Digest, fold.Record.Series.Digest);
            Assert.Null(InventoryRevision.Apply(once, Binding, 2, noStep));
            Assert.Null(InventoryRevision.Apply(once, Binding, 2, stepWithoutSamples));
            Assert.Null(InventoryRevision.Apply(once, Binding, 2, sameEnd));
            Assert.Null(InventoryRevision.Apply(once, Binding, 2, badDigest));
            Assert.Null(InventoryRevision.Apply(null, Binding, 1, InventorySpecimen.Delta()).Series);
        }

        // [Constraint] an oracle for where Version 3 places its additions in a seal, independent of this writer and of
        //   V3Golden: Version 3 bodies are derived from the real Version 2 frame's body (Version2SealFrame, its stored
        //   manifest digest kept as written) by the documented changes alone, located from the old bytes. Its first
        //   command is an Uncertain one with a result, a tuple Version 3 refuses, so its two canonical forms are
        //   derived from it. The Completed form changes only the 4-byte Stage, gains a presence byte at the result's
        //   Elapsed (01 before the ticks, or 00 in their place when absent) and a 00 after the Uncertainty for its
        //   absent block. The Uncertain form has 00 for its absent result and, after the Uncertainty, 00 for no block,
        //   or 01 and the result's old sequence with its presence byte at Elapsed's place. The sparse Admitted command
        //   after it (its flag, a null admission, its Stage, a null issuance and a null result before its
        //   Uncertainty) gains a 00 block. A presence byte other than 00 or 01 at any of these places, or a Stage
        //   changed to one that does not carry the payload or to no stage at all, is Corrupt once the frame digest is
        //   made consistent again.
        [Fact]
        public void AVersion3SealFrame_IsDerivedFromTheVersion2FrameBytes_WithTheElapsedFlagAndCommandBlocksAtTheirPlaces()
        {
            byte[] old = SealBody(Version2SealFrame.Bytes());
            // [Constraint] the derivation is of the command section, so it uses the sealed-job shape those Version 2
            //   bytes actually hold: no attempt summary. Where the Version 6 field is inserted instead has its own
            //   case below (SealedJobAttempts_AreInsertedInsideTheSealedJobs_...).
            SourceManifest manifest = WithoutAttempts(SealSpecimen.PreVersion3Manifest(digest: Version2SealFrame.ManifestDigest, inventoryRevision: 1, session: new ObservedSession("session-9", 4)));
            CommandFact tuple = manifest.Execution.Commands[0];
            CommandFact sparse = manifest.Execution.Commands[1];
            // Version 4 adds an explicit absent selector after the old meaning's timeout source.
            int selector = OnlyIndex(old, Text(tuple.Admission.Meaning.TimeoutSource)) + Text(tuple.Admission.Meaning.TimeoutSource).Length;
            old = Concat(Slice(old, 0, selector), Flag(false), Slice(old, selector, old.Length));
            // Version 6's manifest encoding 5 adds one attempt-summary field to each present sealed job, after its
            // windows. These Version 2 bytes have none and this manifest's jobs carry none, so the derivation inserts
            // the absent flag for the full job and for the sparse job; the null job writes only its own flag.
            int sparse2 = SparseSealedJobAt(old, false), sparseEnd = sparse2 + SparseSealedJob().Length;
            old = Concat(Slice(old, 0, sparse2), Flag(false), Slice(old, sparse2, sparseEnd), Flag(false), Slice(old, sparseEnd, old.Length));
            CommandObservations kept = tuple.Result.Observations;
            int stage = OnlyIndex(old, Concat(Int32Bytes((int)tuple.Stage), Flag(true), Text(tuple.Issuance.AttemptId)));
            int elapsed = OnlyIndex(old, Int64Bytes(kept.Elapsed.Value.Ticks));
            int block = OnlyIndex(old, Concat(Int32Bytes((int)tuple.Uncertainty), Int32Bytes((int)tuple.Continuation), Int32Bytes(tuple.SoftFailureCount), Int64Bytes(tuple.Revision))) + 4;
            int sequence = OnlyIndex(old, Concat(Flag(true), Int32Bytes((int)tuple.Result.Kind), Flag(kept.EffectObserved), Flag(kept.CompletionObserved), Text(kept.ProviderCode))) + 5;
            int result = sequence - 5;
            int sparseStart = block + 4 + 4 + 8;
            int sparseBlock = sparseStart + 1 + 1 + 4 + 1 + 1 + 4;
            Assert.True(stage < result && elapsed > sequence && elapsed < block - 4, "the Stage precedes the result, whose Elapsed lies before the Uncertainty");
            Assert.Equal(Concat(Flag(true), Flag(false), Int32Bytes((int)sparse.Stage), Flag(false), Flag(false), Int32Bytes((int)sparse.Uncertainty)), Slice(old, sparseStart, sparseBlock));
            byte[] before = Slice(old, sequence, elapsed);
            byte[] ticks = Slice(old, elapsed, elapsed + 8);
            byte[] after = Slice(old, elapsed + 8, block - 4);
            byte[] uncertainty = Slice(old, block - 4, block);
            byte[] rest = Concat(Slice(old, block, sparseBlock), Flag(false), Slice(old, sparseBlock, old.Length));
            byte[] completedHead = Concat(Slice(old, 0, stage), Int32Bytes((int)CommandStage.Completed), Slice(old, stage + 4, elapsed));
            byte[] uncertainHead = Concat(Slice(old, 0, result), Flag(false), uncertainty);
            CommandFact completed = Shaped(tuple, CommandStage.Completed, tuple.Result, null);
            CommandFact uncertain = Shaped(tuple, CommandStage.Uncertain, null, kept);

            Assert.Equal(Concat(completedHead, Flag(true), ticks, after, uncertainty, Flag(false), rest), SealBody(SealFrame(WithFirstCommand(manifest, completed))));
            Assert.Equal(Concat(completedHead, Flag(false), after, uncertainty, Flag(false), rest),
                SealBody(SealFrame(WithFirstCommand(manifest, Shaped(tuple, CommandStage.Completed, new ObjectiveResult(tuple.Result.Kind, WithElapsed(kept, null)), null)))));
            Assert.Equal(Concat(uncertainHead, Flag(false), rest), SealBody(SealFrame(WithFirstCommand(manifest, Shaped(tuple, CommandStage.Uncertain, null, null)))));
            Assert.Equal(Concat(uncertainHead, Flag(true), before, Flag(true), ticks, after, rest), SealBody(SealFrame(WithFirstCommand(manifest, uncertain))));
            Assert.Equal(Concat(uncertainHead, Flag(true), before, Flag(false), after, rest),
                SealBody(SealFrame(WithFirstCommand(manifest, Shaped(tuple, CommandStage.Uncertain, null, WithElapsed(kept, null))))));
            Assert.Throws<ArgumentException>(() => SealFrame(manifest));

            byte[] completedFrame = SealFrame(WithFirstCommand(manifest, completed));
            byte[] uncertainFrame = SealFrame(WithFirstCommand(manifest, uncertain));
            int sparsePresence = uncertainHead.Length + 1 + before.Length + 1 + 8 + after.Length + (sparseBlock - block);
            var presences = new[]
            {
                Tuple.Create(completedFrame, elapsed), Tuple.Create(completedFrame, block + 1), Tuple.Create(uncertainFrame, uncertainHead.Length),
                Tuple.Create(uncertainFrame, uncertainHead.Length + 1 + before.Length), Tuple.Create(uncertainFrame, sparsePresence),
            };
            foreach (Tuple<byte[], int> presence in presences)
            {
                Assert.Equal(InventoryFormat.Version, BitConverter.ToInt32(presence.Item1, 8));
                Assert.Equal(InventoryFrameStatus.Valid, FoldOne(presence.Item1).Status);
                Assert.True(presence.Item1[FrameHeader + presence.Item2] <= 1, "a presence byte sits at " + presence.Item2);
                byte[] damaged = (byte[])presence.Item1.Clone();
                damaged[FrameHeader + presence.Item2] = 2;
                Assert.Equal(InventoryFrameStatus.Corrupt, FoldOne(Redigest(damaged)).Status);
            }
            foreach (Tuple<byte[], CommandStage> changed in new[]
            {
                Tuple.Create(completedFrame, CommandStage.Uncertain), Tuple.Create(completedFrame, CommandStage.Issued), Tuple.Create(completedFrame, CommandStage.Admitted),
                Tuple.Create(uncertainFrame, CommandStage.Completed), Tuple.Create(uncertainFrame, CommandStage.Issued), Tuple.Create(uncertainFrame, CommandStage.Admitted),
                Tuple.Create(completedFrame, (CommandStage)4), Tuple.Create(uncertainFrame, (CommandStage)4),
            })
            {
                byte[] damaged = (byte[])changed.Item1.Clone();
                Array.Copy(Int32Bytes((int)changed.Item2), 0, damaged, FrameHeader + stage, 4);
                Assert.Equal(InventoryFrameStatus.Corrupt, FoldOne(Redigest(damaged)).Status);
            }
        }

        // [Constraint] Version 3's sealed command shape (InventoryFormat.Canonical): a Version 3 write or digest
        //   refuses each command whose payload its stage does not carry (Completed without its result or with its own
        //   observations; Uncertain with a result; Admitted or Issued with either) and each stage value that names no
        //   command stage, even with empty payloads, as invalid input. The canonical manifest and its empty Admitted
        //   and Issued neighbours seal, digest and fold.
        [Fact]
        public void AVersion3Seal_RefusesACommandWhosePayloadItsStageDoesNotCarry()
        {
            SourceManifest manifest = SealSpecimen.Manifest();
            CommandFact c = manifest.Execution.Commands[0];
            CommandFact u = manifest.Execution.Commands[1];
            var contradictory = new[]
            {
                Shaped(c, CommandStage.Completed, null, null), Shaped(c, CommandStage.Completed, c.Result, u.Observations),
                Shaped(u, CommandStage.Uncertain, c.Result, u.Observations), Shaped(u, CommandStage.Uncertain, c.Result, null),
                Shaped(u, CommandStage.Issued, null, u.Observations), Shaped(u, CommandStage.Issued, c.Result, null),
                Shaped(u, CommandStage.Admitted, null, u.Observations), Shaped(u, CommandStage.Admitted, c.Result, null),
                Shaped(u, (CommandStage)4, null, null), Shaped(u, (CommandStage)(-1), null, null), Shaped(u, (CommandStage)int.MaxValue, null, null),
            };

            Assert.Equal(InventoryFrameStatus.Valid, FoldOne(SealFrame(manifest)).Status);
            foreach (CommandFact fact in contradictory)
            {
                SourceManifest invalid = WithFirstCommand(manifest, fact);
                Assert.Throws<ArgumentException>(() => SealFrame(invalid));
                Assert.Throws<ArgumentException>(() => InventoryFormat.ManifestDigestOf(invalid));
            }
            foreach (CommandStage empty in new[] { CommandStage.Admitted, CommandStage.Issued })
            {
                SourceManifest valid = WithFirstCommand(manifest, Shaped(u, empty, null, null));
                InventoryFold fold = FoldOne(SealFrame(valid));
                Assert.Equal(InventoryFrameStatus.Valid, fold.Status);
                Assert.Equal(empty, fold.Record.Seal.Execution.Commands[0].Stage);
                Assert.Matches("^[0-9a-f]{64}$", InventoryFormat.ManifestDigestOf(valid));
            }
        }

        // [Constraint] the seal frame Version2SealFrame was written from, at this writer's version: revision 1 of
        //   Binding chained to the genesis digest, with SealSpecimen.Handoff() and `seal`.
        private static byte[] SealFrame(SourceManifest seal)
        {
            var delta = new InventoryDelta(InventorySpecimen.None<ProducerSummary>(), InventorySpecimen.None<ItemSummary>(), InventorySpecimen.None<ItemQualification>(),
                InventorySpecimen.None<EvidenceGap>(), 0, InventorySpecimen.None<JobSummary>(), SealSpecimen.Handoff(), seal, InventorySpecimen.None<CleanupDuty>());
            return InventoryFormat.EncodeFrame(Binding, 1, delta, InventoryFormat.GenesisDigest);
        }

        // [Constraint] a frame's body: after the FrameHeader bytes (whose last 4 give its length), before the 32-byte
        //   frame digest.
        private static byte[] SealBody(byte[] frame)
        {
            Assert.Equal(frame.Length - FrameHeader - 32, BitConverter.ToInt32(frame, FrameHeader - 4));
            return Slice(frame, FrameHeader, frame.Length - 32);
        }

        // [Constraint] the manifest with `fact` as its first sealed command; every other value is the same.
        private static SourceManifest WithFirstCommand(SourceManifest m, CommandFact fact)
        {
            SealedExecution e = m.Execution;
            var execution = new SealedExecution(e.HistoryRevision, e.ExternalReferences, e.Terminal, e.Commands.SetItem(0, fact), e.Events);
            return new SourceManifest(m.ExecutionId, m.ManifestDigest, m.InventoryRevision, m.Entries, m.Jobs, m.Triggers, m.Policy, m.Series, m.Completeness, m.Gaps, execution);
        }

        // [Constraint] the command with `stage`, `result` and its own `observations` in place of its own; every other
        //   field is the same value.
        private static CommandFact Shaped(CommandFact f, CommandStage stage, ObjectiveResult result, CommandObservations observations)
        {
            return new CommandFact(f.Admission, stage, f.Issuance, result, f.Uncertainty, observations, f.Continuation, f.SoftFailureCount, f.Revision);
        }

        private static CommandObservations WithElapsed(CommandObservations o, TimeSpan? elapsed)
        {
            return new CommandObservations(o.ProviderCode, o.Details, o.Diagnostics, o.DiagnosticsCollection, o.Polls, o.Session, o.EffectStarted, o.EffectObserved, o.CompletionObserved, elapsed, o.Observed);
        }

        // [Constraint] the offset of the one occurrence of `pattern`; a pattern found elsewhere too fails the case.
        private static int OnlyIndex(byte[] bytes, byte[] pattern)
        {
            int found = -1;
            int count = 0;
            for (int i = 0; i + pattern.Length <= bytes.Length; i++)
            {
                int j = 0;
                while (j < pattern.Length && bytes[i + j] == pattern[j]) j++;
                if (j == pattern.Length) { found = i; count++; }
            }
            Assert.Equal(1, count);
            return found;
        }

        private static byte[] Slice(byte[] bytes, int from, int to)
        {
            byte[] part = new byte[to - from];
            Array.Copy(bytes, from, part, 0, part.Length);
            return part;
        }

        private static byte[] Concat(params byte[][] parts)
        {
            var all = new List<byte>();
            foreach (byte[] part in parts) all.AddRange(part);
            return all.ToArray();
        }

        private static byte[] Flag(bool value) { return new[] { value ? (byte)1 : (byte)0 }; }

        private static byte[] Int32Bytes(int value) { return BitConverter.GetBytes(value); }

        private static byte[] Int64Bytes(long value) { return BitConverter.GetBytes(value); }

        // [Constraint] text as written: its presence flag, its 4-byte length, then its UTF-16 code units, low byte
        //   first.
        private static byte[] Text(string value)
        {
            var bytes = new List<byte>(Concat(Flag(true), Int32Bytes(value.Length)));
            foreach (char c in value) { bytes.Add((byte)c); bytes.Add((byte)(c >> 8)); }
            return bytes.ToArray();
        }

        private static List<string> JobsView(InventoryRecord record)
        {
            var f = new List<string>();
            SealFieldView.Jobs(f, "jobs", record.Jobs);
            return f;
        }

        // [Constraint] the real Version 3 job frame (Version3JobFrame, the Version 3 writer's bytes) folds as written,
        //   and a Version 4 frame recording the same job's attempt Deferred chains after it.
        [Fact]
        public void AVersion3JobFrame_FoldsAsWritten_AndAVersion4DeferralFollowsIt()
        {
            byte[] old = Version3JobFrame.Bytes();
            byte[] next = InventoryFormat.EncodeFrame(Binding, 2, JobSpecimen.Delta(JobSpecimen.Job(AttemptState.Deferred, JobDisposition.Pending, PendingReason.Paused)), InventoryFormat.FrameDigest(old));

            InventoryFold first = FoldOne(old);
            InventoryFold both = FoldAll(new List<byte[]> { old, next });

            Assert.Equal(Version3JobFrame.Length, old.Length);
            Assert.Equal(3, BitConverter.ToInt32(old, 8));
            Assert.Equal(Version3JobFrame.FrameDigest, InventoryFormat.FrameDigest(old));
            Assert.Equal(InventoryFrameStatus.Valid, first.Status);
            Assert.Equal(JobsView(new InventoryRecord(Binding, 1, ImmutableArray<ProducerSummary>.Empty, ImmutableArray<ItemSummary>.Empty, ImmutableArray<ItemQualification>.Empty,
                ImmutableArray<EvidenceGap>.Empty, 0, ImmutableArray.Create(JobSpecimen.Job(AttemptState.Open)), null, null, ImmutableArray<CleanupDuty>.Empty)), JobsView(first.Record));
            Assert.Equal(InventoryFormat.Version, BitConverter.ToInt32(next, 8));
            Assert.Equal(InventoryFrameStatus.Valid, both.Status);
            AttemptSummary attempts = both.Record.Jobs.Single().Attempts;
            Assert.Equal(AttemptState.Deferred, attempts.Latest.State);
            Assert.Null(attempts.Latest.FoundAt);
            Assert.Equal(AttemptState.FoundUnclosed, attempts.LastFoundUnclosed.State);
            Assert.Equal(1, attempts.FoundUnclosedCount);
            Assert.Equal(PendingReason.Paused, both.Record.Jobs.Single().Pending);
        }

        // [Constraint] the same intact frame bytes holding Deferred are Valid under Version 4 and Corrupt under Version
        //   3, whose enum bound ends at FoundUnclosed; a version above the written one stays Incompatible.
        [Fact]
        public void Deferred_IsReadOnlyFromAVersion4Frame_AndAnUnknownVersionStaysIncompatible()
        {
            byte[] frame = InventoryFormat.EncodeFrame(Binding, 1, JobSpecimen.Delta(JobSpecimen.Job(AttemptState.Deferred, JobDisposition.Pending, PendingReason.Paused)), InventoryFormat.GenesisDigest);
            byte[] asVersion4 = (byte[])frame.Clone();
            PutInt32(asVersion4, 8, 4);
            asVersion4 = Redigest(asVersion4);
            byte[] asVersion3 = (byte[])frame.Clone();
            PutInt32(asVersion3, 8, 3);
            asVersion3 = Redigest(asVersion3);
            // [Constraint] one past the highest written version, so this control names whatever is actually
            //   unsupported and cannot become a Valid read when the writer advances.
            byte[] beyondWritten = (byte[])frame.Clone();
            PutInt32(beyondWritten, 8, InventoryFormat.Version + 1);
            beyondWritten = Redigest(beyondWritten);
            byte[] open = InventoryFormat.EncodeFrame(Binding, 1, JobSpecimen.Delta(JobSpecimen.Job(AttemptState.Open)), InventoryFormat.GenesisDigest);
            byte[] openAsVersion3 = (byte[])open.Clone();
            PutInt32(openAsVersion3, 8, 3);
            openAsVersion3 = Redigest(openAsVersion3);

            Assert.Equal(InventoryFrameStatus.Valid, FoldOne(frame).Status);
            Assert.Equal(InventoryFrameStatus.Valid, FoldOne(asVersion4).Status);
            Assert.Equal(InventoryFrameStatus.Corrupt, FoldOne(asVersion3).Status);
            Assert.Equal(InventoryFrameStatus.Incompatible, FoldOne(beyondWritten).Status);
            Assert.Equal(InventoryFrameStatus.Valid, FoldOne(openAsVersion3).Status);
            Assert.Equal(Version3JobFrame.Bytes(), openAsVersion3);
        }
    }
}
