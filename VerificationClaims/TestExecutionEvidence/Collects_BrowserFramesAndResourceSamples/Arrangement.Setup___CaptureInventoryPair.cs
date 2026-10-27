// ◆ Composes the capture box and the real evidence inventory box (with the real byte qualifier) on one owned root for
//   the capture-to-inventory Pair, offers real JPEG frames, reads the inventory's record, and cleans up after itself.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    // [Constraint] one live arrangement per case. Real: the capture box as composed, the inventory box with its store
    //   on this root, and the byte qualifier (platform JPEG decoding) that the inventory receives; all share
    //   TimeProvider.System. Disclosed stand-ins: the frame stream (scripted offers of real JPEG bytes), the
    //   execution record's reads for both boxes (the frozen activation and terms), the authority (Valid, every write
    //   tail admitted) and the uncalled host readers (the series admits no tick). The root is this arrangement's own
    //   directory under the process TEMP. Start's lapsed cut establishes Closed resource admission and explicit
    //   Degraded(series-closed), never healthy whole-source startup. Run preserves primary/cleanup failures and
    //   available case bytes; only a successful case with actual qualifier retirement deletes its own root.
    internal sealed class CaptureInventoryPair : IDisposable
    {
        private readonly EvidenceBytesOffer _qualifier;
        private readonly IQualificationRetirement _retirement;
        private bool _retainRoot;

        internal CaptureInventoryPair(PolicyTerms terms) : this(terms, null)
        {
        }

        internal CaptureInventoryPair(PolicyTerms terms, Func<IQualificationRetirement, IQualificationRetirement> arrangeRetirement)
        {
            RootPath = Path.Combine(Path.GetTempPath(), "mega-capture-pair-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(RootPath);
                TemporaryRoot = Path.Combine(RootPath, "temporary");
                Directory.CreateDirectory(TemporaryRoot);
                Binding = new ExecutionBinding(new StorageRoot(RootPath), CaptureValues.ExecutionId, "activation-1");
                Grant = new WriterGrant(Binding, "holder-1", CaptureValues.Epoch, "fence-1", GrantPurpose.Live);
                var authority = new LiveWriterAuthority();
                _qualifier = EvidenceBytesBox.Create(new EvidenceBytesOptions(RootPath, TimeProvider.System));
                _retirement = arrangeRetirement == null ? _qualifier.Retirement : arrangeRetirement(_qualifier.Retirement);
                Inventory = EvidenceInventoryBox.Create(new EvidenceInventoryOptions(Binding.Root, TimeProvider.System), new FrozenExecutionHistory(Binding, terms), authority, _qualifier.Qualification);
                var record = new FrozenExecutionRecord(terms, Binding);
                var options = new BrowserFramesAndResourceSamplesOptions(TemporaryRoot, TimeProvider.System);
                Control = BrowserFramesAndResourceSamplesBox.Create(options, Inventory.Intake, Inventory.Jobs, Stream, new UncalledHostObservation(), new UncalledOwnedProcesses(), record, authority, authority);
            }
            catch (Exception primary)
            {
                _retainRoot = true;
                DisposeAfter(primary);
                throw;
            }
        }

        internal string RootPath { get; }
        internal string TemporaryRoot { get; }
        internal ExecutionBinding Binding { get; }
        internal WriterGrant Grant { get; }
        internal EvidenceInventoryOffer Inventory { get; }
        internal ICaptureControl Control { get; }
        internal ScriptedFrameStream Stream { get; } = new ScriptedFrameStream();

        internal CaptureAnswer Start()
        {
            return Control.StartCapture(new StartCaptureRequest(Grant, CaptureValues.Scope, CaptureValues.LapsedExecutionCut(), CaptureValues.Cut()), CancellationToken.None);
        }

        // [Constraint] offers one real JPEG sampled at `seconds`, its content varying with the time.
        internal void Offer(double seconds)
        {
            Stream.Offer(CaptureValues.At(seconds), PairImages.Jpeg((int)(seconds * 10)));
        }

        internal BoundaryAnswer Boundary(CommandReference command, BoundaryPhase phase, TriggerClass? triggerClass, double seconds, bool verification)
        {
            var request = new BoundaryRequest(Grant, command, phase, triggerClass, verification, TimeSpan.FromSeconds(30), CaptureValues.At(seconds), CaptureValues.Cut());
            return Control.RecordCommandBoundary(request, CancellationToken.None);
        }

        internal RetireCaptureAnswer Retire(TerminalSnapshot terminal, TriggerClass? terminalClass, double cutoffSeconds)
        {
            return Control.RetireCapture(new RetireCaptureRequest(Grant, CaptureValues.At(cutoffSeconds), terminal, terminalClass, CaptureValues.Cut()), CancellationToken.None);
        }

        // [Constraint] the inventory's own current record of this execution, read through its public read offer.
        internal EvidenceSnapshot Read()
        {
            EvidenceAnswer answer = Inventory.Read.ReadEvidence(new ReadEvidenceRequest(Binding, null, new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30))), CancellationToken.None);
            if (answer == null || answer.Status != EvidenceReadStatus.Found) throw new InvalidOperationException("the inventory's record was not read: " + (answer == null ? "no answer" : answer.Status.ToString()));
            return answer.Snapshot;
        }

        internal bool TemporaryFilesRemain()
        {
            return Directory.Exists(TemporaryRoot) && Directory.GetFileSystemEntries(TemporaryRoot, "*", SearchOption.AllDirectories).Length > 0;
        }

        internal void Run(Action<CaptureInventoryPair> assertion)
        {
            Exception primary = null;
            try { assertion(this); }
            catch (Exception failure) { primary = failure; throw; }
            finally { DisposeAfter(primary); }
        }

        private void DisposeAfter(Exception primary)
        {
            if (primary != null) _retainRoot = true;
            try { Dispose(); }
            catch (Exception cleanup)
            {
                _retainRoot = true;
                if (primary != null) throw new AggregateException("Pair assertion and qualification cleanup both failed", primary, cleanup);
                throw;
            }
        }

        public void Dispose()
        {
            var failures = new List<Exception>();
            try
            {
                if (Control != null && Control.StopCaptureSources(new StopCaptureSourcesRequest(Binding, null)).Status != CaptureStopStatus.Stopped)
                    failures.Add(new InvalidOperationException("media Pair sources did not stop; retained root: " + RootPath));
            }
            catch (Exception failure) { failures.Add(new InvalidOperationException("media Pair source stop threw; retained root: " + RootPath, failure)); }
            IQualificationRetirement retirement = _retirement ?? (_qualifier == null ? null : _qualifier.Retirement);
            QualificationRetirement retired = QualificationRetirement.Retired;
            try
            {
                if (retirement != null) retired = retirement.Retire(new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30)), CancellationToken.None);
            }
            catch (Exception failure)
            {
                failures.Add(new InvalidOperationException("qualification retirement threw; native duty unestablished; retained root: " + RootPath, failure));
            }
            if (retired != QualificationRetirement.Retired)
                failures.Add(new InvalidOperationException("qualification retirement " + retired + "; native retirement is not established; retained root: " + RootPath));
            if (failures.Count == 1) throw failures[0];
            if (failures.Count > 1) throw new AggregateException("media Pair cleanup incomplete; retained root: " + RootPath, failures);
            if (_retainRoot) Console.WriteLine("retained media Pair evidence location: " + RootPath);
            else if (Directory.Exists(RootPath)) Directory.Delete(RootPath, true);
        }
    }
}
