// ◆ The immutable inputs and progress of one protection's still-before-window delivery course, and how one drive of it
//   ended.
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    internal enum BoundaryDeliveryStage { Still, Window, End }

    // [Constraint] one drive of a course: Ended (its protection ended once, End says how), Pending (its stage is
    //   preserved for a later bounded attempt), Contended (another driver holds its claim; nothing was done),
    //   AuthorityLost (a StaleAuthority answer; nothing more is sent), Expired or Cancelled (this attempt's cut or
    //   caller ended it; the stage is preserved).
    internal enum CourseStep { Ended, Pending, Contended, AuthorityLost, Expired, Cancelled }

    internal sealed class CourseOutcome
    {
        internal CourseOutcome(CourseStep step, BoundaryDeliveryStage stage, ProtectionEnd? end, JobRef job) { Step = step; Stage = stage; End = end; Job = job; }
        internal CourseStep Step { get; }
        // [Constraint] the stage the course stands at after this drive (End once ended).
        internal BoundaryDeliveryStage Stage { get; }
        internal ProtectionEnd? End { get; }
        // [Constraint] the accepted job when this drive established the window's delivery; null otherwise.
        internal JobRef Job { get; }
    }

    // [Constraint] one snapshot per protection, bounded by MaxWindows and protected bytes. Inputs are fixed at the
    //   original boundary: exact observed time, admission mark, selected still obligation and decided
    //   window/trigger/video obligation. Null Still or Window means that use was not requested; a Video with a null
    //   Window is a video use whose window could not be established (its Degraded gap is already recorded). Stage
    //   advances Still -> Window -> End, skipping absent uses. End is set only at End: Released with no video use,
    //   Transferred on Established, Abandoned on definitive refusal, a delivery never submitted, an unestablished
    //   window or displacement. Snapshots retain no JPEG bytes; submission owns a selected still before this course
    //   may narrow its protection.
    internal sealed class PendingBoundary
    {
        internal PendingBoundary(FrameProtection protection, CommandReference command, ObservationTime observed,
            long admittedThrough, EvidenceObligation still, FrameWindow window, string triggerId,
            EvidenceObligation video, BoundaryDeliveryStage stage, ProtectionEnd? end)
        { Protection = protection; Command = command; Observed = observed; AdmittedThrough = admittedThrough; Still = still;
          Window = window; TriggerId = triggerId; Video = video; Stage = stage; End = end; }
        internal FrameProtection Protection { get; }
        internal CommandReference Command { get; }
        internal ObservationTime Observed { get; }
        internal long AdmittedThrough { get; }
        internal EvidenceObligation Still { get; }
        internal FrameWindow Window { get; }
        internal string TriggerId { get; }
        internal EvidenceObligation Video { get; }
        internal BoundaryDeliveryStage Stage { get; }
        internal ProtectionEnd? End { get; }
    }
}
