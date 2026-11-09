//◆ Scope: The private runtime host launch answer.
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
        //◆ BoundInference:
        //◆   From:       Started with Runner.
        //◆   Warrants:   The exact Self read for this launch scope supplied the PID and start time for host-side peer
        //◆               authentication. A course with no published host supplies null Runner.
        public ProcessRef Runner { get; }
        public ChannelBinding Binding { get; }
    }
}
