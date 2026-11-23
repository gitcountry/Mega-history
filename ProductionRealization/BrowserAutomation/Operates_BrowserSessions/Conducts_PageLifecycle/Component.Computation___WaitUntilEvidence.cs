//◆ Scope: Check the held wait inputs and describe observed visibility and refresh outcomes.
using System;
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal static class WaitUntilEvidence
    {
        internal static bool Admits(PerformRequest request)
        {
            WaitUntilOptions options = request.WaitUntil;
            if (options == null || request.ExpectedRequest != null || !string.IsNullOrEmpty(request.Value)
                || request.SingleObservation || !request.ExpectedPatternFlags.IsDefault || request.PollInterval <= TimeSpan.Zero
                || string.IsNullOrEmpty(request.AuthoredTarget) || request.AuthoredTarget.Length > WaitUntilOptions.MaximumTargetLength
                || options.FailureTarget != null && (options.FailureTarget.Length == 0
                    || options.FailureTarget.Length > WaitUntilOptions.MaximumTargetLength)) return false;
            long limit = options.Limit.Ticks;
            if (request.Cut.Bound > options.Limit || limit % TimeSpan.TicksPerMillisecond != 0
                || limit < WaitUntilOptions.MinimumMilliseconds * TimeSpan.TicksPerMillisecond
                || limit > WaitUntilOptions.MaximumMilliseconds * TimeSpan.TicksPerMillisecond) return false;
            long? refresh = options.RefreshInterval?.Ticks;
            return !refresh.HasValue || refresh.Value % TimeSpan.TicksPerMillisecond == 0
                && refresh.Value >= WaitUntilOptions.MinimumRefreshMilliseconds * TimeSpan.TicksPerMillisecond
                && refresh.Value < limit;
        }

        internal static string Digest(WaitUntilOptions options)
        {
            return ValueDigest.Of(ImmutableArray.Create(options.FailureTarget,
                options.RefreshInterval?.Ticks.ToString(CultureInfo.InvariantCulture),
                options.Limit.Ticks.ToString(CultureInfo.InvariantCulture)));
        }

        internal static bool? Visible(ProviderObservation answer)
        {
            if (answer?.Status != ProviderOperationStatus.Completed || answer.Details.IsDefault
                || answer.Details.Length != 1) return null;
            CommandDetail detail = answer.Details[0];
            if (detail?.Observation == Disposition.Absent && detail.Stage == "target-missing") return false;
            if (detail?.Observation != Disposition.Observed || detail.Cells.IsDefault || detail.Cells.Length != 1) return null;
            ComparisonCell cell = detail.Cells[0];
            if (cell?.Observation != Disposition.Observed || cell.Column != "visibility") return null;
            if (cell.ProtectedObserved == "true") return true;
            if (cell.ProtectedObserved == "false") return false;
            return null;
        }

        internal static ImmutableArray<CommandDetail> Details(bool? ready, ObservationTime readyAt,
            bool? failure, ObservationTime failureAt, bool expectsFailure, int refreshes, int failedRefreshes)
        {
            CommandDetail readyDetail = Visibility("wait-ready", ready, true, readyAt);
            CommandDetail failureDetail = expectsFailure ? Visibility("wait-failure", failure, false, failureAt) : null;
            if (refreshes == 0)
                return failureDetail == null ? ImmutableArray.Create(readyDetail) : ImmutableArray.Create(readyDetail, failureDetail);
            var refresh = new CommandDetail("wait-refresh", null, "attempted", Disposition.Observed, null,
                ImmutableArray.Create(
                    new ComparisonCell(0, "attempts", null, Disposition.Observed, refreshes.ToString(CultureInfo.InvariantCulture), null, false),
                    new ComparisonCell(0, "failedOrUnconfirmed", null, Disposition.Observed,
                        failedRefreshes.ToString(CultureInfo.InvariantCulture), null, false)));
            return failureDetail == null ? ImmutableArray.Create(readyDetail, refresh)
                : ImmutableArray.Create(readyDetail, failureDetail, refresh);
        }

        private static CommandDetail Visibility(string identity, bool? visible, bool expected, ObservationTime observed)
        {
            Disposition disposition = visible.HasValue ? Disposition.Observed : Disposition.Unavailable;
            return new CommandDetail(identity, null, visible.HasValue ? "observed" : "unestablished", disposition, observed,
                ImmutableArray.Create(new ComparisonCell(0, "visibility", expected ? "true" : "false",
                    disposition, !visible.HasValue ? null : visible.Value ? "true" : "false",
                    "ordinal-equals", visible == expected)));
        }
    }
}
