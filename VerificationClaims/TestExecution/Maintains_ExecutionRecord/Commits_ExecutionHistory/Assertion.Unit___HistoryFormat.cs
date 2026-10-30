// ◆ Unit cases for HistoryFormat: lossless chunked revisions folded back, chain and head validation, size measure and
//   digests; pure, no store or clock.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using System.Security.Cryptography;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    public sealed class HistoryFormatUnitTest
    {
        // [Constraint] opaque provider fields use the real codec; fixed historical specimens remain unchanged.
        [Fact]
        public void ProviderDiagnostics_RoundTripOpaquely_WithoutChangingHistoricalSpecimens()
        {
            CommandFact basis = HistorySpecimen.Full(Binding, 2).Commands[0];
            CommandObservations old = basis.Result.Observations;
            var diagnostics = ImmutableArray.Create<ResultDiagnostic>(null,
                new ResultDiagnostic("mega.http.response.v1", "{\"version\":1,\"status\":500}", 0, HistorySpecimen.Time(4)),
                new ResultDiagnostic("mega.http.collection.v1", "{\"version\":1,\"phase\":\"end\"}", 0, null),
                new ResultDiagnostic("mega.http.response.v999", null, 13, HistorySpecimen.Time(4)));
            var observations = new CommandObservations(old.ProviderCode, old.Details, diagnostics, old.DiagnosticsCollection, old.Polls, old.Session, old.EffectStarted, old.EffectObserved, old.CompletionObserved, old.Elapsed, old.Observed);
            var fact = new CommandFact(basis.Admission, basis.Stage, basis.Issuance, new ObjectiveResult(basis.Result.Kind, observations), basis.Uncertainty, basis.Observations, basis.Continuation, basis.SoftFailureCount, basis.Revision);
            var delta = new HistoryDelta(null, fact, 1, null, null, null);
            HistoryHead head;
            byte[] log = HistorySpecimen.Chain(Binding, new[] { HistorySpecimen.ActivationDelta(Binding, "provider-facts"), delta }, out head);
            HistoryFold fold = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, log, Binding);
            Assert.Equal(HistoryFrameStatus.Valid, fold.Status);
            var expected = new HistoryRecord(Binding, 2, fold.Record.Activation, ImmutableArray.Create(fact), 1, ImmutableArray<LifecycleFact>.Empty, null, null);
            AssertSameFields(HistoryFieldView.Of(expected), HistoryFieldView.Of(fold.Record));
        }

        // [Constraint] conservative full-metadata envelope size through the real codec, not HTTP validity,
        //   a second size estimator, a live receipt or an arbitrary whole-command admission guarantee.
        [Fact]
        public void BoundedDiagnosticCarrier_WithFullObservationMetadata_FitsTheExistingRevisionAdmission()
        {
            var observed = new ObservationTime(new string('d', 64), false, 0, 123456789, Disposition.Observed,
                new DateTimeOffset(2026, 10, 28, 1, 2, 3, TimeSpan.Zero), new DateTimeOffset(2026, 10, 28, 1, 2, 4, TimeSpan.Zero), TimeShape.Point, TimeSpan.FromTicks(7));
            var diagnostics = new List<ResultDiagnostic>();
            int consoleBytes = 0;
            for (int at = 0; at < 4096; at++)
            {
                const string kind = "console.log";
                string text = new string('x', 245);
                int bytes = 2 * (kind.Length + text.Length);
                if (consoleBytes + bytes > 2 * 1024 * 1024 - 4096) break;
                diagnostics.Add(new ResultDiagnostic(kind, text, 17, observed));
                consoleBytes += bytes;
            }
            diagnostics.Add(new ResultDiagnostic("mega.diagnostics.omitted.v1", new string('m', 2048), 0, observed));
            for (int window = 0; window < 2; window++)
            {
                diagnostics.Add(new ResultDiagnostic("mega.http.collection.v1", new string('b', 2048), 0, observed));
                int remaining = 128 * 1024 - 8 * 1024;
                for (int at = 0; at < 128 && remaining > "mega.http.response.v1".Length; at++)
                {
                    string text = new string('r', Math.Min(2048, remaining - "mega.http.response.v1".Length));
                    diagnostics.Add(new ResultDiagnostic("mega.http.response.v1", text, 0, observed));
                    remaining -= text.Length + "mega.http.response.v1".Length;
                }
                diagnostics.Add(new ResultDiagnostic("mega.http.collection.v1", new string('e', 2048), 0, observed));
            }
            CommandFact basis = HistorySpecimen.Full(Binding, 2).Commands[0];
            CommandObservations old = basis.Result.Observations;
            var observations = new CommandObservations(old.ProviderCode, old.Details, ImmutableArray.CreateRange(diagnostics), DiagnosticsCollection.Observed, old.Polls, old.Session, observed, true, true, old.Elapsed, observed);
            var fact = new CommandFact(basis.Admission, CommandStage.Completed, basis.Issuance, new ObjectiveResult(basis.Result.Kind, observations), UncertaintyKind.None, null, basis.Continuation, basis.SoftFailureCount, basis.Revision);
            var delta = new HistoryDelta(null, fact, 1, null, null, null);
            long measured = HistoryFormat.MeasureRevision(Binding, delta);
            Console.WriteLine("bounded diagnostic carrier actual measured bytes=" + measured);
            Assert.True(measured <= HistoryFormat.ProvisionalCommitBytes, "actual encoded diagnostic carrier bytes=" + measured);
            byte[] encoded = HistoryFormat.EncodeRevision(Binding, 2, delta, HistoryFormat.GenesisDigest);
            Assert.True(encoded.Length >= measured);
            Assert.True(consoleBytes > 2 * 1024 * 1024 - 8192);
        }

        private static readonly ExecutionBinding Binding = HistorySpecimen.Binding("C:\\history-root", "exec-1");

        [Fact]
        public void PriorVersion3Bytes_KeepTheirOriginalChain_AndEverySelectorUnestablished()
        {
            var binding = new ExecutionBinding(new StorageRoot(@"C:\MW\t\n26\s\mega-sr-8b64c34e47134efe9776db4fe5229578\data"),
                "c989df3fac31e8104bbc03e27db3d546fc065d772adcc1fc6c2c0becd368034e", "6278497a594323712298cff89336aea044da42bbf459b26e5989ec2a8208fef1");
            byte[] log = PriorReadSelectionBytes.Log();
            Assert.Equal(3, BitConverter.ToInt32(log, 8));
            HeadDecoding head = HistoryFormat.DecodeHead(PriorReadSelectionBytes.Head(), binding);
            HistoryFold fold = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, log, binding);
            Assert.Equal(HistoryFrameStatus.Valid, head.Status);
            Assert.Equal(HistoryFrameStatus.Valid, fold.Status);
            Assert.Equal(head.Head.Revision, fold.Revision);
            Assert.Equal(head.Head.TailDigest, fold.TailDigest);
            Assert.Equal(4, fold.Record.Commands.Length);
            Assert.All(fold.Record.Commands, command => Assert.Null(command.Admission.Meaning.ReadSelection));
            Assert.Equal(log, PriorReadSelectionBytes.Log());
        }

        [Fact]
        public void ReadSelection_RoundTripsAllFields_WithNoObservation_AndIsMeasuredBeforeEncoding()
        {
            var selections = new[] { null, BrowserReadSelection.None,
                new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty),
                new BrowserReadSelection(BrowserReadKind.ControlValue, null, null, ImmutableArray<string>.Empty),
                new BrowserReadSelection(BrowserReadKind.Visibility, null, null, ImmutableArray<string>.Empty),
                new BrowserReadSelection(BrowserReadKind.TableRow, "Key \uD800", "", ImmutableArray.Create("Second", "First")),
                new BrowserReadSelection(BrowserReadKind.TableRow, "", null, default(ImmutableArray<string>)) };
            foreach (BrowserReadSelection read in selections)
            {
                var meaning = new ProtectedCommandMeaning("selection", 7, CommandIntent.WaitCondition, "same raw", "#target", "g", "s", "digest", WaitIntent.Verification,
                    "p", ImmutableArray.Create("same", "fields"), "", TimeSpan.FromSeconds(1), "default", read);
                var admission = new CommandAdmission(new CommandReference(Binding.ExecutionId, "selection", 1), meaning, EffectiveClassification.ContinuationPermitted, null, 2);
                var empty = new CommandObservations(null, ImmutableArray<CommandDetail>.Empty, ImmutableArray<ResultDiagnostic>.Empty,
                    DiagnosticsCollection.NotCollected, ImmutableArray<ResultPoll>.Empty, null, null, false, false, TimeSpan.FromSeconds(1), null);
                var fact = new CommandFact(admission, CommandStage.Completed, null, new ObjectiveResult(ObjectiveResultKind.WaitExpired, empty), UncertaintyKind.None, null, ContinuationKind.Continue, 1, 2);
                var delta = new HistoryDelta(null, fact, 1, null, null, null);
                HistoryHead head;
                byte[] log = HistorySpecimen.Chain(Binding, new[] { HistorySpecimen.ActivationDelta(Binding, "m"), delta }, out head);
                HistoryFold fold = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, log, Binding);
                Assert.Equal(HistoryFrameStatus.Valid, fold.Status);
                AssertSameFields(HistoryFieldView.Of(new HistoryRecord(Binding, 2, fold.Record.Activation, ImmutableArray.Create(fact), 1, ImmutableArray<LifecycleFact>.Empty, null, null)), HistoryFieldView.Of(fold.Record));
                Assert.Equal(HistoryFormat.EncodeRevision(Binding, 2, delta, HistoryFormat.GenesisDigest).Length - HistoryFormat.ChunkHeaderBytes, HistoryFormat.MeasureRevision(Binding, delta));
                Assert.Empty(fold.Record.Commands[0].Result.Observations.Details);
                Assert.Empty(fold.Record.Commands[0].Result.Observations.Polls);
                if (read != null && read.KeyColumn == "Key \uD800")
                {
                    byte[] first = HistoryFormat.EncodeRevision(Binding, 1, HistorySpecimen.ActivationDelta(Binding, "m"), HistoryFormat.GenesisDigest);
                    string previous = HistoryFormat.InspectChunks(first, 1, HistoryFormat.GenesisDigest).TailDigest;
                    byte[] second = HistoryFormat.EncodeRevision(Binding, 2, delta, previous);
                    int kind = OnlyIndex(Body(second), Text(read.KeyColumn)) - 4;
                    int count = kind + 4 + Text(read.KeyColumn).Length + Text(read.RowKey).Length + 1;
                    foreach (byte[] damaged in new[] { Rechunked(second, kind - 1, new byte[] { 2 }), Rechunked(second, kind, Int32Bytes(5)), Rechunked(second, count, Int32Bytes(int.MaxValue)) })
                        Assert.Equal(HistoryFrameStatus.Corrupt, HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, Join(first, damaged), Binding).Status);
                }
            }
        }

        [Fact]
        public void Fold_KeepsAKnownBoundaryProcess_AndMeasuresItsExistingRepresentationExactly()
        {
            var birth = new DateTimeOffset(2026, 10, 26, 12, 34, 56, TimeSpan.FromMinutes(330)).AddTicks(17);
            var fact = new LifecycleFact("loss:1", LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome,
                BoundaryObservationKind.StopObserved, ObservedEffect.None, TerminalDeliveryStanding.None, null,
                new ParticipantIdentity(7002, birth, "BrowserMember"), null, HistorySpecimen.Time(20),
                HistorySpecimen.Time(7), null, OwnClosureScope.None, null, new ObservedSession("session-1", 3), null, 2);
            var delta = new HistoryDelta(null, null, 0, fact, null, null);
            byte[] frame = HistoryFormat.EncodeRevision(Binding, 2, delta, HistoryFormat.GenesisDigest);
            Assert.Equal(frame.Length - (long)HistoryFormat.ChunkHeaderBytes, HistoryFormat.MeasureRevision(Binding, delta));
            HistoryHead head;
            byte[] log = HistorySpecimen.Chain(Binding, new[] { HistorySpecimen.ActivationDelta(Binding, "m"), delta }, out head);

            HistoryFold fold = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, log, Binding);

            Assert.Equal(HistoryFrameStatus.Valid, fold.Status);
            LifecycleFact found = Assert.Single(fold.Record.Events);
            Assert.Equal(7002, found.Participant.Pid);
            Assert.Equal(birth.Ticks, found.Participant.StartTime.Ticks);
            Assert.Equal(birth.Offset, found.Participant.StartTime.Offset);
            Assert.Equal("BrowserMember", found.Participant.Role);
            Assert.Equal(HistoryFieldView.Of(new HistoryRecord(Binding, 2, fold.Record.Activation,
                ImmutableArray<CommandFact>.Empty, 0, ImmutableArray.Create(fact), null, null)), HistoryFieldView.Of(fold.Record));
        }

        [Fact]
        public void Fold_RebuildsEveryFieldUnchanged_FromChainedRevisions()
        {
            HistoryHead head;
            byte[] log = HistorySpecimen.Chain(Binding, HistorySpecimen.FullDeltas(Binding), out head);
            HistoryFold fold = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, log, Binding);
            Assert.Equal(HistoryFrameStatus.Valid, fold.Status);
            Assert.Equal(HistorySpecimen.FullRevision, fold.Revision);
            Assert.Equal(head.TailDigest, fold.TailDigest);
            AssertSameFields(HistoryFieldView.Of(HistorySpecimen.Full(Binding, HistorySpecimen.FullRevision)), HistoryFieldView.Of(fold.Record));
        }

        // [Constraint] folding in two parts from the intermediate revision and digest gives the same record.
        [Fact]
        public void Fold_ContinuesFromAnIntermediateRevision()
        {
            HistoryDelta[] deltas = HistorySpecimen.FullDeltas(Binding);
            HistoryHead firstHead;
            byte[] first = HistorySpecimen.Chain(Binding, new[] { deltas[0], deltas[1], deltas[2] }, out firstHead);
            HistoryHead fullHead;
            byte[] all = HistorySpecimen.Chain(Binding, deltas, out fullHead);
            HistoryFold partial = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, first, Binding);
            byte[] rest = new byte[all.Length - first.Length];
            Array.Copy(all, first.Length, rest, 0, rest.Length);
            HistoryFold continued = HistoryFormat.Fold(partial.Record, partial.Revision, partial.TailDigest, rest, Binding);
            Assert.Equal(HistoryFrameStatus.Valid, continued.Status);
            Assert.Equal(fullHead.TailDigest, continued.TailDigest);
            AssertSameFields(HistoryFieldView.Of(HistorySpecimen.Full(Binding, HistorySpecimen.FullRevision)), HistoryFieldView.Of(continued.Record));
        }

        // [Constraint] a revision whose body exceeds one chunk spans several chunks and folds back whole.
        [Fact]
        public void EncodeRevision_SpansChunks_WhenBodyExceedsOneChunk()
        {
            var large = HistorySpecimen.FactDelta(new string('x', HistoryFormat.ChunkPayloadMax), 2);
            HistoryHead head;
            byte[] log = HistorySpecimen.Chain(Binding, new[] { HistorySpecimen.ActivationDelta(Binding, "m"), large }, out head);
            Assert.True(log.Length > 2 * HistoryFormat.ChunkPayloadMax);
            HistoryFold fold = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, log, Binding);
            Assert.Equal(HistoryFrameStatus.Valid, fold.Status);
            Assert.Equal(HistoryFormat.ChunkPayloadMax, fold.Record.Events[0].Identity.Length);
        }

        [Fact]
        public void MeasureRevision_EqualsTheEncodedBodySize()
        {
            HistoryDelta[] deltas = HistorySpecimen.FullDeltas(Binding);
            for (int i = 0; i < deltas.Length; i++)
            {
                byte[] chunks = HistoryFormat.EncodeRevision(Binding, i + 1, deltas[i], HistoryFormat.GenesisDigest);
                long measured = HistoryFormat.MeasureRevision(Binding, deltas[i]);
                int frames = (int)Math.Max(1, (measured + HistoryFormat.ChunkPayloadMax - 1) / HistoryFormat.ChunkPayloadMax);
                Assert.Equal(chunks.Length - (long)frames * HistoryFormat.ChunkHeaderBytes, measured);
            }
        }

        // [Constraint] a changed byte, a missing tail, a wrong predecessor or a revision gap is refused; nothing of it
        //   is folded.
        [Fact]
        public void Fold_AnswersCorrupt_ForChangedBytesTruncationBrokenChainOrGap()
        {
            HistoryHead head;
            byte[] log = HistorySpecimen.Chain(Binding, HistorySpecimen.FullDeltas(Binding), out head);
            for (int i = 0; i < log.Length; i += 61)
            {
                byte[] changed = (byte[])log.Clone();
                changed[i] ^= 0x5A;
                HistoryFold fold = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, changed, Binding);
                Assert.True(fold.Status != HistoryFrameStatus.Valid, "byte " + i + " was accepted");
                Assert.Null(fold.Record);
            }
            byte[] torn = new byte[log.Length - 1];
            Array.Copy(log, torn, torn.Length);
            Assert.Equal(HistoryFrameStatus.Corrupt, HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, torn, Binding).Status);
            Assert.Equal(HistoryFrameStatus.Corrupt, HistoryFormat.Fold(null, 0, new string('1', 64), log, Binding).Status);
            byte[] second = HistoryFormat.EncodeRevision(Binding, 2, HistorySpecimen.FactDelta("f", 2), HistoryFormat.GenesisDigest);
            Assert.Equal(HistoryFrameStatus.Corrupt, HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, second, Binding).Status);
        }

        // [Constraint] revision 1 must carry the activation and no later revision may.
        [Fact]
        public void Fold_AnswersCorrupt_WhenActivationIsMissingAtRevisionOneOrRepeatedLater()
        {
            HistoryHead head;
            Assert.Equal(HistoryFrameStatus.Corrupt, HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, HistorySpecimen.Chain(Binding, new[] { HistorySpecimen.FactDelta("f", 1) }, out head), Binding).Status);
            Assert.Equal(HistoryFrameStatus.Corrupt, HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, HistorySpecimen.Chain(Binding, new[] { HistorySpecimen.ActivationDelta(Binding, "m"), HistorySpecimen.ActivationDelta(Binding, "n") }, out head), Binding).Status);
        }

        // [Constraint] a revision carrying a terminal or a closure when one is already committed is damage,
        //   Corrupt like a repeated activation, never silently ignored.
        [Fact]
        public void Fold_AnswersCorrupt_ForASecondTerminalOrASecondClosure()
        {
            HistoryDelta[] deltas = HistorySpecimen.FullDeltas(Binding);
            HistoryRecord full = HistorySpecimen.Full(Binding, HistorySpecimen.FullRevision);
            var secondTerminal = new HistoryDelta(null, null, 0, null, full.Terminal, null);
            var secondClosure = new HistoryDelta(null, null, 0, null, null, full.RecordingClosure);
            foreach (HistoryDelta extra in new[] { secondTerminal, secondClosure })
            {
                var all = new HistoryDelta[deltas.Length + 1];
                Array.Copy(deltas, all, deltas.Length);
                all[deltas.Length] = extra;
                HistoryHead head;
                Assert.Equal(HistoryFrameStatus.Corrupt, HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, HistorySpecimen.Chain(Binding, all, out head), Binding).Status);
            }
        }

        [Fact]
        public void Fold_AnswersForeign_WhenRevisionsBelongToAnotherBinding()
        {
            HistoryHead head;
            byte[] log = HistorySpecimen.Chain(Binding, new[] { HistorySpecimen.ActivationDelta(Binding, "m") }, out head);
            Assert.Equal(HistoryFrameStatus.Foreign, HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, log, new ExecutionBinding(Binding.Root, "exec-1", "act-other")).Status);
        }

        [Fact]
        public void InspectChunks_AcceptsExactlyOneChainedRevision()
        {
            byte[] chunks = HistoryFormat.EncodeRevision(Binding, 3, HistorySpecimen.FactDelta("f", 3), new string('a', 64));
            Assert.True(HistoryFormat.InspectChunks(chunks, 3, new string('a', 64)).Valid);
            Assert.False(HistoryFormat.InspectChunks(chunks, 4, new string('a', 64)).Valid);
            Assert.False(HistoryFormat.InspectChunks(chunks, 3, new string('b', 64)).Valid);
            byte[] torn = new byte[chunks.Length - 1];
            Array.Copy(chunks, torn, torn.Length);
            Assert.False(HistoryFormat.InspectChunks(torn, 3, new string('a', 64)).Valid);
        }

        [Fact]
        public void Head_RoundTrips_AndRefusesDamageAnotherBindingOrAnInconsistentGenesis()
        {
            var head = new HistoryHead(5, 12345, new string('c', 64));
            byte[] bytes = HistoryFormat.EncodeHead(Binding, head);
            HeadDecoding decoded = HistoryFormat.DecodeHead(bytes, Binding);
            Assert.Equal(HistoryFrameStatus.Valid, decoded.Status);
            Assert.True(HistoryFormat.SameHead(head, decoded.Head));
            for (int i = 0; i < bytes.Length; i++)
            {
                byte[] changed = (byte[])bytes.Clone();
                changed[i] ^= 0x01;
                Assert.NotEqual(HistoryFrameStatus.Valid, HistoryFormat.DecodeHead(changed, Binding).Status);
            }
            Assert.Equal(HistoryFrameStatus.Foreign, HistoryFormat.DecodeHead(bytes, new ExecutionBinding(Binding.Root, "exec-2", "act-exec-1")).Status);
            Assert.Equal(HistoryFrameStatus.Valid, HistoryFormat.DecodeHead(HistoryFormat.EncodeHead(Binding, new HistoryHead(0, 0, HistoryFormat.GenesisDigest)), Binding).Status);
            Assert.Equal(HistoryFrameStatus.Corrupt, HistoryFormat.DecodeHead(HistoryFormat.EncodeHead(Binding, new HistoryHead(0, 10, HistoryFormat.GenesisDigest)), Binding).Status);
        }

        [Fact]
        public void Digest_IsStableForEqualBytes_AndMatchesTheEmptyInputAnchor()
        {
            Assert.Equal(HistoryFormat.Digest(new byte[] { 1, 2 }), HistoryFormat.Digest(new byte[] { 1, 2 }));
            Assert.NotEqual(HistoryFormat.Digest(new byte[] { 1, 2 }), HistoryFormat.Digest(new byte[] { 1, 3 }));
            Assert.Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", HistoryFormat.Digest(new byte[0]));
        }

        private static void AssertSameFields(List<string> expected, List<string> actual)
        {
            for (int i = 0; i < Math.Min(expected.Count, actual.Count); i++) Assert.Equal(expected[i], actual[i]);
            Assert.Equal(expected.Count, actual.Count);
        }

        // [Constraint] a committed literal produced by the version 1 writer, not by this writer: HistoryFormat as of
        //   the ID 1a head (Version 1, no Session field), run once for execution exec-v1 under root C:\history-root.
        //   Revision 1 is an activation, revision 2 a Chrome Disconnected fact with a closure target (main, 1); the
        //   head is the version 1 head of both. The digests are the chain digests that writer produced.
        private const string V1Revision1 = "SElTVENITksBAAAAAQAAAAAAAAAAAAAAAQAAALIBAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAMNAjM+3C/Eaf+xxiCgMlyz3+IWQYSdExKnZWm2WSFtPAQEBDwAAAEMAOgBcAGgAaQBzAHQAbwByAHkALQByAG8AbwB0AAEHAAAAZQB4AGUAYwAtAHYAMQABCwAAAGEAYwB0AC0AZQB4AGUAYwAtAHYAMQABAAAAAAAAAAAAAAAAAAAAAQEBAQ8AAABDADoAXABoAGkAcwB0AG8AcgB5AC0AcgBvAG8AdAABBwAAAGUAeABlAGMALQB2ADEAAQsAAABhAGMAdAAtAGUAeABlAGMALQB2ADEAARIAAABpAG4AdgBvAGMAYQB0AGkAbwBuAC0AZQB4AGUAYwAtAHYAMQABAQUAAAByAHUAbgAtADEAAAEAAAAAAQB4QcsCAAAAAAQAAAAAAQEAAAAAAAAAAAABFc1bBwAAAAABBgAAAGIAbwBvAHQALQBhAAB4QcsCAAAAAQEGAAAAYgBvAG8AdAAtADEAAP7///////9/AQAAAAAAAIABAAAAgbdSamox3wgAPLgZLgAAAHEiKh3gMN8IAIiPzKP///8BAAAA/v////////8BAAAAAAAAAAEKAAAAbQBlAGEAbgBpAG4AZwAtAHYAMQAHAAAAAAAAAAAAAAA=";
        private const string V1Digest1 = "9e6a1498debeb683eaca2dccb1a9088a33353fe9675c15357961f35a07344a8c";
        private const string V1Revision2 = "SElTVENITksBAAAAAgAAAAAAAAAAAAAAAQAAAKoBAACeahSY3r62g+rKLcyxqQiKMzU/6WdcFTV5YfNaBzRKjE52s2v24vPiKL+vSeBOkrt0kDIoGBrEG4+yTC9l9wWdAQEBDwAAAEMAOgBcAGgAaQBzAHQAbwByAHkALQByAG8AbwB0AAEHAAAAZQB4AGUAYwAtAHYAMQABCwAAAGEAYwB0AC0AZQB4AGUAYwAtAHYAMQACAAAAAAAAAAAAAAAAAAAAAAABAQcAAABsAG8AcwBzAC0AdgAxAAIAAAAEAAAAAQAAAAMAAAAAAAAAAAAAAQEGAAAAYgBvAG8AdAAtADUAAPr///////9/BQAAAAAAAIACAAAAhbdSamox3wgAPLgZLgAAAHkiKh3gMN8IAIiPzKP///8BAAAA+v////////8BAQYAAABiAG8AbwB0AC0ANgAB+f///////38GAAAAAAAAgAAAAACGt1JqajHfCAA8uBkuAAAAeyIqHeAw3wgAiI/Mo////wAAAAD5/////////wEBBgAAAGIAbwBvAHQALQA3AAD4////////fwcAAAAAAACAAQAAAIe3UmpqMd8IADy4GS4AAAB9Iiod4DDfCACIj8yj////AQAAAPj/////////AQAAAAEBBAAAAG0AYQBpAG4AAQAAAAACAAAAAAAAAAAA";
        private const string V1Digest2 = "f1537b88e5754de9c6da3a96f57c98cf475e4d4f9a589ae79f1248f27a70ff34";
        private const string V1Head = "SElTVEhFQUQBAAAAAQEBDwAAAEMAOgBcAGgAaQBzAHQAbwByAHkALQByAG8AbwB0AAEHAAAAZQB4AGUAYwAtAHYAMQABCwAAAGEAYwB0AC0AZQB4AGUAYwAtAHYAMQACAAAAAAAAABwEAAAAAAAA8VN7iOV1TenG2jqW9XyYz0deTU+aWJrnnxJI8npw/zSlbCjBwlQQs5Vlvmlx285Ov53k54aXLdggblHy68X5Hw==";

        private static byte[] Join(byte[] first, byte[] second)
        {
            byte[] joined = new byte[first.Length + second.Length];
            Array.Copy(first, joined, first.Length);
            Array.Copy(second, 0, joined, first.Length, second.Length);
            return joined;
        }

        // [Constraint] a version 1 log keeps its original bytes and chain digests and is read with Session unknown
        //   (null): the closure target is context and is never copied into it. The literals are version 1 frames
        //   (the version int follows the 8-byte magic).
        [Fact]
        public void Fold_ReadsAVersionOneLog_WithSessionNull_AndItsOriginalBytesAndDigests()
        {
            ExecutionBinding binding = HistorySpecimen.Binding("C:\\history-root", "exec-v1");
            byte[] first = Convert.FromBase64String(V1Revision1);
            byte[] second = Convert.FromBase64String(V1Revision2);
            Assert.Equal(1, BitConverter.ToInt32(first, 8));
            Assert.Equal(1, BitConverter.ToInt32(second, 8));
            Assert.Equal(V1Digest1, HistoryFormat.InspectChunks(first, 1, HistoryFormat.GenesisDigest).TailDigest);
            Assert.Equal(V1Digest2, HistoryFormat.InspectChunks(second, 2, V1Digest1).TailDigest);

            HistoryFold fold = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, Join(first, second), binding);

            Assert.Equal(HistoryFrameStatus.Valid, fold.Status);
            Assert.Equal(2, fold.Revision);
            Assert.Equal(V1Digest2, fold.TailDigest);
            Assert.Single(fold.Record.Events);
            LifecycleFact loss = fold.Record.Events[0];
            Assert.Equal("loss-v1", loss.Identity);
            Assert.Equal(BoundaryObservationKind.Disconnected, loss.Observation);
            Assert.Equal(OwnClosureScope.Session, loss.ClosureScope);
            Assert.Equal("main", loss.ClosureTarget.SessionId);
            Assert.Equal(1, loss.ClosureTarget.Occurrence);
            Assert.Null(loss.Session);
            Assert.Null(loss.Participant);
            HeadDecoding head = HistoryFormat.DecodeHead(Convert.FromBase64String(V1Head), binding);
            Assert.Equal(HistoryFrameStatus.Valid, head.Status);
            Assert.True(HistoryFormat.SameHead(new HistoryHead(2, first.Length + second.Length, V1Digest2), head.Head));
        }

        // [Constraint] current-version revisions append to a version 1 log without touching it: the new frames and
        //   head carry the written Version and Session, the earlier fact stays unknown, the whole mixed log folds from
        //   genesis to the same record and digest, and the new head decodes.
        [Fact]
        public void Fold_ContinuesAVersionOneLogWithCurrentRevisions_ThatKeepSession()
        {
            ExecutionBinding binding = HistorySpecimen.Binding("C:\\history-root", "exec-v1");
            byte[] old = Join(Convert.FromBase64String(V1Revision1), Convert.FromBase64String(V1Revision2));
            HistoryFold prior = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, old, binding);
            var loss = new LifecycleFact("loss-v2", LifecycleFactKind.BoundaryObservation, BoundaryKind.Chrome, BoundaryObservationKind.StopObserved, ObservedEffect.Unknown, TerminalDeliveryStanding.None, null, null, null,
                HistorySpecimen.Time(8), null, null, OwnClosureScope.None, null, new ObservedSession("main", 1), null, 3);
            byte[] added = HistoryFormat.EncodeRevision(binding, 3, new HistoryDelta(null, null, 0, loss, null, null), V1Digest2);
            Assert.Equal(HistoryFormat.Version, BitConverter.ToInt32(added, 8));

            HistoryFold next = HistoryFormat.Fold(prior.Record, 2, V1Digest2, added, binding);
            HistoryFold whole = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, Join(old, added), binding);

            Assert.Equal(HistoryFrameStatus.Valid, next.Status);
            Assert.Equal(3, next.Revision);
            Assert.Equal(2, next.Record.Events.Length);
            Assert.Null(next.Record.Events[0].Session);
            Assert.Equal("main", next.Record.Events[1].Session.SessionId);
            Assert.Equal(1, next.Record.Events[1].Session.Occurrence);
            Assert.Equal(HistoryFrameStatus.Valid, whole.Status);
            Assert.Equal(next.TailDigest, whole.TailDigest);
            AssertSameFields(HistoryFieldView.Of(next.Record), HistoryFieldView.Of(whole.Record));
            byte[] head = HistoryFormat.EncodeHead(binding, new HistoryHead(3, old.Length + added.Length, next.TailDigest));
            Assert.Equal(HistoryFormat.Version, BitConverter.ToInt32(head, 8));
            HeadDecoding decoded = HistoryFormat.DecodeHead(head, binding);
            Assert.Equal(HistoryFrameStatus.Valid, decoded.Status);
            Assert.Equal(3, decoded.Head.Revision);
        }

        // [Constraint] a frame whose version this reader does not know (0, or above the written Version) is not a
        //   frame: its header is invalid, the chunk scan fails and a fold is Corrupt, never read as the nearest known
        //   version. The known versions (the version 1 and 2 literals, and this writer's version 3) are the controls
        //   and stay valid.
        [Fact]
        public void Frames_OfAnUnknownVersion_AreRefused_WhileEveryKnownVersionIsRead()
        {
            ExecutionBinding binding = HistorySpecimen.Binding("C:\\history-root", "exec-v1");
            byte[] v1 = Convert.FromBase64String(V1Revision1);
            byte[] v2 = Version2HistoryLog.Revision(1);
            byte[] v3 = HistoryFormat.EncodeRevision(binding, 1, HistorySpecimen.ActivationDelta(binding, "m"), HistoryFormat.GenesisDigest);
            Assert.Equal(new[] { 1, 2, 4 }, new[] { BitConverter.ToInt32(v1, 8), BitConverter.ToInt32(v2, 8), BitConverter.ToInt32(v3, 8) });
            foreach (byte[] known in new[] { v1, v2, v3 })
            {
                Assert.True(HistoryFormat.ReadChunkHeader(known).Valid);
                Assert.True(HistoryFormat.InspectChunks(known, 1, HistoryFormat.GenesisDigest).Valid);
            }
            foreach (int unknown in new[] { 0, 5, int.MaxValue })
            {
                byte[] patched = (byte[])v3.Clone();
                Array.Copy(BitConverter.GetBytes(unknown), 0, patched, 8, 4);

                Assert.False(HistoryFormat.ReadChunkHeader(patched).Valid);
                Assert.False(HistoryFormat.InspectChunks(patched, 1, HistoryFormat.GenesisDigest).Valid);
                Assert.Equal(HistoryFrameStatus.Corrupt, HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, patched, binding).Status);
            }
        }

        // [Constraint] a version 2 log keeps its original bytes, chain digests and head and folds to the record its
        //   writer was given, every command reading Observations null (absent, never empty-filled); the completed
        //   results keep every observation in their unchanged field sequence. The literal is the version 2 writer's
        //   output (Version2HistoryLog), not this writer's.
        [Fact]
        public void Fold_ReadsAVersionTwoLog_WithEveryCommandsObservationsAbsent_AndItsOriginalBytesAndDigests()
        {
            ExecutionBinding binding = HistorySpecimen.Binding("C:\\history-root", "exec-v2");
            byte[] log = Version2HistoryLog.Log();
            string previous = HistoryFormat.GenesisDigest;
            for (int revision = 1; revision <= 7; revision++)
            {
                byte[] frames = Version2HistoryLog.Revision(revision);
                Assert.Equal(2, BitConverter.ToInt32(frames, 8));
                Assert.Equal(Version2HistoryLog.Digest(revision), HistoryFormat.InspectChunks(frames, revision, previous).TailDigest);
                previous = Version2HistoryLog.Digest(revision);
            }

            HistoryFold fold = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, log, binding);

            Assert.Equal(Version2HistoryLog.Length, log.Length);
            Assert.Equal(HistoryFrameStatus.Valid, fold.Status);
            Assert.Equal(7, fold.Revision);
            Assert.Equal(Version2HistoryLog.TailDigest, fold.TailDigest);
            Assert.All(fold.Record.Commands, c => Assert.Null(c.Observations));
            AssertSameFields(HistoryFieldView.Of(HistorySpecimen.Version2(binding)), HistoryFieldView.Of(fold.Record));
            HeadDecoding head = HistoryFormat.DecodeHead(Version2HistoryLog.Head(), binding);
            Assert.Equal(HistoryFrameStatus.Valid, head.Status);
            Assert.True(HistoryFormat.SameHead(new HistoryHead(7, log.Length, Version2HistoryLog.TailDigest), head.Head));
        }

        // [Constraint] version 3 revisions append to the version 2 log without touching it: the Uncertain command they
        //   commit keeps its own observations (null, missing and empty arrays distinct), the version 2 commands stay
        //   absent, the whole mixed log folds from genesis to the same record and digest, and the new head decodes.
        [Fact]
        public void Fold_ContinuesAVersionTwoLogWithVersionThreeRevisions_ThatKeepUncertainObservations()
        {
            ExecutionBinding binding = HistorySpecimen.Binding("C:\\history-root", "exec-v2");
            byte[] old = Version2HistoryLog.Log();
            HistoryFold prior = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, old, binding);
            CommandFact sparse = prior.Record.Commands[1];
            var uncertain = new CommandFact(sparse.Admission, CommandStage.Uncertain, null, null, UncertaintyKind.CompletionUnobserved, HistorySpecimen.FactObservations(), ContinuationKind.Continue, 0, 8);
            byte[] added = HistoryFormat.EncodeRevision(binding, 8, new HistoryDelta(null, uncertain, 0, null, null, null), Version2HistoryLog.TailDigest);

            HistoryFold next = HistoryFormat.Fold(prior.Record, 7, Version2HistoryLog.TailDigest, added, binding);
            HistoryFold whole = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, Join(old, added), binding);

            Assert.Equal(4, BitConverter.ToInt32(added, 8));
            Assert.Equal(HistoryFrameStatus.Valid, next.Status);
            Assert.Null(next.Record.Commands[0].Observations);
            CommandFact kept = next.Record.Commands[1];
            Assert.Equal(CommandStage.Uncertain, kept.Stage);
            Assert.Null(kept.Result);
            List<string> expected = HistoryFieldView.Of(new HistoryRecord(binding, 8, prior.Record.Activation, ImmutableArray.Create(prior.Record.Commands[0], uncertain), prior.Record.CommandHighWater, prior.Record.Events, prior.Record.Terminal, prior.Record.RecordingClosure));
            AssertSameFields(expected, HistoryFieldView.Of(next.Record));
            Assert.Equal(HistoryFrameStatus.Valid, whole.Status);
            Assert.Equal(next.TailDigest, whole.TailDigest);
            AssertSameFields(HistoryFieldView.Of(next.Record), HistoryFieldView.Of(whole.Record));
            HeadDecoding head = HistoryFormat.DecodeHead(HistoryFormat.EncodeHead(binding, new HistoryHead(8, old.Length + added.Length, next.TailDigest)), binding);
            Assert.Equal(HistoryFrameStatus.Valid, head.Status);
        }

        // [Constraint] an Uncertain command's own observations are written only with their presence flag, so a fact
        //   with none differs from one with some by exactly the block, and measuring stays exact either way.
        [Fact]
        public void EncodeRevision_WritesAnUncertainCommandsObservations_AndMeasuresThemExactly()
        {
            CommandFact with = HistorySpecimen.Full(Binding, HistorySpecimen.FullRevision).Commands[1];
            CommandFact without = Shaped(with, with.Stage, null, null);
            foreach (CommandFact fact in new[] { with, without })
            {
                var delta = new HistoryDelta(null, fact, 0, null, null, null);
                byte[] chunks = HistoryFormat.EncodeRevision(Binding, 2, delta, HistoryFormat.GenesisDigest);
                Assert.Equal(chunks.Length - (long)HistoryFormat.ChunkHeaderBytes, HistoryFormat.MeasureRevision(Binding, delta));
            }
            long difference = HistoryFormat.MeasureRevision(Binding, new HistoryDelta(null, with, 0, null, null, null)) - HistoryFormat.MeasureRevision(Binding, new HistoryDelta(null, without, 0, null, null, null));
            Assert.True(difference > 1, "the observations block is written after its presence flag");
        }

        // [Constraint] The current writer keeps an absent Elapsed (no duration from the retained coordinates) distinct
        //   from a measured zero, in a Completed command's result and in an Uncertain command's own observations: each
        //   folds back as written, the two decoded records differ, and the measure stays exact.
        [Fact]
        public void Fold_CurrentWriterKeepsAbsentElapsedDistinctFromMeasuredZero_AndMeasuresExactly()
        {
            HistoryRecord full = HistorySpecimen.Full(Binding, HistorySpecimen.FullRevision);
            CommandFact c = full.Commands[0];
            CommandFact u = full.Commands[1];
            var lists = new List<List<string>>();
            foreach (TimeSpan? elapsed in new TimeSpan?[] { null, TimeSpan.Zero })
            {
                CommandFact completed = Shaped(c, c.Stage, new ObjectiveResult(c.Result.Kind, WithElapsed(c.Result.Observations, elapsed)), null);
                CommandFact uncertain = Shaped(u, u.Stage, null, WithElapsed(u.Observations, elapsed));
                var deltas = new[] { new HistoryDelta(full.Activation, null, 0, null, null, null), new HistoryDelta(null, completed, full.CommandHighWater, null, null, null), new HistoryDelta(null, uncertain, 0, null, null, null) };
                var record = new HistoryRecord(Binding, 3, full.Activation, ImmutableArray.Create(completed, uncertain), full.CommandHighWater, ImmutableArray<LifecycleFact>.Empty, null, null);
                HistoryHead head;
                HistoryFold fold = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, HistorySpecimen.Chain(Binding, deltas, out head), Binding);

                Assert.Equal(HistoryFrameStatus.Valid, fold.Status);
                Assert.Equal(elapsed, fold.Record.Commands[0].Result.Observations.Elapsed);
                Assert.Equal(elapsed, fold.Record.Commands[1].Observations.Elapsed);
                AssertSameFields(HistoryFieldView.Of(record), HistoryFieldView.Of(fold.Record));
                foreach (HistoryDelta delta in deltas)
                    Assert.Equal(Encode(Binding, 2, delta, HistoryFormat.GenesisDigest).Length - (long)HistoryFormat.ChunkHeaderBytes, HistoryFormat.MeasureRevision(Binding, delta));
                lists.Add(HistoryFieldView.Of(fold.Record));
            }
            Assert.NotEqual(lists[0], lists[1]);
        }

        // [Constraint] version 3's command shape (HistoryFormat.Canonical) refuses a command whose payload its stage
        //   does not carry (Completed without its result or with its own observations; Uncertain with a result;
        //   Admitted or Issued with either). The writer refuses each as invalid input, the version 2 specimen's own
        //   tuples included. A reader refuses as Corrupt a version 3 frame whose 4-byte Stage alone was changed and
        //   whose payload digest was made consistent again, while the unchanged frame is read. The version 2 literal
        //   holding such tuples is still read as written (Fold_ReadsAVersionTwoLog_...).
        [Fact]
        public void VersionThree_RefusesACommandWhosePayloadItsStageDoesNotCarry_OnWriteAndOnRead()
        {
            HistoryRecord full = HistorySpecimen.Full(Binding, HistorySpecimen.FullRevision);
            CommandFact c = full.Commands[0];
            CommandFact u = full.Commands[1];
            var contradictory = new[]
            {
                Shaped(c, CommandStage.Completed, null, null), Shaped(c, CommandStage.Completed, c.Result, u.Observations),
                Shaped(u, CommandStage.Uncertain, c.Result, u.Observations), Shaped(u, CommandStage.Uncertain, c.Result, null),
                Shaped(u, CommandStage.Issued, null, u.Observations), Shaped(u, CommandStage.Issued, c.Result, null),
                Shaped(u, CommandStage.Admitted, null, u.Observations), Shaped(u, CommandStage.Admitted, c.Result, null),
            };
            foreach (CommandFact fact in contradictory)
                Assert.Throws<ArgumentException>(() => Encode(Binding, 2, new HistoryDelta(null, fact, 0, null, null, null), HistoryFormat.GenesisDigest));
            ExecutionBinding old = HistorySpecimen.Binding("C:\\history-root", "exec-v2");
            Assert.Throws<ArgumentException>(() => Encode(old, 2, HistorySpecimen.Version2Deltas(old)[1], HistoryFormat.GenesisDigest));
            Assert.Throws<ArgumentException>(() => Encode(old, 3, HistorySpecimen.Version2Deltas(old)[2], HistoryFormat.GenesisDigest));

            byte[] first = Encode(Binding, 1, new HistoryDelta(full.Activation, null, 0, null, null, null), HistoryFormat.GenesisDigest);
            string chained = HistoryFormat.InspectChunks(first, 1, HistoryFormat.GenesisDigest).TailDigest;
            foreach (CommandFact fact in new[] { c, u })
            {
                byte[] second = Encode(Binding, 2, new HistoryDelta(null, fact, 0, null, null, null), chained);
                int stage = OnlyIndex(Body(second), Concat(Int32Bytes((int)fact.Stage), Flag(true), Text(fact.Issuance.AttemptId)));
                Assert.Equal(HistoryFrameStatus.Valid, HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, Join(first, second), Binding).Status);
                foreach (CommandStage other in new[] { CommandStage.Admitted, CommandStage.Issued, CommandStage.Completed, CommandStage.Uncertain })
                {
                    if (other == fact.Stage) continue;
                    byte[] changed = Rechunked(second, stage, Int32Bytes((int)other));
                    Assert.Equal(HistoryFrameStatus.Corrupt, HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, Join(first, changed), Binding).Status);
                }
            }
        }

        // [Constraint] version 3's closed stage (HistoryFormat.Canonical): only Admitted and Issued carry an empty
        //   payload. A stage value that names no command stage, with neither a result nor own observations, is invalid
        //   input to the writer. A version 3 frame whose empty Admitted or Issued command had its 4-byte Stage changed
        //   to such a value, its payload digest made consistent again, is Corrupt, while the unchanged empty
        //   neighbours are written and read back at their own stage.
        [Fact]
        public void VersionThree_RefusesAnUnknownStageWithEmptyPayloads_AndKeepsEmptyAdmittedAndIssued()
        {
            HistoryRecord full = HistorySpecimen.Full(Binding, HistorySpecimen.FullRevision);
            CommandFact u = full.Commands[1];
            byte[] first = Encode(Binding, 1, new HistoryDelta(full.Activation, null, 0, null, null, null), HistoryFormat.GenesisDigest);
            string chained = HistoryFormat.InspectChunks(first, 1, HistoryFormat.GenesisDigest).TailDigest;
            int[] unknown = { 4, -1, int.MaxValue };
            foreach (int value in unknown)
                Assert.Throws<ArgumentException>(() => Encode(Binding, 2, new HistoryDelta(null, Shaped(u, (CommandStage)value, null, null), 0, null, null, null), chained));

            foreach (CommandStage empty in new[] { CommandStage.Admitted, CommandStage.Issued })
            {
                byte[] second = Encode(Binding, 2, new HistoryDelta(null, Shaped(u, empty, null, null), 0, null, null, null), chained);
                HistoryFold fold = HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, Join(first, second), Binding);
                Assert.Equal(HistoryFrameStatus.Valid, fold.Status);
                Assert.Equal(empty, fold.Record.Commands[0].Stage);
                int stage = OnlyIndex(Body(second), Concat(Int32Bytes((int)empty), Flag(true), Text(u.Issuance.AttemptId)));
                foreach (int value in unknown)
                {
                    byte[] changed = Rechunked(second, stage, Int32Bytes(value));
                    Assert.Equal(HistoryFrameStatus.Corrupt, HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, Join(first, changed), Binding).Status);
                }
            }
        }

        // [Constraint] an oracle for where version 3 places its additions, independent of this writer: version 3
        //   bodies are derived from the version 2 writer's bodies (Version2HistoryLog) by the documented changes
        //   alone, located from the old bytes. Revisions without a command are unchanged. Revision 2 holds an Uncertain
        //   command with a result, a tuple version 3 refuses, so its two canonical forms are derived from it. The
        //   Completed form changes only the 4-byte Stage, gains a presence byte at the result's Elapsed (01 before
        //   the ticks, or 00 in their place when absent) and a 00 after the Uncertainty for its absent block. The
        //   Uncertain form has 00 for its absent result and, after the Uncertainty, 00 for no block, or 01 and the
        //   result's old sequence with its presence byte at Elapsed's place. A presence byte other than 00 or 01 at any
        //   of these places is Corrupt.
        [Fact]
        public void VersionThreeRevisions_AreDerivedFromTheVersionTwoBytes_WithTheElapsedFlagAndCommandBlockAtTheirPlaces()
        {
            ExecutionBinding binding = HistorySpecimen.Binding("C:\\history-root", "exec-v2");
            HistoryDelta[] deltas = HistorySpecimen.Version2Deltas(binding);
            foreach (int unchanged in new[] { 1, 4, 5, 6, 7 })
                Assert.Equal(Body(Version2HistoryLog.Revision(unchanged)), Body(Encode(binding, unchanged, deltas[unchanged - 1], HistoryFormat.GenesisDigest)));

            byte[] old = Body(Version2HistoryLog.Revision(2));
            CommandFact tuple = deltas[1].Command;
            // [Constraint] Version 4 adds an explicit absent selector after the old meaning's timeout source.
            int selector = OnlyIndex(old, Text(tuple.Admission.Meaning.TimeoutSource)) + Text(tuple.Admission.Meaning.TimeoutSource).Length;
            old = Concat(Slice(old, 0, selector), Flag(false), Slice(old, selector, old.Length));
            CommandObservations kept = tuple.Result.Observations;
            int stage = OnlyIndex(old, Concat(Int32Bytes((int)tuple.Stage), Flag(true), Text(tuple.Issuance.AttemptId)));
            int elapsed = OnlyIndex(old, Int64Bytes(kept.Elapsed.Value.Ticks));
            int block = OnlyIndex(old, Concat(Int32Bytes((int)tuple.Uncertainty), Int32Bytes((int)tuple.Continuation), Int32Bytes(tuple.SoftFailureCount), Int64Bytes(tuple.Revision))) + 4;
            int sequence = OnlyIndex(old, Concat(Flag(true), Int32Bytes((int)tuple.Result.Kind), Flag(kept.EffectObserved), Flag(kept.CompletionObserved), Text(kept.ProviderCode))) + 5;
            int result = sequence - 5;
            Assert.True(stage < result && elapsed > sequence && elapsed < block - 4, "the Stage precedes the result, whose Elapsed lies before the Uncertainty");
            byte[] before = Slice(old, sequence, elapsed);
            byte[] ticks = Slice(old, elapsed, elapsed + 8);
            byte[] after = Slice(old, elapsed + 8, block - 4);
            byte[] uncertainty = Slice(old, block - 4, block);
            byte[] tail = Slice(old, block, old.Length);
            byte[] completedHead = Concat(Slice(old, 0, stage), Int32Bytes((int)CommandStage.Completed), Slice(old, stage + 4, elapsed));
            byte[] uncertainHead = Concat(Slice(old, 0, result), Flag(false), uncertainty);
            CommandFact completed = Shaped(tuple, CommandStage.Completed, tuple.Result, null);
            CommandFact uncertain = Shaped(tuple, CommandStage.Uncertain, null, kept);

            Assert.Equal(Concat(completedHead, Flag(true), ticks, after, uncertainty, Flag(false), tail), Body(Encode(binding, 2, Commanding(deltas[1], completed), HistoryFormat.GenesisDigest)));
            Assert.Equal(Concat(completedHead, Flag(false), after, uncertainty, Flag(false), tail),
                Body(Encode(binding, 2, Commanding(deltas[1], Shaped(tuple, CommandStage.Completed, new ObjectiveResult(tuple.Result.Kind, WithElapsed(kept, null)), null)), HistoryFormat.GenesisDigest)));
            Assert.Equal(Concat(uncertainHead, Flag(false), tail), Body(Encode(binding, 2, Commanding(deltas[1], Shaped(tuple, CommandStage.Uncertain, null, null)), HistoryFormat.GenesisDigest)));
            Assert.Equal(Concat(uncertainHead, Flag(true), before, Flag(true), ticks, after, tail), Body(Encode(binding, 2, Commanding(deltas[1], uncertain), HistoryFormat.GenesisDigest)));
            Assert.Equal(Concat(uncertainHead, Flag(true), before, Flag(false), after, tail),
                Body(Encode(binding, 2, Commanding(deltas[1], Shaped(tuple, CommandStage.Uncertain, null, WithElapsed(kept, null))), HistoryFormat.GenesisDigest)));

            byte[] first = Encode(binding, 1, deltas[0], HistoryFormat.GenesisDigest);
            string chained = HistoryFormat.InspectChunks(first, 1, HistoryFormat.GenesisDigest).TailDigest;
            byte[] completedFrame = Encode(binding, 2, Commanding(deltas[1], completed), chained);
            byte[] uncertainFrame = Encode(binding, 2, Commanding(deltas[1], uncertain), chained);
            var presences = new[]
            {
                Tuple.Create(completedFrame, elapsed), Tuple.Create(completedFrame, block + 1),
                Tuple.Create(uncertainFrame, uncertainHead.Length), Tuple.Create(uncertainFrame, uncertainHead.Length + 1 + before.Length),
            };
            foreach (Tuple<byte[], int> presence in presences)
            {
                Assert.Equal(HistoryFrameStatus.Valid, HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, Join(first, presence.Item1), binding).Status);
                Assert.True(Body(presence.Item1)[presence.Item2] <= 1, "a presence byte sits at " + presence.Item2);
                byte[] changed = Rechunked(presence.Item1, presence.Item2, new byte[] { 2 });
                Assert.Equal(HistoryFrameStatus.Corrupt, HistoryFormat.Fold(null, 0, HistoryFormat.GenesisDigest, Join(first, changed), binding).Status);
            }
        }

        // [Constraint] the layout named only here, for the placement oracle: a revision of one chunk is its
        //   ChunkHeaderBytes header (count at offset 24, payload length at 28, the payload's SHA-256 in its last 32
        //   bytes) and then its body.
        private static byte[] Body(byte[] revision)
        {
            Assert.Equal(1, BitConverter.ToInt32(revision, 24));
            Assert.Equal(revision.Length - HistoryFormat.ChunkHeaderBytes, BitConverter.ToInt32(revision, 28));
            return Slice(revision, HistoryFormat.ChunkHeaderBytes, revision.Length);
        }

        // [Constraint] the one-chunk revision with its body bytes from `at` replaced by `values` and its payload digest
        //   made consistent again, so only the decoding can refuse it.
        private static byte[] Rechunked(byte[] revision, int at, byte[] values)
        {
            byte[] copy = (byte[])revision.Clone();
            Array.Copy(values, 0, copy, HistoryFormat.ChunkHeaderBytes + at, values.Length);
            byte[] digest;
            using (var sha = new SHA256Managed()) { digest = sha.ComputeHash(copy, HistoryFormat.ChunkHeaderBytes, copy.Length - HistoryFormat.ChunkHeaderBytes); }
            Array.Copy(digest, 0, copy, HistoryFormat.ChunkHeaderBytes - 32, 32);
            return copy;
        }

        private static byte[] Encode(ExecutionBinding binding, long revision, HistoryDelta delta, string previous)
        {
            return HistoryFormat.EncodeRevision(binding, revision, delta, previous);
        }

        private static HistoryDelta Commanding(HistoryDelta delta, CommandFact fact)
        {
            return new HistoryDelta(delta.Activation, fact, delta.HighWater, delta.Appended, delta.Terminal, delta.Closure);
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
    }
}
