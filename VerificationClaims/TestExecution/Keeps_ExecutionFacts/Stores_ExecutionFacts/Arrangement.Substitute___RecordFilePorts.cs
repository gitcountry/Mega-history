//◆ Forwards this unit's own file ports to the real Mechanism while recording each actual read range per instance.
//◆ Best-known arts: adapter over the real port; mechanical per-instance observation; one named local fault.
//◇ Minimal sufficiency: a forwarding record of actual offsets replaces a production counter, ETW or a watcher.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts;

namespace Mega.Tests.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts
{
    //◆ One actual crossing of the file read port: where it asked, how much it asked for and how much it received.
    internal sealed class ObservedRead
    {
        internal ObservedRead(long offset, int requested, int returned)
        { Offset = offset; Requested = requested; Returned = returned; }
        internal long Offset { get; }
        internal int Requested { get; }
        internal int Returned { get; }
    }

    //◆ Stands exactly where the unit's own composition puts RecordFiles, holding the real RecordFiles and the real
    //◆  files it returns. Every call reaches the real Mechanism unchanged except where a case names a fault, so the
    //◆  bytes, handles and exclusion under proof stay genuinely native.
    //◇ A fault or a reentrant call arranged here is controlled evidence about this Protocol's ordering. It is not
    //◇ proof that an operating-system call stalled, that a foreign process progressed, or that a callback joined.
    internal sealed class RecordFilePorts : IRecordFiles
    {
        private readonly RecordFiles _actual;
        //◆ One list per stream, so a Commands oracle and an Evidence oracle each measure only their own stream's
        //◆  crossings and neither can be satisfied by the other's traffic.
        private readonly List<ObservedRead> _reads = new List<ObservedRead>();
        private readonly List<ObservedRead> _evidenceReads = new List<ObservedRead>();
        private int _flushFaultsOwed;
        private int _evidenceFlushFaultsOwed;
        private bool _closeHeld;
        private int _appends;
        private int _evidenceAppends;
        private int _flushes;
        private IRecordControl _closeDuringAppend;
        private RecordStream _closeDuringAppendStream;
        private RecordCloseAnswer _closeDuringAppendAnswer;
        private Action _duringNextClose;
        private bool _expireAfterAppendOwed;
        private RecordStream _expireAfterAppendStream;
        private bool _expireNextSubmission;
        //◆ One stream+offset pair per named read-side standing, so the fault fires exactly where a case names it
        //◆  (the real next frame's head), never by counting crossings or any clock.
        private bool _expireReadOwed;
        private RecordStream _expireReadStream;
        private long _expireReadOffset;
        private bool _cancelReadOwed;
        private RecordStream _cancelReadStream;
        private long _cancelReadOffset;

        internal RecordFilePorts(TimeProvider time) { _actual = new RecordFiles(time); }

        internal IReadOnlyList<ObservedRead> Reads { get { return _reads; } }

        internal IReadOnlyList<ObservedRead> EvidenceReads { get { return _evidenceReads; } }

        internal void ForgetReads() { _reads.Clear(); _evidenceReads.Clear(); }

        //◆ Refuse exactly the next flush without reaching the real one, so the submitted bytes genuinely are not
        //◆  durable yet and the course must re-flush them before it may answer Existing.
        internal void FaultNextFlush() { _flushFaultsOwed = 1; }

        internal int FlushFaultsOwed { get { return _flushFaultsOwed; } }

        //◆ The same refusal for the Evidence stream's own next flush, counted separately so neither stream's
        //◆  arranged fault can be consumed by the other's traffic.
        internal void FaultNextEvidenceFlush() { _evidenceFlushFaultsOwed = 1; }

        internal int EvidenceFlushFaultsOwed { get { return _evidenceFlushFaultsOwed; } }

        //◆ Hold the close acknowledgement of every handle this adapter hands out as Owed, across as many attempts as
        //◆  occur, while still forwarding the real close each time. The hold is global to this adapter, not attached
        //◆  to one magically selected handle: it is simply withheld from whichever handles are asked to close while
        //◆  it stands. Only an explicit ReleaseHeldClose lets answers through again, so a held acknowledgement can
        //◆  never be consumed by an incidental second call.
        //◇ This is controlled evidence about this Protocol's retention and join ordering. It establishes nothing
        //◇ about operating-system custody: no handle is actually stuck here.
        internal void HoldNextCloseOwed() { _closeHeld = true; }

        internal bool CloseHeld { get { return _closeHeld; } }

        internal void ReleaseHeldClose() { _closeHeld = false; }

        //◆ Actual crossings of the write side, counted per stream: a re-flush with no further append is visible as a
        //◆ flush whose append count did not move. Flushes stay Commands-scoped and counted only there; the Evidence
        //◆ stream's own flush fault is armed and consumed independently of that count.
        internal int Appends { get { return _appends; } }

        internal int EvidenceAppends { get { return _evidenceAppends; } }

        internal int Flushes { get { return _flushes; } }

        //◆ Ask this course to close from inside its own next append to the named stream, while that append's operation
        //◆  is in flight. Naming the stream is what lets a case reach a Commands append or an Evidence one, since
        //◆  either may be the next append a course submits.
        internal void CloseDuringNextAppend(IRecordControl control, RecordStream stream)
        {
            _closeDuringAppend = control;
            _closeDuringAppendStream = stream;
        }

        internal RecordCloseAnswer CloseDuringAppendAnswer { get { return _closeDuringAppendAnswer; } }

        public FileOpenAnswer Open(ExecutionBinding binding, RecordStream stream, RecordOpenPurpose purpose,
            MonotonicCut cut, CancellationToken cancellation, out IRecordFile file)
        {
            IRecordFile inner;
            FileOpenAnswer answer = _actual.Open(binding, stream, purpose, cut, cancellation, out inner);
            file = inner == null ? null : new Port(this, inner, stream);
            return answer;
        }

        public FileOpenAnswer OpenRead(StorageRoot readRoot, ExecutionBinding binding, RecordStream stream,
            bool excludeWriters, MonotonicCut cut, CancellationToken cancellation, out IRecordFile file)
        {
            IRecordFile inner;
            FileOpenAnswer answer = _actual.OpenRead(readRoot, binding, stream, excludeWriters, cut, cancellation,
                out inner);
            file = inner == null ? null : new Port(this, inner, stream);
            return answer;
        }

        private void Record(RecordStream stream, long offset, int requested, int returned)
        {
            if (stream == RecordStream.Commands) _reads.Add(new ObservedRead(offset, requested, returned));
            else _evidenceReads.Add(new ObservedRead(offset, requested, returned));
        }

        private void CountAppend(RecordStream stream)
        {
            if (stream == RecordStream.Commands) _appends++;
            else _evidenceAppends++;
        }

        //◇ Both the count and the named fault belong to the Commands stream this adapter observes, so an Evidence
        //◇ flush can neither move the count nor consume a fault a case armed for Commands.
        private bool TakeFlushFault(RecordStream stream)
        {
            if (stream != RecordStream.Commands)
            {
                if (_evidenceFlushFaultsOwed <= 0) return false;
                _evidenceFlushFaultsOwed--;
                return true;
            }
            _flushes++;
            if (_flushFaultsOwed <= 0) return false;
            _flushFaultsOwed--;
            return true;
        }

        //◆ Run one supplied operation from inside the next handle close this adapter forwards, so a case positively
        //◆  reaches an overlap at that exact point: the course's own cleanup is part-way through closing a handle
        //◆  whose end nobody has observed when the second operation arrives. One-shot, consumed before it runs.
        //◇ The overlap is reentrant on this one thread, so the interleaving is reached deterministically and never by
        //◇ a sleep, a clock ordinal or a hoped-for scheduling order. It is controlled evidence about this Protocol's
        //◇ own ordering; a true multithreaded race remains a separate obligation.
        internal void RunDuringNextClose(Action overlap) { _duringNextClose = overlap; }

        private void RunOverlapDuringClose()
        {
            Action overlap = _duringNextClose;
            if (overlap == null) return;
            _duringNextClose = null;
            overlap();
        }

        //◆ Make this stream's very next native submission, after its NEXT successful Append completes, answer as
        //◆  an already-lapsed cut: no clock is read and nothing sleeps, so a multi-frame copy meets an honest
        //◆  Expired mid-copy deterministically, under the SAME original cut the caller supplied. One-shot: armed
        //◆  once, consumed once.
        //◇ This is controlled evidence about this Protocol's own ordering, not a genuine operating-system stall.
        internal void ExpireAfterNextAppend(RecordStream stream)
        {
            _expireAfterAppendOwed = true;
            _expireAfterAppendStream = stream;
        }

        private void ArmExpiryIfOwed(RecordStream stream, FileWriteAnswer appended)
        {
            if (!_expireAfterAppendOwed || stream != _expireAfterAppendStream
                || appended.Standing != FileIoStanding.Completed) return;
            _expireAfterAppendOwed = false;
            _expireNextSubmission = true;
        }

        private bool TakeExpiry(RecordStream stream)
        {
            if (!_expireNextSubmission || stream != _expireAfterAppendStream) return false;
            _expireNextSubmission = false;
            return true;
        }

        //◆ Refuse the next crossing at the named stream and offset; every other crossing still reaches the native file.
        //◇ Controlled protocol evidence, not a kernel stall or elapsed clock.
        internal void ExpireReadAt(RecordStream stream, long offset)
        {
            _expireReadOwed = true;
            _expireReadStream = stream;
            _expireReadOffset = offset;
        }

        //◆ The same boundary-armed fault, answering the distinct Cancelled standing instead of Expired, so a case
        //◆  can assert its own named precedence without reusing or conflating the Expired path.
        internal void CancelReadAt(RecordStream stream, long offset)
        {
            _cancelReadOwed = true;
            _cancelReadStream = stream;
            _cancelReadOffset = offset;
        }

        private bool TakeReadExpiry(RecordStream stream, long offset)
        {
            if (!_expireReadOwed || stream != _expireReadStream || offset != _expireReadOffset) return false;
            _expireReadOwed = false;
            return true;
        }

        private bool TakeReadCancellation(RecordStream stream, long offset)
        {
            if (!_cancelReadOwed || stream != _cancelReadStream || offset != _cancelReadOffset) return false;
            _cancelReadOwed = false;
            return true;
        }

        private void RunCloseDuringAppend(RecordStream stream, MonotonicCut cut, CancellationToken cancellation)
        {
            IRecordControl control = _closeDuringAppend;
            if (control == null || stream != _closeDuringAppendStream) return;
            _closeDuringAppend = null;
            _closeDuringAppendAnswer = control.Close(cut, cancellation);
        }

        private sealed class Port : IRecordFile
        {
            private readonly RecordFilePorts _owner;
            private readonly IRecordFile _inner;
            private readonly RecordStream _stream;

            internal Port(RecordFilePorts owner, IRecordFile inner, RecordStream stream)
            { _owner = owner; _inner = inner; _stream = stream; }

            public FileReadAnswer ReadAt(long offset, int maximumBytes, MonotonicCut cut,
                CancellationToken cancellation)
            {
                if (_owner.TakeExpiry(_stream))
                    return new FileReadAnswer(FileIoStanding.Expired, RecordFault.None, -1,
                        default(ImmutableArray<byte>));
                if (_owner.TakeReadExpiry(_stream, offset))
                    return new FileReadAnswer(FileIoStanding.Expired, RecordFault.None, -1,
                        default(ImmutableArray<byte>));
                if (_owner.TakeReadCancellation(_stream, offset))
                    return new FileReadAnswer(FileIoStanding.Cancelled, RecordFault.None, -1,
                        default(ImmutableArray<byte>));
                FileReadAnswer answer = _inner.ReadAt(offset, maximumBytes, cut, cancellation);
                _owner.Record(_stream, offset, maximumBytes, answer.Bytes.IsDefault ? 0 : answer.Bytes.Length);
                return answer;
            }

            public FileWriteAnswer Append(ImmutableArray<byte> completeFrame, MonotonicCut cut,
                CancellationToken cancellation)
            {
                _owner.RunCloseDuringAppend(_stream, cut, cancellation);
                if (_owner.TakeExpiry(_stream))
                    return new FileWriteAnswer(FileIoStanding.Expired, RecordFault.None, -1, false);
                _owner.CountAppend(_stream);
                FileWriteAnswer answer = _inner.Append(completeFrame, cut, cancellation);
                _owner.ArmExpiryIfOwed(_stream, answer);
                return answer;
            }

            public FileWriteAnswer FlushThrough(long observedEnd, MonotonicCut cut, CancellationToken cancellation)
            {
                if (_owner.TakeFlushFault(_stream))
                    return new FileWriteAnswer(FileIoStanding.Failed, RecordFault.IoFailure, observedEnd, false);
                return _inner.FlushThrough(observedEnd, cut, cancellation);
            }

            public FileWriteAnswer TruncateIncomplete(long observedLength, long retainedEnd, MonotonicCut cut,
                CancellationToken cancellation)
            {
                return _inner.TruncateIncomplete(observedLength, retainedEnd, cut, cancellation);
            }

            public ReaderCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
            {
                _owner.RunOverlapDuringClose();
                ReaderCloseAnswer answer = _inner.Close(cut, cancellation);
                return _owner.CloseHeld
                    ? new ReaderCloseAnswer(ReaderCloseStatus.Owed, RecordFault.IoFailure) : answer;
            }
        }
    }
}
