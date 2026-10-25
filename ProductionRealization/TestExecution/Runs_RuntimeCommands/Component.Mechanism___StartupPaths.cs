// ◆ Filesystem checks for the configured startup paths; no startup policy, discovery or root creation.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal sealed class StartupPaths : IStartupPaths
    {
        internal StartupPaths(TimeProvider time) { throw new NotImplementedException(); }
        public StartupPathAnswer Validate(RuntimeMode mode, RuntimeDeployment requested, MonotonicCut cut, CancellationToken cancellation) { throw new NotImplementedException(); }
    }
}
