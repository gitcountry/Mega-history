//◆ Scope: Records Start/Retire and returns the selected outcome, including a held host exit.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Launches_PrivateRuntimeHost;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Translates_FixtureCalls
{
    internal sealed class ScriptedLaunch : IRuntimeLaunch
    {
        //◆ Invariant:    A held exit counts each attempted retirement and answers Owed without a real wait.
        internal RuntimeLaunchAnswer StartAnswer;
        internal RuntimeLaunchRetireAnswer RetireAnswer = RuntimeLaunchRetireAnswer.Retired;
        internal bool ExitHeld;
        internal int StartCalls;
        internal int RetireCalls;
        internal int HeldRetires;
        internal LaunchBootstrap StartBootstrap;
        internal MonotonicCut StartCut;
        internal MonotonicCut RetireCut;

        public RuntimeLaunchAnswer Start(LaunchBootstrap bootstrap, MonotonicCut cut, CancellationToken cancellation)
        {
            StartCalls++;
            StartBootstrap = bootstrap;
            StartCut = cut;
            return StartAnswer;
        }

        public RuntimeLaunchRetireAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            RetireCalls++;
            RetireCut = cut;
            if (!ExitHeld) return RetireAnswer;
            HeldRetires++;
            return RuntimeLaunchRetireAnswer.Owed;
        }
    }
}
