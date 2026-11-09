//◆ Scope: Observe native image facts and actual decoder retirement for exact bytes.
//◆ Best-known arts: resource ownership; thread-affine teardown.
//◇ Minimal sufficiency: pure JPEG framing cannot replace required native image qualification.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal interface IDecodedImage
    {
        //◆ Invariant:    At most one outstanding decode per instance on its own native thread.
        //◆ BoundInference:
        //◆   From:       Unfinished after the cut lapses or the caller withdraws while a decode acts.
        //◆   Warrants:   That decode still owns the slot. Its late result is discarded and cannot answer a later call.
        //◆ BoundInference:
        //◆   From:       Busy.
        //◆   Warrants:   An earlier decode is still pending or acting. This call starts no decode.
        ImageDecodeFacts Decode(byte[] bytes, MonotonicCut cut, CancellationToken cancellation);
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
        internal ImageDecodeFacts(ImageDecodeStatus status, int width, int height, string format) { Status = status; Width = width; Height = height; Format = format; }
        internal ImageDecodeStatus Status { get; }
        internal int Width { get; }
        internal int Height { get; }
        internal string Format { get; }
    }
}
