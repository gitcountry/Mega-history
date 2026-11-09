//◆ Scope:        Allows only the configured independent image to launch without retained custody.
//◆ Best-known arts: least authority; explicit ownership transfer.
//◇ Minimal sufficiency: one worker-kick image; no arbitrary detached process launcher.
using System.Threading;

namespace Mega.TestExecution.Controls_OwnedProcesses
{
    public interface IIndependentLaunch
    {
        //◆ LaunchIndependentProcess [REQ-017, REQ-028, REQ-014]
        //◆ Duty:
        //◆   Actor:      The owned-process box
        //◆   Do:         Start only the configured independent image, with no inherited handle or stdio pipes, through
        //◆               the owned launches’ native owner. Pin only to read its exact start identity. Return that pin
        //◆               before answering if Create returned, or settle it on the acquisition activity after an earlier
        //◆               bounded answer. Never admit, intervene against or retire the process in any scope. This offer
        //◆               never detaches an owned or adopted process.
        //◆ Meaning:
        //◆   From:       The disposition and observed creation fields
        //◆   Warrants:   Apply elapsed first, then cancellation. Launched means creation and exact identity were
        //◆               established within the cut before withdrawal. When a creation returned before the answer after
        //◆               lapse or withdrawal, preserve the observed creation with Expired or Cancelled. While Create
        //◆               still acts, answer Creation Unknown. Keep the worker unowned and running. Refused for no
        //◆               configured image or AcquisitionBusy or AcquisitionClosed submits nothing.
        //◆   Excludes:   A returned launch standing never says the independently launched worker completed.
        IndependentLaunchResult LaunchIndependent(IndependentLaunchRequest request, CancellationToken cancellation);
    }
}
