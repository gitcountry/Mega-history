//◆ Checks the presented launch credential against its authentication digest.
//◆ Best-known arts: one-way credential verification; explicit input validation.
//◇ Minimal sufficiency: checks the launch digest; no credential store.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Computes_ValueDigests;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    internal static class CredentialDigest
    {
        //◆ ValueDigest.Of([credential]), case-sensitive. A digest that is not 64 lowercase hexadecimal
        //◆  characters is refused before any comparison; a well-formed one is compared over all 64 characters with one
        //◆  accumulator, no early mismatch return.
        internal static bool Matches(string credential, string authenticationDigest)
        {
            if (credential == null || !Shaped(authenticationDigest)) return false;
            string presented = ValueDigest.Of(ImmutableArray.Create(credential));
            if (presented.Length != authenticationDigest.Length) return false;
            int difference = 0;
            for (int i = 0; i < presented.Length; i++) difference |= presented[i] ^ authenticationDigest[i];
            return difference == 0;
        }

        //◆ The digest's only valid shape: exactly 64 lowercase hexadecimal characters.
        internal static bool Shaped(string digest)
        {
            if (digest == null || digest.Length != 64) return false;
            for (int i = 0; i < digest.Length; i++)
            {
                char c = digest[i];
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
            }
            return true;
        }
    }
}
