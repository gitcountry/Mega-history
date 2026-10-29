// ◆ The jobs-and-pins section change; constructed only by this unit.
using System.Collections.Immutable;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_VideoJobTransitions
{
    public enum JobDecisionKind { Proposed, NoChange, Refused }

    public sealed class JobProposal
    {
        internal JobProposal(JobSummary job, ItemSummary output, CleanupDuty scratchDuty, ImmutableArray<EvidenceGap> newGaps,
            ItemUse outputUse)
        { Job = job; Output = output; ScratchDuty = scratchDuty; NewGaps = newGaps; OutputUse = outputUse; }
        public JobSummary Job { get; }
        public ItemSummary Output { get; }
        // [Constraint] the new output's sole use at ordinal0; null when this proposal creates no output.
        public ItemUse OutputUse { get; }
        // [Constraint] job-admission window gaps not already recorded with equal content; committed atomically with
        //   Job. Progress proposals carry Empty. No caller separately records this same set after accepting the job.
        public ImmutableArray<EvidenceGap> NewGaps { get; }
        // [Constraint] for the job's first Processing, its one EncoderScratch duty (ProgressRequest.ScratchLocator),
        //   committed before any scratch exists; null for every later progress (the duty already exists and stays open
        //   through Completed, a rejected or failed adoption, Irrecoverable, a crash or a lost reply, until
        //   RecordCleanup closes it).
        public CleanupDuty ScratchDuty { get; }
    }

    public sealed class JobDecision
    {
        internal JobDecision(JobDecisionKind kind, JobProposal proposal, EvidenceRefusal refusal, CandidateRejection rejection) { Kind = kind; Proposal = proposal; Refusal = refusal; Rejection = rejection; }
        public JobDecisionKind Kind { get; }
        public JobProposal Proposal { get; }
        public EvidenceRefusal Refusal { get; }
        // [Constraint] Changed with Refused(Conflict) when an opening or keyed deferral names another attempt than the
        //   record's (a predecessor that is not the open attempt, an AttemptId already found unclosed, a deferral of
        //   other than the latest): a race to re-read, not a durable conflict. BindingMismatch with
        //   Refused(QualificationRefused) when the qualified length or digest is not the candidate's. None otherwise.
        public CandidateRejection Rejection { get; }
    }
}
