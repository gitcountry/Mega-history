//◆ Exact rooted JPEG candidate, producer binding, admitted layout bounds and the qualified answer.
using System;
using Mega.SharedPrimitives.Binds_ContentBytes;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes
{
    //◆ The one immutable rule this unit qualifies against, named here at its owner rather than chosen by a
    //◆  caller. The id names one immutable rule: a changed rule gets a new id, never new semantics under a
    //◆  recorded one. These are the exact bytes already recorded in every qualified still artifact.
    public sealed class RepresentationRules
    {
        private RepresentationRules() { }
        public const string JpegV1Version = "1";
        public const string JpegV1RuleId = "jpeg-decoded-facts-v1";
    }

    public sealed class RepresentationBounds
    {
        public RepresentationBounds(long maxBytes, int maxWidth, int maxHeight) { MaxBytes = maxBytes; MaxWidth = maxWidth; MaxHeight = maxHeight; }
        public long MaxBytes { get; }
        public int MaxWidth { get; }
        public int MaxHeight { get; }
    }

    //◆ One candidate JPEG named by a locator the reader admits only strictly beneath its own allowed root.
    //◆ The representation and its rule are this unit's own, so no caller selects or varies them.
    public sealed class QualificationRequest
    {
        public QualificationRequest(string locator, ContentBinding binding, RepresentationBounds bounds, MonotonicCut cut)
        { Locator = locator; Binding = binding; Bounds = bounds; Cut = cut; }
        public string Locator { get; }
        //◆ Expected producer bytes only; qualification still checks actual content and the admitted representation.
        public ContentBinding Binding { get; }
        public RepresentationBounds Bounds { get; }
        public MonotonicCut Cut { get; }
    }

    public enum QualificationStatus { Qualified, Refused, Unavailable, Expired, Cancelled }
    public enum QualificationRefusal { None, BindingMismatch, OverBound, Malformed, Truncated, UnsupportedLayout, Changed }

    //◆ The established answer alone: Qualified means the exact bytes read equal the producer binding and meet
    //◆  the admitted layout, so a caller needs no echoed copy of what it already holds to act on it.
    public sealed class QualificationResult
    {
        public QualificationResult(QualificationStatus status, QualificationRefusal refusal) { Status = status; Refusal = refusal; }
        public QualificationStatus Status { get; }
        public QualificationRefusal Refusal { get; }
    }
}
