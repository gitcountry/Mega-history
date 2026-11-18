//◆ Scope: Withholds one named disclosure or holds its enabled forwarding; other writes reach the real Record.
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
        private int _holdNextEnabledWrite;
        private int _forwardingEntered;
        private int _forwardingReleased;
        private TimeSpan _forwardingBound;
        internal ManualResetEventSlim Withheld { get; } = new ManualResetEventSlim();

        internal WithheldDisclosure(IRecordCapture record, string identity)
        {
            _record = record;
            _identity = identity;
        }

        internal void Enable() { Volatile.Write(ref _enabled, 1); }
        internal bool ForwardingEntered { get { return Volatile.Read(ref _forwardingEntered) != 0; } }
        internal void HoldNextEnabledWrite(TimeSpan bound)
        {
            _forwardingBound = bound;
            Volatile.Write(ref _holdNextEnabledWrite, 1);
        }
        internal void ReleaseForwarding() { Volatile.Write(ref _forwardingReleased, 1); }
        public void Dispose() { Withheld.Dispose(); }

        public bool IsEvidenceEndUnestablished() { return _record.IsEvidenceEndUnestablished(); }

        public FactWriteAnswer RecordGap(GapFact gap, MonotonicCut cut, CancellationToken cancellation)
        {
            if (gap.Identity == _identity && Volatile.Read(ref _enabled) == 0)
            {
                Withheld.Set();
                return new FactWriteAnswer(FactWriteStatus.Unavailable, RecordFault.Unestablished, null);
            }
            if (gap.Identity == _identity && Interlocked.Exchange(ref _holdNextEnabledWrite, 0) != 0)
            {
                Volatile.Write(ref _forwardingEntered, 1);
                if (!SpinWait.SpinUntil(() => Volatile.Read(ref _forwardingReleased) != 0, _forwardingBound))
                    throw new TimeoutException("the enabled gap forwarding hold was not released");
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
