// ◆ Why the FitSharp entry refused its startup configuration: which setting, and why.
using System;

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
