// ◆ The activation section ActivationCatalog decided, and HistoryCommitter's commit answer.
using System;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    public sealed class ActivationFreeze
    {
        public ActivationFreeze(WriterGrant grant, ActivationSnapshot activation, MonotonicCut cut) { Grant = grant; Activation = activation; Cut = cut; }
        public WriterGrant Grant { get; }
        public ActivationSnapshot Activation { get; }
        public MonotonicCut Cut { get; }
    }

    public enum ActivationCommitStatus { Committed, Existing, Conflict, Uncertain, StaleAuthority, Unavailable, Expired, Cancelled }

    public sealed class ActivationCommitAnswer
    {
        internal ActivationCommitAnswer(ActivationCommitStatus status, ActivationSnapshot existing) { Status = status; Existing = existing; }
        public ActivationCommitStatus Status { get; }
        public ActivationSnapshot Existing { get; }
    }
}
