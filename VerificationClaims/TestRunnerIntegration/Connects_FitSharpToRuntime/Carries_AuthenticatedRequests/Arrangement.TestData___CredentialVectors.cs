//◆ Scope:        Supplies literal credential and authentication-digest vectors computed outside Mega.

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    //◇ Assumption:
    //◇   Source:     Windows PowerShell SHA256 over the declared one-element-list bytes.
    //◇   Fact:       The credential and its uppercase form have distinct expected digests.
    internal static class CredentialVectors
    {
        internal const string Credential = "6b1f0e9a4c2d7385f0a1b2c3d4e5f607";
        internal const string Digest = "55a4ff9d53ff80f3326c2cd39279205cd603bd21c841b3fa92166df3c4738b45";
        internal const string UpperCredential = "6B1F0E9A4C2D7385F0A1B2C3D4E5F607";
        internal const string UpperCredentialDigest = "53d27e8396429caeed8a961e3200a55d1fb5965b6bc4eab1e2246527866d57b6";
    }
}
