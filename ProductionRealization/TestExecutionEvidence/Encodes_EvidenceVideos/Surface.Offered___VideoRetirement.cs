// ◆ Retirement of video processing's native encode tail, offered only to the process root that composed this box.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos
{
    public interface IVideoRetirement
    {
        // [Constraint] from the first call no new encode session starts (ProcessVideo then answers Busy and the job
        //   stays Pending, EncoderBusy). Retired only after every native call the encoder admitted returned and its
        //   context was torn down on the encoder's own thread; Owed, naming the acting job, while one still acts (its
        //   caller already had a bounded Unfinished); Expired when the cut lapsed before either could be established. A
        //   later call answers Retired once that call returned and its context was torn down (Owed then Retired is the
        //   healthy progression); an Owed answer is never upgraded without that; repeated calls are safe. The job's
        //   scratch cleanup stays a separate owed duty. Whether a Media Foundation call can stay stuck permanently is
        //   an owed real-provider observation, not a promise.
        VideoRetirement Retire(MonotonicCut cut, CancellationToken cancellation);
    }
}
