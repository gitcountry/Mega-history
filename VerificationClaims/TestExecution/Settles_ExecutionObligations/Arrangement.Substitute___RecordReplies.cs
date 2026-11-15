//◆ Scope: Forwards every course call to the real record and withholds, scripts or delays one named reply.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations
{
    //◆ Scope:
    //◆   Covers:     The real course factory reached through one forwarding boundary. While a close is withheld for
    //◆               a named execution, that course's Close answers neither stream closed and asks the real course
    //◆               nothing, so its real writer stays held. While an artifact acknowledgement is withheld, the
    //◆               first artifact write answers Uncertain, after the real write when it is set to land and without
    //◆               it otherwise. A case probe may run inside the pass before each forwarded close. The next job
    //◆               definition may be answered or delayed by the case, and the next acquisition of existing
    //◆               Evidence may be answered with a scripted standing.
    //◆               One named gap can be forwarded with a spent write cut.
    //◆   Excludes:   Authoring, reading or storing any row. Commands and Capture pass through untouched.
    internal sealed class RecordReplies : IRecordCourseFactory
    {
        private readonly IRecordCourseFactory _real;
        private string _heldClose;
        private bool _loseArtifact;
        private bool _artifactLands;

        internal RecordReplies(IRecordCourseFactory real)
        {
            if (real == null) throw new ArgumentNullException(nameof(real));
            _real = real;
        }

        internal int WithheldCloses { get; private set; }

        internal int LostArtifacts { get; private set; }
        internal string ExpiringGap { get; set; }
        internal GapFact ExpiredGap { get; private set; }

        //◆ Invariant:    Run inside the pass before each course close is forwarded, while its real writer is still
        //◆               held. The case clears it once observed.
        internal Action Closing { get; set; }

        //◆ Invariant:    Asked once, with that write's own cut, at the next job definition. An answer it returns stands
        //◆               for the write, which then never reaches the real course. A null answer forwards the write.
        internal Func<MonotonicCut, FactWriteAnswer> Defining { get; set; }

        //◆ Invariant:    The next acquisition of existing Evidence answers this standing and asks the real course
        //◆               nothing.
        internal RecordOpenStatus? Acquisition { get; set; }

        internal void HoldClose(ExecutionBinding binding) { _heldClose = binding.ExecutionId; }

        internal void ReleaseClose() { _heldClose = null; }

        internal void LoseNextArtifact(bool lands)
        {
            _loseArtifact = true;
            _artifactLands = lands;
        }

        public void Create(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
            out IRecordWork work)
        {
            IRecordControl realControl;
            IRecordWork realWork;
            _real.Create(out realControl, out commands, out capture, out realWork);
            control = realControl == null ? null : new RepliedControl(this, realControl);
            work = realWork == null ? null : new RepliedWork(this, realWork);
        }

        private bool Withholds(string executionId)
        {
            if (executionId == null || !string.Equals(executionId, _heldClose, StringComparison.Ordinal))
                return false;
            WithheldCloses++;
            return true;
        }

        private sealed class RepliedControl : IRecordControl
        {
            private readonly RecordReplies _owner;
            private readonly IRecordControl _real;
            private string _executionId;

            internal RepliedControl(RecordReplies owner, IRecordControl real)
            {
                _owner = owner;
                _real = real;
            }

            public RecordOpenAnswer Open(ExecutionBinding binding, RecordOpenPurpose purpose, MonotonicCut cut,
                CancellationToken cancellation)
            {
                _executionId = binding?.ExecutionId;
                return _real.Open(binding, purpose, cut, cancellation);
            }

            public RecordCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
            {
                _owner.Closing?.Invoke();
                if (_owner.Withholds(_executionId)) return new RecordCloseAnswer(false, false, RecordFault.Unestablished);
                return _real.Close(cut, cancellation);
            }
        }

        private sealed class RepliedWork : IRecordWork
        {
            private readonly RecordReplies _owner;
            private readonly IRecordWork _real;

            internal RepliedWork(RecordReplies owner, IRecordWork real)
            {
                _owner = owner;
                _real = real;
            }

            //◆ Invariant:    Only the first artifact write after LoseNextArtifact answers Uncertain. A landing loss
            //◆               lets the real record write first, so the row stands while its acknowledgement is lost.
            public FactWriteAnswer RecordArtifact(QualifiedArtifact artifact, MonotonicCut cut,
                CancellationToken cancellation)
            {
                if (!_owner._loseArtifact) return _real.RecordArtifact(artifact, cut, cancellation);
                _owner._loseArtifact = false;
                _owner.LostArtifacts++;
                if (_owner._artifactLands) _real.RecordArtifact(artifact, cut, cancellation);
                return new FactWriteAnswer(FactWriteStatus.Uncertain, RecordFault.Unestablished, null);
            }

            public FactWriteAnswer RecordProgress(JobProgress progress, MonotonicCut cut,
                CancellationToken cancellation)
            { return _real.RecordProgress(progress, cut, cancellation); }

            public FactWriteAnswer RecordAbsence(InputAbsence absence, MonotonicCut cut,
                CancellationToken cancellation)
            { return _real.RecordAbsence(absence, cut, cancellation); }

            public FactWriteAnswer RecordGap(GapFact gap, MonotonicCut cut, CancellationToken cancellation)
            {
                if (string.Equals(gap.Identity, _owner.ExpiringGap, StringComparison.Ordinal))
                {
                    _owner.ExpiringGap = null;
                    _owner.ExpiredGap = gap;
                    cut = new MonotonicCut(cut.EntryTimestamp, TimeSpan.Zero);
                }
                return _real.RecordGap(gap, cut, cancellation);
            }

            public RecordOpenStatus EstablishExistingEvidence(MonotonicCut cut, CancellationToken cancellation,
                out RecordFault fault)
            {
                RecordOpenStatus? scripted = _owner.Acquisition;
                _owner.Acquisition = null;
                if (scripted == null) return _real.EstablishExistingEvidence(cut, cancellation, out fault);
                fault = RecordFault.Busy;
                return scripted.Value;
            }

            public FactWriteAnswer RecordRecoveredLifecycle(LifecycleFact fact, TerminalProposal terminal,
                MonotonicCut cut, CancellationToken cancellation)
            { return _real.RecordRecoveredLifecycle(fact, terminal, cut, cancellation); }

            public FactWriteAnswer CloseRecoveredRecording(RecordingClosure closure, MonotonicCut cut,
                CancellationToken cancellation)
            { return _real.CloseRecoveredRecording(closure, cut, cancellation); }

            public FactWriteAnswer CloseRecoveredCapture(CaptureClosure closure, MonotonicCut cut,
                CancellationToken cancellation)
            { return _real.CloseRecoveredCapture(closure, cut, cancellation); }

            public FactWriteAnswer DefineRecoveredJob(VideoJob job, MonotonicCut cut,
                CancellationToken cancellation)
            {
                Func<MonotonicCut, FactWriteAnswer> defining = _owner.Defining;
                _owner.Defining = null;
                return defining?.Invoke(cut) ?? _real.DefineRecoveredJob(job, cut, cancellation);
            }

            public FactWriteAnswer BindRecoveredHandoff(HandoffFact handoff, MonotonicCut cut,
                CancellationToken cancellation)
            { return _real.BindRecoveredHandoff(handoff, cut, cancellation); }

            public FactWriteAnswer Finalize(FinalizedFact finalized, MonotonicCut cut,
                CancellationToken cancellation)
            { return _real.Finalize(finalized, cut, cancellation); }

            public FactWriteAnswer RecordPublication(PublicationFact publication, MonotonicCut cut,
                CancellationToken cancellation)
            { return _real.RecordPublication(publication, cut, cancellation); }

            public SourceRead CopyStablePrefixes(RecordPrefix commands, RecordPrefix evidence, StorageRoot stage,
                MonotonicCut cut, CancellationToken cancellation)
            { return _real.CopyStablePrefixes(commands, evidence, stage, cut, cancellation); }
        }
    }
}
