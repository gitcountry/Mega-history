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
        internal RuntimeLaunchAnswer(RuntimeLaunchStatus status, ProcessRef host, ChannelBinding binding) { Status = status; Host = host; Binding = binding; }
        public RuntimeLaunchStatus Status { get; }
        public ProcessRef Host { get; }
        public ChannelBinding Binding { get; }
    }
}
