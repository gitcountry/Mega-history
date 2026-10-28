// ◆ The private live-host startup helper; ordinary arguments are input, never guessed product facts.
using System;
using System.Threading;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;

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
        //   Process exit follows RuntimeHostComposition's Server, Browser, Kick, Processes, Video, Qualification order; physical
        //   Owed tails keep the process alive. Neither this helper nor a fixture kills a published healthy host.
        // [Constraint] Exit code, after retirement: 0 when StartServing answered Serving, 1 when it answered Refused or
        //   Unavailable or threw; no exit code reports a test or channel outcome.
        private static class LiveRuntimeEntry
        {
            internal static int Run(string[] arguments, RuntimeDeployment deployment, TimeProvider time)
            {
                if (arguments.Length != LaunchBootstrap.ArgumentCount) return Refuse("live startup takes exactly " + LaunchBootstrap.ArgumentCount.ToString(System.Globalization.CultureInfo.InvariantCulture) + " arguments");
                string endpoint = arguments[LaunchBootstrap.ArgumentEndpoint];
                string digest = arguments[LaunchBootstrap.ArgumentAuthenticationDigest];
                long pid, ticks;
                if (endpoint.Length == 0) return Refuse("live endpoint is empty");
                if (!Unsigned(arguments[LaunchBootstrap.ArgumentRunnerPid], out pid) || pid <= 0 || pid > int.MaxValue) return Refuse("runner PID is not a positive Int32 in invariant decimal");
                if (!Unsigned(arguments[LaunchBootstrap.ArgumentRunnerStartUtcTicks], out ticks) || ticks > DateTime.MaxValue.Ticks) return Refuse("runner start is not representable UTC ticks in invariant decimal");
                if (!LowerHex64(digest)) return Refuse("authentication digest is not 64 lowercase hex characters");
                var runner = new ProcessRef((int)pid, new DateTimeOffset(ticks, TimeSpan.Zero), null);
                LiveHostOffer root;
                IProcessExit exit;
                try
                {
                    Guid context = RuntimeHostComposition.CreateClockContextSource().Acquire();
                    root = RuntimeHostComposition.CreateLiveHost(Live(deployment, endpoint, context, time));
                    exit = RuntimeHostComposition.CreateLiveExit(root, time, deployment.RetirementBudget, Report);
                }
                catch (Exception) { return Refuse("live construction threw before serving admission"); }
                ServeAnswer served = ServeAnswer.Unavailable;
                try
                {
                    served = root.Server.StartServing(new ServeRequest(runner, digest), CancellationToken.None);
                    Report("live host serving answer " + served);
                }
                catch (Exception)
                {
                    served = ServeAnswer.Unavailable;
                    Report("live host StartServing threw; exit 1 after retirement");
                }
                finally { exit.AwaitRetired(); }
                return served == ServeAnswer.Serving ? 0 : 1;
            }

            // [Constraint] Invariant unsigned decimal as the producer writes it: digits only, no leading zero except
            //   "0" itself.
            private static bool Unsigned(string text, out long value)
            {
                value = 0;
                if (string.IsNullOrEmpty(text) || (text.Length > 1 && text[0] == '0')) return false;
                return Decimal(text, out value);
            }

            private static bool LowerHex64(string text)
            {
                if (text.Length != 64) return false;
                for (int i = 0; i < text.Length; i++)
                {
                    char c = text[i];
                    if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
                }
                return true;
            }
        }
    }
}
