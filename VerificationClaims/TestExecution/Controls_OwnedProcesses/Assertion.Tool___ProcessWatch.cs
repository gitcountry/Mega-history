//◆ Scope: Checks a refused process observation acquires no emergency cleanup authority over another owned child.
using System;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.TestExecution.Controls_OwnedProcesses;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses
{
    public sealed class ProcessWatchToolTest : IDisposable
    {
        private readonly ControlsOwnedProcessesSetup _owner = new ControlsOwnedProcessesSetup();

        //◆ Scope: The PID belongs to this case's other owner; no unrelated process is observed or terminated.
        [Fact]
        public void Watch_RejectsWrongBirthWithoutKillingTheOtherOwnersChildOnDisposal()
        {
            LaunchResult launched = _owner.Offer.Control.Launch(_owner.Launch(StdioInheritance.Disabled),
                CancellationToken.None);
            Assert.Equal(LaunchStatus.Launched, launched.Status);
            Process actual = _owner.Watch(launched.Process.Pid, launched.Process.StartTime);
            Assert.False(actual.HasExited);
            var observer = new ControlsOwnedProcessesSetup();
            Exception primary = null, cleanup = null;
            try
            {
                Assert.Throws<InvalidOperationException>(() => observer.Watch(launched.Process.Pid,
                    launched.Process.StartTime.AddTicks(1)));
            }
            catch (Exception failure) { primary = failure; }
            try { observer.Dispose(); }
            catch (Exception failure) { cleanup = failure; }
            if (primary != null && cleanup != null) throw new AggregateException(primary, cleanup);
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
            Assert.False(actual.HasExited, "the refused observer ended the other owner's child: " + cleanup);
            Assert.Null(cleanup);

            RetireOwnedResult retired = _owner.Offer.Control.Retire(new RetireOwnedRequest(_owner.Scope,
                ControlsOwnedProcessesSetup.Cut()), CancellationToken.None);
            Assert.Equal(RetireOwnedStatus.Retired, retired.Status);
            Assert.True(ControlsOwnedProcessesSetup.Ends(actual));
            Assert.Equal(137, actual.ExitCode);
        }

        public void Dispose() { _owner.Dispose(); }
    }
}
