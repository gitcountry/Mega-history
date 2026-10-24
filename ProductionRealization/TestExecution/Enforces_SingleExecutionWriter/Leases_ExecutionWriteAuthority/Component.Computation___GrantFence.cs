// ◆ The fence text persisted with each newly advanced epoch and carried by its grant.
using System.Globalization;

namespace Mega.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    // [Constraint] The epoch, the acquiring call's clock reading and that call's process-local serial in invariant
    //   digits: distinct for every acquisition attempt of one process. Equality is its only use; nothing parses it.
    internal static class GrantFence
    {
        internal static string Text(long epoch, long timestamp, long serial)
        {
            return epoch.ToString(CultureInfo.InvariantCulture) + "." + timestamp.ToString(CultureInfo.InvariantCulture) + "." + serial.ToString(CultureInfo.InvariantCulture);
        }
    }
}
