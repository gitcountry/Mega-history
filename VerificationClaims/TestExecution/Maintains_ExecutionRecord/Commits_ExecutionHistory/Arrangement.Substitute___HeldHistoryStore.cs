// ◆ A scripted IHistoryStore protocol for the committer's own tests: holds one record per execution in memory, can hold
//   a replacement inside the call until the test releases it, and can answer a scripted status with or without applying
//   the frame.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] one coherent store protocol: a replacement applies only at the execution's expected revision (else
    //   Conflict), reads return that execution's current frame or Absent. A scripted answer is used once, by the next
    //   replacement only. A held replacement signals Entered and waits for Release, bounded by its own watchdog so a
    //   stuck test fails instead of hanging; the watchdog never answers for the store.
    internal sealed class HeldHistoryStore : IHistoryStore
    {
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(20);
        private readonly object _sync = new object();
        private readonly ManualResetEventSlim _entered = new ManualResetEventSlim(false);
        private readonly ManualResetEventSlim _release = new ManualResetEventSlim(false);
        private readonly Dictionary<string, byte[]> _frames = new Dictionary<string, byte[]>();
        private readonly Dictionary<string, long> _revisions = new Dictionary<string, long>();
        private bool _hold;
        private HistoryCommitStatus? _scripted;
        private bool _applyScripted;
        private int _replacements;
        private int _reads;
        private int _acting;
        private int _maximumActing;

        internal int Replacements { get { lock (_sync) return _replacements; } }
        internal int Reads { get { lock (_sync) return _reads; } }
        internal int MaximumConcurrentReplacements { get { lock (_sync) return _maximumActing; } }
        // [Constraint] the execution's current frame, or null.
        internal byte[] Frame(ExecutionBinding binding) { lock (_sync) { byte[] frame; return _frames.TryGetValue(binding.ExecutionId, out frame) ? frame : null; } }
        internal StoredHistoryStatus? ReadAnswer { get; set; }

        // [Constraint] the next replacement answers this status; apply says whether its frame lands anyway (an
        //   unestablished commit that in fact happened).
        internal void ScriptNext(HistoryCommitStatus status, bool apply) { lock (_sync) { _scripted = status; _applyScripted = apply; } }

        internal void HoldNext() { lock (_sync) { _hold = true; _entered.Reset(); _release.Reset(); } }
        internal bool Entered(TimeSpan bound) { return _entered.Wait(bound); }
        internal void Release() { _release.Set(); }

        public StoredHistory Read(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_sync)
            {
                _reads++;
                if (ReadAnswer.HasValue) return new StoredHistory(ReadAnswer.Value, null);
                byte[] frame;
                return _frames.TryGetValue(binding.ExecutionId, out frame) ? new StoredHistory(StoredHistoryStatus.Found, frame) : new StoredHistory(StoredHistoryStatus.Absent, null);
            }
        }

        public HistoryCommit Replace(WriterGrant grant, ExecutionBinding binding, long expectedRevision, byte[] content, MonotonicCut cut, CancellationToken cancellation)
        {
            bool hold;
            lock (_sync)
            {
                _replacements++;
                _acting++;
                _maximumActing = Math.Max(_maximumActing, _acting);
                hold = _hold;
                _hold = false;
            }
            try
            {
                if (hold)
                {
                    _entered.Set();
                    if (!_release.Wait(Watchdog)) throw new TimeoutException("held replacement was never released");
                }
                lock (_sync)
                {
                    string key = binding.ExecutionId;
                    long revision;
                    if (!_revisions.TryGetValue(key, out revision)) revision = 0;
                    if (_scripted.HasValue)
                    {
                        HistoryCommitStatus status = _scripted.Value;
                        _scripted = null;
                        if (_applyScripted && revision == expectedRevision) { _frames[key] = content; _revisions[key] = expectedRevision + 1; }
                        return new HistoryCommit(status);
                    }
                    if (revision != expectedRevision) return new HistoryCommit(HistoryCommitStatus.Conflict);
                    _frames[key] = content;
                    _revisions[key] = expectedRevision + 1;
                    return new HistoryCommit(HistoryCommitStatus.Committed);
                }
            }
            finally
            {
                lock (_sync) _acting--;
            }
        }
    }
}
