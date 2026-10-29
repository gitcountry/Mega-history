// ◆ Controlled evidence submission: gap attempts and producer retirements are recorded, a scripted number of gap
//   hand-offs fail before custody transfers. Registration/gap/Flush answer Done; the producer fence is deliberately
//   Uncertain, keeping this Unit claim before the foreign buffer's Finish. Startup cases can make a named
//   registration stale or all registrations owed; no frame, window or still payload is produced.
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

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    internal sealed class RecordingGapSubmission : IEvidenceSubmission
    {
        private readonly object _gate = new object();
        private readonly List<KeyValuePair<ProducerRef, EvidenceGap>> _gaps = new List<KeyValuePair<ProducerRef, EvidenceGap>>();
        private readonly List<ProducerRef> _registrations = new List<ProducerRef>();
        private int _throwsLeft;
        private int _flushes;
        private int _retirements;

        internal int ThrowOnRecordGap { set { lock (_gate) _throwsLeft = value; } }
        internal int Flushes { get { lock (_gate) return _flushes; } }
        internal int Retirements { get { lock (_gate) return _retirements; } }
        internal EvidenceSourceKind? StaleRegistration { get; set; }
        internal SubmissionStatus RegistrationStatus { get; set; } = SubmissionStatus.Done;
        internal ImmutableArray<ProducerRef> Registrations { get { lock (_gate) return ImmutableArray.CreateRange(_registrations); } }

        // [Constraint] every RecordGap call in order, those that threw included.
        internal ImmutableArray<KeyValuePair<ProducerRef, EvidenceGap>> Gaps { get { lock (_gate) return ImmutableArray.CreateRange(_gaps); } }

        public SubmissionAnswer Register(WriterGrant grant, ProducerRef producer, MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate) _registrations.Add(producer);
            return new SubmissionAnswer(StaleRegistration == producer.Source ? SubmissionStatus.StaleAuthority : RegistrationStatus, null, 0, 0);
        }

        public void Begin(SubmissionScope scope) { }

        public WindowDelivery SubmitWindow(WriterGrant grant, FrameProtection window, FrameWindow decided, string triggerId, EvidenceObligation video, MonotonicCut cut, CancellationToken cancellation)
        {
            throw new InvalidOperationException("no window is submitted without media");
        }

        public SubmissionAnswer SubmitStill(WriterGrant grant, BufferedFrame frame, CommandReference command, EvidenceObligation still, MonotonicCut cut, CancellationToken cancellation)
        {
            throw new InvalidOperationException("no still is submitted without media");
        }

        public SubmissionAnswer RecordGap(WriterGrant grant, ProducerRef producer, EvidenceGap gap, MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate)
            {
                _gaps.Add(new KeyValuePair<ProducerRef, EvidenceGap>(producer, gap));
                if (_throwsLeft > 0)
                {
                    _throwsLeft--;
                    throw new InvalidOperationException("the scripted gap hand-off failed");
                }
            }
            return new SubmissionAnswer(SubmissionStatus.Done, null, 0, 0);
        }

        public void QueueSamples(ImmutableArray<MachineSample> samples) { }

        public void QueueSamplingGap(ResourceSamplingGap gap) { }

        public SubmissionAnswer Flush(WriterGrant grant, MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate) _flushes++;
            return new SubmissionAnswer(SubmissionStatus.Done, null, 0, 0);
        }

        public ProducerRetirement RetireProducer(WriterGrant grant, ProducerRef producer, MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate) _retirements++;
            return new ProducerRetirement(ProducerRetirementStatus.Uncertain, 0);
        }
    }
}
