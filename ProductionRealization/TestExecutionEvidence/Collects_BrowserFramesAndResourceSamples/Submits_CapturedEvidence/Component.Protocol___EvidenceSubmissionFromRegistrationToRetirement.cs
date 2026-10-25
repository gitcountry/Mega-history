// ◆ Submits windows, stills, gaps and samples to Maintains_EvidenceInventory and owns what is admitted by capture but
//   not yet established there.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence
{
    // [Constraint] Owns: owed stills, gaps and sample batches (PendingSubmissions) and the exact identities that make
    //   retries converge.
    // [Constraint] Excludes: hold or end frame protections, decide windows, or retry an uncertain UI effect (only
    //   idempotent record submissions).
    // [Constraint] Owns: Unit Submits_CapturedEvidence: its scope is exactly what capture submitted but
    //   Maintains_EvidenceInventory has not yet established.
    internal sealed class EvidenceSubmissionFromRegistrationToRetirement : IEvidenceSubmission
    {
        internal EvidenceSubmissionFromRegistrationToRetirement(IEvidenceIntake intake, IVideoJobs jobs, IWindowFrames frames, TimeProvider time) { throw new NotImplementedException(); }
        public SubmissionAnswer Register(WriterGrant grant, ProducerRef producer, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public void Begin(SubmissionScope scope) { throw new NotImplementedException(); }
        public WindowDelivery SubmitWindow(WriterGrant grant, FrameProtection window, FrameWindow decided, string triggerId, Mega.TestExecutionEvidence.Resolves_EvidenceSettings.TriggerClass triggerClass, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public SubmissionAnswer RecordGap(WriterGrant grant, ProducerRef producer, EvidenceGap gap, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public SubmissionAnswer SubmitStill(WriterGrant grant, BufferedFrame frame, CommandReference command, EvidenceObligation still, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public void QueueSamples(ImmutableArray<MachineSample> samples) { throw new NotImplementedException(); }
        public void QueueSamplingGap(ResourceSamplingGap gap) { throw new NotImplementedException(); }
        public SubmissionAnswer Flush(WriterGrant grant, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
        public ProducerRetirement RetireProducer(WriterGrant grant, ProducerRef producer, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
