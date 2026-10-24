// ◆ The immutable inputs and progress of one protection's still-before-window delivery course.
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    internal enum BoundaryDeliveryStage { Still, Window, End }

    // [Constraint] one snapshot per protection, bounded by MaxWindows and protected bytes. Inputs are fixed at the
    //   original boundary: exact observed time, admission mark, selected still obligation and decided
    //   window/trigger/video obligation. Null Still or Window means that use was not requested. Stage advances Still ->
    //   Window -> End, skipping absent uses. End is set only at End: Released with no window, Transferred on
    //   Established, Abandoned on definitive refusal. Snapshots retain no JPEG bytes; submission owns a selected still
    //   before this course may narrow its protection.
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
