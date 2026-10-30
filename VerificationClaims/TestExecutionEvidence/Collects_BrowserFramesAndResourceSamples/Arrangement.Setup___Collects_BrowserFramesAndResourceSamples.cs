// ◆ Composes Collects_BrowserFramesAndResourceSamples through its public factory over controlled neighbours and one
//   owned temporary frame root; retires its controlled work and retains available failure inputs.
using System;
using System.IO;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    // [Constraint] one live arrangement per case: the real buffer, failure-window rules, submission, sampling loop and
    //   capture lifecycle as the box composes them, with the frame stream, inventory, execution record, authority and
    //   host readers controlled. Start deliberately uses a lapsed execution cut, so resource admission is Closed and
    //   startup is Degraded(series-closed); no tick or host reading is admitted. The temporary root is owned under
    //   TEMP; Run retains available case bytes and exact locations on primary/setup/cleanup failure while stopping
    //   sources, releasing held calls and joining its admitted boundary tasks; a successful case deletes only its own
    //   root.
    internal sealed class CaptureRig : IDisposable
    {
        private readonly List<Task> _boundaries = new List<Task>();
        private bool _retainRoot, _disposed;
        internal CaptureRig() : this(CaptureValues.Terms())
        {
        }

        internal CaptureRig(PolicyTerms terms)
        {
            Root = Path.Combine(Path.GetTempPath(), "mega-capture-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(Root);
                Record = new FrozenExecutionRecord(terms);
                var authority = new LiveWriterAuthority();
                var options = new BrowserFramesAndResourceSamplesOptions(Root, TimeProvider.System);
                Control = BrowserFramesAndResourceSamplesBox.Create(options, Inventory, Inventory, Stream, new UncalledHostObservation(), new UncalledOwnedProcesses(), Record, authority, authority);
            }
            catch (Exception primary)
            {
                _retainRoot = true;
                DisposeAfter(primary);
                throw;
            }
        }

        internal string Root { get; }
        internal ICaptureControl Control { get; }
        internal ScriptedFrameStream Stream { get; } = new ScriptedFrameStream();
        internal RecordingInventory Inventory { get; } = new RecordingInventory();
        internal FrozenExecutionRecord Record { get; }
        internal void OwnBoundary(Task boundary) { _boundaries.Add(boundary); }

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

        internal void Run(Action<CaptureRig> assertion)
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
                try { PreserveAvailableInputs(); }
                catch (Exception preservation)
                {
                    if (primary != null) throw new AggregateException("capture case, cleanup and evidence preservation failed; root: " + Root, primary, cleanup, preservation);
                    throw new AggregateException("capture cleanup and evidence preservation failed; root: " + Root, cleanup, preservation);
                }
                Console.WriteLine("capture failure evidence locations: " + Root + "; first-input snapshot location: " + Root + ".retained");
                if (primary != null) throw new AggregateException("capture case and cleanup both failed", primary, cleanup);
                throw;
            }
        }

        // [Constraint] before releasing acting work on a failed case, preserve the bytes presently available. Keep
        //   both the first snapshot and final original root; never overwrite earlier failure evidence or infer bytes
        //   that were already unavailable. This is case evidence, not a donor or another product store.
        private void PreserveAvailableInputs()
        {
            if (!Directory.Exists(Root))
            {
                Console.WriteLine("input snapshot unestablished; original evidence location: " + Root);
                return;
            }
            string snapshot = Root + ".retained";
            Directory.CreateDirectory(snapshot);
            foreach (string file in Directory.GetFiles(Root, "*", SearchOption.AllDirectories))
            {
                string destination = Path.Combine(snapshot, file.Substring(Root.Length + 1));
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                if (!File.Exists(destination)) File.Copy(file, destination);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            var failures = new List<Exception>();
            if (_retainRoot) try { PreserveAvailableInputs(); } catch (Exception failure) { failures.Add(failure); }
            try
            {
                if (Control != null && Control.StopCaptureSources(new StopCaptureSourcesRequest(CaptureValues.Binding, null)).Status != CaptureStopStatus.Stopped)
                    failures.Add(new InvalidOperationException("controlled capture sources did not stop"));
            }
            catch (Exception failure) { failures.Add(failure); }
            try { Inventory.ReleaseHeldJobs(); } catch (Exception failure) { failures.Add(failure); }
            foreach (Task boundary in _boundaries)
            {
                try { if (!boundary.Wait(TimeSpan.FromSeconds(30))) failures.Add(new TimeoutException("an owned boundary call did not end")); }
                catch (Exception failure) { failures.Add(failure); }
            }
            try { Inventory.Dispose(); } catch (Exception failure) { failures.Add(failure); }
            if (failures.Count > 0)
            {
                _retainRoot = true;
                try { PreserveAvailableInputs(); } catch (Exception failure) { failures.Add(failure); }
                throw new AggregateException("capture cleanup incomplete; evidence root: " + Root, failures);
            }
            if (_retainRoot) Console.WriteLine("capture failure evidence locations: " + Root + "; first-input snapshot location: " + Root + ".retained");
            else if (Directory.Exists(Root)) Directory.Delete(Root, true);
            _disposed = true;
        }
    }
}
