// ◆ The names an encoding attempt derives: its job's one scratch locator and a fresh attempt id.
using System;
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal static class AttemptNames
    {
        // [Constraint] the job's one scratch file: "<scratch root>\<ValueDigest of (encoder-scratch, ExecutionId,
        //   JobId)>.mp4", so every later attempt for the same execution and job reconstructs the same locator, and no
        //   id text can leave the scratch root (the file name is lowercase hex). Null for a missing root or ids.
        internal static string ScratchLocator(string scratchRoot, JobRef job)
        {
            if (string.IsNullOrEmpty(scratchRoot) || job == null || job.ExecutionId == null || job.JobId == null) return null;
            string name = ValueDigest.Of(ImmutableArray.Create("encoder-scratch", job.ExecutionId, job.JobId));
            char last = scratchRoot[scratchRoot.Length - 1];
            return last == '\\' || last == '/' ? scratchRoot + name + ".mp4" : scratchRoot + "\\" + name + ".mp4";
        }

        // [Constraint] a fresh AttemptId: the ValueDigest of the job's exact JobRef, the opening process's identity
        //   (ProcessId, ProcessStart ticks), the opening's receipt tick and this encoder instance's attempt ordinal, so
        //   two openings never share one.
        internal static string AttemptId(JobRef job, int processId, DateTimeOffset processStart, long openedTick, long ordinal)
        {
            return ValueDigest.Of(ImmutableArray.Create("encoding-attempt", job.ExecutionId, job.JobId, job.TriggerId, job.AcceptedRevision.ToString(CultureInfo.InvariantCulture), processId.ToString(CultureInfo.InvariantCulture), processStart.UtcTicks.ToString(CultureInfo.InvariantCulture), openedTick.ToString(CultureInfo.InvariantCulture), ordinal.ToString(CultureInfo.InvariantCulture)));
        }
    }
}
