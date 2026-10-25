// ◆ Copies an immutable byte array for comparison with literal byte vectors.
using System.Collections.Immutable;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    // [Constraint] The pinned System.Collections.Immutable 1.2.3 identity has no ImmutableArray.ToArray member.
    internal static class ImmutableBytes
    {
        internal static byte[] ToArray(this ImmutableArray<byte> bytes)
        {
            byte[] copy = new byte[bytes.Length];
            for (int i = 0; i < copy.Length; i++) copy[i] = bytes[i];
            return copy;
        }
    }
}
