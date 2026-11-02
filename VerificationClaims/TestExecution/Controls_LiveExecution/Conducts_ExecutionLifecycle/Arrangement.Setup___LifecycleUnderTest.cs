//◆ Composes this unit's own internal classes over scripted ports and owns their unconditional retirement.
//◆ Best-known arts: direct composition of the owning unit; case-local mutable instances; owner-driven exit.
//◇ Minimal sufficiency: the unit's own generated friendship composes the real classes, with no shared fixture.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    //◇ Every resource here is in-memory and case-local, so no case can reach another's state and a leaked timer
    //◇ cannot outlive its own case.
    //◆ Each instance owns its own clock, ports and standing. Dispose always asks the composed lifecycle to
    //◆ retire and records what that attempt actually observed, even when an assertion already failed; the
    //◆ retirement claim itself is asserted by the retirement fact, not by this helper.
    //◇ A case that leaves its execution live is answered Owed and keeps its owners, which is the subject of
    //◇ the retirement fact rather than a leak here: this clock's timers are its own case-local fakes that only
    //◇ a deliberate FireEnabledTimers delivers, so an undisposed one can neither fire nor outlive its case.
    internal sealed class LifecycleUnderTest : IDisposable
    {
        internal LifecycleUnderTest()
        {
            Time = new ControlledTime();
            //◆ A deliberately nonzero raw origin, so a body that stamps zero or default cannot match a reading.
            Time.StartAt(7000L);
            Host = new ScriptedHostFacts(Time);
            Record = new ScriptedRecordCourse(LifecycleValues.Binding());
            //◆ The Evidence append stream of the same scripted course, as its own instance: the independence of
            //◆ that slot from the Commands course is itself under test, so one object cannot answer for both.
            Evidence = new ScriptedEvidenceCourse();
            Outcomes = new ScriptedOutcomeRules();
            Lines = new ScriptedLineExecution();
            Cleanup = new ScriptedCleanupParticipants(LifecycleValues.Process(4242), Time);
            Standing = new LifecycleStanding();
            Deadline = new LiveDeadline(Time);
            Progress = new LifecycleProgress(Time);
            Subject = new ExecutionLifecycle(LifecycleValues.Root(), Lines, Record, Record, Evidence, Record,
                Outcomes, Host, Cleanup, Cleanup, Cleanup, Host, Host, Cleanup, Cleanup, Host, Deadline, Progress,
                Standing, Time);
        }

        internal ControlledTime Time { get; }
        internal ScriptedHostFacts Host { get; }
        internal ScriptedRecordCourse Record { get; }
        internal ScriptedEvidenceCourse Evidence { get; }
        internal ScriptedOutcomeRules Outcomes { get; }
        internal ScriptedLineExecution Lines { get; }
        internal ScriptedCleanupParticipants Cleanup { get; }
        internal LifecycleStanding Standing { get; }
        internal LiveDeadline Deadline { get; }
        internal LifecycleProgress Progress { get; }
        internal ExecutionLifecycle Subject { get; }
        internal ActivationSnapshot Activation { get; private set; }
        internal RunRetireAnswer Retirement { get; private set; }
        internal bool TimersDisposedAtExit { get; private set; }

        //◆ Install the activation an accepted Activate would have retained, for a case whose subject is a later
        //◆ protocol step. It arranges this unit's own standing and is never the oracle for activation itself.
        internal ActivationSnapshot SeedActivation(TimeSpan duration, int softFailureMaximum)
        { return SeedActivation(duration, softFailureMaximum, true); }

        //◆ acknowledged false installs the proposal alone, which is what an Activate whose own append was
        //◆ refused or left unknown retains: the standing's own distinction, with no judgement of it here.
        internal ActivationSnapshot SeedActivation(TimeSpan duration, int softFailureMaximum, bool acknowledged)
        {
            long raw = Time.GetTimestamp();
            Activation = LifecycleValues.Activation(PersistedTickOf(raw), duration, softFailureMaximum);
            //◆ The retained live cut keeps this process's raw timestamp, as an accepted Activate would, while the
            //◆ snapshot carries only the persisted coordinate.
            Standing.RetainProposedActivation(Activation, new MonotonicCut(raw, duration));
            if (acknowledged) Standing.AcknowledgeActivation();
            return Activation;
        }

        //◆ The same instant in persisted 100 ns units, through the real shared conversion the host reading uses.
        internal long PersistedTickOf(long rawTimestamp)
        {
            return Mega.SharedPrimitives.Derives_ObservationTiming.ObservedDuration.ToPersistedUnits(rawTimestamp,
                Time.TimestampFrequency);
        }

        //◆ Drive the unit's real Activate, which derives its binding through the actual shared identity helper.
        //◇ One neutral proposal is scripted because the activation append asks the outcome rule for its decision
        //◇ like every other append; the real rule's own answer for a null pending cause is its own unit's fact.
        internal RunActivationAnswer Activate(RunnerPredecessor predecessor)
        {
            Outcomes.Script(LifecycleValues.Decision(ContinuationKind.Continue,
                LifecycleValues.Summary(0, false, 0), null));
            RunActivationAnswer answered = Subject.Activate(new RunActivationRequest("invocation-1",
                LifecycleValues.References(), false, TimeSpan.Zero, false, 0, LifecycleValues.Process(1111),
                predecessor, CallerCut(TimeSpan.FromSeconds(30))), Host, CancellationToken.None);
            Activation = Standing.ReadActivation();
            return answered;
        }

        //◆ The live cut this owner actually retained, read back from its own standing. It is never rebuilt from
        //◆ the snapshot's persisted coordinate, which is exactly what the unit must not do either.
        internal MonotonicCut ExecutionCut()
        { return Standing.ReadLiveExecutionCut().Value; }

        //◆ The one proposal this owner's Propose calls received that carried an ending cause.
        internal ProposalCall EndingProposal()
        {
            for (int index = 0; index < Outcomes.Proposals.Count; index++)
                if (Outcomes.Proposals[index].PendingLifecycle != null) return Outcomes.Proposals[index];
            return null;
        }

        internal MonotonicCut CallerCut(TimeSpan bound)
        { return new MonotonicCut(Time.GetTimestamp(), bound); }

        public void Dispose()
        {
            Retirement = Subject.Retire(new RunRetireRequest(CallerCut(TimeSpan.FromSeconds(5))),
                CancellationToken.None);
            TimersDisposedAtExit = Time.AllTimersDisposed();
        }
    }
}
