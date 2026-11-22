//◆ Scope: Prove the lifecycle offers one closed policy effect and exact session through its required Record port.
using System;
using System.Linq;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    public sealed class ResponsePolicyEndingUnitTest
    {
        //◆ Scope:
        //◆   Covers:     The actual lifecycle protocol over its case-local ports.
        //◆   Excludes:   Native policy closure, actual outcome election, durable bytes and recovery.
        [Fact]
        public void End_OffersFaultUnknownAndCleanReadings_WithOnlyTheFaultsExactSession()
        {
            foreach (ResponsePolicyClosureKind kind in new[] { ResponsePolicyClosureKind.Fault,
                ResponsePolicyClosureKind.Unestablished, ResponsePolicyClosureKind.Closed,
                ResponsePolicyClosureKind.Unprofiled })
            using (var arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                var fault = kind == ResponsePolicyClosureKind.Fault
                    ? new ResponsePolicyFault(new SessionRef(arranged.Activation.Binding.ExecutionId,
                        "session-first", 3), "GET", "https://denied.example/", null) : null;
                arranged.Cleanup.ResponsePolicy = new ResponsePolicyClosure(kind, fault);
                Decide(arranged, kind == ResponsePolicyClosureKind.Fault ? TerminalOutcome.Failed
                    : kind == ResponsePolicyClosureKind.Unestablished ? TerminalOutcome.Interrupted : TerminalOutcome.Succeeded);
                End(arranged, "end-policy");
                LifecycleFact offered = arranged.Record.Lifecycles.First(write =>
                    write.Fact.Kind == LifecycleFactKind.NormalEnd).Fact;
                Assert.Equal(kind == ResponsePolicyClosureKind.Fault ? ObservedEffect.Failed
                    : kind == ResponsePolicyClosureKind.Unestablished ? ObservedEffect.Unknown : ObservedEffect.None,
                    offered.Effect);
                if (fault == null) Assert.Null(offered.Session);
                else
                {
                    Assert.Equal("session-first", offered.Session.SessionId);
                    Assert.Equal(3, offered.Session.Occurrence);
                }
                if (fault != null) Assert.Contains(arranged.Cleanup.BoundaryCauses, cause => ReferenceEquals(cause, offered));
                else Assert.DoesNotContain(arranged.Cleanup.BoundaryCauses,
                    cause => cause.Kind == LifecycleFactKind.NormalEnd);
            }
        }

        [Fact]
        public void End_RetriesTheExactOfferedFact_WhenALaterInterventionClaimsACleanPolicy()
        {
            using (var arranged = new LifecycleUnderTest())
            {
                Assert.Equal(RunActivationStatus.Activated, arranged.Activate(null).Status);
                arranged.Cleanup.ResponsePolicy = new ResponsePolicyClosure(ResponsePolicyClosureKind.Fault,
                    new ResponsePolicyFault(new SessionRef(arranged.Activation.Binding.ExecutionId,
                        "session-first", 3), "GET", null, null));
                Decide(arranged, TerminalOutcome.Failed);
                arranged.Record.Script(FactWriteStatus.Uncertain, FactWriteStatus.Existing);
                arranged.Record.BeforeLifecycleWrite = fact =>
                {
                    if (fact.Kind == LifecycleFactKind.NormalEnd)
                        arranged.Cleanup.ResponsePolicy = new ResponsePolicyClosure(ResponsePolicyClosureKind.Closed, null);
                };
                End(arranged, "end-first");
                End(arranged, "end-retry");
                LifecycleFact[] offered = arranged.Record.Lifecycles.Where(write =>
                    write.Fact.Kind == LifecycleFactKind.NormalEnd).Select(write => write.Fact).ToArray();
                Assert.True(offered.Length >= 2);
                Assert.All(offered, fact => Assert.Same(offered[0], fact));
                Assert.Equal(ObservedEffect.Failed, offered[0].Effect);
                Assert.Equal("session-first", offered[0].Session.SessionId);
            }
        }

        private static EndAnswer End(LifecycleUnderTest arranged, string id)
        { return arranged.Subject.End(new EndRequest(arranged.Activation.Binding, id,
            arranged.CallerCut(TimeSpan.FromSeconds(30)), false), CancellationToken.None); }

        private static void Decide(LifecycleUnderTest arranged, TerminalOutcome outcome)
        { arranged.Outcomes.StandingDecision = LifecycleValues.Decision(ContinuationKind.Stop,
            LifecycleValues.Summary(0, false, 0), LifecycleValues.Proposal(outcome, 0, 800, BasisKind.Lifecycle, "end")); }
    }
}
