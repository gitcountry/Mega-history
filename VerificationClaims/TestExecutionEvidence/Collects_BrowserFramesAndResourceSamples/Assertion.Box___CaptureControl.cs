// ◆ Box cases for CaptureControl: the public factory composes the box inertly; the retirement cases stay owed.
using System;
using System.IO;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    // [Constraint] Owed Box case through the public offer: StopCaptureSources then RetireCapture over real units, the
    //   cutoff held from the first, sources joined once, a late admitted ending boundary kept; healthy twin without the
    //   early stop.
    public sealed class CaptureControlBoxTest
    {
        // [Constraint] composition is inert: every unit's construction (buffer, submission, sampling loop, capture
        //   lifecycle) stores what it receives and calls none of it, so the box composes with no neighbour reachable
        //   and the temporary root is not created.
        [Fact]
        public void Create_ComposesTheCaptureControl_WithoutTouchingAnyNeighbourOrTheTemporaryRoot()
        {
            string root = Path.Combine(Path.GetTempPath(), "mega-capture-" + Guid.NewGuid().ToString("N"));
            var options = new BrowserFramesAndResourceSamplesOptions(root, TimeProvider.System);

            ICaptureControl control = BrowserFramesAndResourceSamplesBox.Create(options, null, null, null, null, null, null, null, null);

            Assert.NotNull(control);
            Assert.False(Directory.Exists(root));
        }
    }
}
