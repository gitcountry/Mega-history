// ◆ Pure job admission and progression.
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Decides_VideoJobTransitions
{
    public interface IJobRules
    {
        // [Constraint] after equal exact retries, every window frame must name a recorded item whose WHOLE ProducerRef
        //   equals JobRequest.Producer (ExecutionId, ProducerId, Source, Generation), whose recorded occurrence equals
        //   the frame's occurrence and which carries a use for that window; otherwise Refused(Conflict). Same execution
        //   alone is insufficient. The pins are those items; no multi-producer job or inferred producer provenance is
        //   supported. Equal existing JobId/content retries precede bound checks. A genuinely new job is refused
        //   OverBound once this execution's accepted-job count (including terminal jobs) reaches frozen
        //   terms.Video.MaxVideoJobs. The request's specification must equal the frozen one. No accepted job is evicted
        //   to admit another; the bound is per execution, not a deployment-wide backlog limit. Never infer a
        //   window-count bound from number of distinct frames. The request's trigger class must have the frozen
        //   FailureVideo obligation and agree with every window input use. Windows empty/default or repeating a
        //   WindowId is Invalid; more Windows than Capture.MaxWindows, or Frames in one window than
        //   Capture.MaxFramesPerWindow, is OverBound. Windows may share accepted frames. Each window.Missing is present
        //   (default => Invalid), with CaptureMissing gaps of that obligation/requirement by JobWindow.Missing's
        //   convention: more than three or a different ordinal GapId is Invalid. A known extent has both ends
        //   SourceKnown and lies within the window; any unknown endpoint keeps the extent unestablished, preserving
        //   known endpoint facts. Envelopes may overlap and need no chronological ordering across absence sources. Zero
        //   Frames is admissible with its one full-window extent; unknown extent stays explicitly unestablished, never
        //   invented precise time or a reason to pretend healthy coverage. Any recorded same GapId with different
        //   content is Conflict. Equal gaps are reused; the proposal carries only NewGaps for one atomic job commit.
        //   Exact job equality includes Producer, TriggerClass and every window's Missing content/order. Retain them
        //   through all progress and recovery. Usable accepted frames are not discarded merely because original
        //   coverage is unknown.
        JobDecision Accept(JobView view, PolicyTerms terms, JobRequest request);
        // [Constraint] Precondition: allowed while the job is non-terminal, before or after the handoff. For a
        //   Completed candidate, `qualifiedOutput` was obtained before the gate for the scratch file whose binding
        //   AdoptScratch then re-verifies; the rule never issues a VerifiedOutput without it. Accept, by contrast,
        //   refuses once the handoff is bound.
        // [Constraint] Irrecoverable without a Failure is Refused(Invalid); the accepted Failure is kept in the
        //   JobSummary. On a terminal job an equal progress (a lost-reply retry) is NoChange and keeps the first fact;
        //   a different one is Refused(Conflict), never a replacement.
        JobDecision Progress(JobView view, ProgressRequest request, QualifiedRepresentation qualifiedOutput);
    }
}
