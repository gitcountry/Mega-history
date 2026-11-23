//◆ Scope: Run one bounded visibility course with exact refresh authority and failure-first observation.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal sealed partial class PageLifecycle
    {
        private EffectFacts WaitUntil(ExecutionBinding binding, PerformRequest request, IOutstandingOperation operation,
            IProviderPage page, Course course, CancellationToken cancellation)
        {
            MonotonicCut cut = request.Cut;
            WaitUntilOptions options = request.WaitUntil;
            string address = null;
            if (options.RefreshInterval.HasValue)
            {
                address = page.WaitRefreshAddress();
                if (address == null) return RefusedEffect(course, BrowserRefusal.Invalid);
                var actual = new OperationBinding(binding, request.Intent, request.Session.SessionId,
                    request.AuthoredTarget, WaitUntilEvidence.Digest(options));
                if (!AuthorizeEffect(request.Attempt, actual, cut, course, cancellation))
                    return DecideEffect(course, cut, cancellation);
            }
            if (!RecordStartObservation(course)) return DecideEffect(course, cut, cancellation);

            bool checksFailure = options.FailureTarget != null;
            bool? lastReady = null, lastFailure = null;
            ObservationTime readyAt = null, failureAt = null;
            int refreshes = 0, failedRefreshes = 0;
            TimeSpan nextRefresh = options.RefreshInterval ?? TimeSpan.MaxValue;
            while (true)
            {
                ClockReading reading = _observation.ReadClock();
                if (reading == null) return Effect(course, EffectStatus.CompletionUnknown, null);
                TimeSpan elapsed = _time.GetElapsedTime(cut.EntryTimestamp, reading.Timestamp);
                CutEnd end = cut.End(elapsed, cancellation.IsCancellationRequested || operation.Token.IsCancellationRequested);
                if (end != CutEnd.None) return EndWaitUntil(course, cut, cancellation, reading, end);

                if (address != null && elapsed >= nextRefresh)
                {
                    if (!AdmitProviderUse(operation, course)) return DecideEffect(course, cut, cancellation);
                    TimeSpan period = options.RefreshInterval.Value;
                    TimeSpan remaining = cut.Remaining(elapsed);
                    var refreshCut = new MonotonicCut(reading.Timestamp, remaining < period ? remaining : period);
                    ProviderOperationOutcome refreshed = page.Execute(CommandIntent.Navigate, address, null,
                        refreshCut, operation.Token);
                    refreshes++;
                    if (refreshed?.Status != ProviderOperationStatus.Completed) failedRefreshes++;
                    if (refreshed != null)
                    {
                        if (refreshed.DeliveryObserved) course.DeliveryObserved = true;
                        course.Collect(refreshed.Diagnostics, refreshed.Collection);
                        if (WaitLost(course, request.Session, refreshed.Status, cut, cancellation))
                            return DecideEffect(course, cut, cancellation);
                    }
                    course.Details = WaitUntilEvidence.Details(lastReady, readyAt, lastFailure, failureAt,
                        checksFailure, refreshes, failedRefreshes);
                    reading = _observation.ReadClock();
                    if (reading == null) return Effect(course, EffectStatus.CompletionUnknown, null);
                    elapsed = _time.GetElapsedTime(cut.EntryTimestamp, reading.Timestamp);
                    end = cut.End(elapsed, cancellation.IsCancellationRequested || operation.Token.IsCancellationRequested);
                    if (end != CutEnd.None) return EndWaitUntil(course, cut, cancellation, reading, end);
                    nextRefresh = elapsed + period;
                }

                bool? failure = null, ready = null;
                if (checksFailure && !ReadWaitSignal(request, options.FailureTarget, operation, page, course,
                    cancellation, out failure)) return DecideEffect(course, cut, cancellation);
                if ((!checksFailure || failure == false) && !ReadWaitSignal(request, request.AuthoredTarget, operation,
                    page, course, cancellation, out ready)) return DecideEffect(course, cut, cancellation);
                //◆ Invariant: Read failure again before accepting new readiness. It may have appeared in the redraw.
                if (checksFailure && ready == true && !ReadWaitSignal(request, options.FailureTarget, operation,
                    page, course, cancellation, out failure)) return DecideEffect(course, cut, cancellation);

                reading = _observation.ReadClock();
                if (reading == null) return Effect(course, EffectStatus.CompletionUnknown, null);
                end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp, reading.Timestamp),
                    cancellation.IsCancellationRequested || operation.Token.IsCancellationRequested);
                if (end != CutEnd.None) return EndWaitUntil(course, cut, cancellation, reading, end);
                if (ready.HasValue) { lastReady = ready; readyAt = reading.Observed; }
                if (failure.HasValue) { lastFailure = failure; failureAt = reading.Observed; }
                course.Details = WaitUntilEvidence.Details(lastReady, readyAt, lastFailure, failureAt,
                    checksFailure, refreshes, failedRefreshes);
                bool passed = ready == true && (!checksFailure || failure == false);
                course.AddPoll(passed, reading.Observed);
                if (passed || failure == true)
                {
                    course.Settled(true, passed, !passed);
                    course.ProviderCode = passed ? "wait-until:ready" : "wait-until:failure-visible";
                    return DecideEffectAt(course, cut, cancellation, reading);
                }
                operation.AwaitNextPoll(request.PollInterval);
            }
        }

        private EffectFacts EndWaitUntil(Course course, MonotonicCut cut, CancellationToken cancellation,
            ClockReading reading, CutEnd end)
        {
            if (end == CutEnd.Withdrawn)
                return Effect(course, course.ProviderWork ? EffectStatus.CompletionUnknown : EffectStatus.Cancelled,
                    reading.Observed);
            course.ProviderCode = "wait-until:elapsed";
            return DecideEffectAt(course, cut, cancellation, reading);
        }

        private bool ReadWaitSignal(PerformRequest request, string target, IOutstandingOperation operation,
            IProviderPage page, Course course, CancellationToken cancellation, out bool? visible)
        {
            visible = null;
            if (!AdmitProviderUse(operation, course)) return false;
            ProviderObservation observed = page.Observe(request.ReadSelection, target, request.Cut, operation.Token);
            if (observed == null) return true;
            course.Collect(observed.Diagnostics, observed.Collection);
            if (WaitLost(course, request.Session, observed.Status, request.Cut, cancellation)) return false;
            if (observed.Status == ProviderOperationStatus.Failed)
            {
                course.ProviderCode = observed.ProviderCode;
                course.Settled(true, false, true);
                return false;
            }
            visible = WaitUntilEvidence.Visible(observed);
            return true;
        }

        private bool WaitLost(Course course, SessionRef session, ProviderOperationStatus status, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (status != ProviderOperationStatus.ConnectionLost && status != ProviderOperationStatus.PageClosed) return false;
            Settle(course, session, status);
            MergeMemberExits(cut, cancellation);
            return true;
        }
    }
}
