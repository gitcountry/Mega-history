//◆ Scope: Exact rooted JPEG candidate, producer binding, admitted layout bounds and the qualified answer.
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes
{
    //◆ Duty:
    //◆   Actor:      The representation rule owner.
    //◆   Do:         Give a changed rule a new id. Preserve the meaning and exact id bytes already recorded for
    //◆               qualified still artifacts.
    public sealed class RepresentationRules
    {
        private RepresentationRules() { }
        public const string JpegV1RuleId = "jpeg-decoded-facts-v1";
    }

    public sealed class RepresentationBounds
    {
        public RepresentationBounds(long maxBytes, int maxWidth, int maxHeight) { MaxBytes = maxBytes; MaxWidth = maxWidth; MaxHeight = maxHeight; }
        public long MaxBytes { get; }
        public int MaxWidth { get; }
        public int MaxHeight { get; }
    }

    //◆ Precondition:
    //◆   Requires:   Supply a locator strictly beneath the reader's allowed root.
    //◆   By:         The qualification caller.
    //◆ Scope:
    //◆   Covers:     One candidate bound to the representation and rule chosen by this unit.
    //◆   Excludes:   Caller selection or variation of the representation rule.
    public sealed class QualificationRequest
    {
        public QualificationRequest(string locator, ContentBinding binding, RepresentationBounds bounds, MonotonicCut cut)
        { Locator = locator; Binding = binding; Bounds = bounds; Cut = cut; }
        public string Locator { get; }
        //◆ BoundInference:
        //◆   From:       The supplied producer binding.
        //◆   Warrants:   Expected length and digest.
        //◆   LeavesOpen: Whether actual bytes match the binding and qualify.
        public ContentBinding Binding { get; }
        public RepresentationBounds Bounds { get; }
        public MonotonicCut Cut { get; }
    }

    public enum QualificationStatus { Qualified, Refused, Unavailable, Expired, Cancelled, Pending }
    public enum QualificationRefusal { None, BindingMismatch, OverBound, Malformed, Truncated, UnsupportedLayout, Changed }

    public sealed class QualificationResult
    {
        public QualificationResult(QualificationStatus status, QualificationRefusal refusal) { Status = status; Refusal = refusal; }
        public QualificationStatus Status { get; }
        public QualificationRefusal Refusal { get; }
    }
}
