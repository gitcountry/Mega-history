//◆ Scope: Forward healthy Record file calls while counting them and scripting exact faults.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Keeps_ExecutionFacts.Appends_ExecutionRecord;

namespace Mega.Tests.TestExecution.Keeps_ExecutionFacts.Appends_ExecutionRecord
{
    internal sealed class ObservedRead
    {
        internal ObservedRead(long offset, int requested, int returned)
        { Offset = offset; Requested = requested; Returned = returned; }
        internal long Offset { get; }
        internal int Requested { get; }
        internal int Returned { get; }
    }

    //◆ Scope:        Intercept the owning file port and forward healthy submissions to real RecordFiles.
    internal sealed class RecordFilePorts : IRecordFiles
    {
        private readonly RecordFiles _actual;
        //◆ Invariant:    Count read ranges independently for the two streams.
        private readonly List<ObservedRead> _reads = new List<ObservedRead>();
        private readonly List<ObservedRead> _evidenceReads = new List<ObservedRead>();
        private int _flushFaultsOwed;
        private int _evidenceFlushFaultsOwed;
        private bool _closeHeld;
        private int _appends;
        private int _evidenceAppends;
        private int _flushes;
        private int _evidenceFlushes;
        private int _evidenceOpens;
        private IRecordControl _closeDuringAppend;
        private RecordStream _closeDuringAppendStream;
        private RecordCloseAnswer _closeDuringAppendAnswer;
        private Action _duringNextClose;
        private Action _duringNextAppend;
        private RecordStream _duringNextAppendStream;
        private bool _openReadFaultOwed;
        private RecordStream _openReadFaultStream;
        private bool _expireAfterAppendOwed;
        private RecordStream _expireAfterAppendStream;
        private bool _expireNextSubmission;
        //◆ Invariant:    A configured read fault matches exactly one stream and offset.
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

        //◆ Invariant:    Refuse the next Commands flush without forwarding it.
        internal void FaultNextFlush() { _flushFaultsOwed = 1; }

        internal int FlushFaultsOwed { get { return _flushFaultsOwed; } }

        //◆ Invariant:    The Evidence flush refusal is independent of Commands.
        internal void FaultNextEvidenceFlush() { _evidenceFlushFaultsOwed = 1; }

        internal int EvidenceFlushFaultsOwed { get { return _evidenceFlushFaultsOwed; } }

        //◆ BoundInference:
        //◆   From:       The substitute's Owed after forwarding Close.
        //◆   Warrants:   Record receives an unconfirmed close while the real answer is withheld.
        //◆   LeavesOpen: Whether the native close released the handle.
        internal void HoldNextCloseOwed() { _closeHeld = true; }

        internal bool CloseHeld { get { return _closeHeld; } }

        internal void ReleaseHeldClose() { _closeHeld = false; }

        //◆ Invariant:    Count Append and Flush separately so re-flush without a new append is visible, and count the
        //◆               two streams independently so one stream's silence is its own fact.
        internal int Appends { get { return _appends; } }

        internal int EvidenceAppends { get { return _evidenceAppends; } }

        internal int Flushes { get { return _flushes; } }

        internal int EvidenceFlushes { get { return _evidenceFlushes; } }

        //◆ Invariant:    Count every Evidence open request, writer or read-only, before it is forwarded or refused.
        internal int EvidenceOpens { get { return _evidenceOpens; } }

        //◆ Invariant:    The reentrant close runs inside the next named stream append, while the protocol still owns
        //◆               the slot.
        internal void CloseDuringNextAppend(IRecordControl control, RecordStream stream)
        {
            _closeDuringAppend = control;
            _closeDuringAppendStream = stream;
        }

        internal RecordCloseAnswer CloseDuringAppendAnswer { get { return _closeDuringAppendAnswer; } }

        public FileOpenAnswer Open(ExecutionBinding binding, RecordStream stream, RecordOpenPurpose purpose,
            bool createMissing, MonotonicCut cut, CancellationToken cancellation, out IRecordFile file)
        {
            if (stream == RecordStream.Evidence) _evidenceOpens++;
            IRecordFile inner;
            FileOpenAnswer answer = _actual.Open(binding, stream, purpose, createMissing, cut, cancellation,
                out inner);
            file = inner == null ? null : new Port(this, inner, stream);
            return answer;
        }

        //◆ Invariant:    Refuse the next read-only open of the named stream with IoFailure without forwarding it. The
        //◆               other stream and every writer handle stay real.
        internal void FaultNextOpenRead(RecordStream stream)
        {
            _openReadFaultOwed = true;
            _openReadFaultStream = stream;
        }

        internal bool OpenReadFaultOwed { get { return _openReadFaultOwed; } }

        //◆ Invariant:    The overlap runs inside the next named stream append, while the protocol still owns that
        //◆               stream's slot.
        internal void RunDuringNextAppend(RecordStream stream, Action overlap)
        {
            _duringNextAppend = overlap;
            _duringNextAppendStream = stream;
        }

        public FileOpenAnswer OpenRead(StorageRoot readRoot, ExecutionBinding binding, RecordStream stream,
            bool excludeWriters, MonotonicCut cut, CancellationToken cancellation, out IRecordFile file)
        {
            if (stream == RecordStream.Evidence) _evidenceOpens++;
            if (_openReadFaultOwed && stream == _openReadFaultStream)
            {
                _openReadFaultOwed = false;
                file = null;
                return new FileOpenAnswer(FileIoStanding.Failed, RecordFault.IoFailure, -1);
            }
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

        private bool TakeFlushFault(RecordStream stream)
        {
            if (stream != RecordStream.Commands)
            {
                _evidenceFlushes++;
                if (_evidenceFlushFaultsOwed <= 0) return false;
                _evidenceFlushFaultsOwed--;
                return true;
            }
            _flushes++;
            if (_flushFaultsOwed <= 0) return false;
            _flushFaultsOwed--;
            return true;
        }

        //◆ Invariant:    Invoke the arranged contender inside the next forwarded handle close to reach the owed-cleanup
        //◆               interleaving.
        internal void RunDuringNextClose(Action overlap) { _duringNextClose = overlap; }

        private void RunOverlapDuringClose()
        {
            Action overlap = _duringNextClose;
            if (overlap == null) return;
            _duringNextClose = null;
            overlap();
        }

        //◆ Invariant:    Arm the expiry after a real successful append, so the next crossing sees it rather than the
        //◆               append itself.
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

        internal void ExpireReadAt(RecordStream stream, long offset)
        {
            _expireReadOwed = true;
            _expireReadStream = stream;
            _expireReadOffset = offset;
        }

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

        private void RunOverlapDuringAppend(RecordStream stream)
        {
            Action overlap = _duringNextAppend;
            if (overlap == null || stream != _duringNextAppendStream) return;
            _duringNextAppend = null;
            overlap();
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
                _owner.RunOverlapDuringAppend(_stream);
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
