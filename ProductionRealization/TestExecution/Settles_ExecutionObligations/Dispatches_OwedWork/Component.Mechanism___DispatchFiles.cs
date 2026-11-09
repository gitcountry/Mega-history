//◆ Scope: Observe execution folders and hold only the configured native Run and Waiter exclusions.
//◆ Best-known arts: bounded streaming enumeration; owned native handles; explicit close.
//◇ Minimal sufficiency: two concrete exclusions and ordinary directories replace a durable work tracker.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    internal sealed class DispatchFiles : IDispatchFolders, IWorkerExclusion, IWorkDispatchRetirement
    {
        //◇ CiteReliedOnFact:
        //◇   Source:     Windows sharing and lock error codes.
        //◇   Fact:       Only these opens establish a live competing holder.
        private const int SharingViolation = 32;
        private const int LockViolation = 33;
        private const string RunFileName = "run.lock";
        private const string WaiterFileName = "waiter.lock";

        private readonly string _directory;
        private readonly TimeProvider _time;
        private readonly Slot _run = new Slot();
        private readonly Slot _waiter = new Slot();
        private int _closed;
        //◆ Invariant:    An active enumeration keeps retirement owed.
        private int _enumerating;

        internal DispatchFiles(string exclusionDirectory, TimeProvider time)
        {
            if (time == null) throw new ArgumentNullException("time");
            _directory = exclusionDirectory;
            _time = time;
        }

        //◆ Invariant:    Bound the retained names by maximumItems. Each ordinal page scans the directory from its
        //◆               beginning.
        //◆ Duty:
        //◆   Actor:      The folder reader.
        //◆   Do:         Check the original cut and withdrawal before every native step and after the last. Return a
        //◆               disclosed Partial if the observation cannot finish in time.
        public ExecutionFolderPage Read(StorageRoot root, string after, int maximumItems, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (root == null || string.IsNullOrEmpty(root.Identity) || maximumItems <= 0)
                return new ExecutionFolderPage(ImmutableArray<string>.Empty, after, false, true, "invalid request");
            CutEnd before = End(cut, cancellation);
            if (before != CutEnd.None)
                return new ExecutionFolderPage(ImmutableArray<string>.Empty, after, false, true, EndReason(before));
            if (Retired())
                return new ExecutionFolderPage(ImmutableArray<string>.Empty, after, false, true, "retired");

            var bounded = new List<string>(maximumItems);
            bool overflow = false;
            bool partial = false;
            string reason = null;
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Use explicit MoveNext.
            //◇   Because:    A foreach would advance before the cut check.
            IEnumerator<string> enumerator = null;
            Interlocked.Increment(ref _enumerating);
            try
            {
                enumerator = Directory.EnumerateDirectories(root.Identity).GetEnumerator();
                while (true)
                {
                    CutEnd end = End(cut, cancellation);
                    if (end != CutEnd.None) { partial = true; reason = EndReason(end); break; }
                    if (!enumerator.MoveNext()) break;
                    string name = Path.GetFileName(enumerator.Current);
                    if (Reserved(name)) continue;
                    if (after != null && string.CompareOrdinal(name, after) <= 0) continue;
                    if (InsertBounded(bounded, name, maximumItems)) overflow = true;
                }
            }
            //◆ BoundInference:
            //◆   From:       DirectoryNotFoundException.
            //◆   Warrants:   Healthy root absence if the final cut still permits the observation.
            catch (DirectoryNotFoundException) { }
            catch (IOException) { partial = true; reason = "io failure"; }
            catch (UnauthorizedAccessException) { partial = true; reason = "unauthorized"; }
            finally
            {
                if (enumerator != null) enumerator.Dispose();
                Interlocked.Decrement(ref _enumerating);
            }

            if (!partial)
            {
                CutEnd final = End(cut, cancellation);
                if (final != CutEnd.None) { partial = true; reason = EndReason(final); }
            }

            string next = bounded.Count > 0 ? bounded[bounded.Count - 1] : after;
            bool complete = !partial && !overflow;
            return new ExecutionFolderPage(ImmutableArray.CreateRange(bounded), next, complete, partial, reason);
        }

        //◆ Invariant:    Only dot-prefixed child names belong to the reserved private namespace. Pass other names to
        //◆               Record for validation, including malformed names.
        private static bool Reserved(string name)
        {
            return name.Length > 0 && name[0] == '.';
        }

        public WorkerExclusionStanding AcquireRun(MonotonicCut cut, CancellationToken cancellation)
        {
            return Acquire(_run, RunFileName, cut, cancellation);
        }

        public WorkerExclusionStanding AcquireWaiter(MonotonicCut cut, CancellationToken cancellation)
        {
            return Acquire(_waiter, WaiterFileName, cut, cancellation);
        }

        public ReaderCloseAnswer CloseRun(MonotonicCut cut, CancellationToken cancellation)
        {
            return Close(_run);
        }

        public ReaderCloseAnswer CloseWaiter(MonotonicCut cut, CancellationToken cancellation)
        {
            return Close(_waiter);
        }

        //◆ Invariant:    A held local slot needs no second open. Only a foreign sharing refusal establishes Busy.
        //◆               Closed admission never reissues an owed handle.
        private WorkerExclusionStanding Acquire(Slot slot, string fileName, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (Retired()) return Answer(End(cut, cancellation), WorkerExclusionStanding.Unavailable);
            if (slot.Stream != null) return WorkerExclusionStanding.Held;
            if (!FullyQualified(_directory)) return Answer(End(cut, cancellation), WorkerExclusionStanding.Unavailable);
            if (Interlocked.CompareExchange(ref slot.Acting, 1, 0) != 0)
                return Answer(End(cut, cancellation), WorkerExclusionStanding.Unavailable);
            try
            {
                if (slot.Stream != null) return WorkerExclusionStanding.Held;
                FileStream opened = null;
                WorkerExclusionStanding established = WorkerExclusionStanding.Unavailable;
                try
                {
                    if (Admitted(cut, cancellation))
                    {
                        Directory.CreateDirectory(_directory);
                        if (Admitted(cut, cancellation))
                            opened = new FileStream(Path.Combine(_directory, fileName), FileMode.OpenOrCreate,
                                FileAccess.Read, FileShare.None);
                    }
                }
                catch (IOException failure)
                {
                    established = Sharing(failure)
                        ? WorkerExclusionStanding.Busy : WorkerExclusionStanding.Unavailable;
                }
                catch (UnauthorizedAccessException) { established = WorkerExclusionStanding.Unavailable; }
                catch (NotSupportedException) { established = WorkerExclusionStanding.Unavailable; }
                catch (ArgumentException) { established = WorkerExclusionStanding.Unavailable; }
                CutEnd end = End(cut, cancellation);
                if (opened != null)
                {
                    //◆ Invariant:    Retain the opened handle before attempting cleanup. If admission ended, close it
                    //◆               without issuing it; an unconfirmed close stays owed.
                    slot.Stream = opened;
                    if (end == CutEnd.None && !Retired()) return WorkerExclusionStanding.Held;
                    try { opened.Dispose(); slot.Stream = null; }
                    catch (IOException) { }
                }
                return Answer(end, established);
            }
            finally { Interlocked.Exchange(ref slot.Acting, 0); }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Claim Acting before judging a slot empty.
        //◇   Because:    An in-flight native open can still return a handle while Stream is null.
        private ReaderCloseAnswer Close(Slot slot)
        {
            if (Interlocked.CompareExchange(ref slot.Acting, 1, 0) != 0)
                return new ReaderCloseAnswer(ReaderCloseStatus.Owed, RecordFault.Busy);
            try
            {
                FileStream stream = slot.Stream;
                if (stream == null) return new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None);
                try { stream.Dispose(); }
                catch (IOException) { return new ReaderCloseAnswer(ReaderCloseStatus.Owed, RecordFault.IoFailure); }
                slot.Stream = null;
                return new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None);
            }
            finally { Interlocked.Exchange(ref slot.Acting, 0); }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Close this owner's existing handles even when the caller's cut has ended.
        //◇   Because:    A cut cannot settle acquired handles. Their actual close remains this owner's duty.
        public ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            Interlocked.Exchange(ref _closed, 1);
            ReaderCloseAnswer run = Close(_run);
            ReaderCloseAnswer waiter = Close(_waiter);
            if (run.Status != ReaderCloseStatus.Retired) return run;
            if (waiter.Status != ReaderCloseStatus.Retired) return waiter;
            if (Interlocked.CompareExchange(ref _enumerating, 0, 0) != 0 || Acting(_run) || Acting(_waiter)
                || _run.Stream != null || _waiter.Stream != null)
                return new ReaderCloseAnswer(ReaderCloseStatus.Owed, RecordFault.Busy);
            return new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None);
        }

        private bool Retired()
        {
            return Interlocked.CompareExchange(ref _closed, 0, 0) != 0;
        }

        private static bool Acting(Slot slot)
        {
            return Interlocked.CompareExchange(ref slot.Acting, 0, 0) != 0;
        }

        private static bool InsertBounded(List<string> sorted, string name, int limit)
        {
            int index = sorted.BinarySearch(name, StringComparer.Ordinal);
            if (index >= 0) return false;
            index = ~index;
            if (sorted.Count < limit)
            {
                sorted.Insert(index, name);
                return false;
            }
            if (index >= sorted.Count) return true;
            sorted.Insert(index, name);
            sorted.RemoveAt(sorted.Count - 1);
            return true;
        }

        private static bool Sharing(IOException failure)
        {
            int code = failure.HResult & 0xFFFF;
            return code == SharingViolation || code == LockViolation;
        }

        private static WorkerExclusionStanding Answer(CutEnd end, WorkerExclusionStanding established)
        {
            if (end == CutEnd.Expired) return WorkerExclusionStanding.Expired;
            if (end == CutEnd.Withdrawn) return WorkerExclusionStanding.Cancelled;
            return established;
        }

        private static string EndReason(CutEnd end) { return end == CutEnd.Expired ? "expired" : "cancelled"; }

        private bool Admitted(MonotonicCut cut, CancellationToken cancellation)
        {
            return End(cut, cancellation) == CutEnd.None;
        }

        private CutEnd End(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }

        private static bool FullyQualified(string directory)
        {
            if (string.IsNullOrEmpty(directory) || directory.Length < 3) return false;
            bool unc = (directory[0] == '\\' || directory[0] == '/') && (directory[1] == '\\' || directory[1] == '/');
            char drive = char.ToUpperInvariant(directory[0]);
            return unc || drive >= 'A' && drive <= 'Z' && directory[1] == ':'
                && (directory[2] == '\\' || directory[2] == '/');
        }

        private sealed class Slot
        {
            internal FileStream Stream;
            internal int Acting;
        }
    }
}
