// ◆ A scripted private-host launch: answers Start with the case's launch answer and records every Start and Retire; it
//   launches nothing.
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
