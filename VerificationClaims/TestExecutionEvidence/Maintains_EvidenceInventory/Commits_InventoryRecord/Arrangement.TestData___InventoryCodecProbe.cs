// ◆ Owned-file access to the actual bounded codec and logical reader; no test fold or ledger model.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] only test input bytes are retained. Each output is one real row/page, observed before the next
    //   decode. The published head is fixture input; native BeginRowScan establishes structure/hash and the actual
    //   InventoryCommitter establishes replacement/append/census laws. Neither helper supplies those conclusions.
    internal sealed class InventoryCodecProbe : IDisposable
    {
        private readonly OwnedInventoryRoot _root = new OwnedInventoryRoot();
        private readonly UndeliveredTimerClock _clock = new UndeliveredTimerClock();
        private readonly ScriptedWriteTail _tail = new ScriptedWriteTail();
        internal ExecutionBinding Binding { get; }
        internal InventoryStore Store { get; }
        internal UndeliveredTimerClock Clock { get { return _clock; } }
        internal InventoryHead Head { get; private set; }
        internal string LastTrace { get; private set; }
        internal MonotonicCut Cut { get { return new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30)); } }
        internal string Log { get { return Path.Combine(_root.Path, Binding.ExecutionId, "inventory", "log"); } }
        internal InventoryCodecProbe(string execution = "exec-1", string activation = "act-1")
        { Binding = InventorySpecimen.Binding(_root.Path, execution, activation); Store = new InventoryStore(_root.Root, _tail, _clock); }
        internal void Publish(byte[] bytes, InventoryHead head)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Log)); File.WriteAllBytes(Log, bytes);
            File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(Log), "head"), InventoryFormat.EncodeHead(Binding, head));
            Head = head;
        }
        internal void Publish(IList<byte[]> frames)
        {
            var bytes = new List<byte>(); foreach (byte[] frame in frames) bytes.AddRange(frame);
            Publish(bytes.ToArray(), frames.Count == 0 ? new InventoryHead(0, 0, InventoryFormat.GenesisDigest) :
                new InventoryHead(BitConverter.ToInt64(frames[frames.Count - 1], 12), bytes.Count,
                    InventoryFormat.FrameDigest(frames[frames.Count - 1])));
        }
        internal InventoryRowScanStatus Scan(Action<InventoryLogRow> observe = null)
        {
            MonotonicCut cut = Cut;
            IInventoryRowScan scan = Store.BeginRowScan(Binding, Head, 16L << 20, 4L << 20, cut, CancellationToken.None);
            Assert.NotNull(scan); var watch = Stopwatch.StartNew();
            LastTrace = "start";
            try
            {
                while (true)
                {
                    Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), "bounded codec scan did not join");
                    InventoryRowScanStep step = scan.Advance(16L << 20, 0, cut, CancellationToken.None);
                    Assert.NotNull(step);
                    LastTrace = LastTrace + " -> " + step.Status + ":" + step.NextInputOffset +
                        (step.Row == null ? "" : ":" + step.Row.Kind + ":" + step.Row.Index);
                    if (LastTrace.Length > 1200) LastTrace = LastTrace.Substring(LastTrace.Length - 1200);
                    if (step.Status == InventoryRowScanStatus.Row) { Assert.NotNull(step.Row); if (observe != null) observe(step.Row); }
                    else if (step.Status == InventoryRowScanStatus.Scanning) Assert.True(step.BytesExamined > 0);
                    else { Assert.Null(step.Row); return step.Status; }
                }
            }
            finally { scan.Close(); }
        }
        internal InventoryRowScanStatus ScanComplete(Action<InventoryLogRow> observe = null)
        { InventoryRowScanStatus status = Scan(observe); Assert.True(status == InventoryRowScanStatus.Complete, LastTrace); return status; }
        internal EvidenceAnswer Read(EvidenceReadSelection selection, long from = 0, InventoryReadPin pin = null)
        {
            var limits = new SourceReadAdmissionLimits(4, 16L << 20, 80L << 20, 4L << 20, TimeSpan.FromSeconds(30));
            var reader = new InventoryCommitter(null, null, null, null, null, null, Store, _clock, limits);
            MonotonicCut cut = Cut; EvidenceReadCursor cursor = null; var watch = Stopwatch.StartNew();
            try
            {
                while (true)
                {
                    Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), "bounded logical read did not join");
                    EvidenceAnswer answer = reader.ReadEvidence(new ReadEvidenceRequest(Binding,
                        new InventoryReadExpectation(pin, 0), selection, from, new SourceReadPageBudget(1, 4L << 20),
                        new SourceReadWorkBudget(16L << 20), cursor, cut), CancellationToken.None);
                    Assert.NotNull(answer);
                    if (answer.Progress != null && answer.Progress.Continuation != null) cursor = answer.Progress.Continuation;
                    if (answer.Page != null && answer.Page.Continuation != null) cursor = answer.Page.Continuation;
                    if (answer.Status != EvidenceReadStatus.Scanning) return answer;
                    Assert.NotNull(answer.Progress); Assert.NotNull(cursor);
                }
            }
            finally { if (cursor != null) reader.ReleaseEvidenceRead(cursor); }
        }
        internal SourceAnswer Open()
        {
            var limits = new SourceReadAdmissionLimits(4, 16L << 20, 80L << 20, 4L << 20, TimeSpan.FromSeconds(30));
            var reader = new InventoryCommitter(null, null, null, null, null, null, Store, _clock, limits);
            SourceReadCursor cursor = null; MonotonicCut cut = Cut; var watch = Stopwatch.StartNew();
            try
            {
                while (true)
                {
                    Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), "bounded source read did not join");
                    SourceAnswer answer = reader.OpenSource(new OpenSourceRequest(Binding, null,
                        new SourceReadWorkBudget(16L << 20), cursor, cut), CancellationToken.None);
                    Assert.NotNull(answer); if (answer.Progress != null) cursor = answer.Progress.Continuation;
                    if (answer.Status != SourceStatus.Scanning) return answer;
                    Assert.NotNull(cursor);
                }
            }
            finally { reader.ReleaseSourceRead(cursor); }
        }
        internal SourcePageAnswer Page(SealedSourceReference source, SealedSourceList list, long from = 0, long maxPayload = 4L << 20)
        {
            var limits = new SourceReadAdmissionLimits(4, 16L << 20, 80L << 20, 4L << 20, TimeSpan.FromSeconds(30));
            var reader = new InventoryCommitter(null, null, null, null, null, null, Store, _clock, limits);
            SourceReadCursor cursor = null; MonotonicCut cut = Cut; var watch = Stopwatch.StartNew();
            try
            {
                while (true)
                {
                    Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), "bounded source page did not join");
                    SourcePageAnswer answer = reader.ReadSourcePage(new ReadSourcePageRequest(source, list, from,
                        new SourceReadPageBudget(1, maxPayload), new SourceReadWorkBudget(16L << 20), cursor, cut), CancellationToken.None);
                    Assert.NotNull(answer); if (answer.Progress != null && answer.Progress.Continuation != null) cursor = answer.Progress.Continuation;
                    if (answer.Page != null && answer.Page.Continuation != null) cursor = answer.Page.Continuation;
                    if (answer.Status != SourcePageStatus.Scanning) return answer;
                    Assert.NotNull(cursor);
                }
            }
            finally { reader.ReleaseSourceRead(cursor); }
        }
        public void Dispose() { Assert.Equal(0, _tail.Held); _root.Dispose(); }
    }
}
