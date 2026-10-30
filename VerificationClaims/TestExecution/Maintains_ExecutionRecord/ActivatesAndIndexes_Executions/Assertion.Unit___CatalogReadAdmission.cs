// ◆ Whole catalog-call count admission, positively held overlap and exception cleanup over controlled neighbours.
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    public sealed class CatalogReadAdmissionUnitTest
    {
        private readonly StorageRoot _root = new StorageRoot("C:\\catalog-count");
        private readonly UndeliveredTimerClock _clock = new UndeliveredTimerClock();

        private ActivationCatalog Subject(ICatalogStore store, int count)
        {
            var history = new ScriptedHistory(new List<string>());
            return new ActivationCatalog(_root, history, history, store, new ScriptedPause(), _clock,
                new ExecutionReadPageBudget(1, 64 * 1024), new ExecutionReadWorkBudget(1024 * 1024, 64), ActivationSpecimen.CatalogReadLimits(count));
        }

        private EnumerateRequest Request()
        { return new EnumerateRequest(_root, null, 4, 1 << 20, null, new MonotonicCut(_clock.GetTimestamp(), TimeSpan.FromSeconds(30))); }

        [Fact]
        public void EnumerateExecutions_RefusesPressureBeforeStore_WhenTwoCallsAreHeld_ThenReadsAgain()
        {
            var hold = new CatalogReadHold();
            var store = new HeldCatalogStore(hold.Enter, _clock);
            ActivationCatalog subject = Subject(store, 2);
            Task<EnumerateResult> first = null, second = null;
            Exception primary = null;
            try
            {
                first = hold.Start(() => subject.EnumerateExecutions(Request(), CancellationToken.None));
                second = hold.Start(() => subject.EnumerateExecutions(Request(), CancellationToken.None));
                hold.AwaitBoth();
                Assert.False(first.IsCompleted);
                Assert.False(second.IsCompleted);
                Assert.Equal(2, store.Reads);
                EnumerateResult pressure = subject.EnumerateExecutions(Request(), CancellationToken.None);
                Assert.Equal(EnumerateStatus.Unavailable, pressure.Status);
                Assert.Empty(pressure.Items);
                Assert.Empty(pressure.DamagedKeys);
                Assert.False(pressure.TraversalComplete);
                Assert.Null(pressure.Continuation);
                Assert.Equal(2, store.Reads);
            }
            catch (Exception failure) { primary = failure; throw; }
            finally
            {
                try { hold.Dispose(); }
                catch (Exception cleanup)
                {
                    if (primary != null) throw new AggregateException(primary, cleanup);
                    throw;
                }
            }
            Assert.Equal(EnumerateStatus.Page, first.Result.Status);
            Assert.Equal(EnumerateStatus.Page, second.Result.Status);
            store.OnRead = () => { };
            EnumerateResult healthy = subject.EnumerateExecutions(Request(), CancellationToken.None);
            Assert.Equal(EnumerateStatus.Page, healthy.Status);
            Assert.True(healthy.TraversalComplete);
            Assert.Equal(3, store.Reads);
        }

        [Fact]
        public void EnumerateExecutions_ReleasesAdmissionWhenStoreThrows_ThenReadsAgain()
        {
            var fault = new InvalidOperationException("controlled catalog read fault");
            var store = new HeldCatalogStore(() => { }, _clock) { NextFault = fault };
            ActivationCatalog subject = Subject(store, 1);
            Assert.Same(fault, Assert.Throws<InvalidOperationException>(() => subject.EnumerateExecutions(Request(), CancellationToken.None)));
            Assert.Equal(1, store.Reads);
            EnumerateResult healthy = subject.EnumerateExecutions(Request(), CancellationToken.None);
            Assert.Equal(EnumerateStatus.Page, healthy.Status);
            Assert.True(healthy.TraversalComplete);
            Assert.Equal(2, store.Reads);
        }
    }
}
