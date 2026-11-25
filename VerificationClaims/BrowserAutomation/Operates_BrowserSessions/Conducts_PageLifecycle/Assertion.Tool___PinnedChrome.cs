//◆ Scope: Checks this arrangement's browser-root resolution, its refusals, and the pin on the image it resolves.
using System;
using System.IO;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Scope:
    //◆   Covers:     PinnedChrome's own resolution of the pinned leaf beneath an explicit or the default browser
    //◆               root, its refusal of an explicitly empty root, of a root holding no image and of an image with
    //◆               another hash, and the hash of the image these cases actually launch.
    //◆   Excludes:   What a launch does with that image, and the other assemblies' own private resolvers.
    public sealed class PinnedChromeToolTest
    {
        [Fact]
        public void PinnedChrome_ResolvesThePinnedLeafUnderAnExplicitOrTheDefaultRoot_AndRefusesAnEmptyRoot()
        {
            string expectedRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
                Environment.SpecialFolderOption.DoNotVerify), "ms-playwright");
            if (Path.IsPathRooted(expectedRoot))
                Assert.Equal(Path.Combine(expectedRoot, PinnedChrome.PinnedLeaf), PinnedChrome.ImageUnder(null));
            else
                Assert.Contains("Browser cache unavailable", Assert.Throws<InvalidOperationException>(
                    () => PinnedChrome.ImageUnder(null)).Message);
            Assert.Equal(Path.Combine(@"D:\portable-kit\ms-playwright", PinnedChrome.PinnedLeaf),
                PinnedChrome.ImageUnder(@"D:\portable-kit\ms-playwright"));

            InvalidOperationException empty = Assert.Throws<InvalidOperationException>(
                () => PinnedChrome.ImageUnder(""));
            Assert.Contains(PinnedChrome.BrowserRootVariable, empty.Message);
            Assert.Contains(PinnedChrome.DefaultRoot, empty.Message);

            //◆ BoundInference:
            //◆   From:       The verified path answered for the browser root this run actually sets
            //◆   Warrants:   The image these cases launch is the one whose hash was compared with the pin.
            //◆   LeavesOpen: Whether that image starts, which the real Chrome cases establish.
            string launched = PinnedChrome.VerifiedImage();
            Assert.Equal(PinnedChrome.ImageUnder(
                Environment.GetEnvironmentVariable(PinnedChrome.BrowserRootVariable)), launched);
            Assert.Equal(PinnedChrome.Sha256, PinnedChrome.Sha256Of(launched));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Drive both refusals through an owned temporary root instead of setting the environment.
        //◇   Because:    A process-wide variable would race every case running beside this one, and an explicit root
        //◇               reaches the same resolution the environment does.
        [Fact]
        public void PinnedChrome_RefusesARootWithNoImageAndAnImageWithAnotherHash_NamingThatRootNotTheDefault()
        {
            string root = Path.Combine(Path.GetTempPath(),
                "mega-pin-control-" + Guid.NewGuid().ToString("N").Substring(0, 12));
            try
            {
                InvalidOperationException missing = Assert.Throws<InvalidOperationException>(
                    () => PinnedChrome.VerifiedImageUnder(root));
                Assert.Contains(root, missing.Message);
                Assert.DoesNotContain(PinnedChrome.DefaultRoot, missing.Message);

                string image = Path.Combine(root, PinnedChrome.PinnedLeaf);
                Directory.CreateDirectory(Path.GetDirectoryName(image));
                File.WriteAllBytes(image, new byte[] { 1, 2, 3 });

                InvalidOperationException other = Assert.Throws<InvalidOperationException>(
                    () => PinnedChrome.VerifiedImageUnder(root));
                Assert.Contains(image, other.Message);
                Assert.Contains(PinnedChrome.Sha256Of(image), other.Message);
                Assert.NotEqual(PinnedChrome.Sha256, PinnedChrome.Sha256Of(image));
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }
    }
}
