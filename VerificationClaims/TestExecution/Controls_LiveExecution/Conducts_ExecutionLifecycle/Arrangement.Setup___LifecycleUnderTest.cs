//◆ Scope:        Composes real lifecycle internals over case-local scripted ports and observes their retirement.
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
    //◇ Meaning:
    //◇   From:       Disposal of this arrangement.
    //◇   Warrants:   The actual retirement answer even after an assertion failure. A retained timer is a case-local
    //◇               fake and only explicit delivery can wake it.
    //◇   Excludes:   An established join merely because disposal was requested.
    internal sealed class LifecycleUnderTest : IDisposable
    {
        internal LifecycleUnderTest()
        {
            Time = new ControlledTime();
            //◇ Reason:
            //◇   Choice:     Choose a nonzero raw origin.
            //◇   Because:    A fabricated zero/default cannot match it.
            Time.StartAt(7000L);
            Host = new ScriptedHostFacts(Time);
            Record = new ScriptedRecordCourse(LifecycleValues.Binding());
            //◇ Reason:
            //◇   Choice:     Script the Evidence append port separately from Commands.
            //◇   Because:    A blocked optional append must be distinguishable from a working command course.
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

        //◇ Meaning:
        //◇   From:       A seeded activation.
        //◇   Warrants:   Standing for a later protocol step.
        //◇   Excludes:   Proof of activation admission.
        internal ActivationSnapshot SeedActivation(TimeSpan duration, int softFailureMaximum)
        { return SeedActivation(duration, softFailureMaximum, true); }

        //◇ Meaning:
        //◇   From:       Acknowledged false when seeding.
        //◇   Warrants:   The proposal alone is retained, as on an unacknowledged activation.
        internal ActivationSnapshot SeedActivation(TimeSpan duration, int softFailureMaximum, bool acknowledged)
        {
            long raw = Time.GetTimestamp();
            Activation = LifecycleValues.Activation(PersistedTickOf(raw), duration, softFailureMaximum);
            //◆ Invariant:    Seed raw time into the live cut and persisted time into the snapshot.
            Standing.RetainProposedActivation(Activation, new MonotonicCut(raw, duration));
            if (acknowledged) Standing.AcknowledgeActivation();
            return Activation;
        }

        //◆ Invariant:    Use the actual shared conversion to obtain the persisted 100 ns coordinate.
        internal long PersistedTickOf(long rawTimestamp)
        {
            return Mega.SharedPrimitives.Derives_ObservationTiming.ObservedDuration.ToPersistedUnits(rawTimestamp,
                Time.TimestampFrequency);
        }

        //◇ Meaning:
        //◇   From:       The real Activate with a neutral scripted proposal.
        //◇   Warrants:   The lifecycle's binding and use of the outcome port.
        //◇   Excludes:   The real outcome rule's policy decision.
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

        //◇ Meaning:
        //◇   From:       Retained live cut.
        //◇   Warrants:   The value read from standing without reconstructing it from persisted coordinates.
        internal MonotonicCut ExecutionCut()
        { return Standing.ReadLiveExecutionCut().Value; }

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
