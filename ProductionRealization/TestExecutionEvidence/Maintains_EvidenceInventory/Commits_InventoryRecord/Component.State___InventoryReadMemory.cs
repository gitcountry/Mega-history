// ◆ One finite inventory read allowance, including its recent exact-binding policy and acting native reads.
using System;
using System.Collections.Generic;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] a fact cache, never permission/current settings. Failed/unestablished reads are not remembered;
    //   a known same-binding contradiction is not overwritten. The operation returns its borrow in finally.
    internal sealed partial class InventoryReadMemory
    {
        private readonly object _sync = new object();
        private readonly long _capacity;
        private readonly long _perRead;
        private readonly long _decoded;
        private readonly int _maxReads;
        private readonly long _infrastructure;
        private readonly TimeProvider _time;
        private readonly TimeSpan _lifetime;
        private readonly Dictionary<long, Held> _borrowed = new Dictionary<long, Held>();
        private ExecutionBinding _binding;
        private FrozenPolicyResolution _policy;
        private long _memoBytes;
        private long _borrowedBytes;
        private long _next;

        internal InventoryReadMemory(SourceReadAdmissionLimits limits) : this(limits, null) { }

        internal InventoryReadMemory(SourceReadAdmissionLimits limits, TimeProvider time)
        {
            _capacity = limits == null ? 0 : limits.MaxStateBytesTotal;
            _perRead = limits == null ? 0 : limits.MaxStateBytesPerRead;
            _decoded = limits == null ? 0 : limits.MaxDecodedRowBytes;
            _maxReads = limits == null ? 0 : limits.MaxReads;
            _time = time;
            _lifetime = limits == null ? TimeSpan.Zero : limits.Lifetime;
            // [Constraint] reserve the bounded dictionary/borrow carriers as well as each complete policy graph.
            //   These local-profile charges require the selected-runtime measurement before body acceptance.
            _infrastructure = 256 + 512L * (_maxReads > 0 ? _maxReads : 0);
            if (limits == null || _maxReads < 1 || _perRead < 1 || _decoded < 1 ||
                _lifetime <= TimeSpan.Zero || _capacity < _infrastructure ||
                _perRead > _capacity - _infrastructure)
                throw new ArgumentException("Read limits must reserve one full operation and fixed owner accounting.", nameof(limits));
        }

        internal FrozenPolicyRead BorrowResident(ExecutionBinding binding, long callerHeldBytes = 0)
        {
            lock (_sync)
            {
                return InventoryFormat.SameBinding(binding, _binding) ? BorrowResidentCore(binding, _policy, callerHeldBytes) : null;
            }
        }

        internal bool HasResident(ExecutionBinding binding)
        {
            lock (_sync) { return InventoryFormat.SameBinding(binding, _binding) && _policy != null; }
        }

        internal FrozenPolicyReadAdmission BeginRead(ExecutionBinding binding)
        {
            lock (_sync)
            {
                long token = Reserve(binding);
                if (token == 0) return null;
                var admission = new FrozenPolicyReadAdmission(token, binding);
                _borrowed.Add(token, new Held(null, admission, _perRead));
                _borrowedBytes += _perRead;
                return admission;
            }
        }

        // [Constraint] one synchronous read keeps its full allowance until its actual work and output assembly
        //   have joined. This shares slots and bytes with incoming policies, outstanding borrows and the one memo.
        internal InventoryReadAdmission BeginOperation(ExecutionBinding binding)
        { return BeginOperationCore(binding, false); }

        internal InventoryReadAdmission BeginPayloadOperation(ExecutionBinding binding)
        { return BeginOperationCore(binding, true); }

        private InventoryReadAdmission BeginOperationCore(ExecutionBinding binding, bool payload)
        {
            lock (_sync)
            {
                long token = Reserve(binding, payload);
                if (token == 0) return null;
                var admission = new InventoryReadAdmission(token, binding);
                var held = new Held(null, null, _perRead)
                { Operation = admission, Created = _time == null ? 0 : _time.GetTimestamp() };
                if (payload && _payload != null && InventoryFormat.SameBinding(binding, _payload.Binding) &&
                    !ProjectionExpired(_payload))
                {
                    held.Payload = _payload; _payload.Borrowers++; _idlePayloadBytes = 0;
                }
                _borrowed.Add(token, held);
                _borrowedBytes += _perRead;
                return admission;
            }
        }

        internal void EndOperation(InventoryReadAdmission admission)
        {
            if (admission == null) return;
            lock (_sync)
            {
                Held held;
                if (!_borrowed.TryGetValue(admission.Token, out held) ||
                    !object.ReferenceEquals(admission, held.Operation)) return;
                ReturnPayloadProjection(held);
                _borrowed.Remove(admission.Token);
                _borrowedBytes -= held.Bytes;
            }
        }

        private long Reserve(ExecutionBinding binding, bool payload = false)
        {
            // [Constraint] an idle graph is either transferred into this full reservation or evicted before any
            //   admission.
            if (_payload != null && (_payload.Borrowers == 0 && (!payload ||
                !InventoryFormat.SameBinding(binding, _payload.Binding)) || ProjectionExpired(_payload))) ForgetPayloadProjection();
            if (binding == null || _perRead < 1 || _maxReads < 1 || _borrowed.Count >= _maxReads ||
                _infrastructure > _capacity || _borrowedBytes > _capacity - _infrastructure ||
                _perRead > _capacity - _infrastructure - _borrowedBytes) return 0;
            if (_memoBytes > _capacity - _infrastructure - _borrowedBytes - _perRead) ForgetMemo();
            return NextToken();
        }

        internal FrozenPolicyRead CompleteRead(FrozenPolicyReadAdmission admission, FrozenPolicyResolution policy)
        {
            if (admission == null || policy == null) return null;
            lock (_sync)
            {
                Held pending;
                if (!_borrowed.TryGetValue(admission.Token, out pending) || !object.ReferenceEquals(pending.Admission, admission)) return null;
                if (InventoryFormat.SameBinding(admission.Binding, _binding) && !FrozenPolicyMemory.Same(policy, _policy)) return null;
                foreach (KeyValuePair<long, Held> pair in _borrowed)
                {
                    Held known = pair.Value;
                    if (known.Read != null && InventoryFormat.SameBinding(admission.Binding, known.Read.Binding) && !FrozenPolicyMemory.Same(policy, known.Read.Policy)) return null;
                }
                long graph = FrozenPolicyMemory.Charge(admission.Binding, policy);
                if (graph > _decoded || graph + 128 > pending.Bytes) return null;
                var read = new FrozenPolicyRead(admission.Token, admission.Binding, policy);
                pending.Read = read;
                pending.Admission = null;
                ForgetMemo();
                if (graph <= _capacity - _infrastructure - _borrowedBytes - _idlePayloadBytes)
                {
                    _binding = admission.Binding;
                    _policy = policy;
                    _memoBytes = graph;
                }
                // [Constraint] retain the full incoming-reply allowance through the operation's final release;
                //   returning a policy subset does not prove the provider's other reply fields have died already.
                return read;
            }
        }

        internal void AbandonRead(FrozenPolicyReadAdmission admission)
        {
            if (admission == null) return;
            lock (_sync)
            {
                Held pending;
                if (!_borrowed.TryGetValue(admission.Token, out pending) || !object.ReferenceEquals(pending.Admission, admission)) return;
                _borrowed.Remove(admission.Token);
                _borrowedBytes -= pending.Bytes;
            }
        }

        private FrozenPolicyRead BorrowResidentCore(ExecutionBinding binding, FrozenPolicyResolution policy, long callerHeldBytes)
        {
            if (_payload != null && _payload.Borrowers == 0) ForgetPayloadProjection();
            if (binding == null || policy == null || _maxReads < 1 || _borrowed.Count >= _maxReads) return null;
            long graph = FrozenPolicyMemory.Charge(binding, policy);
            if (callerHeldBytes < 0 || graph > _perRead - 96 || callerHeldBytes > _perRead - 96 - graph) return null;
            long bytes = graph + 96 + callerHeldBytes;
            if (bytes > _perRead || graph > _decoded || _infrastructure > _capacity ||
                _borrowedBytes > _capacity - _infrastructure || bytes > _capacity - _infrastructure - _borrowedBytes) return null;
            long available = _capacity - _infrastructure - _borrowedBytes - bytes;
            if (_memoBytes > available) ForgetMemo();
            var read = new FrozenPolicyRead(NextToken(), binding, policy);
            _borrowed.Add(read.Token, new Held(read, null, bytes));
            _borrowedBytes += bytes;
            return read;
        }

        internal void Release(FrozenPolicyRead read)
        {
            if (read == null) return;
            lock (_sync)
            {
                Held held;
                if (!_borrowed.TryGetValue(read.Token, out held) || !object.ReferenceEquals(read, held.Read)) return;
                _borrowed.Remove(read.Token);
                _borrowedBytes -= held.Bytes;
            }
        }

        private long NextToken()
        {
            do { _next = _next == long.MaxValue ? 1 : _next + 1; } while (_borrowed.ContainsKey(_next));
            return _next;
        }

        private sealed class Held
        {
            internal CensusFold Fold;
            internal PayloadProjection Payload;
            internal bool WantsPayloadProjection;
            internal Held(FrozenPolicyRead read, FrozenPolicyReadAdmission admission, long bytes)
            { Read = read; Admission = admission; Bytes = bytes; }
            internal FrozenPolicyRead Read;
            internal FrozenPolicyReadAdmission Admission;
            internal InventoryReadAdmission Operation;
            internal string CursorToken;
            internal InventoryReadOperation CursorOperation;
            internal InventoryCursorQuery Query;
            internal InventoryCursorState Cursor;
            internal InventoryHistoryPageState History;
            internal IInventoryRowScan Main;
            internal IInventoryRowScan Probe;
            internal IInventoryFrameScan Frame;
            internal long Created;
            internal bool Active;
            internal bool Closing;
            internal readonly long Bytes;
        }

        private void ForgetMemo() { _binding = null; _policy = null; _memoBytes = 0; }

        internal long RetainedBytes
        {
            get { lock (_sync) { return _infrastructure + _memoBytes + _idlePayloadBytes + _borrowedBytes; } }
        }
    }
}
