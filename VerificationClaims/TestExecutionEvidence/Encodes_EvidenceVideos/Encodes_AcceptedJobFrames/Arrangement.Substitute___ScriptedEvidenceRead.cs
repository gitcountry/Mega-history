// ◆ A scripted payload read for the encoder's frame bytes: one binding's items, scripted faults, a held read, and a
//   record of every request the encoder made.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] Only ReadPayload is scripted; the other reads are never the encoder's and fail the case if reached.
    //   A request whose binding is not the owning binding (root identity, execution and activation) or whose item is
    //   not stored answers Refused. Bytes are served in chunks of at most ChunkBytes from the requested offset, with
    //   the stored total length and digest. A held item blocks its read until Release (bounded at 60 s, after which it
    //   answers Unavailable(Storage) so no read is left behind).
    internal sealed class ScriptedEvidenceRead : IEvidenceRead
    {
        private static readonly TimeSpan HoldBound = TimeSpan.FromSeconds(60);
        private readonly object _gate = new object();
        private readonly ExecutionBinding _binding;
        private readonly Dictionary<string, byte[]> _bytes = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        private readonly Dictionary<string, PayloadAnswer> _faults = new Dictionary<string, PayloadAnswer>(StringComparer.Ordinal);
        private readonly List<PayloadRequest> _requests = new List<PayloadRequest>();
        private readonly ManualResetEventSlim _released = new ManualResetEventSlim(false);
        private readonly ManualResetEventSlim _holding = new ManualResetEventSlim(false);
        private string _held;

        internal ScriptedEvidenceRead(ExecutionBinding binding)
        {
            _binding = binding;
        }

        internal int ChunkBytes { get; set; } = 1 << 20;

        // [Constraint] Runs inside each read before its answer (on the encoder's owner thread), until set to null.
        internal Action OnRead { get; set; }

        internal void Store(string itemId, byte[] bytes)
        {
            lock (_gate) _bytes[itemId] = bytes;
        }

        // [Constraint] The next reads of the item answer this fault until Clear.
        internal void Fault(string itemId, PayloadAnswer answer)
        {
            lock (_gate) _faults[itemId] = answer;
        }

        internal void Clear(string itemId)
        {
            lock (_gate) _faults.Remove(itemId);
        }

        internal void Hold(string itemId)
        {
            lock (_gate)
            {
                _held = itemId;
                _released.Reset();
                _holding.Reset();
            }
        }

        // [Constraint] True once a read of the held item has started and is blocked.
        internal bool WaitHolding(TimeSpan bound) { return _holding.Wait(bound); }

        internal void Release()
        {
            lock (_gate) _held = null;
            _released.Set();
        }

        internal PayloadRequest[] Requests()
        {
            lock (_gate) return _requests.ToArray();
        }

        public PayloadAnswer ReadPayload(PayloadRequest request, CancellationToken cancellation)
        {
            bool hold;
            lock (_gate)
            {
                _requests.Add(request);
                hold = request.Item != null && request.Item.ItemId == _held;
            }
            Action onRead = OnRead;
            if (onRead != null) onRead();
            if (hold)
            {
                _holding.Set();
                if (!_released.Wait(HoldBound)) return new PayloadAnswer(PayloadStatus.Unavailable, default(ImmutableArray<byte>), 0, null, RetainedDataUnavailableReason.Storage);
            }
            lock (_gate)
            {
                if (request.Binding == null || request.Binding.Root == null || request.Binding.Root.Identity != _binding.Root.Identity || request.Binding.ExecutionId != _binding.ExecutionId || request.Binding.ActivationId != _binding.ActivationId || request.Item == null) return Refused();
                PayloadAnswer fault;
                if (_faults.TryGetValue(request.Item.ItemId, out fault)) return fault;
                byte[] stored;
                if (!_bytes.TryGetValue(request.Item.ItemId, out stored) || request.Offset < 0 || request.Offset > stored.Length || request.MaxBytes < 1) return Refused();
                int count = (int)Math.Min(Math.Min(request.MaxBytes, ChunkBytes), stored.Length - request.Offset);
                var chunk = new byte[count];
                Array.Copy(stored, request.Offset, chunk, 0, count);
                return new PayloadAnswer(PayloadStatus.Bytes, ImmutableArray.Create(chunk), stored.Length, request.Item.Sha256, RetainedDataUnavailableReason.None);
            }
        }

        public EvidenceAnswer ReadEvidence(ReadEvidenceRequest request, CancellationToken cancellation) { throw new InvalidOperationException("the encoder never reads the inventory"); }

        public void ReleaseEvidenceRead(EvidenceReadCursor cursor) { throw new InvalidOperationException("the encoder never holds an inventory cursor"); }

        public SourcePageAnswer ReadSourcePage(ReadSourcePageRequest request, CancellationToken cancellation) { throw new InvalidOperationException("the encoder never reads a sealed source page"); }

        public void ReleaseSourceRead(SourceReadCursor cursor) { throw new InvalidOperationException("the encoder never holds a sealed source cursor"); }

        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation) { throw new InvalidOperationException("the encoder never reads a series"); }

        public SourceAnswer OpenSource(OpenSourceRequest request, CancellationToken cancellation) { throw new InvalidOperationException("the encoder never opens a manifest"); }

        private static PayloadAnswer Refused()
        {
            return new PayloadAnswer(PayloadStatus.Refused, default(ImmutableArray<byte>), 0, null, RetainedDataUnavailableReason.None);
        }
    }
}
