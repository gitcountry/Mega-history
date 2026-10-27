// ◆ Closed requests, reads and producer bindings for the pure qualification rules; no read, decode or clock.
using System;
using System.Collections.Immutable;
using System.Security.Cryptography;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal static class QualificationSpecimen
    {
        // [Constraint] literal identities, independent of the unit's own constants, so a renamed rule is caught.
        internal const string Version = "1";
        internal const string JpegRule = "jpeg-decoded-facts-v1";
        internal const string Mp4Rule = "mp4-mega-encoder-layout-v1";
        internal const string Utf8TextRule = "utf8-strict-v1";

        internal static readonly RepresentationBounds Roomy = new RepresentationBounds(1 << 20, 960, 600);

        internal static string RuleOf(RepresentationKind kind)
        {
            switch (kind)
            {
                case RepresentationKind.Jpeg: return JpegRule;
                case RepresentationKind.Mp4: return Mp4Rule;
                default: return Utf8TextRule;
            }
        }

        // [Constraint] the producer's binding for exactly these bytes: their length and lowercase-hex SHA-256.
        internal static ProducerBinding BindingOf(byte[] bytes)
        {
            return new ProducerBinding(bytes.Length, Sha256Hex(bytes));
        }

        internal static string Sha256Hex(byte[] bytes)
        {
            byte[] hash;
            using (var sha = new SHA256Managed()) hash = sha.ComputeHash(bytes);
            return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
        }

        internal static QualificationRequest Request(RepresentationKind kind, byte[] bytes)
        {
            return Request(kind, Version, RuleOf(kind), BindingOf(bytes), Roomy);
        }

        internal static QualificationRequest Request(RepresentationKind kind, byte[] bytes, RepresentationBounds bounds)
        {
            return Request(kind, Version, RuleOf(kind), BindingOf(bytes), bounds);
        }

        internal static QualificationRequest Request(RepresentationKind kind, string version, string ruleId, ProducerBinding binding, RepresentationBounds bounds)
        {
            var source = new CandidateSource(CandidateSourceKind.InlineBytes, ImmutableArray<byte>.Empty, null);
            return new QualificationRequest(source, kind, version, ruleId, binding, bounds, new MonotonicCut(0, TimeSpan.FromSeconds(5)));
        }

        internal static CandidateRead Read(byte[] bytes)
        {
            return new CandidateRead(CandidateReadStatus.Read, bytes, bytes.Length);
        }

        internal static ImageDecodeFacts Decoded(int width, int height)
        {
            return new ImageDecodeFacts(ImageDecodeStatus.Decoded, width, height, "jpeg");
        }

        internal static byte[] Bytes(params int[] values)
        {
            byte[] bytes = new byte[values.Length];
            for (int i = 0; i < values.Length; i++) bytes[i] = checked((byte)values[i]);
            return bytes;
        }
    }
}
