//◆ Scope: Checks the in-memory custody state alone: held offers, exclusion, released markers and close.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter;
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    //◆ Scope:
    //◆   Covers:     Check only the in-memory RecoveryCustody state and returned offer references.
    //◆   Excludes:   The Reconcile/Retire protocol and real native calls.
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Pass controls, Commands and Work offers whose members all throw.
    //◇   Because:    A passing case therefore exercises storage and comparison of references without invoking an offer.
    public sealed class RecoveryCustodyUnitTest
    {
        [Fact]
        public void Retain_KeepsTheExactHeldOffers_AndAnExactRetryCannotReplaceThem()
        {
            var custody = new RecoveryCustody();
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            var control = new NeverCalledControl();
            var commands = new NeverCalledCommands();
            var work = new NeverCalledWork();
            custody.Retain(binding, control, commands, work);
            custody.Retain(binding, new NeverCalledControl(), new NeverCalledCommands(), new NeverCalledWork());
            Assert.True(custody.TryRead(binding, out IRecordControl readControl, out IRecordCommands readCommands,
                out IRecordWork readWork));
            Assert.Same(control, readControl);
            Assert.Same(commands, readCommands);
            Assert.Same(work, readWork);
        }

        [Fact]
        public void Retain_CannotRebindAForeignActivationOfTheSameExecution_AndTryReadRefusesIt()
        {
            var custody = new RecoveryCustody();
            ExecutionBinding original = Binding("exec-02", "activation-01");
            ExecutionBinding foreign = Binding("exec-02", "activation-02");
            var control = new NeverCalledControl();
            var commands = new NeverCalledCommands();
            var work = new NeverCalledWork();
            custody.Retain(original, control, commands, work);
            custody.Retain(foreign, new NeverCalledControl(), new NeverCalledCommands(), new NeverCalledWork());
            Assert.True(custody.TryRead(original, out IRecordControl readControl, out _, out _));
            Assert.Same(control, readControl);
            Assert.False(custody.TryRead(foreign, out _, out _, out _));
            var bindings = custody.ReadBindings();
            Assert.Equal(1, bindings.Length);
            Assert.Equal("activation-01", bindings[0].ActivationId);
        }

        //◆ Scope:
        //◆   Covers:     A concluded tenure closes and leaves its binding marked. A foreign activation of the same
        //◆               execution is then refused custody, and the marker keeps the host it was released under.
        //◆   Excludes:   Answering or sweeping from the marker, which the protocol cases exercise.
        [Fact]
        public void Retain_CannotRebindAForeignActivationOverAReleasedCoursesMarker()
        {
            var custody = new RecoveryCustody();
            ExecutionBinding original = Binding("exec-06", "activation-01");
            ExecutionBinding foreign = Binding("exec-06", "activation-02");
            var control = new NeverCalledControl();
            var host = new ParticipantIdentity(777, new DateTimeOffset(2026, 11, 1, 11, 30, 0, TimeSpan.Zero),
                "runtime-host");
            custody.Retain(original, control, new NeverCalledCommands(), new NeverCalledWork());
            custody.AcceptOpen(original, control, new RecordOpenAnswer(RecordOpenStatus.Opened, RecordFault.None,
                new ActivationSnapshot(original, null, null, null, null, null, host, null, null, 0, null), null,
                null));
            Assert.True(custody.ConfirmRelinquished(original, control,
                new RecordCloseAnswer(true, true, RecordFault.None), null, null, null, true));
            custody.Retain(foreign, new NeverCalledControl(), new NeverCalledCommands(), new NeverCalledWork());
            Assert.False(custody.TryRead(foreign, out _, out _, out _));
            Assert.Empty(custody.ReadBindings());
            Assert.True(custody.MarkerStandsUnheld(original, out ParticipantIdentity released, out _));
            Assert.Same(host, released);
        }

        //◆ Scope:
        //◆   Covers:     Both facts the released-marker read answers: the marked host and first-unopened cut are
        //◆               reported whenever a marker exists, and the returned standing is false once a course of that
        //◆               execution is held again.
        //◆   Excludes:   Answering or sweeping from either fact, which the protocol cases exercise.
        [Fact]
        public void MarkerStandsUnheld_StillReportsTheMarkedHostAndCut_WhenACourseOfThatExecutionIsHeldAgain()
        {
            var custody = new RecoveryCustody();
            ExecutionBinding binding = Binding("exec-07", "activation-01");
            var control = new NeverCalledControl();
            var host = new ParticipantIdentity(909, new DateTimeOffset(2026, 11, 2, 9, 15, 0, TimeSpan.Zero),
                "runtime-host");
            custody.Retain(binding, control, new NeverCalledCommands(), new NeverCalledWork());
            custody.AcceptOpen(binding, control, new RecordOpenAnswer(RecordOpenStatus.Opened, RecordFault.None,
                new ActivationSnapshot(binding, null, null, null, null, null, host, null, null, 0, null), null,
                null));
            Assert.True(custody.ConfirmRelinquished(binding, control,
                new RecordCloseAnswer(true, true, RecordFault.None), null, null, null, true));
            custody.KeepReleased(binding, new MonotonicCut(41L, TimeSpan.FromSeconds(30)));

            Assert.True(custody.MarkerStandsUnheld(binding, out ParticipantIdentity unheldHost,
                out MonotonicCut? unheldCut));
            Assert.Same(host, unheldHost);
            Assert.Equal(41L, unheldCut.Value.EntryTimestamp);

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Reclaim the same binding to hold a course of the released execution again.
            //◇   Because:    That is the only state in which the standing and the marked values disagree, so a read
            //◇               that reported nothing while held would pass every other case.
            Assert.True(custody.Reclaim(binding, control, new NeverCalledCommands(), new NeverCalledWork()));
            Assert.False(custody.MarkerStandsUnheld(binding, out ParticipantIdentity heldHost,
                out MonotonicCut? heldCut));
            Assert.Same(host, heldHost);
            Assert.Equal(41L, heldCut.Value.EntryTimestamp);
            Assert.Equal(TimeSpan.FromSeconds(30), heldCut.Value.Bound);

            Assert.False(custody.MarkerStandsUnheld(Binding("exec-08", "activation-01"),
                out ParticipantIdentity unmarkedHost, out MonotonicCut? unmarkedCut));
            Assert.Null(unmarkedHost);
            Assert.False(unmarkedCut.HasValue);
        }

        [Fact]
        public void ConfirmRetired_KeepsTheOffer_WhenCloseIsUnobservedIncompleteOrFromAForeignControl()
        {
            var custody = new RecoveryCustody();
            ExecutionBinding binding = Binding("exec-03", "activation-01");
            var control = new NeverCalledControl();
            var commands = new NeverCalledCommands();
            var work = new NeverCalledWork();
            custody.Retain(binding, control, commands, work);
            Assert.False(custody.ConfirmRetired(binding, control, null));
            Assert.False(custody.ConfirmRetired(binding, control, new RecordCloseAnswer(true, false, RecordFault.None)));
            Assert.False(custody.ConfirmRetired(binding, control, new RecordCloseAnswer(false, true, RecordFault.None)));
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Present closed streams through a different control reference.
            //◇   Because:    A close observation from a control the custody never held cannot discharge the retained
            //◇               course.
            Assert.False(custody.ConfirmRetired(binding, new NeverCalledControl(),
                new RecordCloseAnswer(true, true, RecordFault.None)));
            Assert.True(custody.TryRead(binding, out IRecordControl readControl, out _, out _));
            Assert.Same(control, readControl);
            Assert.Equal(1, custody.ReadBindings().Length);
        }

        [Fact]
        public void ConfirmRetired_RemovesOnlyTheExactOwnerWithBothStreamsClosed_LeavingTheOtherRetained()
        {
            var custody = new RecoveryCustody();
            ExecutionBinding retiring = Binding("exec-04", "activation-01");
            ExecutionBinding remaining = Binding("exec-05", "activation-01");
            var retiringControl = new NeverCalledControl();
            var remainingControl = new NeverCalledControl();
            custody.Retain(retiring, retiringControl, new NeverCalledCommands(), new NeverCalledWork());
            custody.Retain(remaining, remainingControl, new NeverCalledCommands(), new NeverCalledWork());
            Assert.True(custody.ConfirmRetired(retiring, retiringControl,
                new RecordCloseAnswer(true, true, RecordFault.None)));
            Assert.False(custody.TryRead(retiring, out _, out _, out _));
            Assert.True(custody.TryRead(remaining, out IRecordControl readControl, out _, out _));
            Assert.Same(remainingControl, readControl);
            var bindings = custody.ReadBindings();
            Assert.Equal(1, bindings.Length);
            Assert.Equal("exec-05", bindings[0].ExecutionId);
        }

        private static ExecutionBinding Binding(string executionId, string activationId)
        {
            return new ExecutionBinding(new StorageRoot("C:\\unreached-custody-root"), executionId, activationId);
        }

        private sealed class NeverCalledControl : IRecordControl
        {
            public RecordOpenAnswer Open(ExecutionBinding binding, RecordOpenPurpose purpose, MonotonicCut cut,
                CancellationToken cancellation)
            { throw new NotImplementedException(); }
            public RecordCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
            { throw new NotImplementedException(); }
        }

        private sealed class NeverCalledCommands : IRecordCommands
        {
            public IssueAnswer Issue(CommandReference command, OperationBinding operation, string attemptId,
                EffectReason reason, string justification, MonotonicCut cut, CancellationToken cancellation)
            { throw new NotImplementedException(); }
            public FactWriteAnswer Activate(ActivationSnapshot activation, MonotonicCut cut,
                CancellationToken cancellation)
            { throw new NotImplementedException(); }
            public CommandWriteAnswer Admit(CommandAdmission command, MonotonicCut cut,
                CancellationToken cancellation)
            { throw new NotImplementedException(); }
            public CommandWriteAnswer RecordResult(CommandReference command, string attemptId,
                ObjectiveResult result, ContinuationKind continuation, int softFailureCount,
                TerminalProposal terminal, MonotonicCut cut, CancellationToken cancellation)
            { throw new NotImplementedException(); }
            public CommandWriteAnswer RecordUncertainty(CommandReference command, string attemptId,
                UncertaintyKind uncertainty, CommandObservations observations, ContinuationKind continuation,
                int softFailureCount, TerminalProposal terminal, MonotonicCut cut, CancellationToken cancellation)
            { throw new NotImplementedException(); }
            public FactWriteAnswer RecordLifecycle(LifecycleFact fact, TerminalProposal terminal, MonotonicCut cut,
                CancellationToken cancellation)
            { throw new NotImplementedException(); }
            public FactWriteAnswer CloseRecording(RecordingClosure closure, MonotonicCut cut,
                CancellationToken cancellation)
            { throw new NotImplementedException(); }
            public FactWriteAnswer BindHandoff(HandoffFact handoff, MonotonicCut cut, CancellationToken cancellation)
            { throw new NotImplementedException(); }
        }

        private sealed class NeverCalledWork : IRecordWork
        {
            public FactWriteAnswer RecordProgress(JobProgress progress, MonotonicCut cut,
                CancellationToken cancellation)
            { throw new NotImplementedException(); }
            public FactWriteAnswer RecordArtifact(QualifiedArtifact artifact, MonotonicCut cut,
                CancellationToken cancellation)
            { throw new NotImplementedException(); }
            public FactWriteAnswer RecordAbsence(InputAbsence absence, MonotonicCut cut,
                CancellationToken cancellation)
            { throw new NotImplementedException(); }
            public FactWriteAnswer RecordGap(GapFact gap, MonotonicCut cut, CancellationToken cancellation)
            { throw new NotImplementedException(); }
            public RecordOpenStatus EstablishExistingEvidence(MonotonicCut cut, CancellationToken cancellation,
                out RecordFault fault)
            { throw new NotImplementedException(); }
            public FactWriteAnswer RecordRecoveredLifecycle(LifecycleFact fact, TerminalProposal terminal,
                MonotonicCut cut, CancellationToken cancellation)
            { throw new NotImplementedException(); }
            public FactWriteAnswer CloseRecoveredRecording(RecordingClosure closure, MonotonicCut cut,
                CancellationToken cancellation)
            { throw new NotImplementedException(); }
            public FactWriteAnswer CloseRecoveredCapture(CaptureClosure closure, MonotonicCut cut,
                CancellationToken cancellation)
            { throw new NotImplementedException(); }
            public FactWriteAnswer DefineRecoveredJob(VideoJob job, MonotonicCut cut, CancellationToken cancellation)
            { throw new NotImplementedException(); }
            public FactWriteAnswer BindRecoveredHandoff(HandoffFact handoff, MonotonicCut cut,
                CancellationToken cancellation)
            { throw new NotImplementedException(); }
            public FactWriteAnswer Finalize(FinalizedFact finalized, MonotonicCut cut,
                CancellationToken cancellation)
            { throw new NotImplementedException(); }
            public FactWriteAnswer RecordPublication(PublicationFact publication, MonotonicCut cut,
                CancellationToken cancellation)
            { throw new NotImplementedException(); }
            public SourceRead CopyStablePrefixes(RecordPrefix commands, RecordPrefix evidence, StorageRoot stage,
                MonotonicCut cut, CancellationToken cancellation)
            { throw new NotImplementedException(); }
        }
    }
}
