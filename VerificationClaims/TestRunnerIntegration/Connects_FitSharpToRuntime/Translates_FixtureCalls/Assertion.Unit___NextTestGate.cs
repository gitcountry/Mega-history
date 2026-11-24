//◆ Scope: Checks exact-predecessor closure, refinement, activation latch, release and fresh unbound withdrawal.
using System;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Translates_FixtureCalls;
using Xunit;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Translates_FixtureCalls
{
    public sealed class NextTestGateUnitTest
    {
        private static readonly ProcessRef HostA = new ProcessRef(101, new DateTimeOffset(2026, 10, 26, 9, 0, 0, TimeSpan.Zero), null);
        private static readonly ProcessRef HostB = new ProcessRef(202, new DateTimeOffset(2026, 10, 26, 10, 0, 0, TimeSpan.Zero), null);

        private static ExecutionBinding Binding(string execution, string activation)
        {
            return new ExecutionBinding(new StorageRoot("root"), execution, activation);
        }

        [Fact]
        public void WithdrawUnboundInvocation_OpensOnlyItsExactFreshHold_AndKeepsBoundOrLostPredecessors()
        {
            var gate = new NextTestGate();
            Assert.True(gate.TryCloseForInvocation("fresh", HostA));
            gate.WithdrawUnboundInvocation("other", HostA);
            Assert.Equal(PredecessorStanding.Unreleased, gate.Read().Standing);
            gate.WithdrawUnboundInvocation("fresh", HostB);
            Assert.Equal(PredecessorStanding.Unreleased, gate.Read().Standing);
            gate.WithdrawUnboundInvocation("fresh", HostA);
            Assert.Equal(PredecessorStanding.None, gate.Read().Standing);

            gate.TryCloseForInvocation("bound", HostA);
            ExecutionBinding binding = Binding("e1", "a1");
            gate.CloseFor("bound", HostA, binding);
            gate.RecordActivationAcknowledged(binding);
            gate.RecordReportedTerminal(binding, "terminal");
            gate.WithdrawUnboundInvocation("bound", HostA);
            Assert.Same(binding, gate.Read().Execution);
            Assert.True(gate.Read().ActivationAcknowledged);
            Assert.Equal("terminal", gate.Read().ReportedTerminalIdentity);
            gate.OpenAfterRelease(binding);

            gate.TryCloseForInvocation("lost", HostA);
            gate.HoldAfterLostActivation("lost");
            gate.WithdrawUnboundInvocation("lost", HostA);
            Assert.Equal(PredecessorStanding.Unreleased, gate.Read().Standing);
            Assert.Equal("lost", gate.ReadLostActivation());
        }

        [Fact]
        public void AnOpenGate_ReadsNoPredecessor_ClosesOnceForAnInvocation_AndAClosedGateKeepsItsEarlierPredecessor()
        {
            var gate = new NextTestGate();
            RunnerPredecessor open = gate.Read();
            Assert.Equal(PredecessorStanding.None, open.Standing);
            Assert.Null(open.InvocationId);
            Assert.False(open.ActivationAcknowledged);
            Assert.True(gate.TryCloseForInvocation("inv-1", HostA));
            Assert.False(gate.TryCloseForInvocation("inv-2", HostB));
            RunnerPredecessor held = gate.Read();
            Assert.Equal(PredecessorStanding.Unreleased, held.Standing);
            Assert.Equal("inv-1", held.InvocationId);
            Assert.Same(HostA, held.Host);
            Assert.Null(held.Execution);
            Assert.False(held.ActivationAcknowledged);
        }

        [Fact]
        public void RefiningTheSameInvocation_KeepsItsLatch_WhileAnotherInvocationOrBindingReplacesItWithFalse()
        {
            var gate = new NextTestGate();
            gate.TryCloseForInvocation("inv-1", HostA);
            gate.CloseFor("inv-1", HostA, Binding("e1", "a1"));
            gate.RecordActivationAcknowledged(Binding("E1", "a1"));
            Assert.True(gate.Read().ActivationAcknowledged);
            gate.CloseFor("inv-1", HostA, Binding("e1", "a1"));
            gate.RecordActivationAcknowledged(Binding("e2", "a1"));
            RunnerPredecessor kept = gate.Read();
            Assert.True(kept.ActivationAcknowledged);
            Assert.Equal("e1", kept.Execution.ExecutionId);
            gate.CloseFor("inv-1", HostA, Binding("e9", "a9"));
            Assert.False(gate.Read().ActivationAcknowledged);
            Assert.Equal("e9", gate.Read().Execution.ExecutionId);
            gate.RecordActivationAcknowledged(Binding("e9", "a9"));
            gate.CloseFor("inv-2", HostB, Binding("e2", "a2"));
            RunnerPredecessor replaced = gate.Read();
            Assert.Equal("inv-2", replaced.InvocationId);
            Assert.Same(HostB, replaced.Host);
            Assert.False(replaced.ActivationAcknowledged);
        }

        [Fact]
        public void TheLatch_IsSetOnlyForTheHeldExecution_AndSurvivesRepeatedUnknownInput()
        {
            var gate = new NextTestGate();
            gate.RecordActivationAcknowledged(Binding("e1", "a1"));
            gate.TryCloseForInvocation("inv-1", HostA);
            gate.RecordActivationAcknowledged(Binding("e1", "a1"));
            Assert.False(gate.Read().ActivationAcknowledged);
            gate.CloseFor("inv-1", HostA, Binding("e1", "a1"));
            gate.RecordActivationAcknowledged(new ExecutionBinding(new StorageRoot("other"), "e1", "a1"));
            Assert.False(gate.Read().ActivationAcknowledged);
            gate.RecordActivationAcknowledged(Binding("e1", "a1"));
            gate.CloseFor("inv-1", HostA, null);
            gate.TryCloseForInvocation("inv-3", HostB);
            gate.OpenAfterRelease(Binding("e1", "other"));
            Assert.True(gate.Read().ActivationAcknowledged);
            Assert.Equal("inv-1", gate.Read().InvocationId);
        }

        [Fact]
        public void OnlyAnExactRelease_OpensTheGate_AndTheNextInvocationStartsFalse()
        {
            var gate = new NextTestGate();
            gate.TryCloseForInvocation("inv-1", HostA);
            gate.CloseFor("inv-1", HostA, Binding("e1", "a1"));
            gate.RecordActivationAcknowledged(Binding("e1", "a1"));
            gate.RecordReportedTerminal(Binding("e1", "a1"), "t-1");
            gate.RecordReportedTerminal(Binding("e2", "a1"), "t-2");
            Assert.Equal("t-1", gate.Read().ReportedTerminalIdentity);
            gate.OpenAfterRelease(Binding("e2", "a1"));
            gate.OpenAfterRelease(null);
            Assert.Equal(PredecessorStanding.Unreleased, gate.Read().Standing);
            gate.OpenAfterRelease(Binding("E1", "a1"));
            Assert.Equal(PredecessorStanding.None, gate.Read().Standing);
            Assert.True(gate.TryCloseForInvocation("inv-2", HostB));
            RunnerPredecessor next = gate.Read();
            Assert.Equal("inv-2", next.InvocationId);
            Assert.False(next.ActivationAcknowledged);
            Assert.Null(next.ReportedTerminalIdentity);
            Assert.Null(next.Execution);
        }
    }
}
