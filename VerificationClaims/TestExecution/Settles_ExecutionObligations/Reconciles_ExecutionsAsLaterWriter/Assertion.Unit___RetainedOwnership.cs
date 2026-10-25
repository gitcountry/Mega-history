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

            OwnedScope scope = ownership.OpenScope("a", "execution-1", 7);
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
            OwnedScope first = ownership.OpenScope("a", "execution-1", 7);
            Assert.Equal("execution-1/recovery-7-1", first.ScopeId);
            Assert.Null(ownership.OpenScope("a", "execution-1", 7));
            Assert.NotNull(ownership.OpenScope("b", "execution-2", 7));
            ownership.ClearScope("a", first);
            OwnedScope second = ownership.OpenScope("a", "execution-1", 7);
            Assert.Equal("execution-1/recovery-7-2", second.ScopeId);
        }
    }
}
