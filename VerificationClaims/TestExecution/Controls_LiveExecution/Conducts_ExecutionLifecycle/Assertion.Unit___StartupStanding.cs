// ◆ Cases for StartupStanding's two questions about the held startup: which binding it names and whether a retry
//   agrees with its held inputs; pure, no collaborator runs.
using System;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Conducts_ExecutionLifecycle
{
    public sealed class StartupStandingUnitTest
    {
        // [Constraint] ExecutionBinding's declared identity: execution ids differing only in ASCII letter case are
        //   one execution; the storage root and activation id compare exactly.
        [Fact]
        public void Names_ComparesTheRootAndActivationExactly_AndTheExecutionIdIgnoringCase()
        {
            StartupStanding held = Held(null);

            Assert.True(held.Names(new ExecutionBinding(new StorageRoot("root"), "EXEC-1", "act-1")));
            Assert.False(held.Names(new ExecutionBinding(new StorageRoot("ROOT"), "exec-1", "act-1")));
            Assert.False(held.Names(new ExecutionBinding(new StorageRoot("root"), "exec-1", "ACT-1")));
            Assert.False(held.Names(new ExecutionBinding(new StorageRoot("root"), "exec-2", "act-1")));
            Assert.False(held.Names(null));
        }

        [Fact]
        public void AgreesWith_OnlyTheHeldReferencesAndOverrides_AndNothingWhileNoInputsAreHeld()
        {
            var references = new ExternalReferences("run-1", "test-1", "attempt-1");
            var settings = new LifecycleSettings(TimeSpan.FromMinutes(5), true, 2, true);
            StartupStanding held = Held(new ActivateRequest(null, "invocation-1", references, settings, null, null, null, default(MonotonicCut)));
            var same = new ExternalReferences("run-1", "test-1", "attempt-1");

            Assert.True(held.AgreesWith(same, true, TimeSpan.FromMinutes(5), true, 2));
            Assert.False(held.AgreesWith(new ExternalReferences("run-1", "test-1", "attempt-2"), true, TimeSpan.FromMinutes(5), true, 2));
            Assert.False(held.AgreesWith(same, false, TimeSpan.FromMinutes(5), true, 2));
            Assert.False(held.AgreesWith(same, true, TimeSpan.FromMinutes(6), true, 2));
            Assert.False(held.AgreesWith(same, true, TimeSpan.FromMinutes(5), true, 3));
            Assert.False(held.AgreesWith(null, true, TimeSpan.FromMinutes(5), true, 2));
            Assert.False(Held(null).AgreesWith(same, true, TimeSpan.FromMinutes(5), true, 2));
        }

        private static StartupStanding Held(ActivateRequest inputs)
        {
            var binding = new ExecutionBinding(new StorageRoot("root"), "exec-1", "act-1");
            return new StartupStanding(binding, null, null, true, new MonotonicCut(1, TimeSpan.FromMinutes(5)), inputs, StartupStage.Acquired);
        }
    }
}
