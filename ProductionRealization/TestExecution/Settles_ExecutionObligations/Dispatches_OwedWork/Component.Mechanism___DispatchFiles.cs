//◆ Observe execution folders and hold only the configured native Run and Waiter exclusions.
//◆ Best-known arts: bounded streaming enumeration; owned native handles; explicit close.
//◇ Minimal sufficiency: two concrete exclusions and ordinary directories replace a durable work tracker.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    internal sealed class DispatchFiles : IExecutionFolders, IWorkerExclusion, IWorkDispatchRetirement
    {
        //◇ Windows reports a denied open caused by another holder's share mode as these two system error
        //◇  codes (RecordFiles); they are the only ones that establish a live competing holder.
        private const int SharingViolation = 32;
        private const int LockViolation = 33;
        private const string RunFileName = "run.lock";
        private const string WaiterFileName = "waiter.lock";

        private readonly string _directory;
        private readonly TimeProvider _time;
        private readonly Slot _run = new Slot();
        private readonly Slot _waiter = new Slot();
        //◆ Nonzero once retirement closed admission: no further acquisition or enumeration is submitted, and an
        //◆  acquisition already in flight closes the handle it opened instead of issuing it.
        private int _closed;
        //◆ Nonzero while this owner's own folder enumeration is acting, so a retirement cannot report an
        //◆  absence it has not actually observed.
        private int _enumerating;

        internal DispatchFiles(string exclusionDirectory, TimeProvider time)
        {
            if (time == null) throw new ArgumentNullException("time");
            _directory = exclusionDirectory;
            _time = time;
        }

        //◆ One bounded keyset page of folder names strictly after the given cursor, in ordinal order. Only
        //◆  this exact call's own enumeration is checked against the cut, before it starts and before every
        //◆  further native step; a page already in flight when either ends reports no healthy Complete, only a
        //◆  disclosed Partial with its reason, and never invents an empty directory as evidence of absence.
        //◇ Each call re-walks the directory from its start to apply the cursor, so cost is O(entries) per
        //◇  page rather than O(page size); memory stays bounded to maximumItems, never the whole listing. The
        //◇  configured root's typical entry count is a measured concern for later, not a cursor/index registry here.
        public ExecutionFolderPage Read(StorageRoot root, string after, int maximumItems, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (root == null || string.IsNullOrEmpty(root.Identity) || maximumItems <= 0)
                return new ExecutionFolderPage(ImmutableArray<string>.Empty, after, false, true, "invalid request");
            CutEnd before = End(cut, cancellation);
            if (before != CutEnd.None)
                return new ExecutionFolderPage(ImmutableArray<string>.Empty, after, false, true, EndReason(before));
            //◆ Retirement closed this owner's admission, so no further enumeration is submitted and the refusal
            //◆  is disclosed rather than answered as a healthy empty listing.
            if (Retired())
                return new ExecutionFolderPage(ImmutableArray<string>.Empty, after, false, true, "retired");

            var bounded = new List<string>(maximumItems);
            bool overflow = false;
            bool partial = false;
            string reason = null;
            //◆ An explicit enumerator, so the cut is checked before every native MoveNext rather than after it
            //◆  (a foreach's implicit MoveNext runs first); ordinary Dispose releases it, with no custom
            //◆  enumeration framework.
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
            //◇ A root never yet created is a legitimate absence, not a disclosed defect of this observation,
            //◇  unless the final elapsed-first read below finds the cut already ended by the time it is known.
            catch (DirectoryNotFoundException) { }
            catch (IOException) { partial = true; reason = "io failure"; }
            catch (UnauthorizedAccessException) { partial = true; reason = "unauthorized"; }
            finally
            {
                if (enumerator != null) enumerator.Dispose();
                Interlocked.Decrement(ref _enumerating);
            }

            //◆ One final elapsed-first read after the last admitted MoveNext or the caught absence: a native
            //◆  step that only completed after the cut ended may never be reported as a healthy Complete.
            if (!partial)
            {
                CutEnd final = End(cut, cancellation);
                if (final != CutEnd.None) { partial = true; reason = EndReason(final); }
            }

            string next = bounded.Count > 0 ? bounded[bounded.Count - 1] : after;
            bool complete = !partial && !overflow;
            return new ExecutionFolderPage(ImmutableArray.CreateRange(bounded), next, complete, partial, reason);
        }

        //◆ The one reserved-namespace law, not a list of folders: Record refuses any execution identity whose
        //◆  first character is a dot before it ever forms a path (RecordNames.ValidExecutionId), so a
        //◆  dot-prefixed child of the root cannot be an execution and is never work. That is exactly why the
        //◆  producing owners put their own private namespaces there, this unit's own configured exclusion
        //◆  directory included when it is configured under the root, and a frame or scratch namespace beside
        //◆  it. Observing them as executions makes every pass of an ordinary root disclose a refused read and
        //◆  so never certify an idle one.
        //◆ Nothing else is filtered. A name that is malformed for any other reason is still enumerated, still
        //◆  validated by Record and still disclosed, so a genuinely wrong folder stays visible rather than
        //◆  being hidden by this boundary; and no real execution name can begin with a dot.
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

        //◆ This exact instance's own held handle answers Held again at once, with no second native open, so a
        //◆  holder keeps its place across its own paced calls; a foreign holder's live sharing refusal alone
        //◆  answers Busy; every other open failure is Unavailable, and no attempt retries itself.
        //◆ A retired owner issues no place at all, which is settled before its own open handle is reported: a
        //◆  handle an unfinished retirement still retains is owed custody, never a place to hand out again.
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
                    //◆ The actual handle is retained into the slot before any cleanup attempt, so a failed
                    //◆  release never loses custody; only a confirmed successful close clears the reference. This
                    //◆  call still answers the cut it was actually given, never a Held it never admitted in time.
                    //◆ An acquisition that was already in flight when retirement closed admission closes the
                    //◆  handle it opened rather than issuing it, and a release that fails leaves it retained for
                    //◆  the retirement that follows.
                    slot.Stream = opened;
                    if (end == CutEnd.None && !Retired()) return WorkerExclusionStanding.Held;
                    try { opened.Dispose(); slot.Stream = null; }
                    catch (IOException) { }
                }
                return Answer(end, established);
            }
            finally { Interlocked.Exchange(ref slot.Acting, 0); }
        }

        //◆ Retired only once this exact handle is actually released; a release that fails, or a concurrent
        //◆  acquisition or close of the same slot already acting, leaves custody owed rather than discarded.
        //◇ Acting is claimed before an empty slot may be judged Retired: an Acquire already in its native
        //◇  open leaves Stream null but Acting set, and a stale empty-slot check taken first would falsely
        //◇  report Retired over a handle that attempt can still go on to own.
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

        //◆ Closes admission first, so nothing further is acquired or enumerated, then closes this owner's own
        //◆  two exclusion handles. Retired is answered only once both closes actually ended and no acquisition,
        //◆  enumeration or close of this owner is still acting; otherwise the answer stays Owed with the fault
        //◆  that establishes it, and every handle not yet observed closed remains retained for a later Retire.
        //◇ The cut bounds no step here: closing handles this owner already holds is its owned cleanup, which
        //◇ runs after a lapsed cut, exactly as the retained record courses are closed by their own owner.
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

        //◆ Smallest-first bounded candidate keyset: memory stays at most maximumItems, never the whole
        //◆  directory, and the return value alone discloses whether a larger name was excluded.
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

        //◆ Answer null: no open ever admitted or already released. Acting nonzero: an open or close is in
        //◆  flight, so the slot is neither free for another acquisition nor safe to close yet.
        private sealed class Slot
        {
            internal FileStream Stream;
            internal int Acting;
        }
    }
}
