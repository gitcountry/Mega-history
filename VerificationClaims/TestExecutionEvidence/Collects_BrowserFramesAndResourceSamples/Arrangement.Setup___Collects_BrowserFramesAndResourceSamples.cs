// ◆ Composes Collects_BrowserFramesAndResourceSamples through its public factory over controlled neighbours and one
//   owned temporary frame root, and removes that root afterwards.
using System;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    // [Constraint] one live arrangement per case: the real buffer, failure-window rules, submission, sampling loop and
    //   capture lifecycle as the box composes them, with the frame stream, inventory, execution record, authority and
    //   host readers controlled. Start deliberately uses a lapsed execution cut, so resource admission is Closed and
    //   startup is Degraded(series-closed); no tick or host reading is admitted. The temporary root is owned under TEMP;
    //   Dispose deletes only it. A construction that fails after creating the root deletes it itself (no caller
    //   holds the arrangement to Dispose), rethrowing the primary failure unchanged or with the root's own cleanup
    //   failure, primary first.
    internal sealed class CaptureRig : IDisposable
    {
        internal CaptureRig() : this(CaptureValues.Terms())
        {
        }

        internal CaptureRig(PolicyTerms terms)
        {
            Root = Path.Combine(Path.GetTempPath(), "mega-capture-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
            try
            {
                Record = new FrozenExecutionRecord(terms);
                var authority = new LiveWriterAuthority();
                var options = new BrowserFramesAndResourceSamplesOptions(Root, TimeProvider.System);
                Control = BrowserFramesAndResourceSamplesBox.Create(options, Inventory, Inventory, Stream, new UncalledHostObservation(), new UncalledOwnedProcesses(), Record, authority, authority);
            }
            catch (Exception primary)
            {
                try
                {
                    if (Directory.Exists(Root)) Directory.Delete(Root, true);
                }
                catch (Exception cleanup)
                {
                    throw new AggregateException("capture arrangement construction and its root cleanup both failed; root: " + Root, primary, cleanup);
                }
                throw;
            }
        }

        internal string Root { get; }
        internal ICaptureControl Control { get; }
        internal ScriptedFrameStream Stream { get; } = new ScriptedFrameStream();
        internal RecordingInventory Inventory { get; } = new RecordingInventory();
        internal FrozenExecutionRecord Record { get; }

        internal CaptureAnswer Start()
        {
            return Control.StartCapture(new StartCaptureRequest(CaptureValues.Grant, CaptureValues.Scope, CaptureValues.LapsedExecutionCut(), CaptureValues.Cut()), CancellationToken.None);
        }

        internal BoundaryAnswer Boundary(CommandReference command, BoundaryPhase phase, TriggerClass? triggerClass, double seconds)
        {
            return Boundary(command, phase, triggerClass, seconds, false);
        }

        internal BoundaryAnswer Boundary(CommandReference command, BoundaryPhase phase, TriggerClass? triggerClass, double seconds, bool verification)
        {
            return Boundary(command, phase, triggerClass, CaptureValues.At(seconds), verification);
        }

        internal BoundaryAnswer Boundary(CommandReference command, BoundaryPhase phase, TriggerClass? triggerClass, ObservationTime observed, bool verification)
        {
            var request = new BoundaryRequest(CaptureValues.Grant, command, phase, triggerClass, verification, TimeSpan.FromSeconds(30), observed, CaptureValues.Cut());
            return Control.RecordCommandBoundary(request, CancellationToken.None);
        }

        internal CaptureStopAnswer Stop(double cutoffSeconds)
        {
            return Control.StopCaptureSources(new StopCaptureSourcesRequest(CaptureValues.Binding, CaptureValues.At(cutoffSeconds)));
        }

        internal RetireCaptureAnswer Retire(TerminalSnapshot terminal, TriggerClass? terminalClass, double cutoffSeconds)
        {
            return Retire(terminal, terminalClass, CaptureValues.At(cutoffSeconds));
        }

        internal RetireCaptureAnswer Retire(TerminalSnapshot terminal, TriggerClass? terminalClass, ObservationTime cutoff)
        {
            return Control.RetireCapture(new RetireCaptureRequest(CaptureValues.Grant, cutoff, terminal, terminalClass, CaptureValues.Cut()), CancellationToken.None);
        }

        // [Constraint] changes one byte of every stored frame file under this arrangement's own temporary root, so the
        //   buffer's checked read of any of them no longer matches its binding; returns how many files were changed.
        internal int CorruptStoredFrames()
        {
            int changed = 0;
            foreach (string file in Directory.GetFiles(Root, "*", SearchOption.AllDirectories))
            {
                byte[] bytes = File.ReadAllBytes(file);
                if (bytes.Length < 3) continue;
                bytes[2] = (byte)(bytes[2] ^ 0x5A);
                File.WriteAllBytes(file, bytes);
                changed++;
            }
            return changed;
        }

        // [Constraint] whether any file or directory remains under the arrangement's temporary root.
        internal bool TemporaryFilesRemain()
        {
            return Directory.Exists(Root) && Directory.GetFileSystemEntries(Root, "*", SearchOption.AllDirectories).Length > 0;
        }

        public void Dispose()
        {
            if (Directory.Exists(Root)) Directory.Delete(Root, true);
        }
    }
}
