// ◆ Records the sampling loop's two hand-offs, in order, and refuses every submission member the loop never calls.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    internal sealed class RecordingSubmission : IEvidenceSubmission
    {
        private readonly object _gate = new object();
        private readonly List<MachineSample> _samples = new List<MachineSample>();
        private readonly List<ResourceSamplingGap> _gaps = new List<ResourceSamplingGap>();
        private readonly List<string> _order = new List<string>();
        private int _throwAt = -1;
        private int _sampleCalls;

        internal IReadOnlyList<MachineSample> Samples { get { lock (_gate) return _samples.ToArray(); } }
        internal IReadOnlyList<ResourceSamplingGap> Gaps { get { lock (_gate) return _gaps.ToArray(); } }
        // [Constraint] "sample" or the gap cause, per hand-off, in call order.
        internal IReadOnlyList<string> Order { get { lock (_gate) return _order.ToArray(); } }

        // [Constraint] the QueueSamples hand-off number `call` (0-based) throws, as an intake fault propagated by the
        //   submission would; the sample is not recorded.
        internal void ThrowOnSamples(int call) { lock (_gate) _throwAt = call; }

        public void QueueSamples(ImmutableArray<MachineSample> samples)
        {
            lock (_gate)
            {
                if (_sampleCalls++ == _throwAt) throw new InvalidOperationException("scripted evidence intake fault");
            }
            Record(samples);
        }

        private void Record(ImmutableArray<MachineSample> samples)
        {
            lock (_gate)
            {
                foreach (MachineSample sample in samples)
                {
                    _samples.Add(sample);
                    _order.Add("sample");
                }
            }
        }

        public void QueueSamplingGap(ResourceSamplingGap gap)
        {
            lock (_gate)
            {
                _gaps.Add(gap);
                _order.Add(gap.Cause.ToString());
            }
        }

        public SubmissionAnswer Register(WriterGrant grant, ProducerRef producer, MonotonicCut cut, CancellationToken cancellation) { throw NotCalled(); }
        public void Begin(SubmissionScope scope) { throw NotCalled(); }
        public WindowDelivery SubmitWindow(WriterGrant grant, FrameProtection window, FrameWindow decided, string triggerId, TriggerClass triggerClass, MonotonicCut cut, CancellationToken cancellation) { throw NotCalled(); }
        public SubmissionAnswer RecordGap(WriterGrant grant, ProducerRef producer, EvidenceGap gap, MonotonicCut cut, CancellationToken cancellation) { throw NotCalled(); }
        public SubmissionAnswer SubmitStill(WriterGrant grant, BufferedFrame frame, CommandReference command, EvidenceObligation still, MonotonicCut cut, CancellationToken cancellation) { throw NotCalled(); }
        public SubmissionAnswer Flush(WriterGrant grant, MonotonicCut cut, CancellationToken cancellation) { throw NotCalled(); }
        public ProducerRetirement RetireProducer(WriterGrant grant, ProducerRef producer, MonotonicCut cut, CancellationToken cancellation) { throw NotCalled(); }

        private static Exception NotCalled() { return new InvalidOperationException("the sampling loop hands over samples and sampling gaps only"); }
    }
}
