//◆ Scope: Scripts host time, predecessor, owed-work kick, frozen policy and runner stop answers.
//◆ Best-known arts: injected observation; explicit unavailable readings; scripted collaborator protocol.
//◇ Minimal sufficiency: readings follow the case's own controlled clock, so no host timing enters an assertion.
using System;
using System.Collections.Generic;
using System.Threading;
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
        internal KickRequest Kicked { get; private set; }
        internal int PolicyReads { get; private set; }
        //◆ BoundInference:
        //◆   From:       Null from the scripted clock.
        //◆   Warrants:   There is no established reading. The substitute supplies neither a previous nor a default
        //◆               timestamp.
        internal bool ClockUnavailable { get; set; }
        internal bool ClockIsReceiptOnly { get; set; }
        //◆ Invariant:    A raw reading may still have an unestablished persisted observation or clock domain.
        internal bool ObservationUnavailable { get; set; }
        internal bool DomainUnavailable { get; set; }
        internal SettlementAnswer Settlement { get; set; }
        internal KickStatus KickStanding { get; set; } = KickStatus.Admitted;
        internal Exception KickFailure { get; set; }
        internal ScriptStopAnswer StopAnswer { get; set; } = ScriptStopAnswer.Enqueued;
        internal PolicyResolutionResult Policy { get; set; }

        public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request,
            CancellationToken cancellation)
        { throw new NotSupportedException("Process observation is not this increment's course."); }

        public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("Resource sampling belongs to the capture owner."); }

        //◆ Invariant:    Carry the same instant in raw process units and converted persisted 100 ns units. Never fill
        //◆               an unestablished coordinate or domain.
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
            if (KickFailure != null) throw KickFailure;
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
