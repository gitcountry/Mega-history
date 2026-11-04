//◆ Supplies closed requests, reads and producer bindings; performs no read, decode or clock access.
using System;
using System.Collections.Immutable;
using System.Security.Cryptography;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal static class QualificationSpecimen
    {
        //◇ literal identities, independent of the unit's own constants, so a renamed rule is caught.
        internal const string Version = "1";
        internal const string JpegRule = "jpeg-decoded-facts-v1";
        //◆ The native encoder's own persisted rule id, which this unit admits for NO kind. It is supplied here
        //◆  only as a real unadmitted rule for the refusal controls, never as a qualifiable representation.
        internal const string ForeignRule = "mp4-mega-encoder-layout-v1";

        internal static readonly RepresentationBounds Roomy = new RepresentationBounds(1 << 20, 960, 600);

        internal static string RuleOf(RepresentationKind kind)
        {
            switch (kind)
            {
                case RepresentationKind.Jpeg: return JpegRule;
                default: return null;
            }
        }

        //◆ the producer's binding for exactly these bytes: their length and lowercase-hex SHA-256.
        internal static ContentBinding BindingOf(byte[] bytes)
        {
            return new ContentBinding(bytes.Length, Sha256Hex(bytes));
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

        internal static QualificationRequest Request(RepresentationKind kind, string version, string ruleId, ContentBinding binding, RepresentationBounds bounds)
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
