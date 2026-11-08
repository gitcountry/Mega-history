//◆ Calibrates one owned root's isolation, its boundary refusal and its reported refused teardown.
//◆ Best-known arts: positive and negative calibration; bounded real-effect tests.
//◇ Minimal sufficiency: Two roots and one held handle cover isolation, refusal and survivor cleanup.
using System;
using System.Diagnostics;
using System.IO;
using Xunit;

namespace Mega.Tests.TestFacilities.Controls_OwnedRoots
{
    //◆ Every case removes every root it created, a retained one included, because anything left under the
    //◆  isolated output also fails the acceptance run's before/after hash of out-x\bin.
    //◇ Each case waits only inside the facility's own 2 s removal retry; it adds no sleep of its own.
    public sealed class OwnedRootToolTest
    {
        private const string Prefix = "owned-root-check-";
        private const long Declared = 4096L;

        [Fact]
        public void OwnedRoot_GivesEachRootItsOwnDirectory_WhenTwoExistSimultaneously()
        {
            var first = new OwnedRoot(Prefix, "first");
            try
            {
                var second = new OwnedRoot(Prefix, "second");
                string declared;
                try
                {
                    Assert.NotEqual(first.Path, second.Path);
                    Assert.Equal(Path.GetDirectoryName(first.Path), Path.GetDirectoryName(second.Path));
                    Assert.True(Directory.Exists(first.Path), "the first root was not created");
                    Assert.True(Directory.Exists(second.Path), "the second root was not created");

                    declared = first.WriteSparse("declared.bin", Declared);
                    Assert.Single(Directory.GetFileSystemEntries(first.Path));
                    Assert.Empty(Directory.GetFileSystemEntries(second.Path));
                }
                finally { second.Dispose(); }

                Assert.False(Directory.Exists(second.Path), "the second root was not removed");
                Assert.True(File.Exists(declared), "removing one root removed the other root's file");
            }
            finally { first.Dispose(); }

            Assert.False(Directory.Exists(first.Path), "the first root was not removed");
        }

        //◇ Neither refused path is created, so a refusal that was wrongly admitted would delete nothing; the
        //◇  observation is the refusal itself and the untouched owned root.
        [Fact]
        public void OwnedRoot_RefusesRemoval_OfADirectoryOutsideItsBoundary()
        {
            using (var root = new OwnedRoot(Prefix, "boundary"))
            {
                string output = Path.GetDirectoryName(root.Path);
                string above = Path.Combine(Path.GetDirectoryName(output), Path.GetFileName(root.Path));
                string beside = Path.Combine(output, "not-owned-" + Path.GetFileName(root.Path));

                var outsideOutput = Assert.Throws<InvalidOperationException>(() => root.Remove(above));
                var otherPrefix = Assert.Throws<InvalidOperationException>(() => root.Remove(beside));

                Assert.Equal("refusing to remove a directory outside the owned boundary: " + above, outsideOutput.Message);
                Assert.Equal("refusing to remove a directory outside the owned boundary: " + beside, otherPrefix.Message);
                Assert.True(Directory.Exists(root.Path), "a refused removal removed the owned root");
            }
        }

        //◆ A hold that outlasts the retry reports the retained path and leaves the root undisposed, so its owner
        //◆  removes it once the hold ends; an independent root created meanwhile still removes itself.
        [Fact]
        public void OwnedRoot_ReportsTheRetainedPath_AndStillRemovesAnIndependentRoot_WhenAHandleOutlastsTheRemoval()
        {
            var held = new OwnedRoot(Prefix, "held");
            try
            {
                string file = held.WriteSparse("held.bin", Declared);
                string survived;
                var bounded = new Stopwatch();
                using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    bounded.Start();
                    var reported = Assert.Throws<InvalidOperationException>(() => held.Dispose());
                    bounded.Stop();

                    Assert.Equal("owned held root was not removed; a handle still holds part of it: " + held.Path, reported.Message);
                    Assert.True(reported.InnerException is IOException || reported.InnerException is UnauthorizedAccessException,
                        "the report carried no operating-system failure: " + reported.InnerException);
                    Assert.True(Directory.Exists(held.Path), "the refused teardown did not retain the root");
                    Assert.True(bounded.Elapsed >= TimeSpan.FromSeconds(1), "the removal gave up without retrying, after " + bounded.Elapsed);

                    using (var survivor = new OwnedRoot(Prefix, "survivor"))
                    {
                        survivor.WriteSparse("declared.bin", Declared);
                        survived = survivor.Path;
                    }
                    Assert.False(Directory.Exists(survived), "the independent root was not removed while the held root was retained");
                    Assert.True(Directory.Exists(held.Path), "removing the independent root removed the retained one");
                }
            }
            finally { held.Dispose(); }

            Assert.False(Directory.Exists(held.Path), "the retained root was not removed once the hold ended");
        }
    }
}
