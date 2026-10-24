// ◆ The platform image decoder's measured facts for exact bytes.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal interface IDecodedImage
    {
        // [Constraint] one outstanding decode per decoder instance, on its own native thread. Unfinished: the caller's
        //   cut lapsed while the decode still acts; the slot stays held and its late result is discarded, never applied
        //   to a later call. Busy: an earlier Unfinished decode still holds the slot; no second native decode starts.
        ImageDecodeFacts Decode(byte[] bytes, MonotonicCut cut, CancellationToken cancellation);
        // [Constraint] Retired only after any held decode returned and the native context was torn down on its thread;
        //   Owed while it acts, then Retired once it returned and the context was torn down; never Retired while one
        //   may still act. Construction creates no native context; the first Decode creates it on the decoder's thread,
        //   so a decoder never asked to decode retires at once. Whether a platform decode can stay stuck permanently is
        //   an owed real-provider observation.
        DecodeRetirement Retire(MonotonicCut cut, CancellationToken cancellation);
    }

    internal enum ImageDecodeStatus { Decoded, Undecodable, Unavailable, Expired, Unfinished, Busy }
    internal enum DecodeRetirement { Retired, Owed, Expired }

    internal sealed class ImageDecodeFacts
    {
        internal ImageDecodeFacts(ImageDecodeStatus status, int width, int height, string format) { Status = status; Width = width; Height = height; Format = format; }
        internal ImageDecodeStatus Status { get; }
        internal int Width { get; }
        internal int Height { get; }
        internal string Format { get; }
    }
}
