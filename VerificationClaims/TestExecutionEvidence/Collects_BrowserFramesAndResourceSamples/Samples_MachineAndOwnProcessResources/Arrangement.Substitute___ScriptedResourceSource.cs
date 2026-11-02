//◆ Scripts the machine, own-process and clock readings this series asks its two observation ports for.
//◆ Best-known arts: test double; recorded requests; scripted answers with a visible overrun.
//◇ Minimal sufficiency: one source answers one tick; no counter, processor-group or free-disk mechanism is faked.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    //◆ The two read ports are scripted together because one tick is one coherent host observation: the membership
    //◆ a sample is taken over and the reading taken over it have to agree within a case.
    //◆ Scope of the claim: this establishes the series' protocol and cadence only. It proves nothing about real
    //◆ processor counters, processor groups, free disk or process identity, whose home is the Observes_HostMachine
    //◆ and Controls_OwnedProcesses arrangements.
    internal sealed class ScriptedResourceSource : IHostObservation, IOwnedProcessRead
    {
        //◆ The clock domain every reading of this source is stamped in; a value of another domain is deliberately
        //◆ foreign to it.
        internal const string Domain = "clock-domain-1";
        private static readonly DateTimeOffset Anchor = new DateTimeOffset(2026, 10, 31, 17, 0, 0, TimeSpan.Zero);
        private readonly List<MachineSampleResult> _answers = new List<MachineSampleResult>();
        private readonly List<MachineSampleRequest> _requests = new List<MachineSampleRequest>();
        private readonly List<OwnedScope> _scopes = new List<OwnedScope>();
        private readonly ManualResetEventSlim _released = new ManualResetEventSlim(false);
        private readonly ManualResetEventSlim _reached = new ManualResetEventSlim(false);
        private readonly object _custody = new object();
        private long _receipt = 500000000L;
        private int _holdAt = -1;

        //◆ The membership the next read answers, and whether that read fails outright instead.
        internal OwnedMembers Members { get; set; }
        internal bool MembersFail { get; set; }
        internal int MemberReads { get; private set; }
        //◆ Readings asked for beyond this case's script. A case asserts this stays zero, so an extra or repeated
        //◆ port call cannot pass unnoticed behind a convenient default.
        internal int Overruns { get; private set; }
        internal int ClockReads { get; private set; }

        internal int Requests { get { lock (_custody) { return _requests.Count; } } }
        internal MachineSampleRequest RequestAt(int index) { lock (_custody) { return _requests[index]; } }
        internal OwnedScope ScopeAsked(int index) { lock (_custody) { return _scopes[index]; } }

        //◆ Enqueue one answer for one reading, in the order the case expects them to be asked for.
        internal void Script(MachineSampleResult answer) { lock (_custody) { _answers.Add(answer); } }

        //◆ The reading with this number, counted from one, stays inside the port until ReleaseReading. It holds a
        //◆ case at the one boundary between a tick being measured and that measurement being owned and submitted,
        //◆ which is reachable only from inside this received port.
        internal void HoldReading(int readingNumber) { lock (_custody) { _holdAt = readingNumber; } }

        //◆ Wait until the held reading is actually inside the port, so a case never asserts on a rendezvous that
        //◆ has not happened; false means it never arrived and the case must fail instead of continuing.
        internal bool WaitUntilReading(TimeSpan bound) { return _reached.Wait(bound); }

        internal void ReleaseReading() { _released.Set(); }

        //◆ A reading is inside the port right now and has not been released.
        internal bool ReadingHeld { get { return _reached.IsSet && !_released.IsSet; } }

        //◆ The held reading waited out its bound and was never released, which fails the case rather than hanging
        //◆ the run on a subject that never returns.
        internal bool HeldReadingExpired { get; private set; }

        //◆ One persisted observation of one reading: this source's own clock domain, an increasing receipt tick in
        //◆ persisted 100 ns units, and no source time, which is what a clock finding actually carries.
        internal static ObservationTime At(long receiptTick)
        {
            return new ObservationTime(Domain, false, 0L, receiptTick, Disposition.Observed,
                Anchor.AddTicks(receiptTick), Anchor.AddTicks(receiptTick + 5L), TimeShape.Point,
                TimeSpan.FromMilliseconds(1));
        }

        //◆ A value of a clock domain this source never produces, for a cutoff that must not end this series'
        //◆ extent or retime any reading in it.
        internal static ObservationTime Foreign(long receiptTick)
        {
            return new ObservationTime("clock-domain-elsewhere", false, 0L, receiptTick, Disposition.Observed,
                Anchor.AddTicks(receiptTick), Anchor.AddTicks(receiptTick + 5L), TimeShape.Point,
                TimeSpan.FromMilliseconds(1));
        }

        public OwnedMembers ReadMembers(OwnedScope scope)
        {
            lock (_custody)
            {
                MemberReads++;
                _scopes.Add(scope);
                if (MembersFail) throw new InvalidOperationException("this case's owned-process read fails");
                return Members;
            }
        }

        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
        {
            bool hold;
            MachineSampleResult answer;
            lock (_custody)
            {
                _requests.Add(request);
                hold = _requests.Count == _holdAt;
                if (_requests.Count > _answers.Count)
                {
                    Overruns++;
                    answer = new MachineSampleResult(ReadingStatus.Unavailable, null);
                }
                else answer = _answers[_requests.Count - 1];
            }
            if (hold)
            {
                _reached.Set();
                if (!_released.Wait(TimeSpan.FromSeconds(30))) HeldReadingExpired = true;
            }
            return answer;
        }

        //◆ The resource series observes no process lifecycle, so a call here is a defect in the subject rather than
        //◆ an answer this source is entitled to script.
        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation)
        { throw new InvalidOperationException("the resource series must not observe process lifecycle"); }

        //◆ One reading per call, with a receipt tick strictly later than the last, so a case can tell which actual
        //◆ reading an extent endpoint came from.
        //◆ Limit: the raw Timestamp here is this source's own counter, not the case's clock, so a body that treated
        //◆ it as a TimeProvider timestamp would be reading a foreign unit. This series reads only the observation.
        public ClockReading ReadClock()
        {
            lock (_custody)
            {
                ClockReads++;
                _receipt += 1000L;
                return new ClockReading(_receipt, At(_receipt));
            }
        }
    }
}
