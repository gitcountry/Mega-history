//◆ Scope:        Checks fixture primary-failure preservation beside every real idle-owner cleanup.
//◆ Best-known arts: adversarial teardown; independent cleanup observations.
//◇ Minimal sufficiency: An exact self handle exercises failed pin validation without launching a browser.
using System;
using System.Diagnostics;
using System.Linq;
using Mega.TestExecution.Controls_OwnedProcesses;
using Xunit;

namespace Mega.Tests.CooperationGuarantees
{
    public sealed class ContainedBrowserParticipantsToolTest
    {
        [Fact]
        public void Run_PreservesFailedPinValidationAndCleanupFailure_WhileRetiringEveryOwnerAndClosingThePin()
        {
            using (Process self = Process.GetCurrentProcess())
            {
                foreach (bool failCleanup in new[] { false, true })
                {
                    var participants = new ContainedBrowserParticipants();
                    var cleanupFailure = new InvalidOperationException("local cleanup checkpoint failed");
                    Exception primary = null;
                    Exception observed = Record.Exception(() => participants.Run(actual =>
                    {
                        var wrongBirth = new ProcessRef(self.Id, self.StartTime.ToUniversalTime().AddTicks(1),
                            actual.Scope);
                        primary = Record.Exception(() => actual.HoldRoot(wrongBirth));
                        Assert.IsType<InvalidOperationException>(primary);
                        Assert.Equal(1, actual.HeldPins);
                        throw primary;
                    }, failCleanup ? (Action)(() => { throw cleanupFailure; }) : null));

                    if (failCleanup)
                    {
                        Exception[] failures = Assert.IsType<AggregateException>(observed).Flatten().InnerExceptions
                            .ToArray();
                        Assert.Contains(failures, failure => ReferenceEquals(failure, primary));
                        Assert.Contains(failures, failure => ReferenceEquals(failure.InnerException, cleanupFailure));
                    }
                    else Assert.Same(primary, observed);
                    Assert.True(participants.BrowserRetired);
                    Assert.True(participants.FramesRetired);
                    Assert.True(participants.AcquisitionsRetired);
                    Assert.Equal(0, participants.HeldPins);
                }
            }
        }
    }
}
