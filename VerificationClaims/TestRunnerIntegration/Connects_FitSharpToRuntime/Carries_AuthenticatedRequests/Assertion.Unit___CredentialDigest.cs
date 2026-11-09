//◆ Scope:        Checks credential digests against literal vectors computed outside Mega.
//◆ Best-known arts: known-answer cryptographic tests.
//◇ Minimal sufficiency: independent expected digests; no authentication-protocol claim.
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests;
using Xunit;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    public sealed class CredentialDigestUnitTest
    {
        [Fact]
        public void Matches_AcceptsTheLiteralVector_AndRefusesCaseVariantsAndMalformedDigests()
        {
            Assert.True(CredentialDigest.Matches(CredentialVectors.Credential, CredentialVectors.Digest));
            Assert.True(CredentialDigest.Matches(CredentialVectors.UpperCredential, CredentialVectors.UpperCredentialDigest));
            Assert.False(CredentialDigest.Matches(CredentialVectors.UpperCredential, CredentialVectors.Digest));
            Assert.False(CredentialDigest.Matches(CredentialVectors.Credential, CredentialVectors.UpperCredentialDigest));
            Assert.False(CredentialDigest.Matches(CredentialVectors.Credential, CredentialVectors.Digest.ToUpperInvariant()));
            Assert.False(CredentialDigest.Matches(CredentialVectors.Credential, CredentialVectors.Digest.Substring(0, 63)));
            Assert.False(CredentialDigest.Matches(CredentialVectors.Credential, CredentialVectors.Digest + "0"));
            Assert.False(CredentialDigest.Matches(CredentialVectors.Credential, CredentialVectors.Digest.Substring(0, 63) + "4"));
            Assert.False(CredentialDigest.Matches(CredentialVectors.Credential, "g" + CredentialVectors.Digest.Substring(1)));
            Assert.False(CredentialDigest.Matches(CredentialVectors.Credential, null));
            Assert.False(CredentialDigest.Matches(null, CredentialVectors.Digest));
        }

        [Fact]
        public void Shaped_AcceptsOnly64LowercaseHexadecimalCharacters()
        {
            Assert.True(CredentialDigest.Shaped(CredentialVectors.Digest));
            Assert.False(CredentialDigest.Shaped(CredentialVectors.Digest.ToUpperInvariant()));
            Assert.False(CredentialDigest.Shaped(CredentialVectors.Digest.Substring(1)));
            Assert.False(CredentialDigest.Shaped(CredentialVectors.Digest + "a"));
            Assert.False(CredentialDigest.Shaped(null));
            Assert.False(CredentialDigest.Shaped(""));
        }
    }
}
