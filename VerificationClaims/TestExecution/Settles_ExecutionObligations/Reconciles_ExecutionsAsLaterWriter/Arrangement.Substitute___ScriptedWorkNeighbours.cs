// ◆ Controlled encoding, publication, temporary-frame and owned-process neighbours for the reconciliation unit: each
//   operation answers from its scripted function and records its call; operations outside the protocol are never
//   reached.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    internal sealed class ScriptedVideoProcessing : IVideoProcessing
    {
        private readonly NeighbourCalls _calls;
        internal ScriptedVideoProcessing(NeighbourCalls calls) { _calls = calls; }
        internal Func<ProcessVideoRequest, VideoProcessingAnswer> OnProcess { get; set; }

        public VideoProcessingAnswer ProcessVideo(ProcessVideoRequest request, CancellationToken cancellation) { _calls.Add("ProcessVideo", request, cancellation); return OnProcess(request); }
    }

    internal sealed class ScriptedPublication : IReviewPublication
    {
        private readonly NeighbourCalls _calls;
        internal ScriptedPublication(NeighbourCalls calls) { _calls = calls; }
        internal Func<PublishRequest, PublicationResult> OnPublish { get; set; }

        public PublicationResult PublishReview(PublishRequest request, CancellationToken cancellation) { _calls.Add("PublishReview", request, cancellation); return OnPublish(request); }
    }

    internal sealed class ScriptedFrameCleanup : ITemporaryFrameCleanup
    {
        private readonly NeighbourCalls _calls;
        internal ScriptedFrameCleanup(NeighbourCalls calls) { _calls = calls; }
        internal Func<RemoveFramesRequest, FrameCleanupAnswer> OnRemove { get; set; }

        public FrameCleanupAnswer RemoveExecutionFrames(RemoveFramesRequest request, CancellationToken cancellation) { _calls.Add("RemoveExecutionFrames", request, cancellation); return OnRemove(request); }
    }

    internal sealed class ScriptedOwnedProcesses : IOwnedProcessControl
    {
        private readonly NeighbourCalls _calls;
        internal ScriptedOwnedProcesses(NeighbourCalls calls) { _calls = calls; }
        internal Func<RegisterRequest, RegisterResult> OnRegister { get; set; }
        internal Func<RetireOwnedRequest, RetireOwnedResult> OnRetire { get; set; }

        public RegisterResult Register(RegisterRequest request, CancellationToken cancellation) { _calls.Add("Register", request, cancellation); return OnRegister(request); }
        public RetireOwnedResult Retire(RetireOwnedRequest request, CancellationToken cancellation) { _calls.Add("Retire", request, cancellation); return OnRetire(request); }
        public LaunchResult Launch(LaunchRequest request, CancellationToken cancellation) { throw Unreached.Call("Launch"); }
        public InterveneResult Intervene(InterveneRequest request, CancellationToken cancellation) { throw Unreached.Call("Intervene"); }
        public ContainedMembersResult ObserveContainedMembers(OwnedScope scope, MonotonicCut cut, CancellationToken cancellation) { throw new InvalidOperationException("not reached by this owner's cases"); }
        public ExitPinRelease ReleaseExited(ProcessRef process, MonotonicCut cut, CancellationToken cancellation) { throw Unreached.Call("ReleaseExited"); }
    }
}
