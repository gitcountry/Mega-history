//◆ Own read admission and closure without charging a speculative CLR object graph.
//◆ Best-known arts: bounded concurrency; state encapsulation.
//◇ Minimal sufficiency: one call slot owner, not per-view reservations or a global memory allocator.
using System;
using System.Threading;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    internal sealed class ReadAdmission
    {
        //◆ The whole critical section is these counters and the retained reader handles: no native call and no
        //◆ allocation beyond one snapshot happens inside it. This owner holds the readers and never calls them.
        private readonly object gate = new object();
        private readonly List<ICommandFactReader> owedCommandReaders = new List<ICommandFactReader>();
        private readonly List<IEvidenceFactReader> owedEvidenceReaders = new List<IEvidenceFactReader>();
        private readonly int maximumConcurrentReads;
        private int active;
        private bool closed;

        public ReadAdmission(ReviewReadLimits limits)
        {
            if (limits == null) throw new ArgumentNullException("limits");
            if (limits.MaximumConcurrentReads <= 0)
                throw new ArgumentException("read admission needs a positive concurrent-read limit", "limits");
            this.maximumConcurrentReads = limits.MaximumConcurrentReads;
        }
        public bool TryEnter()
        {
            lock (this.gate)
            {
                //◆ No read starts while admission is closed, every slot is taken, or a previous reader's close is
                //◆ still owed: a stacked open would hide that retained native custody.
                if (this.closed || this.active >= this.maximumConcurrentReads) return false;
                if (this.owedCommandReaders.Count > 0 || this.owedEvidenceReaders.Count > 0) return false;
                this.active = this.active + 1;
                return true;
            }
        }
        public void Leave()
        {
            lock (this.gate) { if (this.active > 0) this.active = this.active - 1; }
        }
        public void CloseAdmission()
        {
            lock (this.gate) { this.closed = true; }
        }
        //◆ A reader whose Close did not answer Retired keeps its native custody, so the handle itself is retained
        //◆ and retirement can ask it again. Never dropped: losing a handle is the one failure this owner exists to
        //◆ prevent. Growth is bounded by the admitted slots, because the first retained handle makes TryEnter
        //◆ refuse every later entrant and each admitted read opens at most one reader per stream.
        public void RetainOwedReader(ICommandFactReader reader)
        {
            if (reader == null) return;
            lock (this.gate) { this.owedCommandReaders.Add(reader); }
        }
        public void RetainOwedReader(IEvidenceFactReader reader)
        {
            if (reader == null) return;
            lock (this.gate) { this.owedEvidenceReaders.Add(reader); }
        }
        //◆ Handed out one at a time so the caller retries each close outside this critical section, and so no
        //◆ collection of handles leaves the owner. The handles stay retained until an actual Retired comes back.
        public int OwedCommandReaderCount()
        {
            lock (this.gate) { return this.owedCommandReaders.Count; }
        }
        public int OwedEvidenceReaderCount()
        {
            lock (this.gate) { return this.owedEvidenceReaders.Count; }
        }
        public ICommandFactReader OwedCommandReaderAt(int index)
        {
            lock (this.gate) { return index >= 0 && index < this.owedCommandReaders.Count ? this.owedCommandReaders[index] : null; }
        }
        public IEvidenceFactReader OwedEvidenceReaderAt(int index)
        {
            lock (this.gate) { return index >= 0 && index < this.owedEvidenceReaders.Count ? this.owedEvidenceReaders[index] : null; }
        }
        //◆ Released on the one observed fact that ends the custody: that exact handle answered Retired.
        public void ReleaseOwedReader(ICommandFactReader reader)
        {
            lock (this.gate)
            {
                for (int i = this.owedCommandReaders.Count - 1; i >= 0; i--)
                    if (object.ReferenceEquals(this.owedCommandReaders[i], reader)) this.owedCommandReaders.RemoveAt(i);
            }
        }
        public void ReleaseOwedReader(IEvidenceFactReader reader)
        {
            lock (this.gate)
            {
                for (int i = this.owedEvidenceReaders.Count - 1; i >= 0; i--)
                    if (object.ReferenceEquals(this.owedEvidenceReaders[i], reader)) this.owedEvidenceReaders.RemoveAt(i);
            }
        }
        public bool IsDrained()
        {
            lock (this.gate)
            {
                return this.closed && this.active == 0
                    && this.owedCommandReaders.Count == 0 && this.owedEvidenceReaders.Count == 0;
            }
        }
    }
}
