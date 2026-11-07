//◆ Scripts the host clock, predecessor settlement, owed-work kick, frozen policy and the runner stop channel.
//◆ Best-known arts: injected observation; explicit unavailable readings; scripted collaborator protocol.
//◇ Minimal sufficiency: readings follow the case's own controlled clock, so no host timing enters an assertion.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    internal sealed class ScriptedHostFacts : IHostObservation, ILiveHandoff, IWorkKick, IPolicyResolutionRead,
        IScriptStop
    {
        private readonly ControlledTime _time;

        internal ScriptedHostFacts(ControlledTime time)
        { _time = time; }

        internal List<SettlementRequest> SettlementRequests { get; } = new List<SettlementRequest>();
        internal List<ScriptStopRequest> StopRequests { get; } = new List<ScriptStopRequest>();
        internal int ClockReads { get; private set; }
        internal int KickCalls { get; private set; }
        //◆ The exact request of the last kick, retained so a case can read what was actually handed over
        //◆ rather than only that a kick happened.
        internal KickRequest Kicked { get; private set; }
        internal int PolicyReads { get; private set; }
        //◆ An unreadable clock answers null, which is the arranged "no established reading" case and never a
        //◆ substituted or remembered time.
        internal bool ClockUnavailable { get; set; }
        internal bool ClockIsReceiptOnly { get; set; }
        //◆ An established raw reading whose persisted observation could not be built, and one whose clock domain
        //◆ is unestablished: neither may be completed with a substituted domain or origin.
        internal bool ObservationUnavailable { get; set; }
        internal bool DomainUnavailable { get; set; }
        internal SettlementAnswer Settlement { get; set; }
        internal KickStatus KickStanding { get; set; } = KickStatus.Admitted;
        internal ScriptStopAnswer StopAnswer { get; set; } = ScriptStopAnswer.Enqueued;
        internal PolicyResolutionResult Policy { get; set; }

        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request,
            CancellationToken cancellation)
        { throw new NotSupportedException("Process observation is not this increment's course."); }

        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("Resource sampling belongs to the capture owner."); }

        //◆ One reading, two different units: the raw process-local timestamp a MonotonicCut uses, and the same
        //◆ instant converted once into persisted 100 ns units through the real shared conversion. A body that
        //◆ writes the raw timestamp where a persisted coordinate belongs therefore reads back differently.
        //◆ An established reading with no persisted observation, or with no clock domain, is arranged separately:
        //◆ the reading stays real and only its coordinates are unestablished.
        public ClockReading ReadClock()
        {
            ClockReads++;
            if (ClockUnavailable) return null;
            long timestamp = _time.GetTimestamp();
            if (ObservationUnavailable) return new ClockReading(timestamp, null);
            long receiptTick = ObservedDuration.ToPersistedUnits(timestamp, _time.TimestampFrequency);
            if (ClockIsReceiptOnly)
            {
                DateTimeOffset utc = LifecycleValues.Birth.AddTicks(receiptTick);
                return new ClockReading(timestamp, new ObservationTime(LifecycleValues.ClockDomain, false, 0,
                    receiptTick, Disposition.Observed, utc, utc, TimeShape.Point, TimeSpan.FromTicks(1)));
            }
            return new ClockReading(timestamp, DomainUnavailable
                ? LifecycleValues.AtWithoutDomain(receiptTick) : LifecycleValues.At(receiptTick));
        }

        public SettlementAnswer ReadSettlement(SettlementRequest request, CancellationToken cancellation)
        {
            SettlementRequests.Add(request);
            return Settlement;
        }

        public KickAnswer Kick(KickRequest request)
        {
            KickCalls++;
            Kicked = request;
            return new KickAnswer(KickStanding);
        }

        public PolicyResolutionResult ResolvePolicy(PolicyResolutionRequest request, CancellationToken cancellation)
        {
            PolicyReads++;
            return Policy ?? new PolicyResolutionResult(PolicyResolutionStatus.NoConfiguredCoverage, null, null,
                InvalidSettingsReason.None);
        }

        public ScriptStopAnswer AnswerTimeout(ScriptStopRequest request)
        {
            StopRequests.Add(request);
            return StopAnswer;
        }
    }
}
