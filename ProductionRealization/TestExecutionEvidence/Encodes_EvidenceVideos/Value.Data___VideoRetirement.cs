//◆ The exact attempt still holding native custody, or observed physical retirement.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos
{
    public enum VideoRetirementStatus { Retired, Owed, Expired, Cancelled, Failed }

    public sealed class VideoRetirement
    {
        public VideoRetirement(
            VideoRetirementStatus status,
            ExecutionBinding binding,
            string jobId,
            string attemptId)
        {
            Status = status;
            Binding = binding;
            JobId = jobId;
            AttemptId = attemptId;
        }
        public VideoRetirementStatus Status { get; }
        public ExecutionBinding Binding { get; }
        public string JobId { get; }
        public string AttemptId { get; }
    }
}
