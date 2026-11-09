//◆ Scope:        Checks current host identity and launched/retired members through the public process-read offer.
//◆ Best-known arts: public-contract integration tests; exact-identity observations.
//◇ Minimal sufficiency: real box composition; no unit-private access.
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Mega.TestExecution.Controls_OwnedProcesses;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses
{
    public sealed class OwnedProcessReadBoxTest : IDisposable
    {
        private readonly ControlsOwnedProcessesSetup _box = new ControlsOwnedProcessesSetup();

        [Fact]
        public void ReadMembers_ReportsThisHostExactly_AndFollowsLaunchAndRetirement()
        {
            OwnedMembers before = _box.Offer.Read.ReadMembers(_box.Scope);
            LaunchResult launched = _box.Offer.Control.Launch(_box.Launch(StdioInheritance.Disabled), CancellationToken.None);
            Process watched = _box.Watch(launched.Process.Pid, launched.Process.StartTime);
            OwnedMembers during = _box.Offer.Read.ReadMembers(_box.Scope);
            _box.Offer.Control.Retire(new RetireOwnedRequest(_box.Scope, ControlsOwnedProcessesSetup.Cut()), CancellationToken.None);
            OwnedMembers after = _box.Offer.Read.ReadMembers(_box.Scope);

            using (Process self = Process.GetCurrentProcess())
            {
                Assert.Equal(self.Id, before.Self.Pid);
                Assert.Equal(self.StartTime.ToUniversalTime(), before.Self.StartTime.UtcDateTime);
            }
            Assert.Same(_box.Scope, before.Self.Scope);
            Assert.Empty(before.Members);
            Assert.Equal(launched.Process.Pid, during.Members.Single().Pid);
            Assert.Empty(after.Members);
            Assert.True(ControlsOwnedProcessesSetup.Ends(watched));
        }

        public void Dispose()
        {
            _box.Dispose();
        }
    }
}
