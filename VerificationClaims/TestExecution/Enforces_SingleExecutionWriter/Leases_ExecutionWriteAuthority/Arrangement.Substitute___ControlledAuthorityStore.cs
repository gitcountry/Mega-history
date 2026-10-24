// ◆ Scripted authority store for the protocol cases: queued answers per operation over a small durable model, every
//   call recorded in order. No native effect; real exclusion and epoch files are the native partitions' subject.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority;

namespace Mega.Tests.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    internal sealed class StoreCall
    {
        internal StoreCall(string operation, ExecutionBinding binding, long epoch, string fence, long expectedEpoch, MonotonicCut cut, CancellationToken cancellation)
        {
            Operation = operation;
            Binding = binding;
            Epoch = epoch;
            Fence = fence;
            ExpectedEpoch = expectedEpoch;
            Cut = cut;
            CancelledAtCall = cancellation.IsCancellationRequested;
        }

        internal string Operation { get; }
        internal ExecutionBinding Binding { get; }
        internal long Epoch { get; }
        internal string Fence { get; }
        internal long ExpectedEpoch { get; }
        internal MonotonicCut Cut { get; }
        internal bool CancelledAtCall { get; }
    }

    // [Constraint] Without a queued step each operation answers from the model: Take Held, Release Released, Probe
    //   Released, ReadEpoch the execution id's durable epoch (Absent at 0), WriteEpoch Committed when expected equals
    //   it (which then becomes durable), Conflict otherwise. A queued step runs outside this substitute's lock, so a
    //   step that blocks or moves the clock never serializes another caller.
    internal sealed class ControlledAuthorityStore : IAuthorityStore
    {
        internal const string Take = "Take";
        internal const string Release = "Release";
        internal const string Probe = "Probe";
        internal const string Read = "ReadEpoch";
        internal const string Write = "WriteEpoch";

        private readonly object _gate = new object();
        private readonly List<StoreCall> _calls = new List<StoreCall>();
        private readonly Dictionary<string, Queue<Func<object>>> _steps = new Dictionary<string, Queue<Func<object>>>();
        private readonly Dictionary<string, long> _durableEpoch = new Dictionary<string, long>();
        private readonly Dictionary<string, string> _durableFence = new Dictionary<string, string>();

        internal void Durable(string execution, long epoch, string fence)
        {
            lock (_gate) { _durableEpoch[execution] = epoch; _durableFence[execution] = fence; }
        }

        internal long DurableEpoch(string execution)
        {
            lock (_gate) return Epoch(execution);
        }

        internal void Next(string operation, Func<object> step)
        {
            lock (_gate)
            {
                Queue<Func<object>> queue;
                if (!_steps.TryGetValue(operation, out queue)) { queue = new Queue<Func<object>>(); _steps.Add(operation, queue); }
                queue.Enqueue(step);
            }
        }

        internal void Next(string operation, ExclusionStatus status) { Next(operation, () => new ExclusionOutcome(status)); }

        internal List<StoreCall> Calls { get { lock (_gate) return new List<StoreCall>(_calls); } }

        internal int Count(string operation)
        {
            int count = 0;
            foreach (StoreCall call in Calls) if (call.Operation == operation) count++;
            return count;
        }

        internal string Sequence()
        {
            var names = new List<string>();
            foreach (StoreCall call in Calls) names.Add(call.Operation);
            return string.Join(",", names);
        }

        public ExclusionOutcome TakeExclusion(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            Func<object> step = Record(new StoreCall(Take, binding, 0, null, 0, cut, cancellation));
            return step != null ? (ExclusionOutcome)step() : new ExclusionOutcome(ExclusionStatus.Held);
        }

        public ExclusionOutcome ReleaseExclusion(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            Func<object> step = Record(new StoreCall(Release, binding, 0, null, 0, cut, cancellation));
            return step != null ? (ExclusionOutcome)step() : new ExclusionOutcome(ExclusionStatus.Released);
        }

        public ExclusionOutcome ProbeExclusion(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            Func<object> step = Record(new StoreCall(Probe, binding, 0, null, 0, cut, cancellation));
            return step != null ? (ExclusionOutcome)step() : new ExclusionOutcome(ExclusionStatus.Released);
        }

        public EpochRead ReadEpoch(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            Func<object> step = Record(new StoreCall(Read, binding, 0, null, 0, cut, cancellation));
            if (step != null) return (EpochRead)step();
            lock (_gate)
            {
                long epoch = Epoch(binding.ExecutionId);
                return epoch == 0 ? new EpochRead(EpochReadStatus.Absent, 0, null) : new EpochRead(EpochReadStatus.Found, epoch, _durableFence[binding.ExecutionId]);
            }
        }

        public EpochWrite WriteEpoch(ExecutionBinding binding, long epoch, string fence, long expectedEpoch, MonotonicCut cut, CancellationToken cancellation)
        {
            Func<object> step = Record(new StoreCall(Write, binding, epoch, fence, expectedEpoch, cut, cancellation));
            if (step != null) return (EpochWrite)step();
            lock (_gate)
            {
                if (expectedEpoch != Epoch(binding.ExecutionId)) return new EpochWrite(EpochWriteStatus.Conflict);
                _durableEpoch[binding.ExecutionId] = epoch;
                _durableFence[binding.ExecutionId] = fence;
                return new EpochWrite(EpochWriteStatus.Committed);
            }
        }

        // [Constraint] Commits the latest recorded write like the model, then runs `after` (a clock move inside it).
        internal Func<object> CommitThen(Action after)
        {
            return () =>
            {
                StoreCall last = null;
                foreach (StoreCall call in Calls) if (call.Operation == Write) last = call;
                lock (_gate) { _durableEpoch[last.Binding.ExecutionId] = last.Epoch; _durableFence[last.Binding.ExecutionId] = last.Fence; }
                after();
                return new EpochWrite(EpochWriteStatus.Committed);
            };
        }

        private long Epoch(string execution)
        {
            long epoch;
            return _durableEpoch.TryGetValue(execution, out epoch) ? epoch : 0;
        }

        private Func<object> Record(StoreCall call)
        {
            lock (_gate)
            {
                _calls.Add(call);
                Queue<Func<object>> queue;
                return _steps.TryGetValue(call.Operation, out queue) && queue.Count > 0 ? queue.Dequeue() : null;
            }
        }
    }
}
