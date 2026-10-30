// ◆ Bounded current-store characterization: synthetic file/codec inputs and the actual public per-frame payload loop.
using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    public sealed class InventoryCurrentCostUnitTest
    {
        private const int PayloadBytes = 128 * 1024;
        private readonly ITestOutputHelper _output;
        public InventoryCurrentCostUnitTest(ITestOutputHelper output) { _output = output; }

        // [Constraint] characterize only this named Fact in a fresh calibrated host. AppDomain allocation is
        //   cumulative churn, including fixture/oracle/measurement/harness work, not live heap or a physical cap.
        //   Process endpoints and OS high-water counters include the entire host lifetime, JIT and ordinary competing
        //   work; before/after endpoints are not a phase peak. No forced collection or quiet-machine assumption.
        //   Native IO counts are unobserved. Public calls and returned bytes are directly counted. Synthetic bytes
        //   bypass JPEG/intake/ER/pure readiness, with scripted write authority; actual Store payload/frame/streamed
        //   seal and public reads are real. The whole job-like sequence runs before seal, matching the encoder's
        //   whole-frame request pattern; its decoder/extra copy/retained encoder graphs are not measured here.
        [Fact]
        public void CurrentOwnedCorpus_CharacterizesWholePerFrameReads_WithBoundedScalingAndExactOracles()
        {
            AppDomain.MonitoringIsEnabled = true;
            var overall = Stopwatch.StartNew();
            // [Constraint] this is the separately bounded target-only course. The preserved earlier characterization
            //   used the cubic whole-course predictor for 8/16/32/128/512; its skipped 512 remains unproved.
            RunCorpus(512, overall);
            _output.WriteLine("EI_COST completeCases=1; targetOnlyFrames=512; totalWallTicks={0}; stopwatchFrequency={1}; overallBudgetSeconds=90; directSubjectBudgetSeconds=30; directSubjectAllocationBudget=1073741824; nativeIOCounts=unobserved; realER=false; realJPEG=false; shippingProfile=false",
                overall.ElapsedTicks, Stopwatch.Frequency);
        }

        [Fact]
        public void CurrentOwnedCorpus32_CharacterizesWholePerFrameReads_WithExactOracles()
        {
            AppDomain.MonitoringIsEnabled = true;
            var overall = Stopwatch.StartNew();
            RunCorpus(32, overall);
            _output.WriteLine("EI_COST completeCases=1; targetOnlyFrames=32; totalWallTicks={0}; stopwatchFrequency={1}; overallBudgetSeconds=90; directSubjectBudgetSeconds=30; directSubjectAllocationBudget=1073741824; nativeIOCounts=unobserved; realER=false; realJPEG=false; shippingProfile=false",
                overall.ElapsedTicks, Stopwatch.Frequency);
        }

        [Fact]
        public void CurrentOwnedCorpus128_CharacterizesWholePerFrameReads_WithExactOracles()
        {
            AppDomain.MonitoringIsEnabled = true;
            var overall = Stopwatch.StartNew();
            RunCorpus(128, overall);
            _output.WriteLine("EI_COST completeCases=1; targetOnlyFrames=128; totalWallTicks={0}; stopwatchFrequency={1}; overallBudgetSeconds=90; directSubjectBudgetSeconds=30; directSubjectAllocationBudget=1073741824; nativeIOCounts=unobserved; realER=false; realJPEG=false; shippingProfile=false",
                overall.ElapsedTicks, Stopwatch.Frequency);
        }

        private void RunCorpus(int frames, Stopwatch overall)
        {
            using (var root = new OwnedInventoryRoot())
            {
                var clock = TimeProvider.System; var tail = new ScriptedWriteTail();
                var store = new InventoryStore(root.Root, tail, clock);
                ExecutionBinding binding = InventorySpecimen.Binding(root.Path);
                var grant = new WriterGrant(binding, "cost-holder", 1, "cost-fence", GrantPurpose.Live);
                var producer = new ProducerRef(binding.ExecutionId, "capture", EvidenceSourceKind.FailureVideo, 1);
                var headers = new ItemSummary[frames];
                var head = new InventoryHead(0, 0, InventoryFormat.GenesisDigest);
                MonotonicCut writeCut = Cut(clock);
                Sample before = Sample.Now(); long writeSubjectTicks = 0, writeSubjectAllocated = 0;
                for (int i = 0; i < frames; i++)
                {
                    byte[] bytes = new byte[PayloadBytes]; for (int at = 0; at < bytes.Length; at++) bytes[at] = ExpectedByte(i, at);
                    string digest = InventoryFormat.Sha256Hex(bytes), id = "frame-" + i.ToString("D4", System.Globalization.CultureInfo.InvariantCulture);
                    var item = new EvidenceReference(binding.ExecutionId, id, head.Revision + 1, id + "-r1", bytes.Length, digest);
                    var occurrence = new SourceOccurrence(id, null, InventorySpecimen.Time(i + 1), true, new ContentBinding(bytes.Length, digest));
                    headers[i] = new ItemSummary(item, producer, occurrence, new ItemUseSummary(item, ItemUseSetStanding.Present, 1, false, true), false, false);
                    var delta = new InventoryDelta(i == 0 ? ImmutableArray.Create(new ProducerSummary(producer, ProducerStanding.Registered, null)) : ImmutableArray<ProducerSummary>.Empty,
                        ImmutableArray.Create(headers[i]), ImmutableArray.Create(new ItemQualification(id, CandidateKind.Jpeg, "declared-cost-rule")),
                        ImmutableArray<EvidenceGap>.Empty, 0, ImmutableArray<JobSummary>.Empty, null, null, ImmutableArray<CleanupDuty>.Empty, null,
                        ImmutableArray.Create(new InventoryUseAppend(item, 0, Use(i))), null);
                    ImmutableArray<byte> request = ImmutableArray.Create(bytes);
                    long alloc = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize, began = Stopwatch.GetTimestamp();
                    StoreOutcome payload = store.WritePayload(grant, binding, item.Generation, request, writeCut, CancellationToken.None);
                    byte[] frame = InventoryFormat.EncodeFrame(binding, head.Revision + 1, delta, head.TailDigest);
                    InventoryCommit accepted = store.Commit(grant, binding, head, frame, writeCut, CancellationToken.None);
                    writeSubjectTicks += Stopwatch.GetTimestamp() - began; writeSubjectAllocated += AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize - alloc;
                    Assert.Equal(StoreOutcomeStatus.Committed, payload.Status); Assert.Equal(InventoryCommitStatus.Committed, accepted.Status); head = accepted.Head;
                }
                string log = Path.Combine(root.Path, binding.ExecutionId, "inventory", "log");
                Report(frames, "native-writes", before, -1, (long)frames * PayloadBytes, new FileInfo(log).Length, writeSubjectTicks, writeSubjectAllocated);

                // [Constraint] experimental admission: one slot, 8 MiB operation plus 768 bytes of current fixed owner
                //   accounting (256+512*MaxReads) in total, and 1 MiB decoded/output allowance. Actual typed rows are
                //   small and each returned 128 KiB payload plus native/hash/basis state fits here. The fixture's
                //   bounded expected-header array is caller input, not owner state or a product cache.
                var limits = new SourceReadAdmissionLimits(1, 8L << 20, (8L << 20) + 768, 1L << 20, TimeSpan.FromSeconds(30));
                var reader = new InventoryCommitter(null, null, null, null, null, null, new InventoryStore(root.Root, tail, clock), clock, limits);
                before = Sample.Now(); int publicCalls = 0;
                if (frames == 8)
                {
                    Assert.Throws<ArgumentException>(() => new InventoryCommitter(null, null, null, null, null, null, store, clock,
                        new SourceReadAdmissionLimits(1, 8L << 20, 8L << 20, 1L << 20, TimeSpan.FromSeconds(30))));
                }
                EvidenceAnswer summary = Read(reader, binding, EvidenceReadSelection.ForSummary(), Cut(clock), ref publicCalls);
                Assert.Equal(frames, summary.Page.Summary.Counts.Items); Assert.Equal(1, summary.Page.Summary.Counts.Producers);
                foreach (int i in new[] { 0, frames - 1 })
                {
                    ItemSummary selected = Assert.Single(Read(reader, binding, EvidenceReadSelection.ForItem(headers[i].Item), Cut(clock), ref publicCalls).Page.Items);
                    Assert.Equal(InventoryFieldView.Of(headers[i]), InventoryFieldView.Of(selected));
                }
                Report(frames, "selected-metadata", before, publicCalls, 0, new FileInfo(log).Length);

                before = Sample.Now(); long subjectTicks = 0, subjectAllocated = 0, returned = 0, oracleTicks = 0;
                long loopBegan = Stopwatch.GetTimestamp(); MonotonicCut originalJobCut = Cut(clock);
                for (int i = 0; i < frames; i++)
                {
                    // [Constraint] stop at the owning call boundary, with no live output or cursor. An incomplete
                    //   target is a failed measurement, not a performance pass or a request for forced process cleanup.
                    if (subjectTicks > 30L * Stopwatch.Frequency || subjectAllocated > 1L << 30 || overall.Elapsed.TotalSeconds > 90)
                    {
                        Report(frames, "live-whole-job-payload-loop-INCOMPLETE", before, i, returned, new FileInfo(log).Length, subjectTicks, subjectAllocated);
                        _output.WriteLine("EI_COST targetComplete=false; completedReads={0}; intendedReads={1}; measuredOracleTicks={2}; measuredLoopTicks={3}; directBudgetSeconds=30; directAllocationBudget=1073741824; overallBudgetSeconds=90",
                            i, frames, oracleTicks, Stopwatch.GetTimestamp() - loopBegan);
                        Assert.True(false, "The bounded target course exceeded its recorded experiment budget before completing all reads.");
                    }
                    var request = new PayloadRequest(binding, headers[i].Item, 0, headers[i].Item.Length, originalJobCut);
                    long alloc = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize, began = Stopwatch.GetTimestamp();
                    PayloadAnswer answer = reader.ReadPayload(request, CancellationToken.None);
                    subjectTicks += Stopwatch.GetTimestamp() - began; subjectAllocated += AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize - alloc;
                    long oracleBegan = Stopwatch.GetTimestamp();
                    Assert.Equal(PayloadStatus.Bytes, answer.Status); Assert.Equal(headers[i].Item.Sha256, answer.Sha256); Assert.Equal(PayloadBytes, answer.TotalLength); Assert.Equal(PayloadBytes, answer.Bytes.Length);
                    for (int at = 0; at < answer.Bytes.Length; at++) Assert.Equal(ExpectedByte(i, at), answer.Bytes[at]);
                    returned += answer.Bytes.Length; answer = null;
                    oracleTicks += Stopwatch.GetTimestamp() - oracleBegan;
                }
                Assert.Equal((long)frames * PayloadBytes, returned); Assert.Equal(0, tail.Held);
                Report(frames, "live-whole-job-payload-loop", before, frames, returned, new FileInfo(log).Length, subjectTicks, subjectAllocated);
                long loopTicks = Stopwatch.GetTimestamp() - loopBegan;
                _output.WriteLine("EI_COST targetComplete=true; completedReads={0}; measuredOracleTicks={1}; measuredLoopTicks={2}; measuredUnattributedLoopTicks={3}; residualIsNotAdjustedSubject=true",
                    frames, oracleTicks, loopTicks, loopTicks - subjectTicks - oracleTicks);
                Assert.True(subjectTicks <= 30L * Stopwatch.Frequency, "Completed target exceeded the30second direct subject experiment budget.");
                Assert.True(subjectAllocated <= 1L << 30, "Completed target exceeded the1GiB cumulative direct subject allocation experiment budget.");

                before = Sample.Now(); MonotonicCut sealCut = Cut(clock);
                var retirement = new InventoryDelta(ImmutableArray.Create(new ProducerSummary(producer, ProducerStanding.Retired, GrantPurpose.Live)),
                    ImmutableArray<ItemSummary>.Empty, ImmutableArray<ItemQualification>.Empty, ImmutableArray<EvidenceGap>.Empty, 0,
                    ImmutableArray<JobSummary>.Empty, null, null, ImmutableArray<CleanupDuty>.Empty);
                InventoryCommit retired = store.Commit(grant, binding, head, InventoryFormat.EncodeFrame(binding, head.Revision + 1, retirement, head.TailDigest), sealCut, CancellationToken.None);
                Assert.Equal(InventoryCommitStatus.Committed, retired.Status); head = retired.Head;
                var handoff = new Handoff("terminal", 0, head.Revision + 1, grant.Epoch);
                InventoryCommit bound = store.Commit(grant, binding, head, InventoryFormat.EncodeFrame(binding, head.Revision + 1,
                    SealedWire.EmptyDelta(handoff, new InventoryHandoffBasis(handoff, head, true)), head.TailDigest), sealCut, CancellationToken.None);
                Assert.Equal(InventoryCommitStatus.Committed, bound.Status); head = bound.Head;
                InventoryCommitStatus? failure;
                IInventorySealWrite writer = store.BeginSeal(grant, binding, head, 0, InventorySealMemory.Control(binding), sealCut, CancellationToken.None, out failure);
                try
                {
                    Assert.NotNull(writer); Assert.Null(failure);
                    Append(writer, InventoryFormat.EncodeSealDeltaBeforeSource()); Assert.Equal(InventoryCommitStatus.Committed, writer.BeginSource());
                    Append(writer, InventoryFormat.EncodeSourceCount(frames));
                    for (int i = 0; i < frames; i++)
                    {
                        var entry = new ManifestEntry(headers[i].Item, producer, headers[i].Occurrence, headers[i].UseSummary, SealedPayload.Present, false);
                        Append(writer, InventoryFormat.EncodeEntryPrefix(entry, 1)); Append(writer, InventoryFormat.EncodeEntryUse(0, Use(i))); Append(writer, InventoryFormat.EncodeEntryEnd(entry));
                    }
                    Append(writer, InventoryFormat.EncodeSourceCount(0)); Append(writer, InventoryFormat.EncodeSourceCount(0));
                    var execution = SealedWire.WireExecution(binding);
                    Append(writer, InventoryFormat.EncodeSourcePolicy(execution.Summary.Activation.Policy, null, Completeness.Incomplete));
                    Append(writer, InventoryFormat.EncodeSourceCount(0)); Append(writer, InventoryFormat.EncodePinnedExecution(execution));
                    Assert.Equal(InventoryCommitStatus.Committed, writer.EndSource());
                    InventoryCommit sealedResult = writer.Complete(); Assert.Equal(InventoryCommitStatus.Committed, sealedResult.Status); head = sealedResult.Head;
                }
                finally { if (writer != null) writer.Close(); }
                Report(frames, "native-streamed-seal", before, -1, 0, new FileInfo(log).Length);

                before = Sample.Now();
                SourceAnswer source = SealedWire.Open(reader, binding, Cut(clock)); Assert.Equal(SourceStatus.Opened, source.Status); Assert.Equal(frames, source.Manifest.Counts.Entries);
                Assert.Equal(head.Revision, source.Manifest.Reference.InventoryRevision); Assert.Equal(binding.Root.Identity, source.Manifest.Reference.Binding.Root.Identity);
                foreach (int i in new[] { 0, frames - 1 })
                {
                    SourcePageAnswer page = Page(reader, source.Manifest.Reference, i, Cut(clock));
                    ManifestEntry entry = Assert.Single(page.Page.Entries); Assert.Equal(InventoryFieldView.Of(headers[i].Item), InventoryFieldView.Of(entry.Item));
                    Assert.Equal(1, entry.UseSummary.Count); Assert.Equal(SealedPayload.Present, entry.Payload);
                    Assert.Equal(i == 0 ? SourcePageEnd.More : SourcePageEnd.Complete, page.Page.End);
                    if (i == 0) Assert.NotNull(page.Page.Continuation); else Assert.Null(page.Page.Continuation);
                }
                // [Constraint] the last page was admitted with maxReads 1 after the earlier More cursor's explicit
                //   Release.
                Assert.Equal(0, tail.Held); Report(frames, "sealed-metadata", before, -1, 0, new FileInfo(log).Length);

                before = Sample.Now();
                foreach (int i in new[] { 0, frames - 1 }) CheckPayload(reader.ReadPayload(new PayloadRequest(binding, headers[i].Item, 0, PayloadBytes, Cut(clock)), CancellationToken.None), headers[i].Item, i);
                if (frames == 8)
                {
                    // [Constraint] establish the actual full-prefix fault after a healthy selected source, then restore
                    //   exact bytes before the measured job loop. No accepted descriptor/pin alone bypasses integrity.
                    byte[] intact = File.ReadAllBytes(log), damaged = (byte[])intact.Clone(); damaged[damaged.Length - 1] ^= 1;
                    try
                    {
                        File.WriteAllBytes(log, damaged);
                        EvidenceAnswer unread = reader.ReadEvidence(new ReadEvidenceRequest(binding, null,
                            EvidenceReadSelection.ForItem(headers[0].Item), 0, new SourceReadPageBudget(1, 1L << 20),
                            new SourceReadWorkBudget(16L << 20), null, Cut(clock)), CancellationToken.None);
                        try { Assert.Equal(EvidenceReadStatus.Unavailable, unread.Status); Assert.Equal(SourceReadIssue.Corrupt, unread.Issue); Assert.Null(unread.Page); }
                        finally { reader.ReleaseEvidenceRead(unread.Progress == null ? null : unread.Progress.Continuation); }
                        PayloadAnswer bad = reader.ReadPayload(new PayloadRequest(binding, headers[0].Item, 0, PayloadBytes, Cut(clock)), CancellationToken.None);
                        Assert.Equal(PayloadStatus.Unavailable, bad.Status); Assert.Equal(RetainedDataUnavailableReason.Storage, bad.Unavailable); Assert.True(bad.Bytes.IsDefaultOrEmpty);
                    }
                    finally { File.WriteAllBytes(log, intact); }
                    CheckPayload(reader.ReadPayload(new PayloadRequest(binding, headers[0].Item, 0, PayloadBytes, Cut(clock)), CancellationToken.None), headers[0].Item, 0);
                }
                Report(frames, "sealed-payload-controls", before, frames == 8 ? 5 : 2, (long)(frames == 8 ? 3 : 2) * PayloadBytes, new FileInfo(log).Length);
                Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(log), "*.seal-*.tmp"));
                _output.WriteLine("EI_COST caseFrames={0}; complete=true; payloadPerFrame={1}; usesPerFrame=1; windowsEvery128Frames=true; logRevision={2}; maxReads=1; statePerRead=8388608; stateTotal=8389376; ownerFixedCharge=768; decodedRow=1048576; leaseSeconds=30; originalPhaseCutSeconds=60; nativeIOCounts=unobserved; qualification=declared-store-input; history=declared-wire; authority=scripted-tail; encoderAndDecodeMemory=false",
                    frames, PayloadBytes, head.Revision);
            }
        }

        private static byte ExpectedByte(int frame, int at) { return (byte)(frame * 17 + at * 31); }
        private static void CheckPayload(PayloadAnswer answer, EvidenceReference item, int frame)
        {
            Assert.Equal(PayloadStatus.Bytes, answer.Status); Assert.Equal(item.Sha256, answer.Sha256); Assert.Equal(PayloadBytes, answer.TotalLength); Assert.Equal(PayloadBytes, answer.Bytes.Length);
            for (int at = 0; at < answer.Bytes.Length; at++) Assert.Equal(ExpectedByte(frame, at), answer.Bytes[at]);
        }
        private static ItemUse Use(int frame)
        { return new ItemUse(ItemRole.VideoInput, EvidenceRequirement.Required, null, "window-" + (frame / 128).ToString(System.Globalization.CultureInfo.InvariantCulture), TriggerClass.BlockingFailure); }
        private static MonotonicCut Cut(TimeProvider clock) { return new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(60)); }
        private static void Append(IInventorySealWrite writer, byte[] bytes) { Assert.Equal(InventoryCommitStatus.Committed, writer.Append(bytes)); }
        private static EvidenceAnswer Read(InventoryCommitter reader, ExecutionBinding binding, EvidenceReadSelection selection, MonotonicCut cut, ref int calls)
        {
            EvidenceReadCursor cursor = null; long pass = -1, offset = -1;
            try
            {
                while (true)
                {
                    calls++; EvidenceAnswer answer = reader.ReadEvidence(new ReadEvidenceRequest(binding, null, selection, 0,
                        new SourceReadPageBudget(1, 1L << 20), new SourceReadWorkBudget(16L << 20), cursor, cut), CancellationToken.None);
                    if (answer.Progress != null) cursor = answer.Progress.Continuation; if (answer.Page != null && answer.Page.Continuation != null) cursor = answer.Page.Continuation;
                    if (answer.Status != EvidenceReadStatus.Scanning) { Assert.Equal(EvidenceReadStatus.Ready, answer.Status); return answer; }
                    Assert.NotNull(cursor); Assert.True(answer.Progress.CompletedPasses > pass || answer.Progress.CompletedPasses == pass && answer.Progress.NextInputOffset > offset);
                    pass = answer.Progress.CompletedPasses; offset = answer.Progress.NextInputOffset;
                }
            }
            finally { reader.ReleaseEvidenceRead(cursor); }
        }
        private static SourcePageAnswer Page(InventoryCommitter reader, SealedSourceReference source, long from, MonotonicCut cut)
        {
            SourceReadCursor cursor = null;
            try
            {
                while (true)
                {
                    SourcePageAnswer answer = reader.ReadSourcePage(new ReadSourcePageRequest(source, SealedSourceList.Entries, from,
                        new SourceReadPageBudget(1, 1L << 20), new SourceReadWorkBudget(16L << 20), cursor, cut), CancellationToken.None);
                    if (answer.Progress != null) cursor = answer.Progress.Continuation; if (answer.Page != null && answer.Page.Continuation != null) cursor = answer.Page.Continuation;
                    if (answer.Status != SourcePageStatus.Scanning) { Assert.Equal(SourcePageStatus.Page, answer.Status); return answer; }
                    Assert.NotNull(cursor);
                }
            }
            finally { reader.ReleaseSourceRead(cursor); }
        }
        private sealed class Sample
        {
            internal long Tick, Allocated, CpuTicks, Private, Working, PeakWorking, PeakPagefile, ProcessStartUtcTicks;
            internal int Gen0, Gen1, Gen2, ProcessId;
            internal static Sample Now()
            {
                using (Process p = Process.GetCurrentProcess())
                {
                    p.Refresh(); return new Sample { Tick = Stopwatch.GetTimestamp(), Allocated = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize,
                        CpuTicks = p.TotalProcessorTime.Ticks, Private = p.PrivateMemorySize64, Working = p.WorkingSet64,
                        PeakWorking = p.PeakWorkingSet64, PeakPagefile = p.PeakPagedMemorySize64,
                        ProcessId = p.Id, ProcessStartUtcTicks = p.StartTime.ToUniversalTime().Ticks,
                        Gen0 = GC.CollectionCount(0), Gen1 = GC.CollectionCount(1), Gen2 = GC.CollectionCount(2) };
                }
            }
        }
        private void Report(int frames, string stage, Sample before, int publicCalls, long payloadBytes, long logBytes, long subjectTicks = -1, long subjectAllocated = -1)
        {
            Sample after = Sample.Now(); Assert.True(after.Allocated >= before.Allocated);
            _output.WriteLine("EI_COST caseFrames={0}; stage={1}; is64Bit={2}; wallTicks={3}; frequency={4}; cpuTicks100ns={5}; allocatedDomainDelta={6}; directSubjectTicks={7}; directSubjectDomainAllocated={8}; privateBefore={9}; privateAfter={10}; workingBefore={11}; workingAfter={12}; hostLifetimePeakWorkingAfter={13}; hostLifetimePeakPagefileAfter={14}; gen0Delta={15}; gen1Delta={16}; gen2Delta={17}; observedPublicReadCalls={18}; phasePayloadBytes={19}; committedLogBytes={20}; ownProcessId={21}; ownProcessStartUtcTicks={22}; negativeMetricMeansUnobserved=true; nativeIOCounts=unobserved; endpointsAreNotPhasePeak=true; sharedMachine=true",
                frames, stage, Environment.Is64BitProcess, after.Tick - before.Tick, Stopwatch.Frequency, after.CpuTicks - before.CpuTicks, after.Allocated - before.Allocated,
                subjectTicks, subjectAllocated, before.Private, after.Private, before.Working, after.Working, after.PeakWorking, after.PeakPagefile,
                after.Gen0 - before.Gen0, after.Gen1 - before.Gen1, after.Gen2 - before.Gen2, publicCalls, payloadBytes, logBytes, after.ProcessId, after.ProcessStartUtcTicks);
        }
    }
}
