// ◆ Exact consumed-byte qualification under one read call's original cut and work quantum.
using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed partial class PublicationStore
    {
        // [Constraint] the decoder and digest see the SAME original bytes, not a later reopen or re-encoded values.
        //   The owner retains only managed digest state across calls; this wrapper and its native input are scoped
        //   to one call. The supplied input/digest remain their caller's cleanup duties.
        private sealed class QualifiedReadStream : Stream
        {
            private readonly Stream _input;
            private readonly SHA256Managed _digest;
            private readonly TimeProvider _clock;
            private readonly MonotonicCut _cut;
            private readonly CancellationToken _cancellation;
            private readonly long _length;
            private readonly byte[] _single = new byte[1];
            private long _position;
            private long _remaining;

            internal QualifiedReadStream(Stream input, SHA256Managed digest, TimeProvider clock, MonotonicCut cut,
                CancellationToken cancellation, long length, long position, long maxInputBytes)
            {
                _input = input; _digest = digest; _clock = clock; _cut = cut; _cancellation = cancellation;
                _length = length; _position = position; _remaining = maxInputBytes;
            }
            public override bool CanRead { get { return true; } }
            public override bool CanSeek { get { return false; } }
            public override bool CanWrite { get { return false; } }
            public override long Length { get { return _length; } }
            public override long Position
            {
                get { return _position; }
                set { throw new NotSupportedException(); }
            }
            internal long RemainingInput { get { return _remaining; } }

            public override int Read(byte[] buffer, int offset, int count)
            {
                CutEnd end = _cut.End(_clock.GetElapsedTime(_cut.EntryTimestamp), _cancellation.IsCancellationRequested);
                if (end != CutEnd.None) throw new BundleReadEnded(end);
                if (buffer == null || offset < 0 || count < 0 || offset > buffer.Length - count)
                    throw new ArgumentException("Invalid read buffer range.");
                if (count > _remaining) throw new BundleReadPressure(true);
                int read = _input.Read(buffer, offset, count);
                if (read < 0 || read > count) throw new IOException("Invalid native read count.");
                if (read != 0) _digest.TransformBlock(buffer, offset, read, null, 0);
                _position += read;
                _remaining -= read;
                return read;
            }

            public override int ReadByte()
            {
                int read = Read(_single, 0, 1);
                return read == 0 ? -1 : _single[0];
            }
            public override void Flush() { }
            public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
            public override void SetLength(long value) { throw new NotSupportedException(); }
            public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
        }
    }
}
