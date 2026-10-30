// ◆ C23's no-child kick course: Closed is no admitted launch, and the accepted job stays durably owed.
using Mega.TestExecution.Settles_ExecutionObligations;

namespace Mega.Tests.CooperationGuarantees
{
    internal sealed class PendingClosedKick : IWorkKick
    {
        internal int Calls { get; private set; }
        internal KickRequest Last { get; private set; }
        public KickAnswer Kick(KickRequest request) { Calls++; Last = request; return KickAnswer.Closed; }
    }
}
