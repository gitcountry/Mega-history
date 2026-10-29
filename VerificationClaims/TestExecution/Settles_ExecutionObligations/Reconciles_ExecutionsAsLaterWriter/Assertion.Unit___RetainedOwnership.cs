// ◆ Unit cases for the reconciliation's retained ownership: only the exact retained grant or scope clears, and a new
//   cohort's scope is never opened while an earlier one is retained.
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter;
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    public sealed class RetainedOwnershipUnitTest
    {
        // [Constraint] a clear naming another grant or scope instance (an equal-looking stale reference) leaves the
        //   retained one in place; the exact one clears it. Bindings are independent.
        [Fact]
        public void Clear_RemovesOnlyTheExactRetainedReference()
        {
            var ownership = new RetainedOwnership();
            WriterGrant held = RecoveryFacts.Grant("holder", 7);
            ownership.HoldGrant("a", held);
            ownership.ClearGrant("a", RecoveryFacts.Grant("holder", 7));
            Assert.Same(held, ownership.Grant("a"));
            Assert.Null(ownership.Grant("b"));
            ownership.ClearGrant("a", held);
            Assert.Null(ownership.Grant("a"));

            ownership.HoldGrant("a", RecoveryFacts.Grant("later-holder", 8));
            OwnedScope scope = ownership.OpenScope("a", "execution-1", 8);
            ownership.ClearScope("a", new OwnedScope(scope.ScopeId, scope.Kind));
            Assert.Same(scope, ownership.Scope("a"));
            ownership.ClearScope("a", scope);
            Assert.Null(ownership.Scope("a"));
        }

        // [Constraint] no new scope while one is retained for that binding; each new scope is a new cohort, so a
        //   retired scope is never handed out again, also under the same epoch.
        [Fact]
        public void OpenScope_RefusesWhileOneIsRetained_AndNeverReusesARetiredScope()
        {
            var ownership = new RetainedOwnership();
            ownership.HoldGrant("a", RecoveryFacts.Grant("holder", 7));
            ownership.HoldGrant("b", new WriterGrant(new ExecutionBinding(RecoveryFacts.Binding().Root, "execution-2", "activation-2"), "other-holder", 7, "other-fence", GrantPurpose.Recovery));
            OwnedScope first = ownership.OpenScope("a", "execution-1", 7);
            Assert.Equal("execution-1/recovery-7-1", first.ScopeId);
            Assert.Null(ownership.OpenScope("a", "execution-1", 7));
            Assert.NotNull(ownership.OpenScope("b", "execution-2", 7));
            ownership.ClearScope("a", first);
            OwnedScope second = ownership.OpenScope("a", "execution-1", 7);
            Assert.Equal("execution-1/recovery-7-2", second.ScopeId);
        }

        [Fact]
        public void ConfirmedRelease_DropsOnlyFullyClearedBindings_InEitherClearOrder()
        {
            var ownership = new RetainedOwnership();
            WriterGrant grant = RecoveryFacts.Grant("holder", 7);
            ownership.HoldGrant("a", grant);
            Assert.Equal(1, ownership.RetainedBindingCount);
            ownership.ClearGrant("a", grant);
            Assert.Equal(0, ownership.RetainedBindingCount);

            foreach (bool scopeFirst in new[] { true, false })
            {
                ownership.HoldGrant("a", grant);
                OwnedScope scope = ownership.OpenScope("a", "execution-1", 7);
                if (scopeFirst) ownership.ClearScope("a", scope);
                else ownership.ClearGrant("a", grant);
                Assert.Equal(1, ownership.RetainedBindingCount);
                if (scopeFirst) Assert.Same(grant, ownership.Grant("a"));
                else Assert.Same(scope, ownership.Scope("a"));
                if (scopeFirst) ownership.ClearGrant("a", grant);
                else ownership.ClearScope("a", scope);
                Assert.Equal(0, ownership.RetainedBindingCount);
            }
        }

        [Fact]
        public void ScopeCohorts_RequireTheHeldEpoch_AndDoNotReuseWithinOrAfterAGrant()
        {
            var ownership = new RetainedOwnership();
            Assert.Null(ownership.OpenScope("a", "execution-1", 7));
            Assert.Equal(0, ownership.RetainedBindingCount);
            WriterGrant firstGrant = RecoveryFacts.Grant("holder", 7);
            ownership.HoldGrant("a", firstGrant);
            Assert.Null(ownership.OpenScope("a", "execution-1", 8));
            OwnedScope first = ownership.OpenScope("a", "execution-1", 7);
            ownership.ClearScope("a", first);
            OwnedScope second = ownership.OpenScope("a", "execution-1", 7);
            Assert.Equal("execution-1/recovery-7-1", first.ScopeId);
            Assert.Equal("execution-1/recovery-7-2", second.ScopeId);
            ownership.ClearGrant("a", firstGrant);
            Assert.Equal(1, ownership.RetainedBindingCount);
            Assert.Null(ownership.OpenScope("a", "execution-1", 7));
            ownership.ClearScope("a", second);
            Assert.Equal(0, ownership.RetainedBindingCount);
            ownership.HoldGrant("a", RecoveryFacts.Grant("later-holder", 8));
            OwnedScope later = ownership.OpenScope("a", "execution-1", 8);
            Assert.StartsWith("execution-1/recovery-8-", later.ScopeId);
            Assert.NotEqual(first.ScopeId, later.ScopeId);
            Assert.NotEqual(second.ScopeId, later.ScopeId);
        }
    }
}
