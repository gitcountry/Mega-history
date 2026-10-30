// ◆ The private live-host startup helper; ordinary arguments are input, never guessed product facts.
using System;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal static partial class RuntimeCommandEntry
    {
        // [Constraint] Protocol: parse exactly LaunchBootstrap's named positions, preserve endpoint/runner identity
        //   and digest, and form ServeRequest from them. Main supplied this process's one clock; acquire its producing
        //   context once through the own-composition source, never deployment. Build the existing LiveHostOptions
        //   with that pair throughout; Holder is this unique endpoint. Call Server.StartServing once.
        //   Failed initial serving still enters its arranged ProcessExit owner. A serving host follows its own
        //   lifecycle and peer-loss course; Server.Retire closes nothing while the authenticated peer remains.
        //   Process exit follows RuntimeHostComposition's Server, Kick, Processes, Video, Qualification order; physical
        //   Owed tails keep the process alive. Neither this helper nor a fixture kills a published healthy host.
        private static class LiveRuntimeEntry
        {
            internal static int Run(string[] arguments, RuntimeDeployment deployment, TimeProvider time) { throw new NotImplementedException(); }
        }
    }
}
