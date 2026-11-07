//◆ Supplies closed requests, reads and producer bindings; performs no read, decode or clock access.
using System;
using System.Security.Cryptography;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal static class QualificationSpecimen
    {
        internal static readonly RepresentationBounds Roomy = new RepresentationBounds(1 << 20, 960, 600);

        //◆ A locator these closed cases never open: each judges a request's shape, its binding against bytes it
        //◆  already holds, or decoder facts, so the name only has to be present and rooted.
        internal const string UnreadLocator = @"C:\candidates\unread.jpg";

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

        internal static QualificationRequest Request(byte[] bytes)
        {
            return Request(BindingOf(bytes), Roomy);
        }

        internal static QualificationRequest Request(byte[] bytes, RepresentationBounds bounds)
        {
            return Request(BindingOf(bytes), bounds);
        }

        internal static QualificationRequest Request(ContentBinding binding, RepresentationBounds bounds)
        {
            return new QualificationRequest(UnreadLocator, binding, bounds, new MonotonicCut(0, TimeSpan.FromSeconds(5)));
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
