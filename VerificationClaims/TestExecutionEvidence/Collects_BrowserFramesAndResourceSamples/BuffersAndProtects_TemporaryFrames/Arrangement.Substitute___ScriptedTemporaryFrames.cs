// ◆ In-memory scripted temporary store for the buffer's protocol cases: records every call, answers as scripted and
//   can hold one read at a test-owned rendezvous.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    // [Constraint] Done writes keep the bytes; Done or AlreadyAbsent deletions drop them. A scripted answer applies to
    //   the named frame id only. A held read waits at most HoldBound and then fails the case through ReadHoldTimedOut.
    internal sealed class ScriptedTemporaryFrames : ITemporaryFrames
    {
        private static readonly TimeSpan HoldBound = TimeSpan.FromSeconds(20);
        private readonly object _gate = new object();
        private readonly Dictionary<string, byte[]> _files = new Dictionary<string, byte[]>();
        private readonly Dictionary<string, TemporaryStatus> _writes = new Dictionary<string, TemporaryStatus>();
        private readonly Dictionary<string, TemporaryStatus> _deletes = new Dictionary<string, TemporaryStatus>();
        private readonly Dictionary<string, TemporaryStatus> _reads = new Dictionary<string, TemporaryStatus>();
        private readonly List<string> _calls = new List<string>();
        private readonly ManualResetEventSlim _held = new ManualResetEventSlim(false);
        private readonly ManualResetEventSlim _release = new ManualResetEventSlim(false);
        private string _holdFrame;

        internal DirectoryRemoval Removal = new DirectoryRemoval(DirectoryRemovalStatus.Removed, 0, 0);
        internal TemporaryStatus Tenure = TemporaryStatus.Done;
        internal TemporaryStatus AllWrites = TemporaryStatus.Done;
        internal bool ReadHoldTimedOut;
        internal TimeSpan LastWriteBound;
        internal TimeSpan LastDeleteBound;
        internal WriterGrant LastGrant;
        internal Action<string> BeforeWriteAnswer;

        internal string[] Calls
        {
            get { lock (_gate) return _calls.ToArray(); }
        }

        internal int Count(string prefix)
        {
            lock (_gate)
            {
                int count = 0;
                foreach (string call in _calls) if (call.StartsWith(prefix, StringComparison.Ordinal)) count++;
                return count;
            }
        }

        internal bool Holds(string frameId)
        {
            lock (_gate) return _files.ContainsKey(frameId);
        }

        internal void WriteAnswers(string frameId, TemporaryStatus status)
        {
            lock (_gate) _writes[frameId] = status;
        }

        internal void DeleteAnswers(string frameId, TemporaryStatus status)
        {
            lock (_gate) _deletes[frameId] = status;
        }

        internal void ReadAnswers(string frameId, TemporaryStatus status)
        {
            lock (_gate) _reads[frameId] = status;
        }

        internal void Corrupt(string frameId)
        {
            lock (_gate) _files[frameId][2] ^= 0x5A;
        }

        internal void HoldRead(string frameId)
        {
            lock (_gate) _holdFrame = frameId;
        }

        internal bool WaitHeld(TimeSpan bound)
        {
            return _held.Wait(bound);
        }

        internal void ReleaseRead()
        {
            _release.Set();
        }

        public TemporaryOutcome Write(WriterGrant grant, string frameId, ImmutableArray<byte> jpeg, MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate)
            {
                _calls.Add("Write " + frameId);
                if (BeforeWriteAnswer != null) BeforeWriteAnswer(frameId);
                LastWriteBound = cut.Bound;
                LastGrant = grant;
                TemporaryStatus status;
                if (!_writes.TryGetValue(frameId, out status)) status = AllWrites;
                if (status == TemporaryStatus.Done || status == TemporaryStatus.Failed) { var copy = new byte[jpeg.Length]; jpeg.CopyTo(copy); _files[frameId] = copy; }
                return new TemporaryOutcome(status);
            }
        }

        public TemporaryRead Read(WriterGrant grant, string frameId, MonotonicCut cut, CancellationToken cancellation)
        {
            bool hold;
            lock (_gate)
            {
                _calls.Add("Read " + frameId);
                hold = frameId == _holdFrame;
            }
            if (hold)
            {
                _held.Set();
                if (!_release.Wait(HoldBound)) ReadHoldTimedOut = true;
            }
            lock (_gate)
            {
                byte[] bytes;
                TemporaryStatus scripted;
                if (_reads.TryGetValue(frameId, out scripted)) return new TemporaryRead(scripted, null);
                if (!_files.TryGetValue(frameId, out bytes)) return new TemporaryRead(TemporaryStatus.AlreadyAbsent, null);
                return new TemporaryRead(TemporaryStatus.Done, (byte[])bytes.Clone());
            }
        }

        public TemporaryOutcome Delete(WriterGrant grant, string frameId, MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate)
            {
                _calls.Add("Delete " + frameId);
                LastDeleteBound = cut.Bound;
                LastGrant = grant;
                TemporaryStatus status;
                if (!_deletes.TryGetValue(frameId, out status)) status = _files.ContainsKey(frameId) ? TemporaryStatus.Done : TemporaryStatus.AlreadyAbsent;
                if (status == TemporaryStatus.Done || status == TemporaryStatus.AlreadyAbsent) _files.Remove(frameId);
                return new TemporaryOutcome(status);
            }
        }

        public DirectoryRemoval RemoveExecution(WriterGrant grant, MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate)
            {
                _calls.Add("Remove " + grant.Binding.ExecutionId);
                if (Removal.Status == DirectoryRemovalStatus.Removed) _files.Clear();
                return Removal;
            }
        }

        public TemporaryOutcome HoldsTenure(WriterGrant grant)
        {
            lock (_gate)
            {
                _calls.Add("Tenure " + grant.Purpose);
                return new TemporaryOutcome(Tenure);
            }
        }
    }
}
