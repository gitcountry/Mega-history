// ◆ Owns one actual ticking capture/submission/inventory arrangement, real machine and own-process readers, its
//   one system-clock context, original execution cut and cleanup. History/authority and the unused frame source are
//   disclosed stand-ins; owned resources retire and the bounded evidence root is retained for review.
using System;
using System.Collections.Immutable;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    internal sealed class ResourceSeriesInventoryPair : IDisposable
    {
        private readonly SeriesStartClock _time = new SeriesStartClock();
        private readonly OwnedScope _scope = new OwnedScope(Guid.NewGuid().ToString("N"), OwnedScopeKind.Execution);
        private readonly ScriptedFrameStream _frames = new ScriptedFrameStream();
        private readonly LiveWriterAuthority _authority = new LiveWriterAuthority();
        private readonly PolicyTerms _terms = CaptureValues.Terms(1000000, 16, CaptureValues.Series);
        private readonly string _root;
        private readonly ExecutionBinding _binding;
        private readonly WriterGrant _grant;
        private readonly OwnedProcessesOffer _owned;
        private readonly EvidenceBytesOffer _qualifier;
        private readonly EvidenceInventoryOffer _inventory;
        private readonly RecordedMachineReadings _host;
        private readonly ICaptureControl _control;
        private readonly MonotonicCut _executionCut;
        private MonotonicCut? _retirementCut;
        private ObservationTime _sourceCutoff;
        private bool _stopped, _disposed;

        internal ResourceSeriesInventoryPair()
        {
            _root = Path.Combine(Path.GetTempPath(), "mc-rs-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
            try
            {
                _binding = new ExecutionBinding(new StorageRoot(_root), CaptureValues.ExecutionId, "activation-1");
                _grant = new WriterGrant(_binding, "holder-1", CaptureValues.Epoch, "fence-1", GrantPurpose.Live);
                Guid context = HostMachineBox.CreateClockContextSource().Acquire();
                _host = new RecordedMachineReadings(HostMachineBox.Create(new HostMachineOptions(_time, context)));
                _owned = OwnedProcessesBox.Create(new OwnedProcessesOptions(_time, null));
                _qualifier = EvidenceBytesBox.Create(new EvidenceBytesOptions(_root, _time));
                _inventory = ComposeInventory();
                Directory.CreateDirectory(Path.Combine(_root, "temporary"));
                var faultedIntake = new SeriesRegistrationIntake(_inventory.Intake, _time);
                var record = new FrozenExecutionRecord(_terms, _binding);
                _control = BrowserFramesAndResourceSamplesBox.Create(new BrowserFramesAndResourceSamplesOptions(Path.Combine(_root, "temporary"), _time), faultedIntake, _inventory.Jobs, _frames, _host, _owned.Read, record, _authority, _authority);
                _executionCut = new MonotonicCut(_time.GetTimestamp(), TimeSpan.FromSeconds(10));
            }
            catch (Exception primary)
            {
                DisposeAfter(primary);
                throw;
            }
        }

        internal int ClockFaults { get { return _time.Faults; } }
        internal int FrameStarts { get { return _frames.Starts; } }
        internal ImmutableArray<MachineSample> ProducedSamples { get { return _host.Samples; } }
        private MonotonicCut Cut() { return new MonotonicCut(_time.GetTimestamp(), TimeSpan.FromSeconds(30)); }
        private EvidenceInventoryOffer ComposeInventory()
        {
            return EvidenceInventoryBox.Create(new EvidenceInventoryOptions(_binding.Root, _time), new FrozenExecutionHistory(_binding, _terms), _authority, _qualifier.Qualification);
        }

        internal CaptureAnswer Start()
        {
            return _control.StartCapture(new StartCaptureRequest(_grant, _scope, _executionCut, Cut()), CancellationToken.None);
        }

        // [Constraint] polling observes actual storage progress under the original execution cut; it never extends
        //   that cut to manufacture more samples. The independent watchdog contains a broken test arrangement.
        internal bool AwaitRecordedSamples(int count)
        {
            var watchdog = Stopwatch.StartNew();
            while (watchdog.Elapsed < TimeSpan.FromSeconds(30) && !_executionCut.Lapsed(_time.GetElapsedTime(_executionCut.EntryTimestamp)))
            {
                SeriesAnswer answer = _inventory.Read.ReadSeries(new ReadSeriesRequest(_binding, null, 0, 32, _executionCut), CancellationToken.None);
                if (answer != null && answer.Status == SeriesReadStatus.Read && answer.Total >= count) return true;
                Thread.Sleep(10);
            }
            return false;
        }

        // [Constraint] first stop fixes the actual host-clock cutoff. All retirement re-asks share one cleanup cut,
        //   separate from but never replacing the original execution cut. No source can be reopened by cleanup.
        internal RetireCaptureAnswer Retire()
        {
            if (!_stopped)
            {
                ClockReading reading = _host.ReadClock();
                _sourceCutoff = reading == null ? null : reading.Observed;
                _control.StopCaptureSources(new StopCaptureSourcesRequest(_binding, _sourceCutoff));
                _stopped = true;
            }
            if (!_retirementCut.HasValue) _retirementCut = Cut();
            var watchdog = Stopwatch.StartNew();
            RetireCaptureAnswer answer;
            do
            {
                answer = _control.RetireCapture(new RetireCaptureRequest(_grant, _sourceCutoff, null, null, _retirementCut.Value), CancellationToken.None);
                if (answer.Status != RetireCaptureStatus.Owed) return answer;
                Thread.Sleep(10);
            } while (watchdog.Elapsed < TimeSpan.FromSeconds(30) && !_retirementCut.Value.Lapsed(_time.GetElapsedTime(_retirementCut.Value.EntryTimestamp)));
            return answer;
        }

        internal EvidenceSnapshot ReadFresh()
        {
            EvidenceAnswer answer = ComposeInventory().Read.ReadEvidence(new ReadEvidenceRequest(_binding, null, Cut()), CancellationToken.None);
            if (answer == null || answer.Status != EvidenceReadStatus.Found) throw new InvalidOperationException("the fresh inventory did not read its record");
            return answer.Snapshot;
        }
        internal ImmutableArray<MachineSample> ReadFreshSeries(SampleSeriesReference expected)
        {
            SeriesAnswer answer = ComposeInventory().Read.ReadSeries(new ReadSeriesRequest(_binding, expected, 0, 32, Cut()), CancellationToken.None);
            if (answer == null || answer.Status != SeriesReadStatus.Read || !answer.Exhausted) throw new InvalidOperationException("the fresh inventory did not read the complete pinned series");
            return answer.Samples;
        }

        internal void Run(Action<ResourceSeriesInventoryPair> assertion)
        {
            Exception primary = null;
            try { assertion(this); }
            catch (Exception failure) { primary = failure; throw; }
            finally { DisposeAfter(primary); }
        }
        private void DisposeAfter(Exception primary)
        {
            try { Dispose(); }
            catch (Exception cleanup)
            {
                if (primary != null) throw new AggregateException("resource-series Pair and cleanup both failed; root retained: " + _root, primary, cleanup);
                throw;
            }
        }
        public void Dispose()
        {
            if (_disposed) return;
            var failures = new List<Exception>();
            try
            {
                if (_control != null && Retire().Status != RetireCaptureStatus.Retired)
                    failures.Add(new InvalidOperationException("capture retirement unestablished"));
            }
            catch (Exception failure) { failures.Add(new InvalidOperationException("capture retirement threw", failure)); }
            // [Constraint] this no-media arrangement never admits qualification or process acquisition. Their
            //   independent retirements are safe even while a sampler read is owed; attempt both after any failure.
            try
            {
                if (_owned != null && _owned.Retirement.Retire(Cut(), CancellationToken.None) != AcquisitionRetirementStatus.Retired)
                    failures.Add(new InvalidOperationException("owned-process acquisition retirement unestablished"));
            }
            catch (Exception failure) { failures.Add(new InvalidOperationException("owned-process acquisition retirement threw", failure)); }
            try
            {
                if (_qualifier != null && _qualifier.Retirement.Retire(Cut(), CancellationToken.None) != QualificationRetirement.Retired)
                    failures.Add(new InvalidOperationException("qualification retirement unestablished"));
            }
            catch (Exception failure) { failures.Add(new InvalidOperationException("qualification retirement threw", failure)); }
            if (failures.Count > 0) throw new AggregateException("resource-series Pair cleanup incomplete; root retained: " + _root, failures);
            Console.WriteLine("retained resource-series Pair proof with owned resources retired: " + _root);
            _disposed = true;
        }
    }
}
