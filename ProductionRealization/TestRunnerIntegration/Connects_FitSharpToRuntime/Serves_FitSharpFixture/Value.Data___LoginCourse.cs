//◆ The one Login spelling's fixed, finite course: each typed substep with its fixed label, plus the paired reset.
using System.Collections.Immutable;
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

    internal sealed class LoginCourse
    {
        internal LoginCourse(ImmutableArray<LoginCourseStep> steps, LoginCourseStep reset)
        {
            Steps = steps;
            Reset = reset;
        }
        internal ImmutableArray<LoginCourseStep> Steps { get; }
        internal LoginCourseStep Reset { get; }
    }
}
