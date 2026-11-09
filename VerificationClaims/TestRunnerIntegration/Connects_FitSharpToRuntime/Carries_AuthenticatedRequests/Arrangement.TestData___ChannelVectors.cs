//◆ Scope:        Supplies literal envelope vectors for the owning unit's envelope/client/connection cases.

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    internal static class ChannelVectors
    {
        //◇ Assumption:
        //◇   Source:     Hand-written envelope.
        //◇   Fact:       Execute (1), ID r1 of two UTF-16 units, and payload AA 00 FF.
        internal static readonly byte[] ExecuteR1 = { 0x01, 0x02, 0x00, 0x00, 0x00, 0x72, 0x00, 0x31, 0x00, 0x03, 0x00, 0x00, 0x00, 0xAA, 0x00, 0xFF };
    }
}
