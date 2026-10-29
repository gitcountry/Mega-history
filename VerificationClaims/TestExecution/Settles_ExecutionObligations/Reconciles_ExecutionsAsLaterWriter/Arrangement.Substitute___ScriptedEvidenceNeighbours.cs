// ◆ Controlled inventory neighbours for the reconciliation unit (intake, jobs, finalization and read): each operation
//   answers from its scripted function and records its call; operations outside the protocol are never reached.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    internal sealed class ScriptedIntake : IEvidenceIntake
    {
        private readonly NeighbourCalls _calls;
        internal ScriptedIntake(NeighbourCalls calls) { _calls = calls; }
        internal Func<RetireProducerRequest, ProducerAnswer> OnRetire { get; set; }

        public ProducerAnswer RetireProducer(RetireProducerRequest request, CancellationToken cancellation) { _calls.Add("RetireProducer", request, cancellation); return OnRetire(request); }
        public ProducerAnswer RegisterProducer(RegisterProducerRequest request, CancellationToken cancellation) { throw Unreached.Call("RegisterProducer"); }
        public AcceptAnswer AcceptCandidate(CandidateRequest request, CancellationToken cancellation) { throw Unreached.Call("AcceptCandidate"); }
        public GapAnswer RecordGap(GapRequest request, CancellationToken cancellation) { throw Unreached.Call("RecordGap"); }
        public SamplesAnswer RecordSamples(SamplesRequest request, CancellationToken cancellation) { throw Unreached.Call("RecordSamples"); }
    }

    internal sealed class ScriptedVideoJobs : IVideoJobs
    {
        private readonly NeighbourCalls _calls;
        internal ScriptedVideoJobs(NeighbourCalls calls) { _calls = calls; }
        internal Func<RetireInputsRequest, RetireInputsAnswer> OnRetireInputs { get; set; }

        public RetireInputsAnswer RetireInputs(RetireInputsRequest request, CancellationToken cancellation) { _calls.Add("RetireInputs", request, cancellation); return OnRetireInputs(request); }
        public JobAnswer AcceptVideoWork(JobRequest request, CancellationToken cancellation) { throw Unreached.Call("AcceptVideoWork"); }
        public ProgressAnswer RecordWorkProgress(ProgressRequest request, CancellationToken cancellation) { throw Unreached.Call("RecordWorkProgress"); }
    }

    internal sealed class ScriptedFinalization : IEvidenceFinalization
    {
        private readonly NeighbourCalls _calls;
        internal ScriptedFinalization(NeighbourCalls calls) { _calls = calls; }
        internal Func<HandoffRequest, HandoffAnswer> OnBind { get; set; }
        internal Func<SealRequest, SealAnswer> OnSeal { get; set; }
        internal Func<CleanupRequest, CleanupAnswer> OnCleanup { get; set; }

        public HandoffAnswer BindHandoff(HandoffRequest request, CancellationToken cancellation) { _calls.Add("BindHandoff", request, cancellation); return OnBind(request); }
        public SealAnswer SealEvidenceSource(SealRequest request, CancellationToken cancellation) { _calls.Add("SealEvidenceSource", request, cancellation); return OnSeal(request); }
        public CleanupAnswer RecordCleanup(CleanupRequest request, CancellationToken cancellation) { _calls.Add("RecordCleanup", request, cancellation); return OnCleanup(request); }
    }

    internal sealed class ScriptedInventoryRead : IEvidenceRead
    {
        private readonly NeighbourCalls _calls;
        internal ScriptedInventoryRead(NeighbourCalls calls) { _calls = calls; }
        internal Func<ReadEvidenceRequest, EvidenceAnswer> OnRead { get; set; }
        internal List<EvidenceReadCursor> Released { get; } = new List<EvidenceReadCursor>();

        public EvidenceAnswer ReadEvidence(ReadEvidenceRequest request, CancellationToken cancellation) { _calls.Add("ReadEvidence", request, cancellation); return OnRead(request); }
        public void ReleaseEvidenceRead(EvidenceReadCursor cursor) { Released.Add(cursor); }
        public SourcePageAnswer ReadSourcePage(ReadSourcePageRequest request, CancellationToken cancellation) { throw Unreached.Call("ReadSourcePage"); }
        public void ReleaseSourceRead(SourceReadCursor cursor) { throw Unreached.Call("ReleaseSourceRead"); }
        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation) { throw Unreached.Call("ReadSeries"); }
        public SourceAnswer OpenSource(OpenSourceRequest request, CancellationToken cancellation) { throw Unreached.Call("OpenSource"); }
        public PayloadAnswer ReadPayload(PayloadRequest request, CancellationToken cancellation) { throw Unreached.Call("ReadPayload"); }
    }

    internal static class Unreached
    {
        internal static Exception Call(string operation) { return new InvalidOperationException(operation + " is not part of the reconciliation protocol"); }
    }
}
