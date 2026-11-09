//◆ Scope:        Own read admission and closure without charging a speculative CLR object graph.
//◆ Best-known arts: bounded concurrency; state encapsulation.
//◇ Minimal sufficiency: one call slot owner, not per-view reservations or a global memory allocator.
using System;
using System.Collections.Generic;
using Mega.TestExecution.Keeps_ExecutionFacts;
namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    internal sealed class ReadAdmission
    {
        //◆ Invariant:    The admission gate guards counters and retained reader handles. Native calls run outside it.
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
                //◆ Invariant:    Admission refuses when closed, at its slot limit or while an earlier reader still owes
                //◆               close.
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
        //◆ Duty:
        //◆   Actor:      ReadAdmission.
        //◆   Do:         Keep the exact owed reader for retirement to retry.
        //◆ Invariant:    Once a reader is retained, later entrants cannot add custody. Each already-admitted call opens
        //◆               at most one reader per stream.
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
        //◆ Invariant:    Retirement takes one handle at a time so it calls Close outside the admission gate.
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
        //◆ Precondition: Release requires Retired from this exact reader.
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
