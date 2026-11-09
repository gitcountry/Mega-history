//◆ Scope:        The same-build worker mode and one independent launch budget; no census-only fallback.
using System;
namespace Mega.TestExecution.Settles_ExecutionObligations
{
    public sealed class WorkerLaunchTerms
    {
        public const string SharedWorkerMode = "--mega-shared-worker";
        public WorkerLaunchTerms(TimeSpan launchBudget) { LaunchBudget = launchBudget; }
        public TimeSpan LaunchBudget { get; }
    }
}
