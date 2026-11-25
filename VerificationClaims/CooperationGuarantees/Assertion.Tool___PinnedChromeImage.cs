//◆ Scope: Checks this assembly's browser-root resolution, its refusals, and the pin on the image it resolves.
using System;
using System.IO;
using Xunit;

namespace Mega.Tests.CooperationGuarantees
{
    //◆ Scope:
    //◆   Covers:     PinnedChromeImage, which both cooperation browser fixtures resolve once: the pinned leaf
    //◆               beneath an explicit or the default browser root, refusal of an explicitly empty root, of a root
    //◆               holding no image and of an image with another hash, and the hash of the resolved image.
    //◆   Excludes:   Composition and launch, owned by the fixtures; the other assemblies' own private resolvers.
    public sealed class PinnedChromeImageToolTest
    {
        [Fact]
        public void PinnedChromeImage_ResolvesThePinnedLeafUnderAnExplicitOrTheDefaultRoot_AndRefusesAnEmptyRoot()
        {
            string expectedRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
                Environment.SpecialFolderOption.DoNotVerify), "ms-playwright");
            if (Path.IsPathRooted(expectedRoot))
                Assert.Equal(Path.Combine(expectedRoot, PinnedChromeImage.PinnedLeaf), PinnedChromeImage.ImageUnder(null));
            else
                Assert.Contains("Browser cache unavailable", Assert.Throws<InvalidOperationException>(
                    () => PinnedChromeImage.ImageUnder(null)).Message);
            Assert.Equal(Path.Combine(@"D:\portable-kit\ms-playwright", PinnedChromeImage.PinnedLeaf),
                PinnedChromeImage.ImageUnder(@"D:\portable-kit\ms-playwright"));

            InvalidOperationException empty = Assert.Throws<InvalidOperationException>(
                () => PinnedChromeImage.ImageUnder(""));
            Assert.Contains(PinnedChromeImage.BrowserRootVariable, empty.Message);
            Assert.Contains(PinnedChromeImage.DefaultRoot, empty.Message);

            //◆ BoundInference:
            //◆   From:       The verified path answered for the browser root this run actually sets
            //◆   Warrants:   The image both fixtures compose is the one whose hash was compared with the pin.
            //◆   LeavesOpen: Whether that image starts, which the real cooperation cases establish.
            string composed = PinnedChromeImage.VerifiedImage();
            Assert.Equal(PinnedChromeImage.ImageUnder(
                Environment.GetEnvironmentVariable(PinnedChromeImage.BrowserRootVariable)), composed);
            Assert.Equal(PinnedChromeImage.Sha256, PinnedChromeImage.Sha256Of(composed));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Drive both refusals through an owned temporary root instead of setting the environment.
        //◇   Because:    A process-wide variable would race every case running beside this one, and an explicit root
        //◇               reaches the same resolution the environment does.
        [Fact]
        public void PinnedChromeImage_RefusesARootWithNoImageAndAnImageWithAnotherHash_NamingThatRootNotTheDefault()
        {
            string root = Path.Combine(Path.GetTempPath(),
                "mega-coop-pin-control-" + Guid.NewGuid().ToString("N").Substring(0, 12));
            try
            {
                InvalidOperationException missing = Assert.Throws<InvalidOperationException>(
                    () => PinnedChromeImage.VerifiedImageUnder(root));
                Assert.Contains(root, missing.Message);
                Assert.DoesNotContain(PinnedChromeImage.DefaultRoot, missing.Message);

                string image = Path.Combine(root, PinnedChromeImage.PinnedLeaf);
                Directory.CreateDirectory(Path.GetDirectoryName(image));
                File.WriteAllBytes(image, new byte[] { 1, 2, 3 });

                InvalidOperationException other = Assert.Throws<InvalidOperationException>(
                    () => PinnedChromeImage.VerifiedImageUnder(root));
                Assert.Contains(image, other.Message);
                Assert.Contains(PinnedChromeImage.Sha256Of(image), other.Message);
                Assert.NotEqual(PinnedChromeImage.Sha256, PinnedChromeImage.Sha256Of(image));
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }
    }
}
