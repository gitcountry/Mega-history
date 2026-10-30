// ◆ Observes inherited and explicitly requested TEMP/TMP in the unmodified stock Runner's own fixture process.
using System;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.ProviderAssumptions.Observes_FitSharpRunner
{
    public sealed class ChildEnvironmentAssumptionTest
    {
        private readonly ITestOutputHelper _output;

        public ChildEnvironmentAssumptionTest(ITestOutputHelper output) { _output = output; }

        [Fact]
        public void RunnerEnvironment_ShowsInheritedTempAndTmp_WhenNoChildRootRequested()
        {
            SlimClient.WithCase(false, _output.WriteLine, client =>
            {
                Assert.Equal(client.ParentBefore.TempPresent, client.Child.TempPresent);
                Assert.Equal(client.ParentBefore.TmpPresent, client.Child.TmpPresent);
                Assert.Equal(client.ParentBefore.Temp, client.Child.Temp);
                Assert.Equal(client.ParentBefore.Tmp, client.Child.Tmp);
                AssertParentUnchanged(client);
            });
        }

        [Fact]
        public void RunnerEnvironment_ShowsRequestedTempAndTmp_WhenPrivateChildRootRequested()
        {
            SlimClient.WithCase(true, _output.WriteLine, client =>
            {
                Assert.False(string.Equals(client.RequestedRoot, client.ParentBefore.Temp, StringComparison.Ordinal));
                Assert.False(string.Equals(client.RequestedRoot, client.ParentBefore.Tmp, StringComparison.Ordinal));
                Assert.True(client.Child.TempPresent);
                Assert.True(client.Child.TmpPresent);
                Assert.Equal(client.RequestedRoot, client.Child.Temp);
                Assert.Equal(client.RequestedRoot, client.Child.Tmp);
                AssertParentUnchanged(client);
            });
        }

        private static void AssertParentUnchanged(SlimClient client)
        {
            Assert.Equal(client.ParentBefore.TempPresent, client.ParentAfter.TempPresent);
            Assert.Equal(client.ParentBefore.TmpPresent, client.ParentAfter.TmpPresent);
            Assert.Equal(client.ParentBefore.Temp, client.ParentAfter.Temp);
            Assert.Equal(client.ParentBefore.Tmp, client.ParentAfter.Tmp);
        }
    }
}
