//◆ Own directory enumeration and every late native enumeration handle.
//◆ Best-known arts: resource ownership; bounded native admission.
//◇ Minimal sufficiency: one read-only filesystem port; no activation codec, folder repair or metadata database.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
namespace Mega.TestExecutionReview.Serves_ReviewReads.Locates_Executions
{
    internal sealed class ExecutionFolders : IExecutionFolders
    {
        private readonly TimeProvider time;
        //◆ The whole critical section is this flag, this counter and the retained handle list: no native call
        //◆ happens inside it, so one enumeration never gates another.
        private readonly object gate = new object();
        //◆ Every enumerator this owner opened and did not see actually released, including one whose own close
        //◆ threw. Bounded by the admitted reads this port's own caller allows at once.
        private readonly List<IEnumerator<string>> retained = new List<IEnumerator<string>>();
        private int acting;
        private bool closed;

        public ExecutionFolders(TimeProvider time)
        {
            this.time = time;
            if (this.time == null) throw new ArgumentNullException("time");
        }

        //◆ One bounded keyset page of folder names strictly after the given cursor, in ordinal order. Native
        //◆ listing order is unspecified, so every name seen is a candidate for the smallest-first bounded set
        //◆ actually retained; a later, truly smaller name may still evict an already-held larger one. Re-walking
        //◆ the whole directory every call keeps memory bounded to the admitted page, never the whole listing.
        //◇ Unreadable stays empty from this layer: a name this call actually enumerated was, by that fact,
        //◇ readable as a name. A folder's own header content is a separate read this port does not attempt.
        public FolderPage Read(StorageRoot root, string afterFolder, int maximumItems, long maximumBytes,
            MonotonicCut cut, CancellationToken cancellation)
        {
            if (root == null || string.IsNullOrEmpty(root.Identity) || maximumItems <= 0 || maximumBytes <= 0)
                return new FolderPage(RecordReadStatus.Refused, ImmutableArray<string>.Empty, afterFolder, false,
                    ImmutableArray<string>.Empty);
            CutEnd before = End(cut, cancellation);
            if (before != CutEnd.None)
                return new FolderPage(StatusOf(before), ImmutableArray<string>.Empty, afterFolder, false,
                    ImmutableArray<string>.Empty);

            lock (this.gate)
            {
                if (this.closed) return new FolderPage(RecordReadStatus.Refused, ImmutableArray<string>.Empty,
                    afterFolder, false, ImmutableArray<string>.Empty);
                this.acting = this.acting + 1;
            }
            List<string> bounded = new List<string>();
            bool overflow = false;
            RecordReadStatus stop = RecordReadStatus.Read;
            IEnumerator<string> enumerator = null;
            try
            {
                enumerator = Directory.EnumerateDirectories(root.Identity).GetEnumerator();
                while (true)
                {
                    CutEnd end = End(cut, cancellation);
                    if (end != CutEnd.None) { stop = StatusOf(end); break; }
                    bool moved;
                    try { moved = enumerator.MoveNext(); }
                    catch (IOException) { stop = RecordReadStatus.Unavailable; break; }
                    catch (UnauthorizedAccessException) { stop = RecordReadStatus.Unavailable; break; }
                    if (!moved) break;
                    string name = Path.GetFileName(enumerator.Current);
                    if (PrivateNamespace(name)) continue;
                    if (afterFolder != null && string.CompareOrdinal(name, afterFolder) <= 0) continue;
                    if (InsertBounded(bounded, name, maximumItems)) overflow = true;
                }
            }
            //◇ A root never yet created is a legitimate absence, not a disclosed defect of this observation,
            //◇ unless the elapsed-first read below finds the cut already ended.
            catch (DirectoryNotFoundException) { }
            finally
            {
                bool released = enumerator == null || Closed(enumerator);
                lock (this.gate)
                {
                    if (!released && enumerator != null) this.retained.Add(enumerator);
                    if (this.acting > 0) this.acting = this.acting - 1;
                }
            }
            if (stop == RecordReadStatus.Read)
            {
                CutEnd final = End(cut, cancellation);
                if (final != CutEnd.None) stop = StatusOf(final);
            }

            //◆ The byte bound trims the already-sorted smallest-first candidates from the front, so a page never
            //◆ exceeds it; a trim short of the full candidate set is itself an overflow, resumed at the last name
            //◆ this page actually kept.
            List<string> kept = new List<string>();
            long bytes = 0;
            for (int i = 0; i < bounded.Count; i++)
            {
                long added = Encoding.UTF8.GetByteCount(bounded[i]);
                if (bytes + added > maximumBytes) { overflow = true; break; }
                kept.Add(bounded[i]);
                bytes = bytes + added;
            }
            string next = kept.Count > 0 ? kept[kept.Count - 1] : afterFolder;
            bool complete = stop == RecordReadStatus.Read && !overflow;
            return new FolderPage(stop, ImmutableArray.Create(kept.ToArray()), next, complete,
                ImmutableArray<string>.Empty);
        }

        //◆ Retirement closes this owner first, so no further enumeration starts, then asks every retained
        //◆ handle again outside the critical section. Retired requires every handle actually released and no
        //◆ enumeration still acting; anything short of that is Owed with the handles still held.
        public ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            lock (this.gate) { this.closed = true; }
            for (int i = RetainedCount() - 1; i >= 0; i--)
            {
                IEnumerator<string> held = RetainedAt(i);
                if (held == null) continue;
                if (Closed(held)) Forget(held);
            }
            lock (this.gate)
            {
                if (this.retained.Count == 0 && this.acting == 0)
                    return new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None);
            }
            return new ReaderCloseAnswer(ReaderCloseStatus.Owed, RecordFault.IoFailure);
        }

        //◆ A leading-dot name is this host's own private namespace, never a recorded execution; every other
        //◆  invalid name is still retained so a later stage discloses it as an honest unreadable gap.
        private static bool PrivateNamespace(string name)
        {
            return name.Length > 0 && name[0] == '.';
        }

        //◆ Smallest-first bounded candidate keyset: memory stays at most maximumItems, never the whole
        //◆ directory, and the return value alone discloses whether a larger name was excluded.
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

        private static bool Closed(IEnumerator<string> enumerator)
        {
            try { enumerator.Dispose(); return true; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
        private void Forget(IEnumerator<string> enumerator)
        {
            lock (this.gate)
            {
                for (int i = this.retained.Count - 1; i >= 0; i--)
                    if (object.ReferenceEquals(this.retained[i], enumerator)) this.retained.RemoveAt(i);
            }
        }
        private int RetainedCount() { lock (this.gate) { return this.retained.Count; } }
        private IEnumerator<string> RetainedAt(int index)
        {
            lock (this.gate) { return index >= 0 && index < this.retained.Count ? this.retained[index] : null; }
        }

        private static RecordReadStatus StatusOf(CutEnd end)
        {
            return end == CutEnd.Withdrawn ? RecordReadStatus.Cancelled : RecordReadStatus.Expired;
        }
        private CutEnd End(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(this.time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }
    }
}
