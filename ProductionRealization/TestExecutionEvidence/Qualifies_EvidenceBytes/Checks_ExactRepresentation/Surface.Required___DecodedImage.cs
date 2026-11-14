//◆ Scope: Observe native image facts and actual decoder retirement for exact bytes.
using System.Threading;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal interface IDecodedImage
    {
        //◆ Precondition:
        //◆   Requires:   Bytes whose length and SHA-256 match the verified binding.
        //◆   By:         The qualification Protocol, after the exact-binding check under the asker's own cut.
        //◆ Invariant:    At most one outstanding decode per instance on its own native thread.
        //◆ BoundInference:
        //◆   From:       Unfinished, returned at once after submission and while the held decode of equal bytes acts.
        //◆   Warrants:   That decode still owns the slot. A later admitted call with equal bytes collects its result.
        //◆ BoundInference:
        //◆   From:       Busy.
        //◆   Warrants:   An earlier decode of other bytes is still pending or acting. This call starts no decode.
        ImageDecodeFacts Decode(byte[] bytes, ContentBinding verified, QualificationReceipt presented, MonotonicCut cut,
            CancellationToken cancellation);
        //◆ Duty:
        //◆   When:       When asked to retire.
        //◆   Actor:      The decoder.
        //◆   Do:         Close admission and keep late native work owned under the observation cut.
        //◆ BoundInference:
        //◆   From:       Retired.
        //◆   Warrants:   The decode, owner thread, callbacks and native teardown have joined. A decoder that never ran
        //◆               owns no native context to close.
        DecodeRetirement Retire(MonotonicCut cut, CancellationToken cancellation);
    }

    internal enum ImageDecodeStatus { Decoded, Undecodable, Unavailable, Expired, Unfinished, Busy }
    internal enum DecodeRetirement { Retired, Owed, Expired, Failed }

    internal sealed class ImageDecodeFacts
    {
        internal ImageDecodeFacts(ImageDecodeStatus status, int width, int height, string format,
            QualificationReceipt receipt = null)
        { Status = status; Width = width; Height = height; Format = format; Receipt = receipt; }
        internal ImageDecodeStatus Status { get; }
        internal int Width { get; }
        internal int Height { get; }
        internal string Format { get; }
        internal QualificationReceipt Receipt { get; }
    }
}
