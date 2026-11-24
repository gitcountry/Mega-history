//◆ Scope: Admit one visibility wait, optional failure selector and optional fixed refresh from FitSharp cells.
using System;
using System.Collections.Immutable;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Translates_FixtureCalls
{
    internal static class WaitUntilFields
    {
        internal static string Refusal(ImmutableArray<string> cells)
        {
            if (cells.Length < 3 || cells.Length > 5) return "WaitUntil expects a selector, wait limit and optional failure selector and refresh";
            if (string.IsNullOrEmpty(cells[1]) || cells[1].Length > WaitUntilOptions.MaximumTargetLength)
                return "malformed Ready selector for WaitUntil";
            long wait = ScriptRowFields.Digits(cells[2], WaitUntilOptions.MaximumMilliseconds);
            if (wait < WaitUntilOptions.MinimumMilliseconds) return "wait limit for WaitUntil must be 100 to 110000 ms";
            if (cells.Length >= 4 && cells[3].Length > WaitUntilOptions.MaximumTargetLength)
                return "malformed Failure selector for WaitUntil";
            if (cells.Length == 5 && !string.IsNullOrEmpty(cells[4]))
            {
                long refresh = ScriptRowFields.Digits(cells[4], WaitUntilOptions.MaximumMilliseconds);
                if (refresh < WaitUntilOptions.MinimumRefreshMilliseconds || refresh >= wait)
                    return "refresh for WaitUntil must be at least 1000 ms and shorter than the wait";
            }
            return null;
        }

        //◆ Precondition: Refusal accepted the cells and the caller preserves the original authored fields.
        internal static WaitUntilOptions Translate(ImmutableArray<string> cells)
        {
            string failure = cells.Length >= 4 && cells[3].Length != 0 ? cells[3] : null;
            long wait = ScriptRowFields.Digits(cells[2], WaitUntilOptions.MaximumMilliseconds);
            TimeSpan? refresh = cells.Length == 5 && cells[4].Length != 0
                ? new TimeSpan(ScriptRowFields.Digits(cells[4], WaitUntilOptions.MaximumMilliseconds) * TimeSpan.TicksPerMillisecond)
                : (TimeSpan?)null;
            return new WaitUntilOptions(new TimeSpan(wait * TimeSpan.TicksPerMillisecond), failure, refresh);
        }
    }
}
