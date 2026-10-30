// ◆ The private runtime host launch answer.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Launches_PrivateRuntimeHost
{
    public enum RuntimeLaunchStatus { Started, Failed, Expired, Cancelled }
    public enum RuntimeLaunchRetireAnswer { Retired, Owed }

    public sealed class RuntimeLaunchAnswer
    {
        public RuntimeLaunchAnswer(RuntimeLaunchStatus status, ProcessRef host, ProcessRef runner, ChannelBinding binding) { Status = status; Host = host; Runner = runner; Binding = binding; }
        public RuntimeLaunchStatus Status { get; }
        public ProcessRef Host { get; }
        // [Constraint] the runner's exact Self, read through this launch scope's ReadMembers and encoded into the
        //   host's launch arguments (runner PID and start time): the identity the host authenticates as its peer.
        //   Present with Started; null on every course that published no host (Failed, Expired, Cancelled: Self
        //   unavailable, the cut or token ended, admission closed by Retire, or a launch that did not produce the
        //   host), so it never names a runner without a launched host to pair it with.
        public ProcessRef Runner { get; }
        public ChannelBinding Binding { get; }
    }
}
