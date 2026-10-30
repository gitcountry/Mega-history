// ◆ Hand-written literal channel envelope vectors shared by this unit's envelope, client and connection cases.

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    internal static class ChannelVectors
    {
        // [Constraint] Execute (1), id "r1" (2 units), payload AA 00 FF, written out by hand from the declared format.
        internal static readonly byte[] ExecuteR1 = { 0x01, 0x02, 0x00, 0x00, 0x00, 0x72, 0x00, 0x31, 0x00, 0x03, 0x00, 0x00, 0x00, 0xAA, 0x00, 0xFF };
    }
}
