// ◆ Startup filesystem admission; validation never supplies deployment policy or reads the evidence-settings terms.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal interface IStartupPaths
    {
        // [Constraint] Validate configured paths for this mode under the original cut, elapsed before withdrawal.
        //   Admit canonical absolute local physical paths, never device/UNC/relative or redirected ancestors; do not
        //   repair/create roots or search PATH. Read-only DataRoot is a logical identity, not a required live source
        //   directory; PublicationRoot/output paths are physical. EvidenceSettings is a location, not a preflight
        //   policy-resolution gate. Accepted carries normalized configuration only on Valid; refusal names a setting,
        //   not its private value. Queries are synchronous and closed on return; an admitted storage query may overrun
        //   its cut under A32, then the final elapsed-first status is returned, never an invented bounded native stop.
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
