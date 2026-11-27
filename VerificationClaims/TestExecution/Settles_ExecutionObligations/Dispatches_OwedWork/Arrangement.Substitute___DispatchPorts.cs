//◆ Scope: Scripts the record read, the recovery and the folder/exclusion ports one dispatch pass receives.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    //◆ Scope:
    //◆   Covers:     Return the exact scripted activation answer for an observed name.
    //◆   Excludes:   Record decoding and durable facts.
    internal sealed class ScriptedRecordRead : IRecordRead
    {
        private readonly object _gate = new object();
        private readonly Dictionary<string, ActivationRead> _answers =
            new Dictionary<string, ActivationRead>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _asked = new List<string>();

        internal IReadOnlyList<string> Asked { get { lock (_gate) return _asked.ToArray(); } }

        internal void Validates(string observed, ExecutionBinding binding)
        {
            Validates(observed, binding, null);
        }

        internal void Validates(string observed, ExecutionBinding binding, ParticipantIdentity host)
        {
            lock (_gate)
                _answers[observed] = new ActivationRead(RecordReadStatus.Read, RecordFault.None,
                    new ActivationSnapshot(binding, null, null, null, null, null, host, null, null, 0, null), null);
        }

        internal void Answers(string observed, RecordReadStatus status, RecordFault fault = RecordFault.None,
            bool unsupportedFormat = false)
        {
            lock (_gate)
                _answers[observed] = new ActivationRead(status, fault, null, null, unsupportedFormat);
        }

        public string ExecutionFolderKey(string executionId)
        {
            throw new InvalidOperationException("dispatch discovers activations by observed name, never by key");
        }

        public ActivationRead DiscoverActivation(StorageRoot root, string executionId, MonotonicCut cut,
            CancellationToken cancellation)
        { throw new System.NotSupportedException("dispatch must use first activation discovery"); }

        public ActivationRead DiscoverFirstActivation(StorageRoot root, string executionId, MonotonicCut cut,
            CancellationToken cancellation)
        {
            lock (_gate)
            {
                _asked.Add(executionId);
                ActivationRead answer;
                if (_answers.TryGetValue(executionId, out answer)) return answer;
                return new ActivationRead(RecordReadStatus.NoActivation, RecordFault.None, null, null);
            }
        }

        public ActivationRead ReadActivation(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut,
            CancellationToken cancellation)
        { throw new NotSupportedException("a dispatch pass reads no activation by binding"); }

        public SourceRead ReadSources(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut,
            CancellationToken cancellation)
        { throw new NotSupportedException("a dispatch pass reads no sources"); }

        public ReleaseRead ReadReleasedHandoff(ExecutionBinding binding, RecordPrefix commands, MonotonicCut cut,
            CancellationToken cancellation)
        { throw new NotSupportedException("a dispatch pass reads no released handoff"); }

        public RecordReadStatus OpenCommands(StorageRoot readRoot, RecordPrefix prefix,
            out ICommandFactReader reader, MonotonicCut cut, CancellationToken cancellation)
        { throw new NotSupportedException("a dispatch pass opens no commands reader"); }

        public RecordReadStatus OpenEvidence(StorageRoot readRoot, RecordPrefix prefix,
            out IEvidenceFactReader reader, out RecordFault fault, out ReaderCloseAnswer close, MonotonicCut cut, CancellationToken cancellation)
        {
            fault = RecordFault.None;
            close = null; throw new NotSupportedException("a dispatch pass opens no evidence reader"); }
    }

    //◆ Scope:
    //◆   Covers:     Record exact reconciliation bindings, return the scripted answers in order and hold one call when
    //◆               requested.
    //◆   Excludes:   Opening, recovering or publishing a real execution.
    internal sealed class ScriptedRecovery : IRecovery
    {
        private static readonly TimeSpan HoldBound = TimeSpan.FromSeconds(30);
        private readonly ManualResetEventSlim _release = new ManualResetEventSlim(true);
        private readonly ManualResetEventSlim _entered = new ManualResetEventSlim(false);
        private readonly object _gate = new object();
        private readonly Dictionary<string, Queue<ReconcileAnswer>> _answers =
            new Dictionary<string, Queue<ReconcileAnswer>>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _asked = new List<string>();
        private readonly List<ReconcileRequest> _requests = new List<ReconcileRequest>();
        private int _holdExpired;

        internal bool HoldExpired { get { return Volatile.Read(ref _holdExpired) != 0; } }

        internal IReadOnlyList<string> Asked { get { lock (_gate) return _asked.ToArray(); } }

        internal ParticipantIdentity HostAskedFor(string executionId)
        {
            lock (_gate)
            {
                for (int i = _requests.Count - 1; i >= 0; i--)
                {
                    ReconcileRequest asked = _requests[i];
                    if (string.Equals(asked.Binding.ExecutionId, executionId, StringComparison.OrdinalIgnoreCase))
                        return asked.ActivatedHost;
                }
                return null;
            }
        }

        internal int AskedFor(string executionId)
        {
            lock (_gate)
            {
                int count = 0;
                for (int i = 0; i < _asked.Count; i++)
                    if (string.Equals(_asked[i], executionId, StringComparison.OrdinalIgnoreCase)) count++;
                return count;
            }
        }

        internal void Answers(string executionId, ReconcileStatus status, bool nativeCustodyOwed)
        {
            lock (_gate)
            {
                Queue<ReconcileAnswer> queued;
                if (!_answers.TryGetValue(executionId, out queued))
                {
                    queued = new Queue<ReconcileAnswer>();
                    _answers[executionId] = queued;
                }
                queued.Enqueue(new ReconcileAnswer(status, ImmutableArray<ReconcilePending>.Empty,
                    nativeCustodyOwed, "scripted"));
            }
        }

        //◆ BoundInference:
        //◆   From:       A scripted answer names its owed obligation.
        //◆   Warrants:   The dispatcher can classify the structural obligation alongside the answer standing. Reason
        //◆               text alone does not supply it.
        internal void Owes(string executionId, ReconcileStatus status, ReconcilePending owed,
            bool nativeCustodyOwed)
        {
            lock (_gate)
            {
                Queue<ReconcileAnswer> queued;
                if (!_answers.TryGetValue(executionId, out queued))
                {
                    queued = new Queue<ReconcileAnswer>();
                    _answers[executionId] = queued;
                }
                queued.Enqueue(new ReconcileAnswer(status,
                    ImmutableArray.Create(owed, ReconcilePending.NativeCustodyOwed), nativeCustodyOwed,
                    "scripted owed"));
            }
        }

        internal void Hold() { _release.Reset(); }
        internal void Release() { _release.Set(); }
        //◆ BoundInference:
        //◆   From:       The port-entry wait succeeds.
        //◆   Warrants:   A reconcile call actually entered the substitute.
        internal bool AwaitEntered() { return _entered.Wait(HoldBound); }

        public ReconcileAnswer ReconcileExecution(ReconcileRequest request, CancellationToken cancellation)
        {
            ReconcileAnswer answer;
            lock (_gate)
            {
                _asked.Add(request.Binding.ExecutionId);
                _requests.Add(request);
                Queue<ReconcileAnswer> queued;
                if (!_answers.TryGetValue(request.Binding.ExecutionId, out queued) || queued.Count == 0)
                    answer = new ReconcileAnswer(ReconcileStatus.Settled, ImmutableArray<ReconcilePending>.Empty,
                        false, "scripted default");
                else answer = queued.Count == 1 ? queued.Peek() : queued.Dequeue();
            }
            _entered.Set();
            if (!_release.Wait(HoldBound)) Volatile.Write(ref _holdExpired, 1);
            return answer;
        }

        public ImmutableArray<ExecutionBinding> ReadRetainedBindings()
        { throw new NotSupportedException("a dispatch pass reads no retained bindings"); }

        public ReconcileAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        { throw new NotSupportedException("a dispatch pass never retires recovery"); }
    }

    //◆ Scope:
    //◆   Covers:     Script the dispatcher's folder page and exclusion answers.
    //◆   Excludes:   Filesystem work, native exclusion and actual folder enumeration, which the DispatchFiles cases
    //◆               exercise.
    internal sealed class ScriptedDispatchFiles : IDispatchFolders, IWorkerExclusion
    {
        private readonly object _gate = new object();
        private readonly Queue<ExecutionFolderPage> _pages = new Queue<ExecutionFolderPage>();
        private readonly List<string> _cursors = new List<string>();
        private readonly List<int> _bounds = new List<int>();

        private int _waiterCloses;

        internal WorkerExclusionStanding Run { get; set; }
        internal WorkerExclusionStanding Waiter { get; set; }
        internal ReaderCloseStatus WaiterClose { get; set; }
        internal int Reads { get { lock (_gate) return _cursors.Count; } }
        internal int WaiterCloses { get { lock (_gate) return _waiterCloses; } }
        internal IReadOnlyList<string> Cursors { get { lock (_gate) return _cursors.ToArray(); } }
        internal IReadOnlyList<int> Bounds { get { lock (_gate) return _bounds.ToArray(); } }

        internal ScriptedDispatchFiles()
        {
            Run = WorkerExclusionStanding.Held;
            Waiter = WorkerExclusionStanding.Held;
            WaiterClose = ReaderCloseStatus.Retired;
        }

        internal void Pages(ImmutableArray<string> names, string next, bool complete, bool partial)
        {
            lock (_gate) _pages.Enqueue(new ExecutionFolderPage(names, next, complete, partial, null));
        }

        public ExecutionFolderPage Read(StorageRoot root, string after, int maximumItems, MonotonicCut cut,
            CancellationToken cancellation)
        {
            lock (_gate)
            {
                _cursors.Add(after);
                _bounds.Add(maximumItems);
                if (_pages.Count == 0)
                    return new ExecutionFolderPage(ImmutableArray<string>.Empty, after, true, false, null);
                return _pages.Dequeue();
            }
        }

        public WorkerExclusionStanding AcquireRun(MonotonicCut cut, CancellationToken cancellation)
        { return Run; }

        public WorkerExclusionStanding AcquireWaiter(MonotonicCut cut, CancellationToken cancellation)
        { return Waiter; }

        public ReaderCloseAnswer CloseWaiter(MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate) _waiterCloses++;
            return new ReaderCloseAnswer(WaiterClose,
                WaiterClose == ReaderCloseStatus.Retired ? RecordFault.None : RecordFault.IoFailure);
        }
    }

    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Use neutral timestamp reads and only an explicit Advance to lapse time.
    //◇   Because:    Incidental extra reads cannot move the case's intended expiry to a different operation.
    internal sealed class AdvanceableDispatchClock : TimeProvider
    {
        private readonly object _gate = new object();
        private long _now = 1_000_000_000L;

        public override long TimestampFrequency { get { return TimeSpan.TicksPerSecond; } }

        public override long GetTimestamp() { lock (_gate) return _now; }

        internal void Advance(TimeSpan by) { lock (_gate) _now += by.Ticks; }

        public override DateTimeOffset GetUtcNow() { return new DateTimeOffset(2026, 11, 6, 0, 0, 0, TimeSpan.Zero); }

        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        { throw new NotSupportedException("this clock creates no timer"); }
    }

    //◆ Invariant:    Record the exact request cut and evaluate it against the supplied clock. This substitute answers
    //◆               Expired only when that cut actually lapses.
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Invoke the before-read hook with the current execution identity.
    //◇   Because:    The case places expiry by scenario rather than by clock-read ordinal. The substitute still
    //◇               measures the actual cut.
    internal sealed class CutHonoringRecovery : IRecovery
    {
        private readonly object _gate = new object();
        private readonly TimeProvider _clock;
        private readonly Dictionary<string, ReconcileAnswer> _answers =
            new Dictionary<string, ReconcileAnswer>(StringComparer.OrdinalIgnoreCase);
        private readonly List<MonotonicCut> _asked = new List<MonotonicCut>();

        internal CutHonoringRecovery(TimeProvider clock) { _clock = clock; }

        internal IReadOnlyList<MonotonicCut> Asked { get { lock (_gate) return _asked.ToArray(); } }

        internal Action<string> BeforeCutReading { get; set; }

        internal void Answers(string executionId, ReconcileStatus status)
        {
            lock (_gate)
                _answers[executionId] = new ReconcileAnswer(status, ImmutableArray<ReconcilePending>.Empty, false,
                    "cut-honoring");
        }

        public ReconcileAnswer ReconcileExecution(ReconcileRequest request, CancellationToken cancellation)
        {
            lock (_gate) _asked.Add(request.Cut);
            Action<string> before = BeforeCutReading;
            if (before != null) before(request.Binding.ExecutionId);
            CutEnd end = request.Cut.End(_clock.GetElapsedTime(request.Cut.EntryTimestamp),
                cancellation.IsCancellationRequested);
            if (end != CutEnd.None)
                return new ReconcileAnswer(
                    end == CutEnd.Expired ? ReconcileStatus.Expired : ReconcileStatus.Cancelled,
                    ImmutableArray<ReconcilePending>.Empty, false, "the cut this request carried has actually ended");
            lock (_gate)
            {
                ReconcileAnswer answer;
                if (_answers.TryGetValue(request.Binding.ExecutionId, out answer)) return answer;
                return new ReconcileAnswer(ReconcileStatus.Settled, ImmutableArray<ReconcilePending>.Empty, false,
                    "cut-honoring default");
            }
        }

        public ImmutableArray<ExecutionBinding> ReadRetainedBindings()
        { throw new NotSupportedException("a dispatch pass reads no retained bindings"); }

        public ReconcileAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        { throw new NotSupportedException("a dispatch pass never retires recovery"); }
    }
}
