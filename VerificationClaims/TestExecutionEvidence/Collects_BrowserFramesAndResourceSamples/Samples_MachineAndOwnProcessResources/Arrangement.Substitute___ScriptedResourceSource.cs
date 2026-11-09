//◆ Scope: Scripts the machine, own-process and clock readings this series asks its two observation ports for.
//◆ Best-known arts: test double; recorded requests; scripted answers with a visible overrun.
//◇ Minimal sufficiency: one source answers one tick; no counter, processor-group or free-disk mechanism is faked.
using System;
using System.Collections.Generic;
using System.Threading;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Samples_MachineAndOwnProcessResources
{
    //◆ Scope:
    //◆   Covers:     Script and record paired membership and resource observations for one series tick.
    //◆   Excludes:   Real machine counters, processor groups, free disk and process identity.
    internal sealed class ScriptedResourceSource : IHostObservation, IOwnedProcessRead
    {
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
        private bool _holdNextClockRead;

        internal OwnedMembers Members { get; set; }
        internal bool MembersFail { get; set; }
        internal int MemberReads { get; private set; }
        internal int Overruns { get; private set; }
        internal int ClockReads { get; private set; }

        internal int Requests { get { lock (_custody) { return _requests.Count; } } }
        internal MachineSampleRequest RequestAt(int index) { lock (_custody) { return _requests[index]; } }
        internal OwnedScope ScopeAsked(int index) { lock (_custody) { return _scopes[index]; } }

        internal void Script(MachineSampleResult answer) { lock (_custody) { _answers.Add(answer); } }

        //◆ Scope:        Hold the numbered measurement after the tick is owned and before the series can offer its
        //◆               sample.
        internal void HoldReading(int readingNumber) { lock (_custody) { _holdAt = readingNumber; } }

        //◆ BoundInference:
        //◆   From:       A successful rendezvous wait.
        //◆   Warrants:   The measurement has reached its port and can be held while the case acts.
        internal bool WaitUntilReading(TimeSpan bound) { return _reached.Wait(bound); }

        internal void HoldNextClockRead() { lock (_custody) { _holdNextClockRead = true; } }

        internal void ReleaseReading() { _released.Set(); }

        internal bool ReadingHeld { get { return _reached.IsSet && !_released.IsSet; } }

        internal bool HeldReadingExpired { get; private set; }

        //◆ Invariant:    Each persisted reading has a receipt tick in 100 ns units and carries no source time.
        internal static ObservationTime At(long receiptTick)
        {
            return new ObservationTime(Domain, false, 0L, receiptTick, Disposition.Observed,
                Anchor.AddTicks(receiptTick), Anchor.AddTicks(receiptTick + 5L), TimeShape.Point,
                TimeSpan.FromMilliseconds(1));
        }

        //◆ Scope:        Supply an intentionally foreign cutoff to distinguish same-domain closure.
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
            if (hold) WaitForReadingRelease();
            return answer;
        }

        //◆ Scope:
        //◆   Covers:     Resource measurements.
        //◆   Excludes:   Process lifecycle observation, which fails the case if called.
        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation)
        { throw new InvalidOperationException("the resource series must not observe process lifecycle"); }

        //◆ Invariant:    Each read yields an increasing receipt observation. Raw Timestamp belongs to this source's
        //◆               counter and is foreign to the injected series clock.
        public ClockReading ReadClock()
        {
            bool hold;
            ClockReading reading;
            lock (_custody)
            {
                ClockReads++;
                _receipt += 1000L;
                reading = new ClockReading(_receipt, At(_receipt));
                hold = _holdNextClockRead;
                _holdNextClockRead = false;
            }
            if (hold) WaitForReadingRelease();
            return reading;
        }

        private void WaitForReadingRelease()
        {
            _reached.Set();
            if (!_released.Wait(TimeSpan.FromSeconds(30))) HeldReadingExpired = true;
        }
    }
}
