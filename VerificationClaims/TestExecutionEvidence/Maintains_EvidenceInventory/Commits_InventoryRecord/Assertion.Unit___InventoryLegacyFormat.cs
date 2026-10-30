// ◆ Original literal legacy bytes and decoder-domain oracles, alongside current streamed-row controls.
using System;
using System.Collections.Immutable;
using System.Linq;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    public sealed partial class InventoryFormatUnitTest
    {
        [Fact]
        public void LegacyCommandPages_PreservePresentKeylessRows_AndDistinguishDefaultFromKnownEmpty()
        {
            using (var p = new InventoryCodecProbe())
            {
                p.Publish(new[] { Relocate(Version2SealFrame.Bytes(), p.Binding) });
                SourceAnswer open = p.Open(); Assert.Equal(SourceStatus.Opened, open.Status); Assert.Equal(3, open.Manifest.Counts.Commands);
                int exactBytes = LegacyCommand(Version2SealFrame.Bytes(), 2).Length;
                SourcePageAnswer shortPage = p.Page(open.Manifest.Reference, SealedSourceList.Commands, 0, exactBytes - 1);
                Assert.Equal(SourcePageStatus.Unavailable, shortPage.Status); Assert.Equal(SourceReadIssue.PageBudget, shortPage.Issue); Assert.Null(shortPage.Page);
                SourcePageAnswer exactPage = p.Page(open.Manifest.Reference, SealedSourceList.Commands, 0, exactBytes);
                Assert.Equal(SourcePageStatus.Page, exactPage.Status); Assert.Equal(SealFieldView.Of(SealSpecimen.PreVersion3Command()), SealFieldView.Of(Assert.Single(exactPage.Page.Commands)));
                for (int i = 0; i < 3; i++)
                {
                    SourcePageAnswer page = p.Page(open.Manifest.Reference, SealedSourceList.Commands, i);
                    Assert.Equal(SourcePageStatus.Page, page.Status); Assert.Equal(SourceReadIssue.None, page.Issue); Assert.NotNull(page.Page);
                    Assert.Equal(i, page.Page.FromIndex); Assert.Single(page.Page.Commands); Assert.Equal(i == 2 ? SourcePageEnd.Complete : SourcePageEnd.More, page.Page.End);
                    CommandFact expected = i == 0 ? SealSpecimen.PreVersion3Command() : i == 1 ? SealSpecimen.Commands()[2] : null;
                    Assert.Equal(SealFieldView.Of(expected), SealFieldView.Of(page.Page.Commands[0]));
                }
                foreach (bool present in new[] { false, true })
                {
                    p.Publish(new[] { Relocate(LegacyCommandMarker(present), p.Binding) });
                    open = p.Open(); Assert.Equal(SourceStatus.Opened, open.Status); Assert.Equal(present ? (long?)0 : null, open.Manifest.Counts.Commands);
                    SourcePageAnswer page = p.Page(open.Manifest.Reference, SealedSourceList.Commands);
                    Assert.Equal(present ? SourcePageStatus.Page : SourcePageStatus.Missing, page.Status); Assert.Equal(SourceReadIssue.None, page.Issue);
                    if (present) { Assert.NotNull(page.Page); Assert.False(page.Page.Commands.IsDefault); Assert.Empty(page.Page.Commands); Assert.Equal(SourcePageEnd.Complete, page.Page.End); }
                    else Assert.Null(page.Page);
                }
            }
            using (var p = new InventoryCodecProbe())
            {
                // [Constraint] derived Version3Fixture keeps the literal fixture's original command bytes/digest
                //   grammar; Relocate changes only the full inventory binding and outer frame checksum for this owned
                //   root.
                byte[] v3 = Version3Fixture(); p.Publish(new[] { Relocate(v3, p.Binding) });
                SourceAnswer open = p.Open(); Assert.Equal(SourceStatus.Opened, open.Status); Assert.Equal(4, open.Manifest.Counts.Commands);
                int exactBytes = LegacyCommand(v3, 3).Length;
                SourcePageAnswer shortPage = p.Page(open.Manifest.Reference, SealedSourceList.Commands, 0, exactBytes - 1);
                Assert.Equal(SourcePageStatus.Unavailable, shortPage.Status); Assert.Equal(SourceReadIssue.PageBudget, shortPage.Issue); Assert.Null(shortPage.Page);
                SourcePageAnswer exactPage = p.Page(open.Manifest.Reference, SealedSourceList.Commands, 0, exactBytes);
                Assert.Equal(SourcePageStatus.Page, exactPage.Status);
                Assert.Equal(SealFieldView.Of(WithoutReadSelection(SealSpecimen.Commands()[0])), SealFieldView.Of(Assert.Single(exactPage.Page.Commands)));
            }
        }

        [Fact]
        public void ProviderDiagnostics_RoundTripOpaquely_WithoutChangingHistoricalSpecimens()
        {
            byte[] original = Version2SealFrame.Bytes(), bytes = CommandBytes(7);
            int start = OnlyIndex(bytes, Text("console")) - 6;
            byte[] after = Concat(Flag(false), Int32Bytes((int)DiagnosticsCollection.NotCollected), Flag(true), Int32Bytes(2), Flag(true), Int32Bytes(1), Flag(true));
            int end = OnlyIndex(bytes, after) + 1;
            byte[] diagnostics = Concat(Flag(true), Int32Bytes(4), Flag(false),
                Flag(true), Text("mega.http.response.v1"), Text("{\"version\":1,\"status\":500}"), Int32Bytes(0), TimeBytes(17),
                Flag(true), Text("mega.http.collection.v1"), Text("{\"version\":1,\"phase\":\"end\"}"), Int32Bytes(0), Flag(false),
                Flag(true), Text("mega.http.response.v999"), Flag(false), Int32Bytes(13), TimeBytes(17));
            bytes = Concat(Slice(bytes, 0, start), diagnostics, Slice(bytes, end, bytes.Length));
            CommandFact decoded = DecodeCommand(bytes, 7), oldFact = SealSpecimen.PreVersion3Command(); CommandObservations o = oldFact.Result.Observations;
            var expectedDiagnostics = ImmutableArray.Create<ResultDiagnostic>(null,
                new ResultDiagnostic("mega.http.response.v1", "{\"version\":1,\"status\":500}", 0, InventorySpecimen.Time(17)),
                new ResultDiagnostic("mega.http.collection.v1", "{\"version\":1,\"phase\":\"end\"}", 0, null),
                new ResultDiagnostic("mega.http.response.v999", null, 13, InventorySpecimen.Time(17)));
            var observations = new CommandObservations(o.ProviderCode, o.Details, expectedDiagnostics, o.DiagnosticsCollection, o.Polls, o.Session, o.EffectStarted, o.EffectObserved, o.CompletionObserved, o.Elapsed, o.Observed);
            Assert.Equal(SealFieldView.Of(Shaped(oldFact, CommandStage.Completed, new ObjectiveResult(oldFact.Result.Kind, observations), null)), SealFieldView.Of(decoded));
            Assert.Equal(original, Version2SealFrame.Bytes());
        }

        [Fact]
        public void Seal_ReadSelectionKeepsPresenceKindKeyAndOrderedColumns_WithNoObservedResultPayload()
        {
            var choices = new[] { null, BrowserReadSelection.None,
                new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty),
                new BrowserReadSelection(BrowserReadKind.ControlValue, null, null, ImmutableArray<string>.Empty),
                new BrowserReadSelection(BrowserReadKind.Visibility, null, null, ImmutableArray<string>.Empty),
                new BrowserReadSelection(BrowserReadKind.TableRow, "Key \uD800", "", ImmutableArray.Create("Second", "First")),
                new BrowserReadSelection(BrowserReadKind.TableRow, "", null, default(ImmutableArray<string>)) };
            byte[] emptyResult = Concat(Flag(true), Int32Bytes((int)ObjectiveResultKind.WaitExpired), Flag(false), Flag(false), Flag(false),
                Flag(true), Int32Bytes(0), Flag(true), Int32Bytes(0), Int32Bytes((int)DiagnosticsCollection.NotCollected), Flag(true), Int32Bytes(0), Flag(false), Flag(false), Flag(true), Int64Bytes(TimeSpan.FromSeconds(1).Ticks), Flag(false));
            foreach (BrowserReadSelection choice in choices)
            {
                byte[] bytes = CommandBytes(5, selection: SelectionBytes(choice), resultOverride: emptyResult);
                CommandFact f = DecodeCommand(bytes, 5); BrowserReadSelection kept = f.Admission.Meaning.ReadSelection;
                Assert.Equal(choice == null, kept == null);
                if (choice != null) { Assert.Equal(choice.Kind, kept.Kind); Assert.Equal(choice.KeyColumn, kept.KeyColumn); Assert.Equal(choice.RowKey, kept.RowKey); Assert.Equal(choice.Columns.IsDefault, kept.Columns.IsDefault); if (!choice.Columns.IsDefault) Assert.Equal(choice.Columns.ToArray(), kept.Columns.ToArray()); }
                Assert.Empty(f.Result.Observations.Details); Assert.Empty(f.Result.Observations.Polls); Assert.Equal(ObjectiveResultKind.WaitExpired, f.Result.Kind);
                if (choice != null && choice.KeyColumn == "Key \uD800")
                {
                    int kind = OnlyIndex(bytes, Text(choice.KeyColumn)) - 4;
                    int count = kind + 4 + Text(choice.KeyColumn).Length + Text(choice.RowKey).Length + 1;
                    foreach (Tuple<int, byte[]> change in new[] { Tuple.Create(kind - 1, new byte[] { 2 }), Tuple.Create(kind, Int32Bytes(5)), Tuple.Create(count, Int32Bytes(int.MaxValue)) })
                    {
                        byte[] bad = (byte[])bytes.Clone(); Array.Copy(change.Item2, 0, bad, change.Item1, change.Item2.Length);
                        Assert.Equal(InventoryScalarStatus.Corrupt, InventoryFormat.DecodeCommandScalar(bad, 0, bad.Length, bad.Length, 4L << 20, 5).Shape.Status);
                    }
                }
            }
        }

        [Fact]
        public void SealedJobAttempts_SurviveAVersion6Frame_WhileEarlierEncodingsNeitherWriteNorInventThem()
        {
            SealedJob expected = SealSpecimen.SealedJobs()[0], stripped = SealSpecimen.SealedJobs(false)[0];
            byte[] bytes = InventoryFormat.EncodeSealedJob(expected), bare = InventoryFormat.EncodeSealedJob(stripped);
            InventoryScalarDecoding d = InventoryFormat.DecodeSealedJobScalar(bytes, 0, bytes.Length, bytes.Length, 4L << 20, 6);
            Assert.Equal(InventoryScalarStatus.Valid, d.Shape.Status); Assert.Equal(SealFieldView.Of(expected), SealFieldView.Of(d.SealedJob));
            Assert.Equal(3, d.SealedJob.Attempts.AttemptsOpened); Assert.Equal(1717, d.SealedJob.Attempts.LastFoundUnclosed.ProcessId);
            Assert.Equal(AttemptState.Open, d.SealedJob.Attempts.Latest.State); Assert.Null(d.SealedJob.Attempts.Latest.FoundAt);
            byte[] prior = Slice(bare, 0, bare.Length - 1);
            for (int version = 1; version <= 5; version++)
            {
                InventoryScalarDecoding old = InventoryFormat.DecodeSealedJobScalar(prior, 0, prior.Length, prior.Length, 4L << 20, version);
                Assert.Equal(InventoryScalarStatus.Valid, old.Shape.Status); Assert.Null(old.SealedJob.Attempts); Assert.Equal(SealFieldView.Of(stripped), SealFieldView.Of(old.SealedJob));
            }
            Assert.Equal(Slice(bytes, 0, bare.Length - 1), prior); Assert.NotEqual(Hash(bytes), Hash(bare));
            byte[] sparse = InventoryFormat.EncodeSealedJob(SealSpecimen.SealedJobs()[1]);
            Assert.Null(InventoryFormat.DecodeSealedJobScalar(sparse, 0, sparse.Length, sparse.Length, 4L << 20, 6).SealedJob.Attempts);
            Assert.Equal(6, InventoryFormat.ManifestEncodingOf(7)); Assert.Equal(5, InventoryFormat.ManifestEncodingOf(6)); Assert.Equal(4, InventoryFormat.ManifestEncodingOf(5)); Assert.Equal(3, InventoryFormat.ManifestEncodingOf(4));
        }

        [Fact]
        public void SealedJobAttempts_AreInsertedInsideTheSealedJobs_LeavingEveryLaterByteWhereItWas()
        {
            byte[] bare = InventoryFormat.EncodeSealedJob(SealSpecimen.SealedJobs(false)[0]), carried = InventoryFormat.EncodeSealedJob(SealSpecimen.SealedJobs()[0]);
            byte[] after = Concat(InventoryFormat.EncodeSealedJob(SealSpecimen.SealedJobs()[1]), InventoryFormat.EncodeSealedJob(null), InventoryFormat.EncodeTrigger(SealSpecimen.Triggers()[0]));
            byte[] oldRows = Concat(bare, after), newRows = Concat(carried, after); int field = bare.Length - 1;
            Assert.True(carried.Length > bare.Length); Assert.Equal(Slice(oldRows, 0, field), Slice(newRows, 0, field));
            Assert.Equal(0, bare[field]); Assert.Equal(1, carried[field]); Assert.Equal(Slice(oldRows, bare.Length, oldRows.Length), Slice(newRows, carried.Length, newRows.Length));
            Assert.Equal(newRows.Length - oldRows.Length, carried.Length - bare.Length);
            using (var p = new InventoryCodecProbe()) { Seal(p); int jobs = 0; Assert.Equal(InventoryRowScanStatus.Complete, p.ScanComplete(r => { if (r.Kind == InventoryLogRowKind.SealedJob) jobs++; })); Assert.Equal(3, jobs); }
        }

        [Fact]
        public void NeutralProcessObservations_RoundTripAtVersion7_AndRespectTheLegacyDomain()
        {
            foreach (BoundaryObservationKind observation in new[] { BoundaryObservationKind.StopObserved, BoundaryObservationKind.ProcessIdentityObserved, BoundaryObservationKind.ProcessExitObserved, BoundaryObservationKind.ProcessNotPresent })
            {
                byte[] bytes = LegacyLifecycle(Version2SealFrame.Bytes(), 2); int enums = 1 + Text("fact-1").Length;
                PutInt32(bytes, enums, (int)LifecycleFactKind.BoundaryObservation); PutInt32(bytes, enums + 4, (int)BoundaryKind.RuntimeHost); PutInt32(bytes, enums + 8, (int)observation);
                LifecycleFact f = DecodeLifecycle(bytes, 7); Assert.Equal(observation, f.Observation); Assert.Equal(BoundaryKind.RuntimeHost, f.Boundary); Assert.Equal(5555, f.Participant.Pid);
                Assert.Equal(observation == BoundaryObservationKind.StopObserved ? InventoryScalarStatus.Valid : InventoryScalarStatus.Corrupt,
                    InventoryFormat.DecodeLifecycleScalar(bytes, 0, bytes.Length, bytes.Length, 4L << 20, 6).Shape.Status);
                PutInt32(bytes, enums + 8, 9); Assert.Equal(InventoryScalarStatus.Corrupt, InventoryFormat.DecodeLifecycleScalar(bytes, 0, bytes.Length, bytes.Length, 4L << 20, 7).Shape.Status);
            }
        }

        [Fact]
        public void Fold_KeepsASealedBoundaryProcessAssociation_AndKeepsAnUnknownOneAbsent()
        {
            byte[] bytes = LegacyLifecycle(Version2SealFrame.Bytes(), 2); LifecycleFact expected = SealSpecimen.Events(session: new ObservedSession("session-9", 4))[0];
            Assert.Equal(SealFieldView.Of(expected), SealFieldView.Of(DecodeLifecycle(bytes, 2)));
            byte[] session = Concat(Flag(true), Text("session-9"), Int32Bytes(4)); int at = OnlyIndex(bytes, session);
            byte[] absent = Concat(Slice(bytes, 0, at), Flag(false), Slice(bytes, at + session.Length, bytes.Length));
            Assert.Null(DecodeLifecycle(absent, 2).Session); Assert.Equal("session-1", DecodeLifecycle(absent, 2).ClosureTarget.SessionId);
            using (var p = new InventoryCodecProbe()) { p.Publish(new[] { Relocate(Version2SealFrame.Bytes(), p.Binding) }); bool saw = false; Assert.Equal(InventoryRowScanStatus.Complete, p.ScanComplete(r => { if (r.Kind == InventoryLogRowKind.Lifecycle && r.Index == 0) { saw = true; Assert.Equal(4, r.Lifecycle.Session.Occurrence); } })); Assert.True(saw); }
        }

        private static void LegacySource(byte[] original, int version, string digest, ObservedSession session)
        {
            InventoryScalarDecoding binding = InventoryFormat.DecodeBindingScalar(original, 56, original.Length - 88, original.Length - 88, 4L << 20, version);
            Assert.Equal(InventoryScalarStatus.Valid, binding.Shape.Status); Assert.Equal(Root, binding.Binding.Root.Identity); Assert.Equal("exec-1", binding.Binding.ExecutionId); Assert.Equal("act-1", binding.Binding.ActivationId);
            Assert.Equal(digest, Hash(CanonicalLegacy(original, digest)));
            Assert.Equal(SealFieldView.Of(SealSpecimen.PreVersion3Command()), SealFieldView.Of(DecodeCommand(LegacyCommand(original, version), version)));
            Assert.Equal(SealFieldView.Of(SealSpecimen.Events(session: session)[0]), SealFieldView.Of(DecodeLifecycle(LegacyLifecycle(original, version), version)));
            using (var p = new InventoryCodecProbe())
            {
                byte[] twin = Relocate(original, p.Binding); Assert.Equal(CanonicalLegacy(original, digest), CanonicalLegacy(twin, digest)); p.Publish(new[] { twin }); int commands = 0, lifecycle = 0; bool source = false;
                Assert.Equal(InventoryRowScanStatus.Complete, p.ScanComplete(r =>
                {
                    AssertLegacyRow(r, session);
                    if (r.Kind == InventoryLogRowKind.Command) { commands++; CommandFact expected = r.Index == 0 ? SealSpecimen.PreVersion3Command() : r.Index == 1 ? SealSpecimen.Commands()[2] : null; Assert.Equal(SealFieldView.Of(expected), SealFieldView.Of(r.Command)); }
                    if (r.Kind == InventoryLogRowKind.Lifecycle) { lifecycle++; Assert.Equal(SealFieldView.Of(SealSpecimen.Events(session: session)[(int)r.Index]), SealFieldView.Of(r.Lifecycle)); }
                    if (r.Kind == InventoryLogRowKind.Source) { source = true; Assert.Equal(digest, r.Source.ManifestDigest); Assert.Equal(SealedExecutionStorage.LegacyEmbedded, r.Source.Execution.Storage); Assert.Null(r.Source.Execution.Pin); Assert.Null(r.Source.Execution.Summary); Assert.Equal(21, r.Source.Execution.Legacy.HistoryRevision); }
                }));
                Assert.Equal(3, commands); Assert.Equal(3, lifecycle); Assert.True(source);
                SourceAnswer opened = p.Open(); Assert.Equal(SourceStatus.Opened, opened.Status); Assert.Equal(digest, opened.Manifest.Reference.ManifestDigest);
                Assert.Equal(SealFieldView.Of(SealSpecimen.Policy()), SealFieldView.Of(opened.Manifest.Policy));
                byte[] cleanup = InventoryFormat.EncodeFrame(p.Binding, 2, InventorySpecimen.Delta(cleanup: ImmutableArray.Create(InventorySpecimen.Duty(true))), InventoryFormat.FrameDigest(twin));
                p.Publish(new[] { twin, cleanup }); Assert.Equal(InventoryRowScanStatus.Complete, p.ScanComplete()); Assert.Equal(digest, p.Open().Manifest.Reference.ManifestDigest);
            }
        }
        private static void AssertLegacyRow(InventoryLogRow row, ObservedSession session)
        {
            if (row.Kind == InventoryLogRowKind.Handoff)
            { Assert.Equal(SealFieldView.Of(SealSpecimen.Handoff()), SealFieldView.Of(row.Handoff)); Assert.Equal(4, row.LegacyWorkCount); }
            if (row.Kind == InventoryLogRowKind.Work)
            {
                if (row.Index == 3) Assert.Null(row.Work);
                else
                {
                    Assert.NotNull(row.Work); Assert.Equal(row.Index == 0 ? OwedWorkKind.Job : row.Index == 1 ? OwedWorkKind.Cleanup : OwedWorkKind.Publish, row.Work.Kind);
                    Assert.Equal(row.Index == 0 ? 2 : row.Index == 1 ? -1 : 0, row.Work.PinCount);
                    if (row.Index == 0) { JobRef expected = SealSpecimen.JobRef(); Assert.Equal(expected.ExecutionId, row.Work.Job.ExecutionId); Assert.Equal(expected.JobId, row.Work.Job.JobId); Assert.Equal(expected.TriggerId, row.Work.Job.TriggerId); Assert.Equal(expected.AcceptedRevision, row.Work.Job.AcceptedRevision); }
                    else Assert.Null(row.Work.Job);
                }
            }
            if (row.Kind == InventoryLogRowKind.WorkPin)
            { Assert.Equal(0, row.WorkIndex); Assert.Equal(InventoryFieldView.Of(row.Index == 0 ? InventorySpecimen.Item("item-7", 2, ImmutableArray<ItemUse>.Empty).Item : null), InventoryFieldView.Of(row.Pin)); }
            if (row.Kind == InventoryLogRowKind.Entry) Assert.Equal(SealFieldView.Of(SealSpecimen.Entries()[(int)row.Index]), SealFieldView.Of(row.Entry));
            if (row.Kind == InventoryLogRowKind.EntryUse) AssertUse(row.Index == 0 ? InventorySpecimen.Window() : InventorySpecimen.Still(), row.Use);
            if (row.Kind == InventoryLogRowKind.SealedJob) Assert.Equal(SealFieldView.Of(SealSpecimen.SealedJobs(false)[(int)row.Index]), SealFieldView.Of(row.SealedJob));
            if (row.Kind == InventoryLogRowKind.Trigger) Assert.Equal(SealFieldView.Of(SealSpecimen.Triggers()[(int)row.Index]), SealFieldView.Of(row.Trigger));
            if (row.Kind == InventoryLogRowKind.SourceGap) Assert.Equal(InventoryFieldView.Of(row.Index == 0 ? InventorySpecimen.Gap("gap-s") : null), InventoryFieldView.Of(row.Gap));
            if (row.Kind == InventoryLogRowKind.Source)
            {
                Assert.Equal(SealFieldView.Of(new SealedExecution(SealSpecimen.LegacyExecution())), SealFieldView.Of(row.Source.Execution));
                Assert.Equal(3, row.Source.OriginalCounts.Entries); Assert.Equal(3, row.Source.OriginalCounts.Jobs); Assert.Equal(3, row.Source.OriginalCounts.Triggers); Assert.Equal(2, row.Source.OriginalCounts.Gaps); Assert.Equal(3, row.Source.OriginalCounts.Commands); Assert.Equal(3, row.Source.OriginalCounts.Lifecycle);
            }
        }
        private static void AssertUse(ItemUse expected, ItemUse actual)
        {
            var before = new System.Collections.Generic.List<string>(); var after = new System.Collections.Generic.List<string>();
            InventoryFieldView.Uses(before, ImmutableArray.Create(expected)); InventoryFieldView.Uses(after, ImmutableArray.Create(actual)); Assert.Equal(before, after);
        }

        [Fact]
        public void ARealVersion1SealFrame_FoldsAsWritten_WithEverySessionNull_AndItsStoredDigestStillMeasuresTheSame()
        { byte[] bytes = OldSealFrame.Bytes(); Assert.Equal(OldSealFrame.Length, bytes.Length); Assert.Equal(1, BitConverter.ToInt32(bytes, 8)); LegacySource(bytes, 1, OldSealFrame.ManifestDigest, null); Assert.Null(DecodeLifecycle(LegacyLifecycle(bytes, 1), 1).Session); }

        [Fact]
        public void AVersion2SealFrame_KeepsANonNullSessionExactly_AndItsDigestMeasuresTheSame()
        {
            byte[] bytes = Version2SealFrame.Bytes(); Assert.Equal(Version2SealFrame.Length, bytes.Length); Assert.Equal(Version2SealFrame.FrameDigest, InventoryFormat.FrameDigest(bytes));
            LegacySource(bytes, 2, Version2SealFrame.ManifestDigest, new ObservedSession("session-9", 4)); Assert.Null(DecodeCommand(LegacyCommand(bytes, 2), 2).Observations);
        }

        [Fact]
        public void ManifestDigest_OfTheSpecimen_IsItsGoldenValue_UnderEachFormatVersion()
        {
            byte[] v1 = CanonicalLegacy(OldSealFrame.Bytes(), OldSealFrame.ManifestDigest), v2 = CanonicalLegacy(Version2SealFrame.Bytes(), Version2SealFrame.ManifestDigest), v3frame = Version3Fixture();
            int revision = 4 + Text("exec-1").Length; PutInt64(v1, revision, 11); PutInt64(v2, revision, 11);
            string digest3 = Hash(CanonicalLegacy(v3frame, ReadStoredDigest(v3frame))); byte[] v3 = CanonicalLegacy(v3frame, digest3); PutInt64(v3, revision, 11);
            Assert.Equal("f875418115f5dd24b1048f25f4fd5931f487d906ed5f3c17af4f212f28d6a4df", Hash(v1));
            Assert.Equal("88e1012315b52f1cc35b86e060c860d81c03692bb72ba7adacb96a3415715832", Hash(v2));
            Assert.Equal("b1866d31a74a6680e39b8a835aa891a6a3515523779fbe515bd77ba3bd32f8bf", Hash(v3));
            Assert.NotEqual(Hash(v1), Hash(v2)); Assert.NotEqual(Hash(v2), Hash(v3));
        }
        private static string ReadStoredDigest(byte[] frame)
        {
            // [Constraint] this fixture's own source prefix is the original one at the one stored 64-character hash
            //   text.
            int at = OnlyIndex(frame, Concat(Flag(true), Text("exec-1"), Flag(true), Int32Bytes(64))) + 1 + Text("exec-1").Length + 5;
            char[] units = new char[64]; for (int i = 0; i < units.Length; i++) units[i] = (char)(frame[at + i * 2] | frame[at + i * 2 + 1] << 8); return new string(units);
        }

        [Fact]
        public void AVersion3SealFrame_KeepsSealedCommandObservationsExactly_AndFollowsAVersion2Frame()
        {
            byte[] frame = Version3Fixture(); using (var p = new InventoryCodecProbe())
            {
                byte[] twin = Relocate(frame, p.Binding); p.Publish(new[] { twin }); int count = 0;
                Assert.Equal(InventoryRowScanStatus.Complete, p.ScanComplete(r =>
                {
                    if (r.Kind != InventoryLogRowKind.Command) return; count++;
                    Assert.Equal(SealFieldView.Of(WithoutReadSelection(SealSpecimen.Commands()[(int)r.Index])), SealFieldView.Of(r.Command));
                    if (r.Index == 0) { Assert.Equal(CommandStage.Completed, r.Command.Stage); Assert.Null(r.Command.Observations); Assert.Equal(TimeSpan.FromTicks(123456789), r.Command.Result.Observations.Elapsed); }
                    if (r.Index == 1) { Assert.Equal(CommandStage.Uncertain, r.Command.Stage); Assert.Null(r.Command.Result); Assert.True(r.Command.Observations.Diagnostics.IsDefault); Assert.False(r.Command.Observations.Details.IsDefault); Assert.Null(r.Command.Observations.Elapsed); }
                    if (r.Index == 2) Assert.Null(r.Command.Observations); if (r.Index == 3) Assert.Null(r.Command);
                })); Assert.Equal(4, count);
                byte[] v2 = Relocate(Version2SealFrame.Bytes(), p.Binding), cleanup = InventoryFormat.EncodeFrame(p.Binding, 2, InventorySpecimen.Delta(cleanup: ImmutableArray.Create(InventorySpecimen.Duty(true))), InventoryFormat.FrameDigest(v2));
                p.Publish(new[] { v2, cleanup }); Assert.Equal(InventoryRowScanStatus.Complete, p.ScanComplete()); Assert.Equal(Version2SealFrame.ManifestDigest, p.Open().Manifest.Reference.ManifestDigest);
            }
        }
        private static CommandFact WithoutReadSelection(CommandFact fact)
        {
            if (fact == null || fact.Admission == null || fact.Admission.Meaning == null) return fact;
            ProtectedCommandMeaning m = fact.Admission.Meaning;
            var meaning = new ProtectedCommandMeaning(m.AuthoredId, m.Row, m.Intent, m.OriginalCommand, m.OriginalTarget, m.Group, m.SessionId, m.ProtectedInputDigest,
                m.WaitIntent, m.Page, m.OriginalFields, m.CollectionRowKey, m.EffectiveTimeout, m.TimeoutSource, null);
            var admission = new CommandAdmission(fact.Admission.Reference, meaning, fact.Admission.Classification, fact.Admission.Started, fact.Admission.Revision);
            return new CommandFact(admission, fact.Stage, fact.Issuance, fact.Result, fact.Uncertainty, fact.Observations, fact.Continuation, fact.SoftFailureCount, fact.Revision);
        }

        [Fact]
        public void AVersion3SealFrame_IsDerivedFromTheVersion2FrameBytes_WithTheElapsedFlagAndCommandBlocksAtTheirPlaces()
        {
            CommandFact old = SealSpecimen.PreVersion3Command();
            foreach (bool elapsed in new[] { true, false })
            {
                byte[] completed = CommandBytes(elapsed: elapsed), uncertain = CommandBytes(stage: CommandStage.Uncertain, elapsed: elapsed, observations: true);
                Assert.Equal(SealFieldView.Of(Shaped(old, CommandStage.Completed, new ObjectiveResult(old.Result.Kind, WithElapsed(old.Result.Observations, elapsed ? old.Result.Observations.Elapsed : null)), null)), SealFieldView.Of(DecodeCommand(completed, 3)));
                Assert.Equal(SealFieldView.Of(Shaped(old, CommandStage.Uncertain, null, WithElapsed(old.Result.Observations, elapsed ? old.Result.Observations.Elapsed : null))), SealFieldView.Of(DecodeCommand(uncertain, 3)));
                Assert.Null(DecodeCommand(CommandBytes(stage: CommandStage.Uncertain, elapsed: elapsed), 3).Observations);
                int present = elapsed ? OnlyIndex(completed, Int64Bytes(123456789)) - 1 : OnlyIndex(completed, TimeBytes(151)) - 1;
                byte[] bad = (byte[])completed.Clone(); Assert.True(bad[present] <= 1); bad[present] = 2;
                Assert.Equal(InventoryScalarStatus.Corrupt, InventoryFormat.DecodeCommandScalar(bad, 0, bad.Length, bad.Length, 4L << 20, 3).Shape.Status);
            }
            using (var p = new InventoryCodecProbe()) { p.Publish(new[] { Relocate(Version3Fixture(), p.Binding) }); Assert.Equal(InventoryRowScanStatus.Complete, p.ScanComplete()); }
        }

        [Fact]
        public void AVersion3Seal_RefusesACommandWhosePayloadItsStageDoesNotCarry()
        {
            byte[] healthy = CommandBytes(), uncertain = CommandBytes(stage: CommandStage.Uncertain, observations: true);
            Assert.Equal(CommandStage.Completed, DecodeCommand(healthy, 3).Stage); Assert.Equal(CommandStage.Uncertain, DecodeCommand(uncertain, 3).Stage);
            foreach (byte[] basis in new[] { healthy, uncertain })
            {
                int at = OnlyIndex(basis, Concat(Int32Bytes((int)(basis == healthy ? CommandStage.Completed : CommandStage.Uncertain)), Flag(true), Text("attempt-1")));
                foreach (int stage in new[] { (int)CommandStage.Admitted, (int)CommandStage.Issued, basis == healthy ? (int)CommandStage.Uncertain : (int)CommandStage.Completed, 4, -1, int.MaxValue })
                { byte[] bad = (byte[])basis.Clone(); PutInt32(bad, at, stage); Assert.Equal(InventoryScalarStatus.Corrupt, InventoryFormat.DecodeCommandScalar(bad, 0, bad.Length, bad.Length, 4L << 20, 3).Shape.Status); }
            }
            foreach (CommandStage stage in new[] { CommandStage.Admitted, CommandStage.Issued }) Assert.Equal(stage, DecodeCommand(CommandBytes(stage: stage), 3).Stage);
        }

        [Fact]
        public void PriorVersion4Seal_StaysInItsOriginalBytesAndDigest_WhenVersion5AppendsCleanup()
        {
            byte[] original = PriorReadSelectionBytes.Log(); string digest = "c5ba6b7b18b3e82dbde0be2d5d7fe84b996ab35627dbd9154b7578c2509fb3e8";
            InventoryScalarDecoding d = InventoryFormat.DecodeBindingScalar(original, 56, original.Length - 88, original.Length - 88, 4L << 20, 4);
            Assert.Equal(InventoryScalarStatus.Valid, d.Shape.Status);
            HeadDecoding head = InventoryFormat.DecodeHead(PriorReadSelectionBytes.Head(), d.Binding); Assert.Equal(InventoryFrameStatus.Valid, head.Status);
            using (var p = new InventoryCodecProbe(d.Binding.ExecutionId, d.Binding.ActivationId))
            {
                var twins = new System.Collections.Generic.List<byte[]>(); int at = 0; string previous = InventoryFormat.GenesisDigest;
                while (at < original.Length)
                {
                    int length = checked((int)InventoryFormat.FrameLength(Slice(original, at, Math.Min(original.Length, at + 56))));
                    byte[] frame = Relocate(Slice(original, at, at + length), p.Binding); Array.Copy(Hex(previous), 0, frame, 20, 32); frame = Redigest(frame);
                    twins.Add(frame); previous = InventoryFormat.FrameDigest(frame); at += length;
                }
                p.Publish(twins);
                Assert.Equal(InventoryRowScanStatus.Complete, p.ScanComplete()); Assert.Equal(digest, p.Open().Manifest.Reference.ManifestDigest);
                byte[] next = InventoryFormat.EncodeFrame(p.Binding, p.Head.Revision + 1, InventorySpecimen.Delta(cleanup: ImmutableArray.Create(InventorySpecimen.Duty(true))), p.Head.TailDigest);
                twins.Add(next); p.Publish(twins); Assert.Equal(InventoryRowScanStatus.Complete, p.ScanComplete()); Assert.Equal(digest, p.Open().Manifest.Reference.ManifestDigest);
                Assert.Equal(original, PriorReadSelectionBytes.Log());
            }
        }

        private const string BindingBytes = "01 01 01 02000000 5200 3A00 01 01000000 6500 01 01000000 6100";
        [Fact]
        public void TheVersion1FrameOfAnEmptyDelta_StillFoldsFromItsLiteralBytes_AndTheWriterEmitsTheSameBodyAtEachLaterVersion()
        {
            var b = new Mega.TestExecution.Enforces_SingleExecutionWriter.ExecutionBinding(new Mega.TestExecution.Enforces_SingleExecutionWriter.StorageRoot("R:"), "e", "a");
            string body = BindingBytes + " 01 00000000 01 00000000 01 00000000 01 00000000 00000000 01 00000000 00 00 01 00000000";
            foreach (int version in Enumerable.Range(1, 7))
            {
                byte[] header = Hex("454E56494E46524D 01000000 0100000000000000 " + new string('0', 64) + " 3D000000"); PutInt32(header, 8, version); byte[] literal = WithDigest(Concat(header, Hex(body)));
                Assert.Equal(61, InventoryFormat.DescribeFrame(Slice(literal, 0, 56), literal.Length).BodyLength);
                InventoryScalarDecoding d = InventoryFormat.DecodeBindingScalar(literal, 56, literal.Length - 88, literal.Length - 88, 4L << 20, version); Assert.Equal(InventoryScalarStatus.Valid, d.Shape.Status); Assert.True(InventoryFormat.SameBinding(b, d.Binding));
                using (var p = new InventoryCodecProbe("e", "a")) { p.Publish(new[] { Relocate(literal, p.Binding) }); Assert.Equal(InventoryRowScanStatus.Complete, p.ScanComplete()); }
            }
            byte[] current = InventoryFormat.EncodeFrame(b, 1, InventorySpecimen.Delta(), InventoryFormat.GenesisDigest);
            Assert.Equal(8, BitConverter.ToInt32(current, 8)); Assert.Equal(60, InventoryFormat.FrameHeaderSize(current));
            Assert.NotEqual(Hex(body), Slice(current, 60, current.Length - 32));
        }

        [Fact]
        public void TheVersion1Head_StillDecodesFromItsLiteralBytes_AndTheWriterEmitsTheSameHeadAtEachLaterVersion()
        {
            var b = new Mega.TestExecution.Enforces_SingleExecutionWriter.ExecutionBinding(new Mega.TestExecution.Enforces_SingleExecutionWriter.StorageRoot("R:"), "e", "a");
            string tail = "00112233445566778899aabbccddeeff00112233445566778899aabbccddeeff";
            foreach (int version in Enumerable.Range(1, 8))
            {
                byte[] content = Hex("454E564948454144 01000000 " + BindingBytes + " 0200000000000000 3412000000000000 " + tail); PutInt32(content, 8, version);
                byte[] literal = WithDigest(content); HeadDecoding d = InventoryFormat.DecodeHead(literal, b); Assert.Equal(InventoryFrameStatus.Valid, d.Status);
                Assert.True(InventoryFormat.SameHead(new InventoryHead(2, 0x1234, tail), d.Head)); if (version == 8) Assert.Equal(literal, InventoryFormat.EncodeHead(b, d.Head));
            }
            byte[] future = InventoryFormat.EncodeHead(b, Genesis); PutInt32(future, 8, 9); Assert.Equal(InventoryFrameStatus.Incompatible, InventoryFormat.DecodeHead(Redigest(future), b).Status);
        }

        [Fact]
        public void AVersion3JobFrame_FoldsAsWritten_AndAVersion4DeferralFollowsIt()
        {
            byte[] original = Version3JobFrame.Bytes(); Assert.Equal(Version3JobFrame.Length, original.Length); Assert.Equal(Version3JobFrame.FrameDigest, InventoryFormat.FrameDigest(original));
            byte[] prefix = Concat(Flag(true), Flag(true), Text("exec-1"), Text("job-1"), Text("trigger-1"));
            byte[] row = ScalarBytes(original, OnlyIndex(original, prefix), InventoryScalarKind.Job, 3);
            InventoryScalarDecoding decoded = InventoryFormat.DecodeJobScalar(row, 0, row.Length, row.Length, 4L << 20, 3);
            Assert.Equal(InventoryScalarStatus.Valid, decoded.Shape.Status); Assert.Equal(SealFieldView.Of(ImmutableArray.Create(JobSpecimen.Job(AttemptState.Open))), SealFieldView.Of(ImmutableArray.Create(decoded.Job)));
            using (var p = new InventoryCodecProbe())
            {
                byte[] twin = Relocate(original, p.Binding), next = InventoryFormat.EncodeFrame(p.Binding, 2, JobSpecimen.Delta(JobSpecimen.Job(AttemptState.Deferred, JobDisposition.Pending, PendingReason.Paused)), InventoryFormat.FrameDigest(twin));
                p.Publish(new[] { twin, next }); Assert.Equal(InventoryRowScanStatus.Complete, p.ScanComplete()); JobSummary job = Ready(p, EvidenceReadSelection.ForJobs()).Jobs.Single();
                Assert.Equal(AttemptState.Deferred, job.Attempts.Latest.State); Assert.Null(job.Attempts.Latest.FoundAt); Assert.Equal(AttemptState.FoundUnclosed, job.Attempts.LastFoundUnclosed.State); Assert.Equal(1, job.Attempts.FoundUnclosedCount); Assert.Equal(PendingReason.Paused, job.Pending);
            }
        }

        [Fact]
        public void Deferred_IsReadOnlyFromAVersion4Frame_AndAnUnknownVersionStaysIncompatible()
        {
            byte[] original = Version3JobFrame.Bytes(), prefix = Concat(Flag(true), Flag(true), Text("exec-1"), Text("job-1"), Text("trigger-1"));
            byte[] job = ScalarBytes(original, OnlyIndex(original, prefix), InventoryScalarKind.Job, 3);
            int state = OnlyIndex(job, Text("a-2")) + Text("a-2").Length + 4 + 16 + TimeBytes(800).Length;
            PutInt32(job, state, (int)AttemptState.Deferred);
            Assert.Equal(InventoryScalarStatus.Valid, InventoryFormat.DecodeJobScalar(job, 0, job.Length, job.Length, 4L << 20, 4).Shape.Status);
            Assert.Equal(InventoryScalarStatus.Corrupt, InventoryFormat.DecodeJobScalar(job, 0, job.Length, job.Length, 4L << 20, 3).Shape.Status);
            byte[] restored = (byte[])job.Clone(); PutInt32(restored, state, (int)AttemptState.Open);
            Assert.Equal(InventoryScalarStatus.Valid, InventoryFormat.DecodeJobScalar(restored, 0, restored.Length, restored.Length, 4L << 20, 3).Shape.Status);
            using (var p = new InventoryCodecProbe())
            {
                byte[] frame = Relocate(original, p.Binding); p.Publish(new[] { frame }); Assert.Equal(InventoryRowScanStatus.Complete, p.ScanComplete());
                PutInt32(frame, 8, 9); p.Publish(new[] { Redigest(frame) }); Assert.Equal(InventoryRowScanStatus.Incompatible, p.Scan());
            }
        }
    }
}
