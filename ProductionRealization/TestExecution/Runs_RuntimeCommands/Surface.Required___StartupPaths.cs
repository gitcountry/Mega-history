// ◆ Startup deployment-path admission; validation never supplies policy or reads the evidence-settings terms.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal interface IStartupPaths
    {
        // [Constraint] Validate only configured deployment paths for this mode under the original cut, elapsed first.
        //   Admit canonical absolute local physical paths, never device/UNC/relative or redirected ancestors; do not
        //   repair/create roots or search PATH. Read-only DataRoot is a logical identity, not a required live source
        //   directory; PublicationRoot is physical, with PublicationRootBudget.MaxLength admission only for producing
        //   modes (Live, SharedWorker, Recovery). Read-only modes retain ordinary physical admission without a staging
        //   budget. CLI output destinations are not received here: CreateNew owns
        //   their admission. EvidenceSettings is a location, not a preflight policy-resolution gate. Accepted carries
        //   normalized configuration only on Valid; refusal names a setting, not its private value. Queries are
        //   synchronous and closed on return; an admitted storage query may overrun its cut under A32, then the final
        //   elapsed-before-withdrawal status is returned, never an invented bounded native stop.
        StartupPathAnswer Validate(RuntimeMode mode, RuntimeDeployment requested, MonotonicCut cut, CancellationToken cancellation);
    }

    internal enum StartupPathStatus { Valid, Invalid, Unavailable, Expired, Cancelled }
    internal sealed class StartupPathAnswer
    {
        internal StartupPathAnswer(StartupPathStatus status, RuntimeDeployment accepted, string setting)
        { Status = status; Accepted = accepted; Setting = setting; }
        internal StartupPathStatus Status { get; }
        internal RuntimeDeployment Accepted { get; }
        internal string Setting { get; }
    }
}
