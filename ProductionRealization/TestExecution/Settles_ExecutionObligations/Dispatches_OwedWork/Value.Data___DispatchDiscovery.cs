//◆ One bounded observed folder page and the existing worker launch budget.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    public enum WorkerExclusionStanding { Held, Busy, Unavailable, Expired, Cancelled }

    public sealed class ExecutionFolderPage
    {
        public ExecutionFolderPage(
            ImmutableArray<string> names,
            string next,
            bool complete,
            bool partial,
            string reason)
        {
            Names = names;
            Next = next;
            Complete = complete;
            Partial = partial;
            Reason = reason;
        }
        public ImmutableArray<string> Names { get; }
        public string Next { get; }
        public bool Complete { get; }
        public bool Partial { get; }
        public string Reason { get; }
    }

}
