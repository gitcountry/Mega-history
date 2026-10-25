// ◆ Exact candidate, producer binding, admitted layout bounds and the qualified answer.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes
{
    public enum RepresentationKind { Jpeg, Mp4, Utf8Text }

    // [Constraint] The only admitted (Version, RuleId) per RepresentationKind; any other pair, missing included, is
    //   refused UnsupportedRule before the candidate is read or decoded. Each id names one immutable rule: a changed
    //   rule gets a new id, never new semantics under a recorded one. Declaring an id does not certify its rule.
    public sealed class RepresentationRules
    {
        private RepresentationRules() { }
        public const string JpegV1Version = "1";
        public const string JpegV1RuleId = "jpeg-decoded-facts-v1";
        public const string Mp4V1Version = "1";
        public const string Mp4V1RuleId = "mp4-mega-encoder-layout-v1";
        public const string Utf8TextV1Version = "1";
        public const string Utf8TextV1RuleId = "utf8-strict-v1";
    }
    public enum CandidateSourceKind { InlineBytes, Locator }

    public sealed class CandidateSource
    {
        public CandidateSource(CandidateSourceKind kind, ImmutableArray<byte> inlineBytes, string locator) { Kind = kind; InlineBytes = inlineBytes; Locator = locator; }
        public CandidateSourceKind Kind { get; }
        public ImmutableArray<byte> InlineBytes { get; }
        public string Locator { get; }
    }

    // [Constraint] The producer's own integrity binding: the length and digest of the bytes it encoded (JPEG) or
    //   decoded back (MP4).
    public sealed class ProducerBinding
    {
        public ProducerBinding(long length, string sha256) { Length = length; Sha256 = sha256; }
        public long Length { get; }
        public string Sha256 { get; }
    }

    public sealed class RepresentationBounds
    {
        public RepresentationBounds(long maxBytes, int maxWidth, int maxHeight) { MaxBytes = maxBytes; MaxWidth = maxWidth; MaxHeight = maxHeight; }
        public long MaxBytes { get; }
        public int MaxWidth { get; }
        public int MaxHeight { get; }
    }

    public sealed class QualificationRequest
    {
        public QualificationRequest(CandidateSource source, RepresentationKind kind, string version, string ruleId, ProducerBinding binding, RepresentationBounds bounds, MonotonicCut cut)
        { Source = source; Kind = kind; Version = version; RuleId = ruleId; Binding = binding; Bounds = bounds; Cut = cut; }
        public CandidateSource Source { get; }
        public RepresentationKind Kind { get; }
        public string Version { get; }
        public string RuleId { get; }
        public ProducerBinding Binding { get; }
        public RepresentationBounds Bounds { get; }
        public MonotonicCut Cut { get; }
    }

    public enum QualificationStatus { Qualified, Refused, Unavailable, Expired, Cancelled }
    public enum QualificationRefusal { None, BindingMismatch, OverBound, Malformed, Truncated, UnsupportedLayout, UnsupportedRule, Changed }

    public sealed class QualifiedRepresentation
    {
        public QualifiedRepresentation(RepresentationKind kind, long length, string sha256, int width, int height, string ruleId)
        { Kind = kind; Length = length; Sha256 = sha256; Width = width; Height = height; RuleId = ruleId; }
        public RepresentationKind Kind { get; }
        public long Length { get; }
        public string Sha256 { get; }
        public int Width { get; }
        public int Height { get; }
        public string RuleId { get; }
    }

    public sealed class QualificationResult
    {
        public QualificationResult(QualificationStatus status, QualifiedRepresentation qualified, QualificationRefusal refusal) { Status = status; Qualified = qualified; Refusal = refusal; }
        public QualificationStatus Status { get; }
        public QualifiedRepresentation Qualified { get; }
        public QualificationRefusal Refusal { get; }
    }
}
