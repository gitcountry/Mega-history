// ◆ A scripted IHistoryStore protocol for the committer's own tests: one published head and log per execution in
//   memory, a held commit the test releases, and a scripted status with or without publishing the revision.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] one coherent store protocol: a commit publishes only at the execution's current head (else
    //   Conflict) and appends its chunks; reads return that head or Absent and the committed bytes after an offset. A
    //   scripted answer is used once, by the next commit only. A held commit signals Entered and waits for Release,
    //   bounded by its own watchdog so a stuck test fails instead of hanging; the watchdog never answers for the store.
    internal sealed class HeldHistoryStore : IHistoryStore
    {
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(20);
        private readonly object _sync = new object();
        private readonly ManualResetEventSlim _entered = new ManualResetEventSlim(false);
        private readonly ManualResetEventSlim _release = new ManualResetEventSlim(false);
        private readonly Dictionary<string, HistoryHead> _heads = new Dictionary<string, HistoryHead>();
        private readonly Dictionary<string, byte[]> _logs = new Dictionary<string, byte[]>();
        private bool _hold;
        private HistoryCommitStatus? _scripted;
        private bool _applyScripted;
        private int _commits;
        private int _headReads;
        private int _chunkReads;
        private int _acting;
        private int _maximumActing;
        private int _readTokens;

        internal int Commits { get { lock (_sync) return _commits; } }
        internal int HeadReads { get { lock (_sync) return _headReads; } }
        internal int ChunkReads { get { lock (_sync) return _chunkReads; } }
        internal int MaximumConcurrentCommits { get { lock (_sync) return _maximumActing; } }
        internal HistoryHeadStatus? ReadAnswer { get; set; }
        public string NewReadToken() { lock (_sync) return "read-" + (++_readTokens).ToString(System.Globalization.CultureInfo.InvariantCulture); }

        // [Constraint] controlled delivery: runs inside each head read, before it answers, so a case can move the clock
        //   or withdraw the call while the read is in progress; it never chooses the read's answer.
        internal Action DuringHeadRead { get; set; }
        internal Action DuringFrameRead { get; set; }

        // [Constraint] no unit case reaches the settled-permission route (it needs the real decision units); the Pair
        //   proves the real admission. A call here fails the case rather than answering for the authority.
        public BeginTailStatus AdmitGrant(WriterGrant grant)
        {
            throw new InvalidOperationException("the held store does not simulate write-tail admission");
        }

        // [Constraint] one history per execution as the real store keeps it: its directory is named by the lower ASCII
        //   spelling of the id, so every spelling of an execution reaches the same head and log.
        private static string Key(ExecutionBinding binding)
        {
            char[] folded = binding.ExecutionId.ToCharArray();
            for (int i = 0; i < folded.Length; i++) if (folded[i] >= 'A' && folded[i] <= 'Z') folded[i] = (char)(folded[i] + 32);
            return new string(folded);
        }

        internal HistoryHead Head(ExecutionBinding binding) { lock (_sync) { HistoryHead head; return _heads.TryGetValue(Key(binding), out head) ? head : null; } }

        // [Constraint] replaces the execution's durable state behind the committer's back, as another writer would.
        internal void Replace(ExecutionBinding binding, HistoryHead head, byte[] log) { lock (_sync) { _heads[Key(binding)] = head; _logs[Key(binding)] = log; } }

        // [Constraint] the next commit answers this status; apply says whether its revision is published anyway (an
        //   unestablished publication that in fact happened).
        internal void ScriptNext(HistoryCommitStatus status, bool apply) { lock (_sync) { _scripted = status; _applyScripted = apply; } }

        internal void HoldNext() { lock (_sync) { _hold = true; _entered.Reset(); _release.Reset(); } }
        internal bool Entered(TimeSpan bound) { return _entered.Wait(bound); }
        internal void Release() { _release.Set(); }

        public HistoryHeadRead ReadHead(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            Action during = DuringHeadRead;
            if (during != null) during();
            lock (_sync)
            {
                _headReads++;
                if (ReadAnswer.HasValue) return new HistoryHeadRead(ReadAnswer.Value, null);
                HistoryHead head;
                return _heads.TryGetValue(Key(binding), out head) ? new HistoryHeadRead(HistoryHeadStatus.Found, head) : new HistoryHeadRead(HistoryHeadStatus.Absent, null);
            }
        }

        public HistoryChunks ReadChunks(ExecutionBinding binding, HistoryHead head, long fromOffset, long maxBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_sync)
            {
                _chunkReads++;
                byte[] log;
                if (!_logs.TryGetValue(Key(binding), out log) || log.Length < head.EndOffset) return new HistoryChunks(HistoryChunksStatus.Corrupt, null, fromOffset);
                byte[] content = new byte[head.EndOffset - fromOffset];
                Array.Copy(log, fromOffset, content, 0, content.Length);
                return new HistoryChunks(HistoryChunksStatus.Found, content, head.EndOffset);
            }
        }

        public HistoryChunks ReadFrames(ExecutionBinding binding, HistoryHead head, long fromOffset, long maxBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            Action during = DuringFrameRead;
            if (during != null) during();
            lock (_sync)
            {
                _chunkReads++;
                byte[] log;
                if (!_logs.TryGetValue(Key(binding), out log) || log.Length < head.EndOffset || head.EndOffset - fromOffset < HistoryFormat.ChunkHeaderBytes) return new HistoryChunks(HistoryChunksStatus.Corrupt, null, fromOffset);
                byte[] header = new byte[HistoryFormat.ChunkHeaderBytes];
                Array.Copy(log, fromOffset, header, 0, header.Length);
                ChunkHeader parsed = HistoryFormat.ReadChunkHeader(header);
                int length = header.Length + parsed.PayloadLength;
                if (!parsed.Valid || head.EndOffset - fromOffset < length) return new HistoryChunks(HistoryChunksStatus.Corrupt, null, fromOffset);
                if (length > maxBytes) return new HistoryChunks(HistoryChunksStatus.Budget, null, fromOffset);
                byte[] frame = new byte[length];
                Array.Copy(log, fromOffset, frame, 0, frame.Length);
                return new HistoryChunks(HistoryChunksStatus.Found, frame, fromOffset + length);
            }
        }

        public HistoryCommit Commit(WriterGrant grant, ExecutionBinding binding, HistoryHead expected, byte[] chunks, MonotonicCut cut, CancellationToken cancellation)
        {
            bool hold;
            lock (_sync)
            {
                _commits++;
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
                    if (!_release.Wait(Watchdog)) throw new TimeoutException("held commit was never released");
                }
                lock (_sync)
                {
                    string key = Key(binding);
                    HistoryHead current;
                    _heads.TryGetValue(key, out current);
                    bool atHead = HistoryFormat.SameHead(current, expected);
                    HistoryHead published = null;
                    bool apply = _scripted.HasValue ? _applyScripted : true;
                    if (atHead && apply)
                    {
                        byte[] log;
                        if (!_logs.TryGetValue(key, out log)) log = new byte[0];
                        byte[] next = new byte[log.Length + chunks.Length];
                        Array.Copy(log, next, log.Length);
                        Array.Copy(chunks, 0, next, log.Length, chunks.Length);
                        long revision = expected == null ? 1 : expected.Revision + 1;
                        published = new HistoryHead(revision, next.Length, HistoryFormat.InspectChunks(chunks, revision, expected == null ? HistoryFormat.GenesisDigest : expected.TailDigest).TailDigest);
                        _logs[key] = next;
                        _heads[key] = published;
                    }
                    if (_scripted.HasValue)
                    {
                        HistoryCommitStatus status = _scripted.Value;
                        _scripted = null;
                        return new HistoryCommit(status, status == HistoryCommitStatus.Committed ? published : null);
                    }
                    return atHead ? new HistoryCommit(HistoryCommitStatus.Committed, published) : new HistoryCommit(HistoryCommitStatus.Conflict, null);
                }
            }
            finally
            {
                lock (_sync) _acting--;
            }
        }
    }
}
