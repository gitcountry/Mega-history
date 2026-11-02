//◆ Allows only the configured independent image to launch without retained custody.
//◆ Best-known arts: least authority; explicit ownership transfer.
//◇ Minimal sufficiency: one worker-kick image; no arbitrary detached process launcher.
using System.Threading;

namespace Mega.TestExecution.Controls_OwnedProcesses
{
    public interface IIndependentLaunch
    {
        //◆ LaunchIndependentProcess [REQ-017, REQ-028, REQ-014]: Start the configured independent image
        //◆  with inheritance disabled (no stdio pipes, no inherited handle) through the same native launch owner as
        //◆  every owned launch; pin it only to read its exact start identity and release that pin before answering,
        //◆  or, when the answer is given while Create still acts, on the box's acquisition activity afterwards. The
        //◆  process is never admitted to any scope: it is never a member, never retired or intervened by this box, and
        //◆  nothing here detaches an owned or adopted process. The answer keeps the observed creation apart from the
        //◆  attempt's disposition, which is decided elapsed first, then the caller's cancellation: Launched only when
        //◆  the process was created and identified within the cut and before cancellation. A process whose creation
        //◆  returned after the cut lapsed or the caller withdrew, but before the answer, is reported Created with
        //◆  Expired or Cancelled; an answer given while Create still acts reports Creation Unknown. Either way the
        //◆  process is left running unowned and never killed to simplify the answer. Refused when no independent image
        //◆  is configured, or with AcquisitionBusy or AcquisitionClosed when the box's one acquisition is busy or
        //◆  closed (nothing submitted).
        IndependentLaunchResult LaunchIndependent(IndependentLaunchRequest request, CancellationToken cancellation);
    }
}
