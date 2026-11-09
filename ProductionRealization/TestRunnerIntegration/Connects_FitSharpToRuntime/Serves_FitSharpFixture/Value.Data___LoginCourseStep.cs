//◆ Scope:        Carries one login substep's typed line and visible failure label.
using Mega.TestExecution.Controls_LiveExecution;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    internal readonly struct LoginCourseStep
    {
        internal LoginCourseStep(AuthoredLine line, string label)
        {
            Line = line;
            Label = label;
        }
        internal AuthoredLine Line { get; }
        internal string Label { get; }
    }
}
