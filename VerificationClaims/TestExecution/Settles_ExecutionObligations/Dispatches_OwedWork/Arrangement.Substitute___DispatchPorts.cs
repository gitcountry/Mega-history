//◆ Scripts the record read, the recovery and the folder/exclusion ports one dispatch pass receives.
//◆ Best-known arts: recording test double; deterministic rendezvous rather than timing.
//◇ Minimal sufficiency: one scripted answer per execution and one bounded hold; no record, worker or OS model.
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
    //◆ A scripted reader, not a record: it decodes nothing and proves no durable fact. It answers the exact
    //◆ ActivationRead a case registered for an observed name, so a case can establish a validated binding, a
    //◆ healthy absence and an untrusted read without writing record bytes.
    internal sealed class ScriptedRecordRead : IRecordRead
    {
        private readonly object _gate = new object();
        private readonly Dictionary<string, ActivationRead> _answers =
            new Dictionary<string, ActivationRead>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _asked = new List<string>();

        internal IReadOnlyList<string> Asked { get { lock (_gate) return _asked.ToArray(); } }

        //◆ The validated binding this reader hands back for that name; the folder name itself never becomes one.
        internal void Validates(string observed, ExecutionBinding binding)
        {
            lock (_gate)
                _answers[observed] = new ActivationRead(RecordReadStatus.Read, RecordFault.None,
                    new ActivationSnapshot(binding, null, null, null, null, null, null, null, null, 0, null), null);
        }

        internal void Answers(string observed, RecordReadStatus status)
        {
            lock (_gate)
                _answers[observed] = new ActivationRead(status, RecordFault.None, null, null);
        }

        public ActivationRead DiscoverActivation(StorageRoot root, string executionId, MonotonicCut cut,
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

        //◆ Unreached by a dispatch pass: verified by inspection of RunDispatch, which reads only
        //◆ DiscoverActivation, not a claim about timing. A call here would be an accidental new dependency.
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

    //◆ A scripted recovery, not a reconciliation: nothing is opened, recovered or published here, so no case
    //◆ using it claims actual recovery. It records the exact bindings it was asked for, answers the scripted
    //◆ answers of that execution in order, and can hold one call open until the case releases it.
    internal sealed class ScriptedRecovery : IRecovery
    {
        //◆ Every hold ends: a case that fails before releasing cannot leave a dispatch pass blocked for ever.
        private static readonly TimeSpan HoldBound = TimeSpan.FromSeconds(30);
        private readonly ManualResetEventSlim _release = new ManualResetEventSlim(true);
        private readonly ManualResetEventSlim _entered = new ManualResetEventSlim(false);
        private readonly object _gate = new object();
        private readonly Dictionary<string, Queue<ReconcileAnswer>> _answers =
            new Dictionary<string, Queue<ReconcileAnswer>>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _asked = new List<string>();

        internal IReadOnlyList<string> Asked { get { lock (_gate) return _asked.ToArray(); } }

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

        //◆ Queued in call order, so one execution can answer Pending once and settle on a later invocation.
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

        //◆ An answer that also NAMES its own owed obligation, which is the shape a real reconcile gives an
        //◆ obligation it cannot advance. The named set is the structural signal a pass classifies on, so a
        //◆ case establishes it here rather than relying on a status or a reason text alone.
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
        //◆ Waits until a reconcile call actually entered this port, so a case never asserts about a pass that
        //◆ has not reached it; false means it never arrived.
        internal bool AwaitEntered() { return _entered.Wait(HoldBound); }

        public ReconcileAnswer ReconcileExecution(ReconcileRequest request, CancellationToken cancellation)
        {
            ReconcileAnswer answer;
            lock (_gate)
            {
                _asked.Add(request.Binding.ExecutionId);
                Queue<ReconcileAnswer> queued;
                if (!_answers.TryGetValue(request.Binding.ExecutionId, out queued) || queued.Count == 0)
                    answer = new ReconcileAnswer(ReconcileStatus.Settled, ImmutableArray<ReconcilePending>.Empty,
                        false, "scripted default");
                else answer = queued.Count == 1 ? queued.Peek() : queued.Dequeue();
            }
            _entered.Set();
            _release.Wait(HoldBound);
            return answer;
        }

        //◆ Unreached by a dispatch pass: verified by inspection of RunDispatch, which asks only for a
        //◆ reconcile. Retained bindings and recovery retirement belong to the process root, not to this pass.
        public ImmutableArray<ExecutionBinding> ReadRetainedBindings()
        { throw new NotSupportedException("a dispatch pass reads no retained bindings"); }

        public ReconcileAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        { throw new NotSupportedException("a dispatch pass never retires recovery"); }
    }

    //◆ Scripts the two own-unit ports a dispatch pass receives, so a case can establish an exact page profile
    //◆ and an exact exclusion standing. It performs no file operation: the real native exclusion and the real
    //◆ folder enumeration are proved against real files in this unit's DispatchFiles cases.
    internal sealed class ScriptedDispatchFiles : IExecutionFolders, IWorkerExclusion
    {
        private readonly object _gate = new object();
        private readonly Queue<ExecutionFolderPage> _pages = new Queue<ExecutionFolderPage>();
        private readonly List<string> _cursors = new List<string>();
        private readonly List<int> _bounds = new List<int>();

        private int _runCloses;
        private int _waiterCloses;

        internal WorkerExclusionStanding Run { get; set; }
        internal WorkerExclusionStanding Waiter { get; set; }
        //◆ The answer this port gives when the dispatcher releases its queued place, so a case can establish a
        //◆ release that did not end and observe what the pass discloses about it.
        internal ReaderCloseStatus WaiterClose { get; set; }
        internal int Reads { get { lock (_gate) return _cursors.Count; } }
        //◆ Counted so a case can establish that a pass does not give its Run place back.
        internal int RunCloses { get { lock (_gate) return _runCloses; } }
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

        public ReaderCloseAnswer CloseRun(MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate) _runCloses++;
            return new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None);
        }

        public ReaderCloseAnswer CloseWaiter(MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate) _waiterCloses++;
            return new ReaderCloseAnswer(WaiterClose,
                WaiterClose == ReaderCloseStatus.Retired ? RecordFault.None : RecordFault.IoFailure);
        }
    }

    //◆ A neutral clock: GetTimestamp only ever reads its current reading, and the one other thing a case may
    //◆  do to it is Advance, an explicit jump stated in real elapsed time. It schedules no lapse at any read
    //◆  ordinal itself, so an incidental extra read anywhere can never move a fault to the wrong step.
    //◇ Minimal sufficiency: one neutral reading plus one explicit advance; reimplemented locally rather than
    //◇ referenced from this root's other existing stepping clocks, so this unit imports no other unit's test
    //◇ fixture just for a clock.
    internal sealed class AdvanceableDispatchClock : TimeProvider
    {
        private readonly object _gate = new object();
        private long _now = 1_000_000_000L;

        public override long TimestampFrequency { get { return TimeSpan.TicksPerSecond; } }

        public override long GetTimestamp() { lock (_gate) return _now; }

        //◆ Jumps this reading forward by a real amount of elapsed time, named here rather than counted: the
        //◆  caller states WHEN it means by calling this, never by which numbered read happens to occur.
        internal void Advance(TimeSpan by) { lock (_gate) _now += by.Ticks; }

        public override DateTimeOffset GetUtcNow() { return new DateTimeOffset(2026, 11, 6, 0, 0, 0, TimeSpan.Zero); }

        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        { throw new NotSupportedException("this clock creates no timer"); }
    }

    //◆ A scripted recovery that first asks the SAME cut its request actually carries whether it has genuinely
    //◆  lapsed against the one clock it was given, and answers Expired only when that real measurement says
    //◆  so -- never a canned Expired under a cut this clock can still show healthy. Every asked cut is
    //◆  recorded, so a case can verify the SAME cut WorkDispatch received is what reached this port.
    //◇ BeforeCutReading is the one narrow hook a case uses to place its own scenario knowledge (which named
    //◇ execution, if any, is where a real lapse belongs) immediately before this port measures the cut; the
    //◇ measurement itself and the Expired/Settled answer it produces remain this substitute's own, genuine
    //◇ and unscripted.
    internal sealed class CutHonoringRecovery : IRecovery
    {
        private readonly object _gate = new object();
        private readonly TimeProvider _clock;
        private readonly Dictionary<string, ReconcileAnswer> _answers =
            new Dictionary<string, ReconcileAnswer>(StringComparer.OrdinalIgnoreCase);
        private readonly List<MonotonicCut> _asked = new List<MonotonicCut>();

        internal CutHonoringRecovery(TimeProvider clock) { _clock = clock; }

        internal IReadOnlyList<MonotonicCut> Asked { get { lock (_gate) return _asked.ToArray(); } }

        //◆ Invoked with the execution id this call is actually about, before this port reads the clock at all.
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

        //◆ Unreached by a dispatch pass, same as ScriptedRecovery above.
        public ImmutableArray<ExecutionBinding> ReadRetainedBindings()
        { throw new NotSupportedException("a dispatch pass reads no retained bindings"); }

        public ReconcileAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        { throw new NotSupportedException("a dispatch pass never retires recovery"); }
    }
}
