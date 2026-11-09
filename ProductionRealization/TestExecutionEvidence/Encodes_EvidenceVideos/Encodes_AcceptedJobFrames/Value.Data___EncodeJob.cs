//◆ Scope:        The ordinary immutable selected windows and exact native attempt being encoded into owned scratch.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal sealed class EncodeJob
    {
        internal EncodeJob(ExecutionBinding binding, VideoJob job, ImmutableArray<WindowFact> windows,
            ImmutableArray<MissingExtent> losses, VideoSpecification specification, CaptureTerms capture,
            string attemptId, string scratchLocator)
        { Binding = binding; Job = job; Windows = windows; Losses = losses; Specification = specification;
          Capture = capture; AttemptId = attemptId; ScratchLocator = scratchLocator; }
        internal ExecutionBinding Binding { get; }
        internal VideoJob Job { get; }
        internal ImmutableArray<WindowFact> Windows { get; }
        //◆ Meaning:
        //◆   From:       The job's retained Losses value.
        //◆   Warrants:   Each encoding resumption uses the original ProcessVideoRequest.Losses. A default belongs to
        //◆               verification, whose caller provides no loss input.
        internal ImmutableArray<MissingExtent> Losses { get; }
        internal VideoSpecification Specification { get; }
        internal CaptureTerms Capture { get; }
        internal string AttemptId { get; }
        internal string ScratchLocator { get; }
    }
}
