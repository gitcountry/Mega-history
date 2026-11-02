//◆ Tests profile ownership/removal over real filesystem Mechanism and Lifetime.
//◆ Best-known arts: real-effect testing; resource lifecycle testing.
//◇ Minimal sufficiency: A refusing process port avoids launching a browser.
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Native-slot only. These cases never launch Chrome; fake process retirement is not B1 proof.
    public sealed class ProfileStorageUnitTest
    {
        [Fact]
        public void Profile_AdmitsNoLeafCreation_WhenTheCutLapsesAfterParentCreation() { StopAfterParentCreation(true); }

        [Fact]
        public void Profile_AdmitsNoLeafCreation_WhenTheCallerWithdrawsAfterParentCreation() { StopAfterParentCreation(false); }

        private static void StopAfterParentCreation(bool expire)
        {
            var clock = new ParentCreationClock();
            using (var withdrawn = new CancellationTokenSource())
            {
                ProfileStorage.With(storage =>
                {
                    Directory.Delete(storage.Parent);
                    clock.Arm(storage.Parent, expire, withdrawn);
                    Assert.Equal(expire ? ProviderStatus.Expired : ProviderStatus.Unknown, storage.Open(withdrawn.Token));
                    Assert.True(clock.ParentCreated);
                    Assert.True(Directory.Exists(storage.Parent));
                    Assert.Empty(storage.Provider.ReadProfiles());
                    Assert.Empty(Directory.GetFileSystemEntries(storage.Parent));
                    Assert.Equal(0, storage.Launches);
                }, clock);
            }
        }

        [Fact]
        public void Profile_RemovesItsExactLeafAfterRefusedLaunch_AndPreservesParentSiblingAndAcceptedInput()
        {
            ProfileStorage.With(storage =>
            {
                string sibling = Path.Combine(storage.Parent, "preexisting-sibling");
                Directory.CreateDirectory(sibling);
                File.WriteAllText(Path.Combine(sibling, "past.txt"), "past profile sentinel");
                Assert.Equal(ProviderStatus.Failed, storage.Open());
                Assert.Equal(1, storage.Launches);
                string leaf = storage.Leaf;
                Assert.True(Directory.Exists(leaf));
                File.WriteAllText(Path.Combine(leaf, "owned.txt"), "owned profile");
                BrowserRetireAnswer retired = storage.Retire();
                Assert.Equal(BrowserRetireStatus.Retired, retired.Status);
                Assert.Equal(BrowserProfileCleanupStatus.Removed, Assert.Single(retired.Profiles).Status);
                Assert.False(Directory.Exists(leaf));
                Assert.True(Directory.Exists(storage.Parent));
                Assert.Equal("past profile sentinel", File.ReadAllText(Path.Combine(sibling, "past.txt")));
                Assert.Equal("accepted input sentinel", File.ReadAllText(storage.Evidence));
            });
        }

        //◆ Two distinct latches, proved separately. The Lifetime's own terminal is cached once retired and
        //◆  never asks the Mechanism again, which the second `storage.Retire()` shows but cannot prove the
        //◆  Mechanism's own per-leaf latch with, since that call never reaches it. The direct
        //◆  `provider.RemoveOwnedProfiles()` after the handle closes does: the leaf is now free, yet the same
        //◆  settled (non-Pending) fact is returned unchanged, because a settled leaf is never reattempted.
        [Fact]
        public void Profile_RetainsTheLeafAfterSharingRefusal_WithoutRetryAfterTheHandleCloses()
        {
            ProfileStorage.With(storage =>
            {
                storage.Open();
                string leafId = storage.Provider.ReadProfiles()[0].LeafId;
                string file = Path.Combine(storage.Leaf, "held.txt");
                File.WriteAllText(file, "held profile bytes");
                string firstReason;
                using (var held = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    BrowserRetireAnswer retired = storage.Retire();
                    Assert.Equal(BrowserRetireStatus.Retired, retired.Status);
                    Assert.Equal(BrowserProfileCleanupStatus.Retained, Assert.Single(retired.Profiles).Status);
                    Assert.Equal("filesystem-refused:io:0x80070020", retired.Profiles[0].Reason);
                    Assert.True(File.Exists(file));
                    firstReason = retired.Profiles[0].Reason;
                }

                //◆ the Lifetime's cached terminal: unchanged scope, kept as-is.
                Assert.Equal(BrowserProfileCleanupStatus.Retained, Assert.Single(storage.Retire().Profiles).Status);

                //◆ the real latch proof: the handle is closed and the leaf is free, but the Mechanism's own
                //◆  settled fact is returned unchanged rather than reattempted.
                BrowserProfileCleanup settled = Assert.Single(storage.Provider.RemoveOwnedProfiles());
                Assert.Equal(leafId, settled.LeafId);
                Assert.Equal(BrowserProfileCleanupStatus.Retained, settled.Status);
                Assert.Equal(firstReason, settled.Reason);
                Assert.True(Directory.Exists(storage.Leaf));
                Assert.Equal("held profile bytes", File.ReadAllText(file));
            });
        }

        [Fact]
        public void Profile_ReportsAlreadyAbsentOnlyBelowItsReachableParent()
        {
            ProfileStorage.With(storage =>
            {
                storage.Open();
                Directory.Delete(storage.Leaf, true);
                Assert.Equal(BrowserProfileCleanupStatus.AlreadyAbsent, Assert.Single(storage.Retire().Profiles).Status);
            });
        }

        [Fact]
        public void Profile_DoesNotInventAbsenceWhenItsParentIsUnreachable()
        {
            ProfileStorage.With(storage =>
            {
                storage.Open();
                string moved = storage.Parent + "-moved";
                Directory.Move(storage.Parent, moved);
                try { Assert.Equal(BrowserProfileCleanupStatus.Retained, Assert.Single(storage.Retire().Profiles).Status); }
                finally { Directory.Move(moved, storage.Parent); }
            });
        }

        [Fact]
        public void Profile_RefusesAnObservedReparseDescendant_AndPreservesItsOutsideTarget()
        {
            ProfileStorage.With(storage =>
            {
                storage.Open();
                string outside = Path.Combine(storage.Root, "outside");
                Directory.CreateDirectory(outside);
                string sentinel = Path.Combine(outside, "accepted.txt");
                File.WriteAllText(sentinel, "outside target");
                storage.Junction(Path.Combine(storage.Leaf, "redirected"), outside);
                Assert.Equal(BrowserProfileCleanupStatus.Retained, Assert.Single(storage.Retire().Profiles).Status);
                Assert.True(Directory.Exists(storage.Leaf));
                Assert.Equal("outside target", File.ReadAllText(sentinel));
            });
        }

        [Fact]
        public void Profile_RefusesAnObservedReparseLeaf_AndPreservesItsOutsideTarget()
        {
            ProfileStorage.With(storage =>
            {
                storage.Open();
                string leaf = storage.Leaf;
                Directory.Delete(leaf, true);
                string outside = Path.Combine(storage.Root, "outside");
                Directory.CreateDirectory(outside);
                File.WriteAllText(Path.Combine(outside, "keep.txt"), "outside target");
                storage.Junction(leaf, outside);
                Assert.Equal(BrowserProfileCleanupStatus.Retained, Assert.Single(storage.Retire().Profiles).Status);
                Assert.Equal("outside target", File.ReadAllText(Path.Combine(outside, "keep.txt")));
            });
        }

        [Fact]
        public void Profile_RefusesAnObservedReparseParentWithoutCreatingOrOwningALeaf()
        {
            ProfileStorage.With(storage =>
            {
                Directory.Delete(storage.Parent);
                string outside = Path.Combine(storage.Root, "outside");
                Directory.CreateDirectory(outside);
                storage.Junction(storage.Parent, outside);
                Assert.Equal(ProviderStatus.Failed, storage.Open());
                Assert.Equal(0, storage.Launches);
                Assert.Empty(storage.Provider.ReadProfiles());
                Assert.Empty(Directory.EnumerateFileSystemEntries(outside));
            });
        }
    }
}
