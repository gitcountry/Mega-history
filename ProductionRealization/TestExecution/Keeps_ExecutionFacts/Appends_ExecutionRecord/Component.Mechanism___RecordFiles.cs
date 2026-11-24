//◆ Scope: Opens Record readers and writers and owns each handle's I/O, flush, repair and close.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecution.Keeps_ExecutionFacts.Appends_ExecutionRecord
{
    internal sealed class RecordFiles : IRecordFiles
    {
        //◇ CiteReliedOnFact:
        //◇   Source:     Windows sharing and lock violation errors.
        //◇   Fact:       These identify a competing holder. Other open errors leave custody indeterminate.
        private const int SharingViolation = 32;
        private const int LockViolation = 33;

        private readonly TimeProvider _time;

        internal RecordFiles(TimeProvider time) { _time = time; }

        //◆ Invariant:    The writer excludes other writers and admits readers. A recovery open takes the same exclusion
        //◆               and can authorize a later proven torn-tail repair.
        //◆ Invariant:    Only a create-mode open makes the execution directory or the stream file. Existing-only takes
        //◆               what is already there, so an absent file and an absent or unreachable origin keep their own
        //◆               distinct standings instead of a generic failure. Create mode keeps its established mapping.
        public FileOpenAnswer Open(ExecutionBinding binding, RecordStream stream, RecordOpenPurpose purpose,
            bool createMissing, MonotonicCut cut, CancellationToken cancellation, out IRecordFile file)
        {
            file = null;
            if (!RecordNames.ValidExecutionId(binding.ExecutionId) || binding.Root == null
                || string.IsNullOrEmpty(binding.Root.Identity))
                return new FileOpenAnswer(FileIoStanding.Failed, RecordFault.Invalid, 0);
            string folder = Path.Combine(binding.Root.Identity, RecordNames.FolderName(binding.ExecutionId));
            string path = Path.Combine(folder, RecordNames.FileName(stream));
            //◆ Duty:
            //◆   Actor:      RecordFiles.
            //◆   Do:         Read the original cut before directory creation, native open and length observation. If
            //◆               the cut ends, close any handle this operation acquired as owned cleanup.
            CutEnd beforeDirectory = End(cut, cancellation, _time);
            if (beforeDirectory != CutEnd.None) return new FileOpenAnswer(Standing(beforeDirectory), RecordFault.None, 0);
            if (createMissing)
            {
                try { Directory.CreateDirectory(folder); }
                catch (IOException failure) { return Denied(failure); }
                catch (UnauthorizedAccessException) { return Unopened(RecordFault.IoFailure); }
                catch (NotSupportedException) { return Unopened(RecordFault.Invalid); }
                catch (ArgumentException) { return Unopened(RecordFault.Invalid); }
            }
            CutEnd beforeOpen = End(cut, cancellation, _time);
            if (beforeOpen != CutEnd.None) return new FileOpenAnswer(Standing(beforeOpen), RecordFault.None, 0);
            FileStream opened;
            try
            {
                opened = new FileStream(path, createMissing ? FileMode.OpenOrCreate : FileMode.Open,
                    FileAccess.ReadWrite, FileShare.Read);
            }
            //◆ BoundInference:
            //◆   From:       A not-found failure under an existing-only open.
            //◆   Warrants:   The named file, or the folder holding it, is absent. Under create mode the same failures
            //◆               are a competing or failed creation and keep the established denial mapping.
            catch (FileNotFoundException absent)
            { return createMissing ? Denied(absent) : Unopened(RecordFault.Missing); }
            catch (DirectoryNotFoundException absent)
            { return createMissing ? Denied(absent) : Unreachable(binding.Root.Identity); }
            catch (IOException competing) { return Denied(competing); }
            catch (UnauthorizedAccessException) { return Unopened(RecordFault.IoFailure); }
            catch (NotSupportedException) { return Unopened(RecordFault.Invalid); }
            catch (ArgumentException) { return Unopened(RecordFault.Invalid); }
            return Established(opened, true, purpose == RecordOpenPurpose.Recovery, cut, cancellation, out file);
        }

        //◆ Precondition: Only the binding's validated origin can supply writer exclusion.
        public FileOpenAnswer OpenRead(StorageRoot readRoot,
            ExecutionBinding binding,
            RecordStream stream,
            bool excludeWriters,
            MonotonicCut cut, CancellationToken cancellation, out IRecordFile file)
        {
            file = null;
            if (readRoot == null || string.IsNullOrEmpty(readRoot.Identity)
                || !RecordNames.ValidExecutionId(binding.ExecutionId))
                return new FileOpenAnswer(FileIoStanding.Failed, RecordFault.Invalid, 0);
            if (excludeWriters && (binding.Root == null
                || !string.Equals(readRoot.Identity, binding.Root.Identity, StringComparison.OrdinalIgnoreCase)))
                return new FileOpenAnswer(FileIoStanding.Failed, RecordFault.ForeignBinding, 0);
            CutEnd beforeOpen = End(cut, cancellation, _time);
            if (beforeOpen != CutEnd.None) return new FileOpenAnswer(Standing(beforeOpen), RecordFault.None, 0);
            string folder = Path.Combine(readRoot.Identity, RecordNames.FolderName(binding.ExecutionId));
            string path = Path.Combine(folder, RecordNames.FileName(stream));
            FileShare share = excludeWriters ? FileShare.Read : FileShare.ReadWrite;
            FileStream opened;
            try { opened = new FileStream(path, FileMode.Open, FileAccess.Read, share); }
            catch (FileNotFoundException) { return Unopened(RecordFault.Missing); }
            catch (DirectoryNotFoundException) { return Unreachable(readRoot.Identity); }
            catch (IOException competing) { return Denied(competing); }
            catch (UnauthorizedAccessException) { return Unopened(RecordFault.IoFailure); }
            catch (NotSupportedException) { return Unopened(RecordFault.Invalid); }
            catch (ArgumentException) { return Unopened(RecordFault.Invalid); }
            return Established(opened, false, false, cut, cancellation, out file);
        }

        //◆ Duty:
        //◆   Actor:      RecordFiles.
        //◆   Do:         Observe the cut before reading length. If ended, release the acquired handle before returning
        //◆               the elapsed-first answer.
        //◆ Invariant:    Only an accepted recovery write handle can be repairable. Physical read copies cannot be
        //◆               repairable.
        private FileOpenAnswer Established(FileStream opened, bool writable, bool repairable, MonotonicCut cut,
            CancellationToken cancellation, out IRecordFile file)
        {
            file = null;
            CutEnd beforeLength = End(cut, cancellation, _time);
            if (beforeLength != CutEnd.None)
            {
                Abandon(opened);
                return new FileOpenAnswer(Standing(beforeLength), RecordFault.None, 0);
            }
            long length;
            try { length = opened.Length; }
            catch (IOException) { Abandon(opened); return Unopened(RecordFault.IoFailure); }
            catch (UnauthorizedAccessException) { Abandon(opened); return Unopened(RecordFault.IoFailure); }
            file = new AppendFile(opened, _time, writable, repairable);
            return new FileOpenAnswer(FileIoStanding.Completed, RecordFault.None, length);
        }

        //◆ Scope:        Attempt cleanup of a handle acquired during an unsuccessful open.
        private static void Abandon(FileStream opened)
        {
            try { opened.Dispose(); }
            catch (IOException) { }
        }

        private static FileOpenAnswer Unopened(RecordFault fault)
        {
            return new FileOpenAnswer(FileIoStanding.Failed, fault, 0);
        }

        //◆ BoundInference:
        //◆   From:       Missing.
        //◆   Warrants:   It requires a reachable root. An unreachable root leaves record presence unestablished.
        private static FileOpenAnswer Unreachable(string root)
        {
            bool rootPresent;
            try { rootPresent = Directory.Exists(root); }
            catch (IOException) { rootPresent = false; }
            catch (UnauthorizedAccessException) { rootPresent = false; }
            return new FileOpenAnswer(FileIoStanding.Failed,
                rootPresent ? RecordFault.Missing : RecordFault.Unestablished, 0);
        }

        private static FileOpenAnswer Denied(IOException failure)
        {
            int code = failure.HResult & 0xFFFF;
            return new FileOpenAnswer(FileIoStanding.Failed,
                code == SharingViolation || code == LockViolation ? RecordFault.Busy : RecordFault.IoFailure, 0);
        }

        private static FileIoStanding Standing(CutEnd end)
        {
            return end == CutEnd.Expired ? FileIoStanding.Expired : FileIoStanding.Cancelled;
        }

        private static CutEnd End(MonotonicCut cut, CancellationToken cancellation, TimeProvider time)
        {
            return cut.End(time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }

        private sealed class AppendFile : IRecordFile
        {
            private readonly FileStream _stream;
            private readonly TimeProvider _time;
            private readonly bool _writable;
            private readonly bool _repairable;
            //◆ Invariant:    A submitted operation remains active until it returns. Close while active stays Owed.
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Let this be a gauge the operations set and clear, not a claim they must win.
            //◇   Because:    IRecordFile declares that its caller serializes reads, appends, flushes, truncation and
            //◇               close, and the owning course honours that: it takes both stream slots before draining,
            //◇               and its owed set only ever holds handles it has already stopped using. A claim here
            //◇               would not make a Close that raced an in-flight native call safe anyway, because
            //◇               disposing the stream under that call raises ObjectDisposedException, which this
            //◇               component's IOException guards do not catch.
            private int _acting;
            private bool _retired;
            //◆ BoundInference:
            //◆   From:       Admitted unflushed bytes.
            //◆   Warrants:   Their flush is owned completion. With none admitted, an ordinary flush remains under the
            //◆               caller's cut.
            private long _submittedUnflushedEnd;

            internal AppendFile(FileStream stream, TimeProvider time, bool writable, bool repairable)
            { _stream = stream; _time = time; _writable = writable; _repairable = repairable; }

            public FileReadAnswer ReadAt(long offset, int maximumBytes, MonotonicCut cut,
                CancellationToken cancellation)
            {
                CutEnd end = End(cut, cancellation, _time);
                if (end != CutEnd.None)
                    return new FileReadAnswer(Standing(end), RecordFault.None, -1, default(ImmutableArray<byte>));
                if (_retired)
                    return new FileReadAnswer(FileIoStanding.Failed, RecordFault.Closed, -1,
                        default(ImmutableArray<byte>));
                Interlocked.Exchange(ref _acting, 1);
                try
                {
                    long length = _stream.Length;
                    if (offset < 0 || maximumBytes < 0)
                        return new FileReadAnswer(FileIoStanding.Failed, RecordFault.Invalid, length,
                            default(ImmutableArray<byte>));
                    int want = offset >= length ? 0 : (int)Math.Min((long)maximumBytes, length - offset);
                    byte[] bytes = new byte[want];
                    _stream.Position = offset;
                    int at = 0;
                    while (at < want)
                    {
                        int got = _stream.Read(bytes, at, want - at);
                        if (got == 0) break;
                        at += got;
                    }
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Hand back the read buffer itself when the read filled it.
                    //◇   Because:    want is already clamped to the remaining extent, so a healthy read returns
                    //◇               exactly that many bytes and the trimming copy was the whole buffer again, on
                    //◇               two reads per frame of every scan, replay and page. A short read still gets
                    //◇               its own exact array, because the buffer's tail would otherwise be reported as
                    //◇               read bytes.
                    if (at == want)
                        return new FileReadAnswer(FileIoStanding.Completed, RecordFault.None, length,
                            ImmutableArray.Create(bytes));
                    byte[] exact = new byte[at];
                    for (int i = 0; i < at; i++) exact[i] = bytes[i];
                    return new FileReadAnswer(FileIoStanding.Completed, RecordFault.None, length,
                        ImmutableArray.Create(exact));
                }
                catch (IOException)
                {
                    return new FileReadAnswer(FileIoStanding.Failed, RecordFault.IoFailure, -1,
                        default(ImmutableArray<byte>));
                }
                finally { Interlocked.Exchange(ref _acting, 0); }
            }

            //◆ Invariant:    Append submits a whole frame at the exact end. A failed submission leaves the end
            //◆               unestablished.
            public FileWriteAnswer Append(ImmutableArray<byte> completeFrame, MonotonicCut cut,
                CancellationToken cancellation)
            {
                if (!_writable)
                    return new FileWriteAnswer(FileIoStanding.Failed, RecordFault.Invalid, -1, false);
                if (_retired) return new FileWriteAnswer(FileIoStanding.Failed, RecordFault.Closed, -1, false);
                CutEnd end = End(cut, cancellation, _time);
                if (end != CutEnd.None) return new FileWriteAnswer(Standing(end), RecordFault.None, -1, false);
                byte[] bytes = new byte[completeFrame.Length];
                for (int i = 0; i < completeFrame.Length; i++) bytes[i] = completeFrame[i];
                Interlocked.Exchange(ref _acting, 1);
                try
                {
                    _stream.Position = _stream.Length;
                    _stream.Write(bytes, 0, bytes.Length);
                    _submittedUnflushedEnd = _stream.Position;
                    return new FileWriteAnswer(FileIoStanding.Completed, RecordFault.None, _submittedUnflushedEnd,
                        false);
                }
                catch (IOException) { return new FileWriteAnswer(FileIoStanding.Failed, RecordFault.IoFailure, -1, false); }
                finally { Interlocked.Exchange(ref _acting, 0); }
            }

            public FileWriteAnswer FlushThrough(long observedEnd, MonotonicCut cut, CancellationToken cancellation)
            {
                if (!_writable)
                    return new FileWriteAnswer(FileIoStanding.Failed, RecordFault.Invalid, observedEnd, false);
                if (_retired)
                    return new FileWriteAnswer(FileIoStanding.Failed, RecordFault.Closed, observedEnd, false);
                if (_submittedUnflushedEnd <= 0)
                {
                    CutEnd end = End(cut, cancellation, _time);
                    if (end != CutEnd.None)
                        return new FileWriteAnswer(Standing(end), RecordFault.None, observedEnd, false);
                }
                Interlocked.Exchange(ref _acting, 1);
                try
                {
                    _stream.Flush(true);
                    _submittedUnflushedEnd = 0;
                    return new FileWriteAnswer(FileIoStanding.Completed, RecordFault.None, _stream.Length, true);
                }
                catch (IOException) { return new FileWriteAnswer(FileIoStanding.Failed, RecordFault.IoFailure, observedEnd, false); }
                finally { Interlocked.Exchange(ref _acting, 0); }
            }

            //◆ Precondition: Truncation requires a proven torn tail, an unchanged observed length and a live cut. It
            //◆               cannot shorten a complete committed frame.
            //◆ BoundInference:
            //◆   From:       Completed repair.
            //◆   Warrants:   The exact shortening and through-flush returned. A failed operation leaves the resulting
            //◆               extent unestablished.
            public FileWriteAnswer TruncateIncomplete(long observedLength, long retainedEnd, MonotonicCut cut,
                CancellationToken cancellation)
            {
                if (!_writable || !_repairable)
                    return new FileWriteAnswer(FileIoStanding.Failed, RecordFault.Invalid, -1, false);
                if (_retired) return new FileWriteAnswer(FileIoStanding.Failed, RecordFault.Closed, -1, false);
                //◆ Invariant:    After successful repair, a fresh walk sees the shorter length and has no torn tail to
                //◆               submit again.
                if (retainedEnd < 0 || observedLength <= retainedEnd)
                    return new FileWriteAnswer(FileIoStanding.Failed, RecordFault.Invalid, -1, false);
                //◆ Precondition: A handle with submitted unflushed bytes cannot establish the end needed for a repair.
                if (_submittedUnflushedEnd > 0)
                    return new FileWriteAnswer(FileIoStanding.Failed, RecordFault.Unestablished, -1, false);
                CutEnd end = End(cut, cancellation, _time);
                if (end != CutEnd.None) return new FileWriteAnswer(Standing(end), RecordFault.None, -1, false);
                Interlocked.Exchange(ref _acting, 1);
                try
                {
                    long actual = _stream.Length;
                    if (actual != observedLength)
                        return new FileWriteAnswer(FileIoStanding.Failed, RecordFault.ForeignBinding, actual, false);
                    _stream.SetLength(retainedEnd);
                    _stream.Flush(true);
                    return new FileWriteAnswer(FileIoStanding.Completed, RecordFault.None, _stream.Length, true);
                }
                catch (IOException)
                { return new FileWriteAnswer(FileIoStanding.Failed, RecordFault.IoFailure, -1, false); }
                finally { Interlocked.Exchange(ref _acting, 0); }
            }

            //◆ BoundInference:
            //◆   From:       Retired.
            //◆   Warrants:   The native operation returned and the handle was actually released. An active operation or
            //◆               failed close remains Owed.
            public ReaderCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
            {
                if (_retired) return new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None);
                if (Interlocked.CompareExchange(ref _acting, 0, 0) != 0)
                    return new ReaderCloseAnswer(ReaderCloseStatus.Owed, RecordFault.Busy);
                try { _stream.Dispose(); }
                catch (IOException) { return new ReaderCloseAnswer(ReaderCloseStatus.Owed, RecordFault.IoFailure); }
                _retired = true;
                return new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None);
            }
        }
    }
}
