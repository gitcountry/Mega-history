//◆ Open the exact two native append files with their one in-flight operation and owned completion.
//◆ Best-known arts: single-writer exclusion; crash-consistent append; explicit native resource ownership.
//◇ Minimal sufficiency: ordinary file handles, exact EOF and flush replace grants, database tables and catalogs.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts
{
    internal sealed class RecordFiles : IRecordFiles
    {
        //◇ Windows reports a denied open caused by another holder's share mode as these two system error codes; they
        //◇ are the only ones that establish a live competing holder rather than an indeterminate failure.
        private const int SharingViolation = 32;
        private const int LockViolation = 33;

        private readonly TimeProvider _time;

        internal RecordFiles(TimeProvider time) { _time = time; }

        //◆ The writer denies other writers and admits readers, so a second course on the same file is Busy until this
        //◆  handle closes. Recovery takes the same exclusion and this open still repairs and rewrites nothing; the
        //◆  purpose decides one thing only, whether the handle handed back may later truncate a proven torn tail.
        public FileOpenAnswer Open(ExecutionBinding binding, RecordStream stream, RecordOpenPurpose purpose,
            MonotonicCut cut, CancellationToken cancellation, out IRecordFile file)
        {
            file = null;
            if (!RecordNames.ValidExecutionId(binding.ExecutionId) || binding.Root == null
                || string.IsNullOrEmpty(binding.Root.Identity))
                return new FileOpenAnswer(FileIoStanding.Failed, RecordFault.Invalid, 0);
            string folder = Path.Combine(binding.Root.Identity, RecordNames.FolderName(binding.ExecutionId));
            string path = Path.Combine(folder, RecordNames.FileName(stream));
            //◆ Three separate native submissions, so the original cut is checked before each one: creating the
            //◆  directory, opening the handle and reading its length. Nothing further is submitted once the cut has
            //◆  ended, and a handle this operation already acquired is released as its own cleanup before the one
            //◆  elapsed-first answer.
            CutEnd beforeDirectory = End(cut, cancellation);
            if (beforeDirectory != CutEnd.None) return new FileOpenAnswer(Standing(beforeDirectory), RecordFault.None, 0);
            try { Directory.CreateDirectory(folder); }
            catch (IOException failure) { return Denied(failure); }
            catch (UnauthorizedAccessException) { return Unopened(RecordFault.IoFailure); }
            catch (NotSupportedException) { return Unopened(RecordFault.Invalid); }
            catch (ArgumentException) { return Unopened(RecordFault.Invalid); }
            CutEnd beforeOpen = End(cut, cancellation);
            if (beforeOpen != CutEnd.None) return new FileOpenAnswer(Standing(beforeOpen), RecordFault.None, 0);
            FileStream opened;
            try { opened = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read); }
            catch (IOException competing) { return Denied(competing); }
            catch (UnauthorizedAccessException) { return Unopened(RecordFault.IoFailure); }
            catch (NotSupportedException) { return Unopened(RecordFault.Invalid); }
            catch (ArgumentException) { return Unopened(RecordFault.Invalid); }
            return Established(opened, true, purpose == RecordOpenPurpose.Recovery, cut, cancellation, out file);
        }

        //◆ Physical copies may be read; writer exclusion is refused unless readRoot is the validated original location
        //◆  named by the binding, because only there can a denied writer witness the original course's release.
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
            CutEnd beforeOpen = End(cut, cancellation);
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

        //◆ Reading the opened handle's length is itself a native submission, so the cut is checked once more first.
        //◆  If the cut has ended, this operation releases the handle it just acquired, as its own cleanup, and then
        //◆  gives one elapsed-first answer; a caller never receives a file it cannot use.
        //◆ repairable says this exact handle came from an accepted recovery open, which is the only handle allowed to
        //◆  truncate afterwards. A physical read copy is never one, whatever purpose its reader was pursuing.
        private FileOpenAnswer Established(FileStream opened, bool writable, bool repairable, MonotonicCut cut,
            CancellationToken cancellation, out IRecordFile file)
        {
            file = null;
            CutEnd beforeLength = End(cut, cancellation);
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

        //◇ Releasing a handle this operation itself acquired is owned cleanup; a failed release leaves nothing for a
        //◇ caller to hold, and the answer already reports that no file was established.
        private static void Abandon(FileStream opened)
        {
            try { opened.Dispose(); }
            catch (IOException) { }
        }

        private static FileOpenAnswer Unopened(RecordFault fault)
        {
            return new FileOpenAnswer(FileIoStanding.Failed, fault, 0);
        }

        //◆ Missing is established only beneath a read root that is actually there; an unreachable root stays an
        //◆  unestablished fact and never becomes an absent record.
        private static FileOpenAnswer Unreachable(string readRoot)
        {
            bool rootPresent;
            try { rootPresent = Directory.Exists(readRoot); }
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

        private CutEnd End(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }

        private sealed class AppendFile : IRecordFile
        {
            private readonly FileStream _stream;
            private readonly TimeProvider _time;
            private readonly bool _writable;
            //◆ True only for a handle an accepted recovery open established. It is this file's whole record of that
            //◆  authority, so a live writer's handle simply cannot shorten the stream it is appending to.
            private readonly bool _repairable;
            //◆ Nonzero while a native operation of this exact file is submitted and has not returned; a close request
            //◆  stays Owed until it is zero, so a stop request is never reported as ended custody.
            private int _acting;
            private bool _retired;
            //◆ Positive while this file's own bytes have been submitted and not yet proved durable. Only then is a
            //◆  flush the owned completion of an admitted submission; with nothing admitted, a flush is an ordinary
            //◆  submission and is bound by the caller's cut like any other.
            private long _submittedUnflushedEnd;

            internal AppendFile(FileStream stream, TimeProvider time, bool writable, bool repairable)
            { _stream = stream; _time = time; _writable = writable; _repairable = repairable; }

            public FileReadAnswer ReadAt(long offset, int maximumBytes, MonotonicCut cut,
                CancellationToken cancellation)
            {
                CutEnd end = End(cut, cancellation);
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

            //◆ Submit the whole frame at the exact current end, after one check of the original cut. A failed
            //◆  submission leaves the stream end unknown to this caller: uncertainty, never a refusal of accepted
            //◆  bytes.
            public FileWriteAnswer Append(ImmutableArray<byte> completeFrame, MonotonicCut cut,
                CancellationToken cancellation)
            {
                if (!_writable)
                    return new FileWriteAnswer(FileIoStanding.Failed, RecordFault.Invalid, -1, false);
                if (_retired) return new FileWriteAnswer(FileIoStanding.Failed, RecordFault.Closed, -1, false);
                CutEnd end = End(cut, cancellation);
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

            //◆ Two distinct duties, told apart by whether this file actually has admitted bytes awaiting durability.
            //◆  With bytes admitted, the flush is the owned completion of that submission: it runs after a lapsed cut
            //◆  and never answers Expired, so the submission does not need a later caller to finish it. With nothing
            //◆  admitted, the flush is an ordinary submission and is refused once the cut has ended.
            public FileWriteAnswer FlushThrough(long observedEnd, MonotonicCut cut, CancellationToken cancellation)
            {
                if (!_writable)
                    return new FileWriteAnswer(FileIoStanding.Failed, RecordFault.Invalid, observedEnd, false);
                if (_retired)
                    return new FileWriteAnswer(FileIoStanding.Failed, RecordFault.Closed, observedEnd, false);
                if (_submittedUnflushedEnd <= 0)
                {
                    CutEnd end = End(cut, cancellation);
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

            //◆ Drop exactly the tail [retainedEnd, observedLength) and prove the shorter file durable before
            //◆  answering. Three extents must agree before anything destructive is submitted: the end the caller
            //◆  retains, the length it validated that tail against, and this file's own actual current length. A file
            //◆  that has changed since that validation is refused untouched, so a repair can never land on bytes
            //◆  nobody authenticated, and a complete committed frame is never dropped because it is never inside a
            //◆  range the caller's own authenticated prefix ends before.
            //◆ The cut is read before the destructive submission, and Completed is answered only after the SetLength
            //◆  and the through-flush have both actually returned. A failed one leaves this extent genuinely unknown
            //◆  and says so, so no caller can read an owed repair as one that already succeeded.
            public FileWriteAnswer TruncateIncomplete(long observedLength, long retainedEnd, MonotonicCut cut,
                CancellationToken cancellation)
            {
                //◆ Only a writable handle from an accepted recovery open may shorten a stream at all.
                if (!_writable || !_repairable)
                    return new FileWriteAnswer(FileIoStanding.Failed, RecordFault.Invalid, -1, false);
                if (_retired) return new FileWriteAnswer(FileIoStanding.Failed, RecordFault.Closed, -1, false);
                //◆ An empty or inverted range is no proven torn tail. A repair that already landed is not retried
                //◆  here either: the next reader observes the shorter length and finds no torn tail to report.
                if (retainedEnd < 0 || observedLength <= retainedEnd)
                    return new FileWriteAnswer(FileIoStanding.Failed, RecordFault.Invalid, -1, false);
                //◆ This handle's own submitted bytes are not yet proved durable, so its real end is not established
                //◆  and no truncate may be judged against it.
                if (_submittedUnflushedEnd > 0)
                    return new FileWriteAnswer(FileIoStanding.Failed, RecordFault.Unestablished, -1, false);
                CutEnd end = End(cut, cancellation);
                if (end != CutEnd.None) return new FileWriteAnswer(Standing(end), RecordFault.None, -1, false);
                Interlocked.Exchange(ref _acting, 1);
                try
                {
                    long actual = _stream.Length;
                    //◆ These are not the bytes the caller authenticated, so this is not that validated tail.
                    if (actual != observedLength)
                        return new FileWriteAnswer(FileIoStanding.Failed, RecordFault.ForeignBinding, actual, false);
                    _stream.SetLength(retainedEnd);
                    _stream.Flush(true);
                    //◆ The end reported is the length actually observed after the flush returned, never the length
                    //◆  this operation was asked for.
                    return new FileWriteAnswer(FileIoStanding.Completed, RecordFault.None, _stream.Length, true);
                }
                catch (IOException)
                { return new FileWriteAnswer(FileIoStanding.Failed, RecordFault.IoFailure, -1, false); }
                finally { Interlocked.Exchange(ref _acting, 0); }
            }

            //◆ Retired only once this file's own native operation has returned and the handle is actually released;
            //◆  an acting operation or a failed release stays Owed.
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

            private CutEnd End(MonotonicCut cut, CancellationToken cancellation)
            {
                return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            }
        }
    }
}
