//◆ Scope: Withholds one named disclosure while forwarding every other write to the real Record.
//◆ Best-known arts: targeted fault injection; real collaborator forwarding.
//◇ Minimal sufficiency: Only the named disclosure write is withheld.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime
{
    internal sealed class WithheldDisclosure : IRecordCapture, IDisposable
    {
        private readonly IRecordCapture _record;
        private readonly string _identity;
        private int _enabled;
        internal ManualResetEventSlim Withheld { get; } = new ManualResetEventSlim();

        internal WithheldDisclosure(IRecordCapture record, string identity)
        {
            _record = record;
            _identity = identity;
        }

        internal void Enable() { Volatile.Write(ref _enabled, 1); }
        public void Dispose() { Withheld.Dispose(); }

        public bool IsEvidenceEndUnestablished() { return _record.IsEvidenceEndUnestablished(); }

        public FactWriteAnswer RecordGap(GapFact gap, MonotonicCut cut, CancellationToken cancellation)
        {
            if (gap.Identity == _identity && Volatile.Read(ref _enabled) == 0)
            {
                Withheld.Set();
                return new FactWriteAnswer(FactWriteStatus.Unavailable, RecordFault.Unestablished, null);
            }
            return _record.RecordGap(gap, cut, cancellation);
        }

        public FactWriteAnswer RecordWindow(WindowFact window, MonotonicCut cut, CancellationToken cancellation)
        { return _record.RecordWindow(window, cut, cancellation); }

        public FactWriteAnswer RecordStill(StillFact still, MonotonicCut cut, CancellationToken cancellation)
        { return _record.RecordStill(still, cut, cancellation); }

        public FactWriteAnswer RecordSample(ResourceSample sample, MonotonicCut cut, CancellationToken cancellation)
        { return _record.RecordSample(sample, cut, cancellation); }

        public FactWriteAnswer RecordSessionDiagnostics(UnassignedDiagnostics diagnostics, MonotonicCut cut,
            CancellationToken cancellation)
        { return _record.RecordSessionDiagnostics(diagnostics, cut, cancellation); }

        public FactWriteAnswer CloseCapture(CaptureClosure closure, MonotonicCut cut, CancellationToken cancellation)
        { return _record.CloseCapture(closure, cut, cancellation); }
    }
}
