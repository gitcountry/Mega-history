// ◆ The recovery port's stable neutral process-observation identity, independent of finding time and job.
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Computes_ValueDigests;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    internal static class ProcessObservationIdentity
    {
        // [Constraint] the narrow port has already validated role, exact identity and neutral kind. Only execution
        //   ASCII case is folded; role/kind spellings and the process's UTC birth stay exact.
        internal static string Of(string executionId, ParticipantIdentity process, BoundaryObservationKind observation)
        {
            char[] folded = executionId.ToCharArray();
            for (int i = 0; i < folded.Length; i++)
                if (folded[i] >= 'A' && folded[i] <= 'Z') folded[i] = (char)(folded[i] + ('a' - 'A'));
            return ValueDigest.Of(ImmutableArray.Create(new string(folded), "process-observation", process.Role,
                process.Pid.ToString(CultureInfo.InvariantCulture), process.StartTime.UtcTicks.ToString(CultureInfo.InvariantCulture),
                observation.ToString()));
        }
    }
}
