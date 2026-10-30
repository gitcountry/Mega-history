// ◆ One-prefix synchronous qualification preserves global use/corruption truth and falls back within a small allowance.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    public sealed class InventoryCensusFoldUnitTest
    {
        private static InventoryDelta Corpus(InventoryCodecProbe p, byte[] payload, bool badOrdinal = false, int largeProducers = 0, int itemIdChars = 0, int itemCount = 3)
        {
            var producer = new ProducerRef(p.Binding.ExecutionId, "capture", EvidenceSourceKind.FailureVideo, 1);
            var producers = ImmutableArray.CreateBuilder<ProducerSummary>();
            producers.Add(new ProducerSummary(producer, ProducerStanding.Registered, null));
            for (int i = 0; i < largeProducers; i++)
                producers.Add(new ProducerSummary(new ProducerRef(p.Binding.ExecutionId,
                    "unselected-" + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + new string('x', 8192),
                    EvidenceSourceKind.BrowserDiagnostics, 1), ProducerStanding.Registered, null));
            var items = ImmutableArray.CreateBuilder<ItemSummary>();
            var uses = ImmutableArray.CreateBuilder<InventoryUseAppend>();
            for (int i = 0; i < itemCount; i++)
            {
                var item = Reference(p, payload, i, itemIdChars);
                items.Add(new ItemSummary(item, producer, new SourceOccurrence("frame-" + i, null,
                    InventorySpecimen.Time(i + 1), true, new ContentBinding(item.Length, item.Sha256)),
                    new ItemUseSummary(item, ItemUseSetStanding.Present, 2, true, false), false, false));
                uses.Add(new InventoryUseAppend(item, 0, new ItemUse(ItemRole.VideoInput, EvidenceRequirement.Required,
                    null, "first-window", TriggerClass.BlockingFailure)));
                uses.Add(new InventoryUseAppend(item, badOrdinal && i == 2 ? 0 : 1,
                    new ItemUse(ItemRole.AdmittedStill, EvidenceRequirement.Optional, null, "second-window", TriggerClass.ContinuedFailure)));
            }
            return new InventoryDelta(producers.ToImmutable(), items.ToImmutable(), ImmutableArray<ItemQualification>.Empty,
                ImmutableArray<EvidenceGap>.Empty, 0, ImmutableArray<JobSummary>.Empty, null, null,
                ImmutableArray<CleanupDuty>.Empty, null, uses.ToImmutable(), null);
        }
        private static EvidenceReference Reference(InventoryCodecProbe p, byte[] payload, int i, int itemIdChars = 0)
        { return new EvidenceReference(p.Binding.ExecutionId, "item-" + i + new string('x', itemIdChars), 1, "item-" + i + "-r1", payload.Length, InventoryFormat.Sha256Hex(payload)); }
        private static InventoryCommitter Reader(InventoryCodecProbe p, long perRead, IInventoryStore store = null)
        {
            return new InventoryCommitter(null, null, null, null, null, null, store ?? p.Store, p.Clock,
                new SourceReadAdmissionLimits(2, perRead, perRead * 4, 64L << 10, TimeSpan.FromSeconds(30)));
        }
        private static void Publish(InventoryCodecProbe p, InventoryDelta delta)
        { p.Publish(new[] { InventoryFormat.EncodeFrame(p.Binding, 1, delta, InventoryFormat.GenesisDigest) }); }
        private static void WritePayloads(InventoryCodecProbe p, byte[] expected)
        {
            var grant = new WriterGrant(p.Binding, "holder", 1, "fence", GrantPurpose.Live);
            for (int i = 0; i < 3; i++)
                Assert.Equal(StoreOutcomeStatus.Committed, p.Store.WritePayload(grant, p.Binding, Reference(p, expected, i).Generation,
                    ImmutableArray.Create(expected), p.Cut, CancellationToken.None).Status);
        }
        private static PayloadAnswer Payload(InventoryCommitter reader, InventoryCodecProbe p, byte[] expected)
        { return reader.ReadPayload(new PayloadRequest(p.Binding, Reference(p, expected, 0), 0, expected.Length, p.Cut), CancellationToken.None); }
        private static void Healthy(PayloadAnswer answer, byte[] expected)
        {
            Assert.Equal(PayloadStatus.Bytes, answer.Status); Assert.Equal(expected.Length, answer.TotalLength);
            Assert.Equal(InventoryFormat.Sha256Hex(expected), answer.Sha256);
            Assert.Equal(expected.Length, answer.Bytes.Length);
            for (int i = 0; i < expected.Length; i++) Assert.Equal(expected[i], answer.Bytes[i]);
        }

        [Fact]
        public void LegalKeylessProducerRows_RetainPhysicalOrderAndUnknownCountAcrossPublicPages()
        {
            foreach (string id in new string[] { null, "" })
            using (var p = new InventoryCodecProbe())
            {
                // [Constraint] the legacy-compatible scalar grammar permits this closed wire shape. Public producer
                //   intake does not emit it. Actual native completion, rather than a scripted page, establishes
                //   legality.
                var producer = new ProducerRef(p.Binding.ExecutionId, id, EvidenceSourceKind.BrowserFrames, 1);
                var rows = ImmutableArray.Create(new ProducerSummary(producer, ProducerStanding.Registered, null),
                    new ProducerSummary(producer, ProducerStanding.Retired, GrantPurpose.Recovery));
                Publish(p, new InventoryDelta(rows, ImmutableArray<ItemSummary>.Empty,
                    ImmutableArray<ItemQualification>.Empty, ImmutableArray<EvidenceGap>.Empty, 0,
                    ImmutableArray<JobSummary>.Empty, null, null, ImmutableArray<CleanupDuty>.Empty));
                int physical = 0;
                p.ScanComplete(row =>
                {
                    if (row.Kind != InventoryLogRowKind.Producer) return;
                    Assert.Equal(id, row.Producer.Producer.ProducerId);
                    Assert.Equal(physical++ == 0 ? ProducerStanding.Registered : ProducerStanding.Retired, row.Producer.Standing);
                });
                Assert.Equal(2, physical);
                var reader = Reader(p, 8L << 20); var cut = p.Cut;
                EvidenceAnswer summary = reader.ReadEvidence(new ReadEvidenceRequest(p.Binding, null, EvidenceReadSelection.ForSummary(),
                    0, new SourceReadPageBudget(1, 65536), new SourceReadWorkBudget(16L << 20), null, cut), CancellationToken.None);
                EvidenceReadCursor summaryCursor = summary.Page == null ? summary.Progress == null ? null : summary.Progress.Continuation : summary.Page.Continuation;
                try { Assert.Equal(EvidenceReadStatus.Ready, summary.Status); Assert.Null(summary.Page.Summary.Counts.Producers); }
                finally { reader.ReleaseEvidenceRead(summaryCursor); }
                EvidenceReadCursor firstCursor = null, secondCursor = null;
                try
                {
                    EvidenceAnswer first = reader.ReadEvidence(new ReadEvidenceRequest(p.Binding, null, EvidenceReadSelection.ForProducers(),
                        0, new SourceReadPageBudget(1, 65536), new SourceReadWorkBudget(16L << 20), null, cut), CancellationToken.None);
                    firstCursor = first.Page == null ? first.Progress == null ? null : first.Progress.Continuation : first.Page.Continuation;
                    Assert.Equal(EvidenceReadStatus.Ready, first.Status);
                    ProducerSummary original = Assert.Single(first.Page.Producers);
                    Assert.Equal(ProducerStanding.Registered, original.Standing); Assert.Null(original.RetiredBy);
                    Assert.Equal(id, original.Producer.ProducerId); Assert.Equal(0, first.Page.FromIndex);
                    Assert.Equal(SourcePageEnd.More, first.Page.End); Assert.NotNull(firstCursor);
                    EvidenceAnswer second = reader.ReadEvidence(new ReadEvidenceRequest(p.Binding, null, EvidenceReadSelection.ForProducers(),
                        0, new SourceReadPageBudget(1, 65536), new SourceReadWorkBudget(16L << 20), firstCursor, cut), CancellationToken.None);
                    secondCursor = second.Page == null ? second.Progress == null ? null : second.Progress.Continuation : second.Page.Continuation;
                    Assert.Equal(EvidenceReadStatus.Ready, second.Status);
                    ProducerSummary later = Assert.Single(second.Page.Producers);
                    Assert.Equal(ProducerStanding.Retired, later.Standing); Assert.Equal<GrantPurpose?>(GrantPurpose.Recovery, later.RetiredBy);
                    Assert.Equal(id, later.Producer.ProducerId); Assert.Equal(1, second.Page.FromIndex);
                    Assert.Equal(first.Page.Pin.Revision, second.Page.Pin.Revision);
                    Assert.Equal(first.Page.Pin.CommittedEndOffset, second.Page.Pin.CommittedEndOffset);
                    Assert.Equal(first.Page.Pin.TailDigest, second.Page.Pin.TailDigest);
                    Assert.Equal(SourcePageEnd.Complete, second.Page.End); Assert.Null(secondCursor);
                }
                finally { try { reader.ReleaseEvidenceRead(secondCursor); } finally { reader.ReleaseEvidenceRead(firstCursor); } }
            }
        }

        [Fact]
        public void LegalKeyedProducerReplacement_RetainsOnlyTheLatestSummaryAndKnownCount()
        {
            using (var p = new InventoryCodecProbe())
            {
                var producer = new ProducerRef(p.Binding.ExecutionId, "known-producer", EvidenceSourceKind.BrowserFrames, 1);
                Publish(p, new InventoryDelta(ImmutableArray.Create(new ProducerSummary(producer, ProducerStanding.Registered, null),
                    new ProducerSummary(producer, ProducerStanding.Retired, GrantPurpose.Recovery)), ImmutableArray<ItemSummary>.Empty,
                    ImmutableArray<ItemQualification>.Empty, ImmutableArray<EvidenceGap>.Empty, 0,
                    ImmutableArray<JobSummary>.Empty, null, null, ImmutableArray<CleanupDuty>.Empty));
                int physical = 0; p.ScanComplete(row => { if (row.Kind == InventoryLogRowKind.Producer) physical++; }); Assert.Equal(2, physical);
                var reader = Reader(p, 8L << 20); var cut = p.Cut;
                EvidenceReadCursor cursor = null;
                try
                {
                    EvidenceAnswer page = reader.ReadEvidence(new ReadEvidenceRequest(p.Binding, null, EvidenceReadSelection.ForProducers(),
                        0, new SourceReadPageBudget(1, 65536), new SourceReadWorkBudget(16L << 20), null, cut), CancellationToken.None);
                    cursor = page.Page == null ? page.Progress == null ? null : page.Progress.Continuation : page.Page.Continuation;
                    Assert.Equal(EvidenceReadStatus.Ready, page.Status);
                    ProducerSummary latest = Assert.Single(page.Page.Producers);
                    Assert.Equal(ProducerStanding.Retired, latest.Standing); Assert.Equal<GrantPurpose?>(GrantPurpose.Recovery, latest.RetiredBy);
                    Assert.Equal(SourcePageEnd.Complete, page.Page.End); Assert.Null(cursor);
                }
                finally { reader.ReleaseEvidenceRead(cursor); }
                EvidenceAnswer summary = reader.ReadEvidence(new ReadEvidenceRequest(p.Binding, null, EvidenceReadSelection.ForSummary(),
                    0, new SourceReadPageBudget(1, 65536), new SourceReadWorkBudget(16L << 20), null, cut), CancellationToken.None);
                cursor = summary.Page == null ? summary.Progress == null ? null : summary.Progress.Continuation : summary.Page.Continuation;
                try { Assert.Equal(EvidenceReadStatus.Ready, summary.Status); Assert.Equal<long?>(1, summary.Page.Summary.Counts.Producers); }
                finally { reader.ReleaseEvidenceRead(cursor); }
            }
        }

        [Fact]
        public void ANewUnkeyedItem_KeepsUnknownAbsenceDistinctFromMissing_WithoutBlockingAnEstablishedPayload()
        {
            using (var p = new InventoryCodecProbe())
            {
                byte[] expected = { 8, 3, 0, 2 }; WritePayloads(p, expected);
                byte[] first = InventoryFormat.EncodeFrame(p.Binding, 1, Corpus(p, expected), InventoryFormat.GenesisDigest);
                p.Publish(new[] { first }); p.ScanComplete();
                var observed = new ObservedInventoryStore(p.Store); var reader = Reader(p, 8L << 20, observed);
                Healthy(Payload(reader, p, expected), expected); Healthy(Payload(reader, p, expected), expected);
                Assert.Equal(1, observed.FrameScanCompletes);
                EvidenceReference recorded = Reference(p, expected, 0);
                var unkeyed = new EvidenceReference(p.Binding.ExecutionId, null, 2, "unkeyed-r2", expected.Length, recorded.Sha256);
                var producer = new ProducerRef(p.Binding.ExecutionId, "capture", EvidenceSourceKind.FailureVideo, 1);
                var header = new ItemSummary(unkeyed, producer,
                    new SourceOccurrence("unkeyed", null, InventorySpecimen.Time(8), true, new ContentBinding(unkeyed.Length, unkeyed.Sha256)),
                    new ItemUseSummary(unkeyed, ItemUseSetStanding.Unknown, null, null, null), false, false);
                var delta = new InventoryDelta(ImmutableArray<ProducerSummary>.Empty, ImmutableArray.Create(header),
                    ImmutableArray<ItemQualification>.Empty, ImmutableArray<EvidenceGap>.Empty, 0,
                    ImmutableArray<JobSummary>.Empty, null, null, ImmutableArray<CleanupDuty>.Empty);
                byte[] second = InventoryFormat.EncodeFrame(p.Binding, 2, delta, InventoryFormat.FrameDigest(first));
                p.Publish(new[] { first, second }); p.ScanComplete();
                var absent = new EvidenceReference(p.Binding.ExecutionId, "not-recorded", 1, "not-recorded-r1", expected.Length, recorded.Sha256);
                var request = new PayloadRequest(p.Binding, absent, 0, expected.Length, p.Cut);
                PayloadAnswer unknown = reader.ReadPayload(request, CancellationToken.None);
                Assert.Equal(PayloadStatus.Unavailable, unknown.Status); Assert.True(unknown.Bytes.IsDefaultOrEmpty);
                Assert.Equal(RetainedDataUnavailableReason.Storage, unknown.Unavailable);
                Healthy(Payload(reader, p, expected), expected);
                EvidenceAnswer census = p.Read(EvidenceReadSelection.ForSummary());
                Assert.Equal(EvidenceReadStatus.Ready, census.Status); Assert.Null(census.Page.Summary.Counts.Items);
                p.Publish(new[] { first }); p.ScanComplete();
                PayloadAnswer knownMissing = reader.ReadPayload(request, CancellationToken.None);
                Assert.Equal(PayloadStatus.Missing, knownMissing.Status); Assert.True(knownMissing.Bytes.IsDefaultOrEmpty);
                Healthy(Payload(reader, p, expected), expected);
            }
        }

        [Fact]
        public void ConcurrentOldAliases_CannotReattachOverANewerProjection_AndOriginalPinsKeepTheirOwnFacts()
        {
            using (var p = new InventoryCodecProbe())
            using (var firstEntered = new ManualResetEventSlim())
            using (var secondEntered = new ManualResetEventSlim())
            using (var firstResume = new ManualResetEventSlim())
            using (var secondResume = new ManualResetEventSlim())
            {
                byte[] expected = { 7, 4, 1, 0 }; WritePayloads(p, expected);
                InventoryDelta original = Corpus(p, expected);
                byte[] first = InventoryFormat.EncodeFrame(p.Binding, 1, original, InventoryFormat.GenesisDigest);
                p.Publish(new[] { first }); p.ScanComplete();
                var pin = new InventoryReadPin(p.Binding, p.Head.Revision, p.Head.EndOffset, p.Head.TailDigest);
                const long perRead = 8L << 20;
                long fixedCharge = new InventoryReadMemory(new SourceReadAdmissionLimits(2, perRead,
                    perRead * 4, 1L << 20, TimeSpan.FromSeconds(30))).RetainedBytes;
                var observed = new ObservedInventoryStore(p.Store);
                var reader = new InventoryCommitter(null, null, null, null, null, null, observed, p.Clock,
                    new SourceReadAdmissionLimits(2, perRead, 2 * perRead + fixedCharge, 1L << 20, TimeSpan.FromSeconds(30)));
                Healthy(Payload(reader, p, expected), expected);
                int openings = 0; Task<PayloadAnswer> a = null, b = null; Exception primary = null;
                observed.FrameScanOpening = () =>
                {
                    int n = Interlocked.Increment(ref openings);
                    if (n == 1) { firstEntered.Set(); Assert.True(firstResume.Wait(TimeSpan.FromSeconds(10))); }
                    if (n == 2) { secondEntered.Set(); Assert.True(secondResume.Wait(TimeSpan.FromSeconds(10))); }
                };
                try
                {
                    a = Task.Run(() => Payload(reader, p, expected)); Assert.True(firstEntered.Wait(TimeSpan.FromSeconds(10)));
                    b = Task.Run(() => Payload(reader, p, expected)); Assert.True(secondEntered.Wait(TimeSpan.FromSeconds(10)));
                    firstResume.Set(); Assert.True(a.Wait(TimeSpan.FromSeconds(10))); Healthy(a.Result, expected);

                    ItemSummary item = original.Items[0];
                    var retired = new ItemSummary(item.Item, item.Producer, item.Occurrence, item.UseSummary, true, true);
                    var delta = new InventoryDelta(ImmutableArray<ProducerSummary>.Empty, ImmutableArray.Create(retired),
                        ImmutableArray<ItemQualification>.Empty, ImmutableArray<EvidenceGap>.Empty, 0,
                        ImmutableArray<JobSummary>.Empty, null, null, ImmutableArray<CleanupDuty>.Empty);
                    byte[] second = InventoryFormat.EncodeFrame(p.Binding, 2, delta, InventoryFormat.FrameDigest(first));
                    p.Publish(new[] { first, second }); p.ScanComplete();
                    PayloadAnswer current = Payload(reader, p, expected);
                    Assert.Equal(PayloadStatus.Retired, current.Status); Assert.True(current.Bytes.IsDefaultOrEmpty);
                    Assert.Equal(2, observed.RowScanBegins);
                    secondResume.Set(); Assert.True(b.Wait(TimeSpan.FromSeconds(10))); Healthy(b.Result, expected);
                    PayloadAnswer stillCurrent = Payload(reader, p, expected);
                    Assert.Equal(PayloadStatus.Retired, stillCurrent.Status); Assert.True(stillCurrent.Bytes.IsDefaultOrEmpty);
                    // [Constraint] the old last-return must not overwrite the newer slot.
                    Assert.Equal(2, observed.RowScanBegins);

                    EvidenceReadCursor cursor = null;
                    try
                    {
                        EvidenceAnswer old = reader.ReadEvidence(new ReadEvidenceRequest(p.Binding, new InventoryReadExpectation(pin, 0),
                            EvidenceReadSelection.ForItem(item.Item), 0, new SourceReadPageBudget(1, 1L << 20),
                            new SourceReadWorkBudget(16L << 20), null, p.Cut), CancellationToken.None);
                        cursor = old.Page == null ? old.Progress == null ? null : old.Progress.Continuation : old.Page.Continuation;
                        Assert.Equal(EvidenceReadStatus.Ready, old.Status); Assert.Equal(1, old.Page.Pin.Revision);
                        ItemSummary historical = Assert.Single(old.Page.Items);
                        Assert.False(historical.DeletionEstablished); Assert.False(historical.RetirementMarked);
                        Assert.Equal(2, historical.UseSummary.Count);
                    }
                    finally { reader.ReleaseEvidenceRead(cursor); }
                }
                catch (Exception e) { primary = e; throw; }
                finally
                {
                    firstResume.Set(); secondResume.Set();
                    HeldRelease.Join(TimeSpan.FromSeconds(10), primary, a, b);
                }
                Assert.Equal(PayloadStatus.Retired, Payload(reader, p, expected).Status);
            }
        }

        [Fact]
        public void PayloadProjectionExpiry_IsNotRenewedByAnInterveningHealthyHit()
        {
            using (var p = new InventoryCodecProbe())
            {
                byte[] expected = { 1, 3, 5, 7 }; WritePayloads(p, expected); Publish(p, Corpus(p, expected));
                var observed = new ObservedInventoryStore(p.Store); var reader = Reader(p, 8L << 20, observed);
                Healthy(Payload(reader, p, expected), expected); Assert.Equal(1, observed.RowScanBegins);
                p.Clock.Advance(TimeSpan.FromSeconds(20));
                Healthy(Payload(reader, p, expected), expected);
                Assert.Equal(1, observed.RowScanBegins); Assert.Equal(1, observed.FrameScanCompletes);
                p.Clock.Advance(TimeSpan.FromSeconds(11));
                Healthy(Payload(reader, p, expected), expected);
                Assert.Equal(2, observed.RowScanBegins); Assert.Equal(1, observed.FrameScanCompletes);
                Healthy(Payload(reader, p, expected), expected); Assert.Equal(2, observed.FrameScanCompletes);
            }
        }

        [Fact]
        public void IdleProjection_TransfersOrEvictsWithinOneReadOfBytes_AndBusyReleaseRestoresProgress()
        {
            using (var p = new InventoryCodecProbe())
            using (var entered = new ManualResetEventSlim())
            using (var resume = new ManualResetEventSlim())
            {
                byte[] expected = { 9, 8, 0, 7 }; WritePayloads(p, expected); Publish(p, Corpus(p, expected));
                const long perRead = 8L << 20;
                long fixedCharge = new InventoryReadMemory(new SourceReadAdmissionLimits(2, perRead,
                    perRead * 4, 1L << 20, TimeSpan.FromSeconds(30))).RetainedBytes;
                var observed = new ObservedInventoryStore(p.Store);
                var reader = new InventoryCommitter(null, null, null, null, null, null, observed, p.Clock,
                    new SourceReadAdmissionLimits(2, perRead, perRead + fixedCharge, 1L << 20, TimeSpan.FromSeconds(30)));
                Healthy(Payload(reader, p, expected), expected);
                int opened = 0; Task<PayloadAnswer> pending = null; Exception primary = null;
                observed.FrameScanOpening = () => { if (Interlocked.Increment(ref opened) == 1) { entered.Set(); Assert.True(resume.Wait(TimeSpan.FromSeconds(10))); } };
                EvidenceReadCursor pressureCursor = null;
                try
                {
                    pending = Task.Run(() => Payload(reader, p, expected));
                    Assert.True(entered.Wait(TimeSpan.FromSeconds(10)), "matching idle projection did not transfer into an admitted full read");
                    PayloadAnswer pressure = Payload(reader, p, expected);
                    Assert.Equal(PayloadStatus.Unavailable, pressure.Status); Assert.Equal(RetainedDataUnavailableReason.ReaderCapacity, pressure.Unavailable);
                    Assert.True(pressure.Bytes.IsDefaultOrEmpty);
                    EvidenceAnswer unrelated = reader.ReadEvidence(new ReadEvidenceRequest(p.Binding, null, EvidenceReadSelection.ForSummary(), 0,
                        new SourceReadPageBudget(1, 1L << 20), new SourceReadWorkBudget(16L << 20), null, p.Cut), CancellationToken.None);
                    pressureCursor = unrelated.Page == null ? unrelated.Progress == null ? null : unrelated.Progress.Continuation : unrelated.Page.Continuation;
                    Assert.Equal(EvidenceReadStatus.Unavailable, unrelated.Status); Assert.Equal(SourceReadIssue.ReaderCapacity, unrelated.Issue);
                }
                catch (Exception e) { primary = e; throw; }
                finally
                {
                    resume.Set(); reader.ReleaseEvidenceRead(pressureCursor);
                    HeldRelease.Join(TimeSpan.FromSeconds(10), primary, pending);
                }
                Healthy(pending.Result, expected); Healthy(Payload(reader, p, expected), expected);
                Assert.Equal(1, observed.RowScanBegins);
                EvidenceReadCursor cursor = null;
                try
                {
                    EvidenceAnswer summary = reader.ReadEvidence(new ReadEvidenceRequest(p.Binding, null, EvidenceReadSelection.ForSummary(), 0,
                        new SourceReadPageBudget(1, 1L << 20), new SourceReadWorkBudget(16L << 20), null, p.Cut), CancellationToken.None);
                    cursor = summary.Page == null ? summary.Progress == null ? null : summary.Progress.Continuation : summary.Page.Continuation;
                    Assert.Equal(EvidenceReadStatus.Ready, summary.Status); Assert.Equal(3, summary.Page.Summary.Counts.Items);
                }
                finally { reader.ReleaseEvidenceRead(cursor); }
                Healthy(Payload(reader, p, expected), expected);
                // [Constraint] an unrelated census, then a fresh payload census after idle eviction.
                Assert.Equal(3, observed.RowScanBegins);
            }
        }

        [Fact]
        public void OptionalProjection_DropsBeforeItCouldRefuseAnOtherwiseAdequateFullPayloadRead()
        {
            using (var p = new InventoryCodecProbe())
            {
                // [Constraint] metadata stress bypasses the real intake's generated short item ids; payload
                //   generations remain native canonical names. The small read establishes the actual projection
                //   before the full reply.
                byte[] expected = new byte[414 * 1024]; for (int i = 0; i < expected.Length; i++) expected[i] = (byte)(i * 17);
                WritePayloads(p, expected); Publish(p, Corpus(p, expected, itemIdChars: 8192, itemCount: 2)); p.ScanComplete();
                const long perRead = 1L << 20;
                var observed = new ObservedInventoryStore(p.Store);
                var reader = new InventoryCommitter(null, null, null, null, null, null, observed, p.Clock,
                    new SourceReadAdmissionLimits(2, perRead, perRead * 4, 1L << 20, TimeSpan.FromSeconds(30)));
                EvidenceReference item = Reference(p, expected, 0, 8192);
                var small = new PayloadRequest(p.Binding, item, 0, 1, p.Cut);
                PayloadAnswer first = reader.ReadPayload(small, CancellationToken.None);
                Assert.Equal(PayloadStatus.Bytes, first.Status); Assert.Equal(expected[0], Assert.Single(first.Bytes));
                PayloadAnswer warm = reader.ReadPayload(small, CancellationToken.None);
                Assert.Equal(PayloadStatus.Bytes, warm.Status); Assert.Equal(expected[0], Assert.Single(warm.Bytes));
                Assert.Equal(1, observed.RowScanBegins); Assert.Equal(1, observed.FrameScanCompletes);
                long chargedWarmAllowance = observed.LastPayloadAllowance;
                // [Constraint] independent lower bound: two distinct decoded stored ids plus the caller's
                //   separately-created requested id all remain live as raw UTF16. This excludes every carrier/other
                //   field on purpose.
                long rawTextMinimum = 2L * (item.ItemId.Length + Reference(p, expected, 0, 8192).ItemId.Length +
                    Reference(p, expected, 1, 8192).ItemId.Length);
                Assert.True(perRead - chargedWarmAllowance >= rawTextMinimum, "native allowance omitted live raw UTF16 projection/request graphs");
                Healthy(reader.ReadPayload(new PayloadRequest(p.Binding, item, 0, long.MaxValue, p.Cut), CancellationToken.None), expected);
                Assert.True(observed.LastPayloadAllowance > chargedWarmAllowance, "optional graph must be dropped before the larger native reply is admitted");
                Healthy(reader.ReadPayload(new PayloadRequest(p.Binding, item, 0, long.MaxValue, p.Cut), CancellationToken.None), expected);
                Assert.Equal(2, observed.RowScanBegins);
                Assert.InRange(observed.MaxCallerPlusNative, 1, perRead);
            }
        }

        [Fact]
        public void FrameScanner_ClosesItsActingFileBeforeEveryPartialReturn_AndRechecksTruncationOnTheNextAdvance()
        {
            using (var p = new InventoryCodecProbe())
            {
                byte[] expected = { 4, 2, 0 }; WritePayloads(p, expected); Publish(p, Corpus(p, expected));
                byte[] intact = File.ReadAllBytes(p.Log);
                IInventoryFrameScan scan = p.Store.BeginFrameScan(p.Binding, p.Head, p.Cut, CancellationToken.None);
                try
                {
                    InventoryFrameScanStep first = scan.Advance(1, p.Cut, CancellationToken.None);
                    Assert.Equal(InventoryFrameScanStatus.Scanning, first.Status); Assert.Equal(1, first.BytesExamined);
                    using (var exclusive = new FileStream(p.Log, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    { Assert.Equal(intact.Length, exclusive.Length); exclusive.SetLength(intact.Length - 1); }
                    Assert.Equal(InventoryFrameScanStatus.Corrupt, scan.Advance(long.MaxValue, p.Cut, CancellationToken.None).Status);
                }
                finally { if (scan != null) scan.Close(); File.WriteAllBytes(p.Log, intact); }
                scan = p.Store.BeginFrameScan(p.Binding, p.Head, p.Cut, CancellationToken.None); long examined = 0;
                try
                {
                    while (true)
                    {
                        InventoryFrameScanStep step = scan.Advance(65536, p.Cut, CancellationToken.None); examined += step.BytesExamined;
                        using (var exclusive = new FileStream(p.Log, FileMode.Open, FileAccess.Read, FileShare.None)) Assert.Equal(intact.Length, exclusive.Length);
                        if (step.Status == InventoryFrameScanStatus.Complete) break;
                        Assert.True(step.Status == InventoryFrameScanStatus.Frame || step.Status == InventoryFrameScanStatus.Scanning);
                        Assert.True(step.BytesExamined > 0);
                    }
                    Assert.Equal(p.Head.EndOffset, examined);
                }
                finally { if (scan != null) scan.Close(); }
                Healthy(Payload(Reader(p, 8L << 20), p, expected), expected);
            }
        }

        [Fact]
        public void ExactHeadPayloadFacts_AreReusedOnlyAfterEveryWarmCallsWholeActualPrefixCompletes()
        {
            using (var p = new InventoryCodecProbe())
            {
                byte[] expected = { 2, 4, 6, 8, 0, 255 }; WritePayloads(p, expected);
                Publish(p, Corpus(p, expected)); p.ScanComplete();
                var observed = new ObservedInventoryStore(p.Store);
                var reader = Reader(p, 8L << 20, observed);
                Healthy(Payload(reader, p, expected), expected);
                Assert.Equal(1, observed.RowScanBegins); Assert.Equal(1, observed.RowScanCompletes);
                Healthy(Payload(reader, p, expected), expected);
                Assert.Equal(1, observed.RowScanBegins);
                Assert.Equal(1, observed.FrameScanBegins); Assert.Equal(1, observed.FrameScanCompletes);

                byte[] intact = File.ReadAllBytes(p.Log); DateTime stamp = File.GetLastWriteTimeUtc(p.Log);
                byte[] damaged = (byte[])intact.Clone(); damaged[damaged.Length - 1] ^= 1;
                try
                {
                    File.WriteAllBytes(p.Log, damaged); File.SetLastWriteTimeUtc(p.Log, stamp);
                    Assert.Equal(intact.Length, new FileInfo(p.Log).Length); Assert.Equal(stamp, File.GetLastWriteTimeUtc(p.Log));
                    PayloadAnswer bad = Payload(reader, p, expected);
                    Assert.Equal(PayloadStatus.Unavailable, bad.Status); Assert.True(bad.Bytes.IsDefaultOrEmpty);
                    Assert.Equal(2, observed.FrameScanBegins); Assert.Equal(1, observed.FrameScanCompletes);
                }
                finally { File.WriteAllBytes(p.Log, intact); File.SetLastWriteTimeUtc(p.Log, stamp); }
                Healthy(Payload(reader, p, expected), expected);
            }
        }

        [Fact]
        public void WarmFullReferenceMismatch_IsMissingLikeAnIndependentColdRead_AfterWholePrefixVerification()
        {
            using (var p = new InventoryCodecProbe())
            {
                byte[] expected = { 5, 0, 4, 9 }; WritePayloads(p, expected);
                Publish(p, Corpus(p, expected)); p.ScanComplete();
                var observed = new ObservedInventoryStore(p.Store);
                var reader = Reader(p, 8L << 20, observed);
                Healthy(Payload(reader, p, expected), expected);
                EvidenceReference item = Reference(p, expected, 0);
                string different = (item.Sha256[0] == 'a' ? "b" : "a") + item.Sha256.Substring(1);
                var foreignContent = new EvidenceReference(item.ExecutionId, item.ItemId, item.InventoryRevision,
                    item.Generation, item.Length, different);
                var request = new PayloadRequest(p.Binding, foreignContent, 0, expected.Length, p.Cut);
                PayloadAnswer warm = reader.ReadPayload(request, CancellationToken.None);
                Assert.Equal(PayloadStatus.Missing, warm.Status); Assert.True(warm.Bytes.IsDefaultOrEmpty);
                Assert.Equal(1, observed.RowScanBegins); Assert.Equal(1, observed.FrameScanCompletes);
                PayloadAnswer cold = Reader(p, 8L << 20).ReadPayload(request, CancellationToken.None);
                Assert.Equal(PayloadStatus.Missing, cold.Status); Assert.True(cold.Bytes.IsDefaultOrEmpty);
                Healthy(Payload(reader, p, expected), expected);
            }
        }

        [Fact]
        public void FullPrefix_RejectsALaterWellFormedUseContradiction_AndSameMtimeDamage_ThenRestoresTheEarlyPayload()
        {
            using (var p = new InventoryCodecProbe())
            {
                byte[] expected = { 9, 1, 7, 0, 255, 3, 2 }; WritePayloads(p, expected);
                Publish(p, Corpus(p, expected)); p.ScanComplete();
                var observed = new ObservedInventoryStore(p.Store);
                var reader = Reader(p, 8L << 20, observed); Healthy(Payload(reader, p, expected), expected);
                Assert.Equal(1, observed.RowScanBegins); Assert.Equal(1, observed.RowScanCompletes);
                Assert.InRange(observed.MaxCallerPlusNative, 1, 8L << 20);
                byte[] intact = File.ReadAllBytes(p.Log); DateTime stamp = File.GetLastWriteTimeUtc(p.Log);
                byte[] broken = (byte[])intact.Clone(); broken[broken.Length - 1] ^= 1;
                File.WriteAllBytes(p.Log, broken); File.SetLastWriteTimeUtc(p.Log, stamp);
                Assert.Equal(intact.Length, new FileInfo(p.Log).Length); Assert.Equal(stamp, File.GetLastWriteTimeUtc(p.Log));
                Assert.Equal(InventoryRowScanStatus.Corrupt, p.Scan());
                PayloadAnswer corrupt = Payload(reader, p, expected);
                Assert.Equal(PayloadStatus.Unavailable, corrupt.Status); Assert.True(corrupt.Bytes.IsDefaultOrEmpty);
                File.WriteAllBytes(p.Log, intact); File.SetLastWriteTimeUtc(p.Log, stamp);
                Healthy(Payload(reader, p, expected), expected);
                Publish(p, Corpus(p, expected, badOrdinal: true));
                // [Constraint] actual native Complete establishes checksum/grammar; global child-use qualification
                //   still fails.
                p.ScanComplete(); PayloadAnswer contradiction = Payload(reader, p, expected);
                Assert.Equal(PayloadStatus.Unavailable, contradiction.Status); Assert.True(contradiction.Bytes.IsDefaultOrEmpty);
                Publish(p, Corpus(p, expected)); Healthy(Payload(reader, p, expected), expected);
            }
        }

        [Fact]
        public void StructuralPrefixStatus_PrecedesAnEarlierGlobalUseDefect_AndTheHealthyWholePrefixStillReads()
        {
            using (var p = new InventoryCodecProbe())
            {
                byte[] expected = { 3, 8, 1, 6 }; WritePayloads(p, expected);
                byte[] first = InventoryFormat.EncodeFrame(p.Binding, 1, Corpus(p, expected), InventoryFormat.GenesisDigest);
                byte[] second = InventoryFormat.EncodeFrame(p.Binding, 2, SealedWire.EmptyDelta(), InventoryFormat.FrameDigest(first));
                p.Publish(new[] { first, second }); p.ScanComplete();
                Assert.Equal(EvidenceReadStatus.Ready, p.Read(EvidenceReadSelection.ForSummary()).Status);
                byte[] badFirst = InventoryFormat.EncodeFrame(p.Binding, 1, Corpus(p, expected, badOrdinal: true), InventoryFormat.GenesisDigest);
                byte[] unknown = InventoryFormat.EncodeFrame(p.Binding, 2, SealedWire.EmptyDelta(), InventoryFormat.FrameDigest(badFirst));
                Array.Copy(BitConverter.GetBytes(InventoryFormat.Version + 1), 0, unknown, 8, 4);
                p.Publish(new[] { badFirst, unknown });
                Assert.Equal(InventoryRowScanStatus.Incompatible, p.Scan());
                EvidenceAnswer unsupported = p.Read(EvidenceReadSelection.ForSummary());
                Assert.Equal(EvidenceReadStatus.Unavailable, unsupported.Status);
                Assert.Equal(SourceReadIssue.IncompatibleFormat, unsupported.Issue); Assert.Null(unsupported.Page);
                byte[] checksum = (byte[])second.Clone(); checksum[checksum.Length - 1] ^= 1;
                p.Publish(new[] { first, checksum }); Assert.Equal(InventoryRowScanStatus.Corrupt, p.Scan());
                EvidenceAnswer corrupt = p.Read(EvidenceReadSelection.ForSummary());
                Assert.Equal(EvidenceReadStatus.Unavailable, corrupt.Status); Assert.Equal(SourceReadIssue.Corrupt, corrupt.Issue);
                p.Publish(new[] { first, second }); p.ScanComplete();
                EvidenceAnswer healthy = p.Read(EvidenceReadSelection.ForSummary());
                Assert.Equal(EvidenceReadStatus.Ready, healthy.Status); Assert.Equal(3, healthy.Page.Summary.Counts.Items);
                Healthy(Payload(Reader(p, 8L << 20), p, expected), expected);
            }
        }

        [Fact]
        public void MoreIdentityGraphsThanTheWholeAllowance_FallBackWithoutDroppingUnselectedRows_AndReleaseForTheNextRead()
        {
            using (var p = new InventoryCodecProbe())
            {
                byte[] expected = { 2, 11, 5, 13 }; WritePayloads(p, expected);
                Publish(p, Corpus(p, expected, largeProducers: 16));
                const long small = 256L << 10; long producerGraphs = 0;
                p.ScanComplete(row => { if (row.Kind == InventoryLogRowKind.Producer) producerGraphs += row.RetainedBytes; });
                Assert.True(producerGraphs > small, "the complete latest producer graphs cannot fit even without native/output overlap");
                var low = new ObservedInventoryStore(p.Store);
                var reader = Reader(p, small, low); Healthy(Payload(reader, p, expected), expected);
                int firstScans = low.RowScanBegins; Assert.True(firstScans > 1, "the actual payload caller must take the rescan fallback");
                Assert.InRange(low.MaxCallerPlusNative, 1, small);
                Healthy(Payload(reader, p, expected), expected);
                Assert.True(low.RowScanBegins > firstScans);
                var enough = new ObservedInventoryStore(p.Store);
                Healthy(Payload(Reader(p, 8L << 20, enough), p, expected), expected);
                Assert.Equal(1, enough.RowScanBegins); Assert.Equal(1, enough.RowScanCompletes);
                Assert.True(enough.MaxCallerHeld >= producerGraphs, "the actual fast scanner must receive the already retained producer graphs as caller-held charge");
                Assert.InRange(enough.MaxCallerPlusNative, 1, 8L << 20);
                EvidenceAnswer summary = p.Read(EvidenceReadSelection.ForSummary());
                Assert.Equal(EvidenceReadStatus.Ready, summary.Status); Assert.Equal(17, summary.Page.Summary.Counts.Producers);
                Assert.Equal(3, summary.Page.Summary.Counts.Items);
            }
        }
    }
}
