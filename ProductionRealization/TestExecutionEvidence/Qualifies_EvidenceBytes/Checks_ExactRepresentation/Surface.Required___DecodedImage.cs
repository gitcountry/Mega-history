//◆ Observe native image facts and actual decoder retirement for exact bytes.
//◆ Best-known arts: resource ownership; thread-affine teardown.
//◇ Minimal sufficiency: pure JPEG framing cannot replace required native image qualification.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal interface IDecodedImage
    {
        //◆ one outstanding decode per decoder instance, on its own native thread. Unfinished: the caller's
        //◆  cut lapsed while the decode still acts; the slot stays held and its late result is discarded, never applied
        //◆  to a later call. Busy: an earlier Unfinished decode still holds the slot; no second native decode starts.
        ImageDecodeFacts Decode(byte[] bytes, MonotonicCut cut, CancellationToken cancellation);
        //◆ Retire closes admission; Retired requires the decode, decoder thread, callbacks and native teardown all
        //◆ joined.
        //◆ The caller cut bounds observation only; late native work stays owned. No decode means no native context to
        //◆ close.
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
