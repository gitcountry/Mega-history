//◆ Scope:        Carries the FitSharp entry's refused deployment subject and reason.

namespace Mega.Automation.RunnerIntegration
{
    public enum HostConfigurationProblem { Missing, Malformed, OutOfRange }

    public sealed class HostConfigurationRefusal
    {
        public HostConfigurationRefusal(string setting, HostConfigurationProblem problem, string detail) { Setting = setting; Problem = problem; Detail = detail; }
        public string Setting { get; }
        public HostConfigurationProblem Problem { get; }
        public string Detail { get; }
    }
}
