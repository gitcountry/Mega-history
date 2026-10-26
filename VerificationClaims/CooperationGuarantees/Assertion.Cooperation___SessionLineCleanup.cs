// ◆ Real writer, record and profile roots: a writer release that is not Released, or a held root whose exit the
//   real host has not established, leaves the owned roots whole and reported beside the primary failure; only a
//   Released writer and an established exit let cleanup remove them.
using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;
using Xunit;

namespace Mega.Tests.CooperationGuarantees
{
    public sealed class SessionLineCleanupCooperationTest
    {
        // [Constraint] The real authority answers Expired for a release whose cut has already lapsed and leaves the
        //   writer held. The roots still hold that writer's record and must then stay, whole, and be reported beside
        //   the authored primary failure; the repeated cleanup with a live cut then releases and removes them.
        [Fact]
        public void Cleanup_RetainsAndReportsTheOwnedRoots_AndKeepsThePrimaryFailure_WhenTheWriterReleaseIsNotReleased()
        {
            var participants = new SessionLineParticipants();
            Exception authored = new InvalidOperationException("authored primary failure");
            Exception assertion = null;
            try
            {
                participants.Prepare();
                string[] before = Entries(participants.OwnedRoot);
                Assert.NotEmpty(before);
                Exception concluded = SessionLineParticipants.Combine(authored, participants.Cleanup(TimeSpan.Zero));

                Assert.True(Directory.Exists(participants.OwnedRoot), "the owned root was removed although the writer release was not Released");
                Assert.Empty(before.Except(Entries(participants.OwnedRoot)));
                Exception[] reported = Assert.IsType<AggregateException>(concluded).Flatten().InnerExceptions.ToArray();
                Assert.Contains(authored, reported);
                Assert.Contains(reported, reason => reason.Message == "writer cleanup answered Expired with 0 acting");
                Assert.Contains(reported, reason => reason.Message == "owned session-line roots remain: " + participants.OwnedRoot);
            }
            catch (Exception failure) { assertion = failure; }
            SessionLineParticipants.Conclude(assertion, participants.Cleanup());
            Assert.False(Directory.Exists(participants.OwnedRoot), "the owned root remained after a Released writer");
        }

        // [Constraint] The held root is a real sort.exe child of this test that reads its input until it is closed.
        //   While it lives, and while the real host's observation of its exit is withheld as Unavailable after it has
        //   really exited, the released writer's roots must stay whole and each reason be reported with the exact process
        //   duty kept; only the real host's later Exited observation lets cleanup remove them.
        [Fact]
        public void Cleanup_RetainsTheOwnedRoots_UntilTheRealHostEstablishesTheHeldRootsExit()
        {
            WithholdingHost host = null;
            var participants = new SessionLineParticipants(real => host = new WithholdingHost(real));
            Process child = null;
            Exception assertion = null;
            try
            {
                participants.Prepare();
                child = StartWaitingChild();
                Assert.False(child.HasExited, "the held child exited before the alive arm");
                participants.HoldRoot(new ProcessRef(child.Id, new DateTimeOffset(child.StartTime.ToUniversalTime()), participants.Scope));
                string[] before = Entries(participants.OwnedRoot);
                Assert.NotEmpty(before);

                AssertRetained(participants, before, "the independently held Chrome root is still alive", participants.Cleanup());

                child.StandardInput.Close();
                Assert.True(child.WaitForExit(30000), "the held child did not exit after its input closed");
                host.Withholding = true;
                AssertRetained(participants, before, "the real host did not establish the exact Chrome root's exit", participants.Cleanup());

                host.Withholding = false;
                Assert.Null(participants.Cleanup());
                Assert.False(Directory.Exists(participants.OwnedRoot), "the owned root remained after the real host established the exit");
            }
            catch (Exception failure) { assertion = failure; }
            if (child != null)
            {
                try
                {
                    if (!child.HasExited) child.Kill();
                    child.WaitForExit(30000);
                    child.Dispose();
                }
                catch (Exception failure) { assertion = SessionLineParticipants.Combine(assertion, failure); }
            }
            SessionLineParticipants.Conclude(assertion, participants.Cleanup());
        }

        private static void AssertRetained(SessionLineParticipants participants, string[] before, string reason, Exception cleanup)
        {
            Assert.True(Directory.Exists(participants.OwnedRoot), "the owned root was removed although the held root's exit was not established: " + reason);
            Assert.Empty(before.Except(Entries(participants.OwnedRoot)));
            Exception[] reported = Assert.IsType<AggregateException>(cleanup).Flatten().InnerExceptions.ToArray();
            Assert.Contains(reported, failure => failure.Message == reason);
            Assert.Contains(reported, failure => failure.Message == "owned session-line roots remain: " + participants.OwnedRoot);
        }

        private static Process StartWaitingChild()
        {
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "sort.exe"))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            return Process.Start(start);
        }

        private sealed class WithholdingHost : IHostObservation
        {
            private readonly IHostObservation _real;

            internal WithholdingHost(IHostObservation real)
            {
                _real = real;
            }

            internal bool Withholding { get; set; }

            public ObserveProcessesResult ObserveProcesses(ObserveProcessesRequest request, CancellationToken cancellation)
            {
                if (Withholding) return new ObserveProcessesResult(ReadingStatus.Unavailable, ImmutableArray<ProcessStanding>.Empty);
                return _real.ObserveProcesses(request, cancellation);
            }

            public MachineSampleResult SampleMachine(MachineSampleRequest request, CancellationToken cancellation)
            {
                return _real.SampleMachine(request, cancellation);
            }

            public ClockReading ReadClock()
            {
                return _real.ReadClock();
            }
        }

        private static string[] Entries(string root)
        {
            if (!Directory.Exists(root)) return new string[0];
            return Directory.EnumerateFileSystemEntries(root, "*", SearchOption.AllDirectories).Select(path => path.Substring(root.Length)).OrderBy(path => path, StringComparer.Ordinal).ToArray();
        }
    }
}
