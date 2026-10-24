// ◆ The answer of video processing's native-tail retirement.
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos
{
    public enum VideoRetirementStatus { Retired, Owed, Expired }

    // [Constraint] Acting names the exact execution-qualified job whose native call still acts when Owed; null
    //   otherwise.
    public sealed class VideoRetirement
    {
        public VideoRetirement(VideoRetirementStatus status, JobRef acting) { Status = status; Acting = acting; }
        public VideoRetirementStatus Status { get; }
        public JobRef Acting { get; }
    }
}
