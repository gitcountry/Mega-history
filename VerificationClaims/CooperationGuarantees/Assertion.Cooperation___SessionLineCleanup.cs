// ◆ Real writer, record and profile roots: a writer release that is not Released, or a held root whose exit the
//   real host has not established, leaves the owned roots whole and reported beside the primary failure; only a
//   Released writer and an established exit let cleanup remove them.
using System;
using System.IO;
using System.Linq;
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

        // [Constraint] The held root is a real child of this test (HeldRootChild) that this case ends by killing it.
        //   While it lives, and while the real host's observation of its exit is withheld as Unavailable after it has
        //   really exited, the released writer's roots must stay whole and each reason be reported with the exact
        //   process duty kept; only the real host's later Exited observation lets cleanup remove them.
        [Fact]
        public void Cleanup_RetainsTheOwnedRoots_UntilTheRealHostEstablishesTheHeldRootsExit()
        {
            WithheldProcessObservation host = null;
            var participants = new SessionLineParticipants(real => host = new WithheldProcessObservation(real));
            var child = new HeldRootChild();
            Exception assertion = null;
            try
            {
                participants.Prepare();
                child.Start();
                Assert.True(child.Alive, "the held child exited before the alive arm");
                participants.HoldRoot(child.Identity(participants.Scope));
                string[] before = Entries(participants.OwnedRoot);
                Assert.NotEmpty(before);

                AssertRetained(participants, before, "the independently held root is still alive", participants.Cleanup());

                Assert.True(child.End(), "the held child did not exit after it was killed");
                host.Withholding = true;
                AssertRetained(participants, before, "the real host did not establish the exact held root's exit", participants.Cleanup());

                host.Withholding = false;
                Assert.Null(participants.Cleanup());
                Assert.False(Directory.Exists(participants.OwnedRoot), "the owned root remained after the real host established the exit");
            }
            catch (Exception failure) { assertion = failure; }
            assertion = SessionLineParticipants.Combine(assertion, child.Cleanup());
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

        private static string[] Entries(string root)
        {
            if (!Directory.Exists(root)) return new string[0];
            return Directory.EnumerateFileSystemEntries(root, "*", SearchOption.AllDirectories).Select(path => path.Substring(root.Length)).OrderBy(path => path, StringComparer.Ordinal).ToArray();
        }
    }
}
