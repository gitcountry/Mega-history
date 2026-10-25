// ◆ The private live-host startup and process-exit entry; ordinary startup arguments are input, never guessed product
//   facts.
using System;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    // [Constraint] Protocol: parse this launch's endpoint, originating runner PID/start and authentication digest from
    //   its arguments, exactly LaunchBootstrap's argument vector read by its named positions (invariant decimal
    //   integers); malformed/missing/extra input fails visibly before serving. Acquire the configured LiveHostOptions
    //   here, with one process TimeProvider, and form ServeRequest from those exact startup facts (never an external
    //   runner label or nearby PID). RuntimeHostComposition.CreateLiveHost is inert; call its Server.StartServing once.
    //   Failed/refused/expired initial serving still follows the failed-setup retirement path, even if no Activate ever
    //   arrived. A successfully serving host follows the existing own lifecycle and peer-loss course, never a
    //   fixture-issued healthy-host kill. Shutdown drives the root's Server/Kick/Video/Qualification retirement in the
    //   declared process-exit order. A held native tail stays owned/alive and Owed is disclosed; no finite native
    //   completion or fabricated release is claimed. Arguments carry only the digest, not the fixture's private
    //   credential. Actual provider/deployment proof remains due.
    // [Constraint] With the one process TimeProvider it acquires the producing clock context once, through
    //   HostMachineBox.CreateClockContextSource().Acquire(), and passes both into HostMachineOptions; never from
    //   configuration, environment, its arguments or a parent. A failed acquisition or composition is a startup
    //   failure.
    internal static class LiveRuntimeEntry
    {
        internal static int Run(string[] arguments) { throw new NotImplementedException(); }
    }
}
