//◆ Drive one actual native encode attempt through admission, verification and physical retirement.
//◆ Best-known arts: explicit state machine; owned native lifetime; finite resource admission.
//◇ Minimal sufficiency: native observations return to Worker; no record writer, catalog or memory-estimate platform.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal sealed class EncodingAttempt : IVideoProcessing, IVideoRetirement
    {
        internal EncodingAttempt(IEncoder encoder, IEncodingAdmission admission, IHostObservation observation,
            EncodeJobSlot slot, TimeProvider time)
        { throw new System.NotImplementedException(); }
        public VideoProcessingAnswer ProcessVideo(ProcessVideoRequest request, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }
        public VideoProcessingAnswer VerifyExisting(VideoVerificationRequest request, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }
        public VideoRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
        { throw new System.NotImplementedException(); }
    }
}
