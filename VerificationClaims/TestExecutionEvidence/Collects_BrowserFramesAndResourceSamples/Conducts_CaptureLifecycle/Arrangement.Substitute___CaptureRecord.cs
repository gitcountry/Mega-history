//◆ Scripts each append's answer or one known storage failure, keeping the exact value and cut it was handed.
//◆ Best-known arts: one-collaborator protocol substitute; recorded interaction; deterministic fault injection.
//◇ Minimal sufficiency: scripted statuses, controlled append holds and known failures; no append course or file.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    //◆ Answers the status a case scripted for that fact kind, in order, and keeps the last one standing. It
    //◆  retains the exact value instance and the exact cut of every call, which is how a case states that a
    //◆  retry resubmitted the ORIGINAL value under its ORIGINAL cut rather than a replacement.
    //◆ This substitute establishes only what capture submitted and how it honoured the answer. Whether a real
    //◆  record commits, conflicts or stays uncertain is the record owner's own claim.
    internal sealed class CaptureRecord : IRecordCapture
    {
        private readonly CaptureLifecycleArrangement.Calls _journal;
        private readonly List<FactWriteStatus> _windowScript = new List<FactWriteStatus>();
        private readonly List<FactWriteStatus> _stillScript = new List<FactWriteStatus>();
        private readonly List<FactWriteStatus> _sampleScript = new List<FactWriteStatus>();
        private readonly List<FactWriteStatus> _closeScript = new List<FactWriteStatus>();
        private readonly List<FactWriteStatus> _jobScript = new List<FactWriteStatus>();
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
        internal List<ResourceSample> Samples { get; }
        internal List<MonotonicCut> SampleCuts { get; }
        internal List<GapFact> Gaps { get; }
        internal List<CaptureClosure> Closures { get; }
        internal List<VideoJob> Jobs { get; }
        internal List<UnassignedDiagnostics> SessionDiagnostics { get; }

        //◆ The statuses this kind answers, call by call; the last scripted status keeps answering afterwards.
        //◆  An unscripted kind commits, so a case scripts only the answers it exercises.
        internal void ScriptWindow(params FactWriteStatus[] statuses) { Script(_windowScript, statuses); }

        internal void ScriptStill(params FactWriteStatus[] statuses) { Script(_stillScript, statuses); }

        internal void ScriptSample(params FactWriteStatus[] statuses) { Script(_sampleScript, statuses); }

        internal void ScriptClose(params FactWriteStatus[] statuses) { Script(_closeScript, statuses); }

        internal void ScriptJob(params FactWriteStatus[] statuses) { Script(_jobScript, statuses); }

        //◆ Throws ONE known operational storage failure at this received boundary, before anything is
        //◆  retained, and behaves normally afterwards. A real record owner's own file layer is where such a
        //◆  failure originates; nothing here reproduces its internals or claims a real storage fault.
        internal void ThrowOnceOnWindow() { lock (_gate) { _throwOnWindow = true; } }

        internal void ThrowOnceOnSample() { lock (_gate) { _throwOnSample = true; } }

        //◆ Answers the next window or still append Refused with RecordFault.Busy, as the real Evidence slot does
        //◆  while another Evidence operation acts, and behaves normally afterwards. The call is still retained.
        internal void BusyOnceOnWindow() { lock (_gate) { _busyOnWindow = true; } }

        internal void BusyOnceOnStill() { lock (_gate) { _busyOnStill = true; } }

        //◆ Holds the next window append inside this port: it signals `entered` and waits for `release` before
        //◆  answering, so a case can observe whether another public call of the subject progresses meanwhile.
        //◆ It is a controlled hold at a real port boundary on another test thread; it is not an operating-system
        //◆  stall and establishes no general concurrency property. The arrangement owns both gates.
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
            return Answer(_jobScript, Jobs.Count);
        }

        private static void Script(List<FactWriteStatus> script, FactWriteStatus[] statuses)
        {
            script.Clear();
            for (int i = 0; i < statuses.Length; i++) script.Add(statuses[i]);
        }

        //◆ A committed answer carries the appended prefix; every other status carries its own fault and no
        //◆  prefix, so a caller cannot read a position out of an unestablished append.
        private FactWriteAnswer Answer(List<FactWriteStatus> script, int call)
        {
            FactWriteStatus status = FactWriteStatus.Committed;
            if (script != null && script.Count > 0)
                status = script[call <= script.Count ? call - 1 : script.Count - 1];
            if (status == FactWriteStatus.Committed || status == FactWriteStatus.Existing)
                return new FactWriteAnswer(status, RecordFault.None,
                    new RecordPrefix(null, RecordStream.Evidence, "source-1", call, call, "chain-" + call));
            RecordFault fault = status == FactWriteStatus.Uncertain ? RecordFault.Unestablished
                : RecordFault.IoFailure;
            return new FactWriteAnswer(status, fault, null);
        }
    }
}
