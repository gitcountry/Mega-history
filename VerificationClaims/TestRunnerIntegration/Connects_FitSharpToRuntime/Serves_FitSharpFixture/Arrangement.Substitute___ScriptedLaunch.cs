//◆ Scope: Records Start/Retire, can hold the host's exit and returns the case's selected launch outcome.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Launches_PrivateRuntimeHost;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    internal sealed class ScriptedLaunch : IRuntimeLaunch
    {
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     While an ExitHold is unset, Retire counts the call, waits up to HeldExitWait and answers Owed.
        //◇   Because:    The real launch observes host exit only within its cut. The wait only bounds a caller that
        //◇               joins a held exit.
        internal static readonly TimeSpan HeldExitWait = TimeSpan.FromSeconds(1);
        internal RuntimeLaunchAnswer StartAnswer;
        internal RuntimeLaunchRetireAnswer RetireAnswer = RuntimeLaunchRetireAnswer.Retired;
        internal ManualResetEventSlim ExitHold;
        internal int StartCalls;
        internal int RetireCalls;
        internal int HeldRetires;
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
            if (ExitHold == null || ExitHold.IsSet) return RetireAnswer;
            HeldRetires++;
            return ExitHold.Wait(HeldExitWait) ? RetireAnswer : RuntimeLaunchRetireAnswer.Owed;
        }
    }
}
