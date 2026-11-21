//◆ Scope: Tests ASCII execution IDs and stable, domain-separated, location-independent invocation identifiers.
using System.Collections.Generic;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Xunit;

namespace Mega.Tests.SharedPrimitives.Identifies_ExecutionSources
{
    public sealed class ExecutionIdentityUnitTest
    {
        [Fact]
        public void IsAsciiExecutionId_RequiresNonemptyTextWithEveryCodeUnitWithinAscii()
        {
            Assert.False(ExecutionIdentity.IsAsciiExecutionId(null));
            Assert.False(ExecutionIdentity.IsAsciiExecutionId(""));
            Assert.True(ExecutionIdentity.IsAsciiExecutionId("execution-1"));
            Assert.True(ExecutionIdentity.IsAsciiExecutionId("\u007f"));
            Assert.False(ExecutionIdentity.IsAsciiExecutionId("\u0080"));
            Assert.False(ExecutionIdentity.IsAsciiExecutionId("ascii-\u0080"));
        }

        [Fact]
        public void BindInvocation_ReturnsTaggedDigestsMatchingIndependentlyComputedLiterals()
        {
            ExecutionBinding first = ExecutionIdentity.BindInvocation(new StorageRoot("root-a"), "inv-001");
            Assert.Equal("f3db3e9b98a0d73cfa7240cdf626a88e167fd14488c9a52b6f2243b85f26cbe1", first.ExecutionId);
            Assert.Equal("f294ff9b0b5da3ea563a1adbc4b686bc833d04920704d7f20e386d3a0511c710", first.ActivationId);

            ExecutionBinding second = ExecutionIdentity.BindInvocation(new StorageRoot("root-a"), "inv-002");
            Assert.Equal("dd6453e99cee6be1769a8fd06c011eb01c695700cdaafd3d639d1979707762a5", second.ExecutionId);
            Assert.Equal("212d84c668ed11a2c4434fed94c4777a477e39ed166efc9fdac12e93d0aaa243", second.ActivationId);

            string[] digests = { first.ExecutionId, first.ActivationId, second.ExecutionId, second.ActivationId };
            foreach (string digest in digests)
            {
                Assert.Equal(64, digest.Length);
                foreach (char c in digest) Assert.True((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'), digest);
            }
        }

        [Fact]
        public void BindInvocation_IsStableAndDomainSeparatedAndRetainsTheExactProvidedRootAcrossDifferentRoots()
        {
            var rootOne = new StorageRoot("root-one");
            var rootTwo = new StorageRoot("root-two");

            ExecutionBinding repeatOne = ExecutionIdentity.BindInvocation(rootOne, "inv-001");
            ExecutionBinding repeatTwo = ExecutionIdentity.BindInvocation(rootOne, "inv-001");
            Assert.Equal(repeatOne.ExecutionId, repeatTwo.ExecutionId);
            Assert.Equal(repeatOne.ActivationId, repeatTwo.ActivationId);
            Assert.NotEqual(repeatOne.ExecutionId, repeatOne.ActivationId);

            ExecutionBinding underOtherRoot = ExecutionIdentity.BindInvocation(rootTwo, "inv-001");
            Assert.Equal(repeatOne.ExecutionId, underOtherRoot.ExecutionId);
            Assert.Equal(repeatOne.ActivationId, underOtherRoot.ActivationId);
            Assert.Same(rootOne, repeatOne.Root);
            Assert.Same(rootTwo, underOtherRoot.Root);
        }

        [Fact]
        public void BindInvocation_DistinguishesCaseWhitespaceNonAsciiAndUnpairedCodeUnitInvocations()
        {
            var root = new StorageRoot("root-a");
            string baseline = ExecutionIdentity.BindInvocation(root, "inv-001").ExecutionId;
            var variants = new Dictionary<string, string>
            {
                { "upper-case", ExecutionIdentity.BindInvocation(root, "INV-001").ExecutionId },
                { "trailing-whitespace", ExecutionIdentity.BindInvocation(root, "inv-001 ").ExecutionId },
                { "non-ascii", ExecutionIdentity.BindInvocation(root, "inv-00é").ExecutionId },
                { "unpaired-surrogate", ExecutionIdentity.BindInvocation(root, "\uD800").ExecutionId },
            };
            Assert.Equal("6cb2951261eff636f96ee8370879d6c813258c4a447c5d0c5e56024efdec6aee",
                variants["upper-case"]);
            Assert.Equal("171e2e6c3304e85b2c06b35d29823f5b602349019a913994192a26db0c664c55",
                variants["trailing-whitespace"]);
            Assert.Equal("21ecf02a8fa4b01fb05b0ba21c2301f5a0c4a3380adcdcc9107ef053952fbd6c",
                variants["non-ascii"]);
            Assert.Equal("6b9a99cc59ebfde2c05e39f44515844435530a8414c2316f36c558694e5c7bfd",
                variants["unpaired-surrogate"]);

            var distinct = new HashSet<string> { baseline };
            foreach (string value in variants.Values) distinct.Add(value);
            Assert.Equal(variants.Count + 1, distinct.Count);
        }
    }
}
