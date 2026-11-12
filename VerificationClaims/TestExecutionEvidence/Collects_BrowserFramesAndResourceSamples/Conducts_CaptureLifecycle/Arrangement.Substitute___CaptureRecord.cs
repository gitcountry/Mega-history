//◆ Scope: Scripts append answers, storage faults and the Evidence-end witness, keeping each submitted value and cut.
//◆ Best-known arts: one-collaborator protocol substitute; recorded interaction; deterministic fault injection.
//◇ Minimal sufficiency: scripted statuses, controlled append holds and known failures; no append course or file.
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    //◆ BoundInference:
    //◆   From:       The retained append calls and scripted answers.
    //◆   Warrants:   Capture's submitted values, original cuts and response handling.
    //◆   LeavesOpen: A real Record commit, conflict or uncertain durability.
    internal sealed class CaptureRecord : IRecordCapture
    {
        private readonly CaptureLifecycleArrangement.Calls _journal;
        private readonly List<FactWriteStatus?> _windowScript = new List<FactWriteStatus?>();
        private readonly List<FactWriteStatus?> _stillScript = new List<FactWriteStatus?>();
        private readonly List<FactWriteStatus?> _sampleScript = new List<FactWriteStatus?>();
        private readonly List<FactWriteStatus?> _closeScript = new List<FactWriteStatus?>();
        private bool _evidenceEndMarked;
        private bool _markOnWindowAnswer;
        private readonly object _gate = new object();
        private ManualResetEventSlim _entered;
        private ManualResetEventSlim _release;
        private ManualResetEventSlim _stillEntered;
        private ManualResetEventSlim _stillRelease;
        private bool _throwOnWindow;
        private bool _throwOnSample;
        private bool _busyOnWindow;
        private bool _busyOnStill;

        internal CaptureRecord(CaptureLifecycleArrangement.Calls journal)
        {
            _journal = journal;
            Windows = new List<WindowFact>();
            WindowCuts = new List<MonotonicCut>();
            Stills = new List<StillFact>();
            StillCuts = new List<MonotonicCut>();
            Samples = new List<ResourceSample>();
            SampleCuts = new List<MonotonicCut>();
            Gaps = new List<GapFact>();
            Closures = new List<CaptureClosure>();
            Jobs = new List<VideoJob>();
            SessionDiagnostics = new List<UnassignedDiagnostics>();
        }

        internal List<WindowFact> Windows { get; }
        internal List<MonotonicCut> WindowCuts { get; }
        internal List<StillFact> Stills { get; }
        internal List<MonotonicCut> StillCuts { get; }
        internal List<ResourceSample> Samples { get; }
        internal List<MonotonicCut> SampleCuts { get; }
        internal List<GapFact> Gaps { get; }
        internal List<CaptureClosure> Closures { get; }
        internal List<VideoJob> Jobs { get; }
        internal List<UnassignedDiagnostics> SessionDiagnostics { get; }

        //◆ Invariant:    An unscripted fact kind commits. A scripted kind repeats its last status after its sequence
        //◆               ends.
        internal void ScriptWindow(params FactWriteStatus?[] statuses) { Script(_windowScript, statuses); }

        internal void ScriptStill(params FactWriteStatus?[] statuses) { Script(_stillScript, statuses); }

        internal void ScriptSample(params FactWriteStatus?[] statuses) { Script(_sampleScript, statuses); }

        internal void ScriptClose(params FactWriteStatus?[] statuses) { Script(_closeScript, statuses); }

        //◆ BoundInference:
        //◆   From:       The next scripted operational storage failure.
        //◆   Warrants:   The selected call throws before this substitute records it.
        //◆   LeavesOpen: A native storage fault.
        internal void ThrowOnceOnWindow() { lock (_gate) { _throwOnWindow = true; } }

        internal void ThrowOnceOnSample() { lock (_gate) { _throwOnSample = true; } }

        //◆ Invariant:    The one-shot Busy response is a Refused append with RecordFault.Busy and the call remains
        //◆               recorded.
        internal void BusyOnceOnWindow() { lock (_gate) { _busyOnWindow = true; } }

        internal void BusyOnceOnStill() { lock (_gate) { _busyOnStill = true; } }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold one window append inside the controlled port.
        //◇   Because:    The case can observe another call at that specific boundary.
        internal void HoldNextWindow(ManualResetEventSlim entered, ManualResetEventSlim release)
        {
            lock (_gate)
            {
                _entered = entered;
                _release = release;
            }
        }

        public FactWriteAnswer RecordWindow(WindowFact window, MonotonicCut cut, CancellationToken cancellation)
        {
            ManualResetEventSlim entered;
            ManualResetEventSlim release;
            FactWriteAnswer answer;
            bool busy;
            lock (_gate)
            {
                if (_throwOnWindow)
                {
                    _throwOnWindow = false;
                    throw new IOException("scripted known storage failure at the window append");
                }
                entered = _entered;
                release = _release;
                _entered = null;
                _release = null;
                Windows.Add(window);
                WindowCuts.Add(cut);
                answer = Answer(_windowScript, Windows.Count);
                busy = _busyOnWindow;
                _busyOnWindow = false;
                //◆ Invariant:    The answer is decided before the mark, so the marked course accepted no write.
                if (_markOnWindowAnswer)
                {
                    _markOnWindowAnswer = false;
                    _evidenceEndMarked = true;
                }
            }
            _journal.Note("record.window");
            if (busy) return new FactWriteAnswer(FactWriteStatus.Refused, RecordFault.Busy, null);
            if (entered != null)
            {
                entered.Set();
                release.Wait();
                _journal.Note("record.window.released");
            }
            return answer;
        }

        internal void HoldNextStill(ManualResetEventSlim entered, ManualResetEventSlim release)
        {
            lock (_gate)
            {
                _stillEntered = entered;
                _stillRelease = release;
            }
        }

        public FactWriteAnswer RecordStill(StillFact still, MonotonicCut cut, CancellationToken cancellation)
        {
            ManualResetEventSlim entered;
            ManualResetEventSlim release;
            FactWriteAnswer answer;
            lock (_gate)
            {
                Stills.Add(still);
                StillCuts.Add(cut);
                answer = _busyOnStill
                    ? new FactWriteAnswer(FactWriteStatus.Refused, RecordFault.Busy, null)
                    : Answer(_stillScript, Stills.Count);
                _busyOnStill = false;
                entered = _stillEntered;
                release = _stillRelease;
                _stillEntered = null;
                _stillRelease = null;
            }
            _journal.Note("record.still");
            if (entered != null)
            {
                entered.Set();
                release.Wait();
            }
            return answer;
        }

        public FactWriteAnswer RecordSample(ResourceSample sample, MonotonicCut cut,
            CancellationToken cancellation)
        {
            lock (_gate)
            {
                if (_throwOnSample)
                {
                    _throwOnSample = false;
                    throw new IOException("scripted known storage failure at the sample append");
                }
                Samples.Add(sample);
                SampleCuts.Add(cut);
            }
            _journal.Note("record.sample");
            return Answer(_sampleScript, Samples.Count);
        }

        internal bool RefuseNextGapAsBusy { get; set; }
        internal bool LeaveNextGapUncertain { get; set; }
        internal string ConflictingGapId { get; set; }
        internal List<GapFact> GapAttempts { get; } = new List<GapFact>();

        //◆ Precondition:
        //◆   Requires:   Submit no further Evidence fact to this substitute once it is marked.
        //◆   By:         The case.
        //◆ Invariant:    An unmarked course withholds the witness. The mark is one way, as the real course's own
        //◆               Evidence-end mark stands until that course physically closes and then accepts no write.
        internal void MarkEvidenceEndUnestablished() { lock (_gate) { _evidenceEndMarked = true; } }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Let the next window answer carry the mark.
        //◇   Because:    An uncertain Evidence append is what leaves that course's append end unestablished, so this
        //◇               is the one truthful way a case can place the transition inside a running retirement.
        internal void MarkEvidenceEndOnNextWindowAnswer() { lock (_gate) { _markOnWindowAnswer = true; } }

        public bool IsEvidenceEndUnestablished()
        {
            bool answer;
            lock (_gate) { answer = _evidenceEndMarked; }
            _journal.Note("record.evidenceEnd");
            return answer;
        }

        public FactWriteAnswer RecordGap(GapFact gap, MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate)
            {
                GapAttempts.Add(gap);
                if (gap.Identity == ConflictingGapId)
                    return new FactWriteAnswer(FactWriteStatus.Conflict, RecordFault.Invalid, null);
                if (RefuseNextGapAsBusy)
                {
                    RefuseNextGapAsBusy = false;
                    return new FactWriteAnswer(FactWriteStatus.Refused, RecordFault.Busy, null);
                }
                if (LeaveNextGapUncertain)
                {
                    LeaveNextGapUncertain = false;
                    return new FactWriteAnswer(FactWriteStatus.Uncertain, RecordFault.IoFailure, null);
                }
                Gaps.Add(gap);
            }
            _journal.Note("record.gap");
            return Answer(null, Gaps.Count);
        }

        public FactWriteAnswer RecordSessionDiagnostics(UnassignedDiagnostics diagnostics, MonotonicCut cut,
            CancellationToken cancellation)
        {
            lock (_gate) { SessionDiagnostics.Add(diagnostics); }
            _journal.Note("record.sessionDiagnostics");
            return Answer(null, SessionDiagnostics.Count);
        }

        public FactWriteAnswer CloseCapture(CaptureClosure closure, MonotonicCut cut,
            CancellationToken cancellation)
        {
            lock (_gate) { Closures.Add(closure); }
            _journal.Note("record.close");
            return Answer(_closeScript, Closures.Count);
        }

        public FactWriteAnswer DefineJob(VideoJob job, MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate) { Jobs.Add(job); }
            _journal.Note("record.job");
            return Answer(null, Jobs.Count);
        }

        private static void Script(List<FactWriteStatus?> script, FactWriteStatus?[] statuses)
        {
            script.Clear();
            for (int i = 0; i < statuses.Length; i++) script.Add(statuses[i]);
        }

        //◆ Invariant:    Only a committed scripted answer carries an appended prefix.
        private FactWriteAnswer Answer(List<FactWriteStatus?> script, int call)
        {
            FactWriteStatus? status = FactWriteStatus.Committed;
            if (script != null && script.Count > 0)
                status = script[call <= script.Count ? call - 1 : script.Count - 1];
            if (!status.HasValue) return null;
            if (status == FactWriteStatus.Committed || status == FactWriteStatus.Existing)
                return new FactWriteAnswer(status.Value, RecordFault.None,
                    new RecordPrefix(null, RecordStream.Evidence, "source-1", call, call, "chain-" + call));
            RecordFault fault = status == FactWriteStatus.Uncertain ? RecordFault.Unestablished
                : RecordFault.IoFailure;
            return new FactWriteAnswer(status.Value, fault, null);
        }
    }
}
