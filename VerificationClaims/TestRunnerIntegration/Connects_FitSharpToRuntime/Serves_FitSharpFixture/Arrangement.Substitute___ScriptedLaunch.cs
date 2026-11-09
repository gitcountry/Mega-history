//◆ Scope:        Records Start/Retire and returns the case's selected private-host launch outcome.
//◆ Best-known arts: recording launch-port substitute.
//◇ Minimal sufficiency: launches no process.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Launches_PrivateRuntimeHost;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    internal sealed class ScriptedLaunch : IRuntimeLaunch
    {
        internal RuntimeLaunchAnswer StartAnswer;
        internal RuntimeLaunchRetireAnswer RetireAnswer = RuntimeLaunchRetireAnswer.Retired;
        internal int StartCalls;
        internal int RetireCalls;
        internal string StartScript;
        internal LaunchBootstrap StartBootstrap;
        internal MonotonicCut StartCut;
        internal MonotonicCut RetireCut;

        public RuntimeLaunchAnswer Start(string scriptIdentity, LaunchBootstrap bootstrap, MonotonicCut cut, CancellationToken cancellation)
        {
            StartCalls++;
            StartScript = scriptIdentity;
            StartBootstrap = bootstrap;
            StartCut = cut;
            return StartAnswer;
        }

        public RuntimeLaunchRetireAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            RetireCalls++;
            RetireCut = cut;
            return RetireAnswer;
        }
    }
}
