// ◆ Real writer, record and profile roots: a writer release that is not Released leaves the owned roots whole and
//   reported beside the primary failure; only a Released writer lets cleanup remove them.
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

        private static string[] Entries(string root)
        {
            if (!Directory.Exists(root)) return new string[0];
            return Directory.EnumerateFileSystemEntries(root, "*", SearchOption.AllDirectories).Select(path => path.Substring(root.Length)).OrderBy(path => path, StringComparer.Ordinal).ToArray();
        }
    }
}
