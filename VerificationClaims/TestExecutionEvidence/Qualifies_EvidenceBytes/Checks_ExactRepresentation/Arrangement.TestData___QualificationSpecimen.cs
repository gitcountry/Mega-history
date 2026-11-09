//◆ Scope: Supplies requests, read answers and producer bindings for closed cases.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a present, rooted locator in the closed cases.
        //◇   Because:    Their shape, binding and decoder-fact checks never open the path.
        internal const string UnreadLocator = @"C:\candidates\unread.jpg";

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
