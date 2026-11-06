//◆ The ordinary immutable selected windows and exact native attempt being encoded into owned scratch.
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
        //◆ The attempt's own frozen ProcessVideoRequest.Losses, which owns their meaning, retained with the job so
        //◆  a resumption bands the same extents the first attempt was given. Default here is the verification
        //◆  route, which is handed no loss input at all.
        internal ImmutableArray<MissingExtent> Losses { get; }
        internal VideoSpecification Specification { get; }
        internal CaptureTerms Capture { get; }
        internal string AttemptId { get; }
        internal string ScratchLocator { get; }
    }
}
