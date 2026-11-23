//◆ Scope: Calculate bounded protection and canonical merged jobs over closed passive window facts.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Calculates_FailureWindows
{
    internal sealed class FailureWindows : IWindowRules, IWindowUnion
    {
        //◆ Invariant:    Lead-in is a maximum. A same-domain floor can move From up to the action start.
        //◆               The active protection cap still ends at the original action start plus its maximum.
        public ProtectionSpec OnStart(CaptureTerms terms, ObservationTime operationStart, ObservationTime leadInFloor,
            TimeSpan? admittedOperationBudget)
        {
            long start = operationStart.ReceiptTick;
            long fromTick = start - terms.LeadIn.Ticks;
            if (leadInFloor != null && leadInFloor.ClockDomain == operationStart.ClockDomain)
                fromTick = Math.Max(fromTick, Math.Min(start, leadInFloor.ReceiptTick));
            TimeSpan cap = terms.ActiveProtectionMaximum + TimeSpan.FromTicks(start - fromTick);
            return new ProtectionSpec(Derived(operationStart, fromTick), cap,
                admittedOperationBudget.HasValue && admittedOperationBudget.Value > terms.ActiveProtectionMaximum);
        }

        //◆ BoundInference:
        //◆   From:       EndSucceeded.
        //◆   Warrants:   Release.
        //◆ BoundInference:
        //◆   From:       EndFailed or NotPerformed with comparable bounds.
        //◆   Warrants:   The ordinary request ends at the earlier of actual end and From plus Cap. An admitted
        //◆               longer operation that fails beyond the cap requests the recent lead-in at actual end.
        //◆               A clamp discloses an end cut by the cap. A tail extends the request from the actual end.
        //◆               Derived endpoints retain domain, shape and precision, without claiming source or UTC.
        //◆ BoundInference:
        //◆   From:       Missing or incomparable coordinates or unrepresentable addition.
        //◆   Warrants:   Return Unestablished without guessing a bound.
        //◆ Scope:
        //◆   Covers:     Candidate extent calculation.
        //◆   Excludes:   Whether the trigger and obligation actually request footage belongs to the caller.
        public WindowDecision OnEnd(CaptureTerms terms,
            ProtectionSpec protection,
            BoundaryPhase phase,
            ObservationTime end,
            bool includeFailureTail = false)
        {
            bool candidate = phase == BoundaryPhase.EndSucceeded || phase == BoundaryPhase.EndFailed
                || phase == BoundaryPhase.NotPerformed;
            if (!candidate) return Unestablished(protection);
            ObservationTime from = protection == null ? null : protection.From;
            bool missing = from == null || end == null;
            if (missing || string.IsNullOrEmpty(from.ClockDomain) || end.ClockDomain != from.ClockDomain)
                return Unestablished(protection);
            long capTicks = protection.Cap.Ticks;
            bool overflow = capTicks > 0 ? from.ReceiptTick > long.MaxValue - capTicks
                : capTicks < 0 && from.ReceiptTick < long.MinValue - capTicks;
            if (overflow) return Unestablished(protection);
            long cappedTick = from.ReceiptTick + capTicks;
            bool capBinds = cappedTick < end.ReceiptTick;
            bool endAnchored = capBinds && protection.PermitsTerminalWindow && phase == BoundaryPhase.EndFailed;
            ObservationTime to = capBinds && !endAnchored ? Derived(from, cappedTick) : end;
            if (phase == BoundaryPhase.EndSucceeded)
                return new WindowDecision(WindowDecisionKind.Release, from, to, capBinds);
            if (endAnchored)
            {
                WindowDecision terminal = OnExecutionBoundary(terms, ImmutableArray<ProtectionSpec>.Empty, end, null);
                if (terminal.Kind != WindowDecisionKind.Window) return Unestablished(protection);
                from = terminal.From;
            }
            if (includeFailureTail && terms.FailureTail > TimeSpan.Zero)
            {
                long tail = terms.FailureTail.Ticks;
                if (end.ReceiptTick > long.MaxValue - tail) return Unestablished(protection);
                to = Derived(end, end.ReceiptTick + tail);
            }
            return new WindowDecision(WindowDecisionKind.Window, from, to, capBinds && !endAnchored, endAnchored);
        }

        //◆ BoundInference:
        //◆   From:       The observation, the supplied lead-in floor and applicable held protections.
        //◆   Warrants:   Use the recent lead-in, raised to a comparable floor strictly before the observation, and
        //◆               extend earlier only for an actual held protection covering the observation. To is the
        //◆               original observation and Clamped is false.
        //◆ BoundInference:
        //◆   From:       Applicable protections tie at the earliest tick, before the recent lead-in.
        //◆   Warrants:   The first received protection supplies From provenance. The tick extent is order-independent,
        //◆               while the chosen ObservationTime can differ across tied input orders.
        //◆ BoundInference:
        //◆   From:       Missing or domainless observation, or unrepresentable lead-in subtraction.
        //◆   Warrants:   Return Unestablished without guessing a bound or inventing an execution start.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Ignore a floor at or after the observation instead of clamping it there.
        //◇   Because:    Clamping would make From equal To and turn the loss point into an empty request. A boundary
        //◇               whose frame activity is not yet earlier keeps its meaningful full request.
        public WindowDecision OnExecutionBoundary(CaptureTerms terms, ImmutableArray<ProtectionSpec> held,
            ObservationTime observed, ObservationTime leadInFloor)
        {
            if (terms == null || observed == null || string.IsNullOrEmpty(observed.ClockDomain))
                return BoundaryUnestablished(observed);
            long leadInTicks = terms.LeadIn.Ticks;
            bool underflow = leadInTicks > 0 ? observed.ReceiptTick < long.MinValue + leadInTicks
                : leadInTicks < 0 && observed.ReceiptTick > long.MaxValue + leadInTicks;
            if (underflow) return BoundaryUnestablished(observed);
            long fromTick = observed.ReceiptTick - leadInTicks;
            if (leadInFloor != null && leadInFloor.ClockDomain == observed.ClockDomain
                && leadInFloor.ReceiptTick < observed.ReceiptTick)
                fromTick = Math.Max(fromTick, leadInFloor.ReceiptTick);
            ObservationTime from = Derived(observed, fromTick);
            if (!held.IsDefault)
                for (int i = 0; i < held.Length; i++)
                {
                    ProtectionSpec spec = held[i];
                    if (!Covers(spec, observed) || spec.From.ReceiptTick >= fromTick) continue;
                    fromTick = spec.From.ReceiptTick;
                    from = spec.From;
                }
            return new WindowDecision(WindowDecisionKind.Window, from, observed, false);
        }

        //◆ Precondition: A protection may extend the extent only in the observation's clock domain, with representable
        //◆               From plus Cap and inclusive coverage of the observation.
        private static bool Covers(ProtectionSpec spec, ObservationTime observed)
        {
            if (spec == null || spec.From == null || string.IsNullOrEmpty(spec.From.ClockDomain)) return false;
            if (spec.From.ClockDomain != observed.ClockDomain) return false;
            long capTicks = spec.Cap.Ticks;
            if (capTicks < 0 || spec.From.ReceiptTick > long.MaxValue - capTicks) return false;
            if (spec.From.ReceiptTick > observed.ReceiptTick) return false;
            return spec.From.ReceiptTick + capTicks >= observed.ReceiptTick;
        }

        //◆ Invariant:    An unestablished boundary carries the original observation, including an absent one.
        private static WindowDecision BoundaryUnestablished(ObservationTime observed)
        {
            return new WindowDecision(WindowDecisionKind.Unestablished, observed, observed, false);
        }

        //◆ Precondition:
        //◆   Requires:   Supply one execution's complete closed-window set from its Capture or Recovery record.
        //◆   By:         The caller.
        //◆ BoundInference:
        //◆   From:       The closed-window merge.
        //◆   Warrants:   A null-command global window participates in the same profile and domain union. Detectably
        //◆               mixed execution identities, invalid timing or conflicting duplicate ids return default. A
        //◆               genuinely empty input returns Empty.
        //◆ Invariant:    Canonical order gives touching or overlapping windows one job id and retains original window
        //◆               ids without copying frame data.
        public ImmutableArray<VideoJob> Merge(ImmutableArray<WindowFact> closedWindows)
        {
            if (closedWindows.IsDefault) return default(ImmutableArray<VideoJob>);
            int total = closedWindows.Length;
            if (total == 0) return ImmutableArray<VideoJob>.Empty;

            var distinct = new WindowFact[total];
            int count = 0;
            string knownExecutionId = null;
            bool executionIdKnown = false;
            for (int i = 0; i < total; i++)
            {
                WindowFact window = closedWindows[i];
                if (!ValidWindow(window)) return default(ImmutableArray<VideoJob>);
                string thisExecutionId = window.Command == null ? null : window.Command.ExecutionId;
                if (thisExecutionId != null)
                {
                    bool conflicting = executionIdKnown && thisExecutionId != knownExecutionId;
                    if (conflicting) return default(ImmutableArray<VideoJob>);
                    knownExecutionId = thisExecutionId;
                    executionIdKnown = true;
                }
                int existing = IndexOfWindowId(distinct, count, window.WindowId);
                if (existing >= 0)
                {
                    if (!SameInterval(distinct[existing], window)) return default(ImmutableArray<VideoJob>);
                    continue;
                }
                distinct[count] = window;
                count++;
            }

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Sort in place over a fresh local array.
            //◇   Because:    MEGA012 permits writes to fresh local array elements, so a helper taking that array as a
            //◇               parameter could not perform them.
            for (int i = 1; i < count; i++)
            {
                WindowFact key = distinct[i];
                int j = i - 1;
                while (j >= 0 && Less(key, distinct[j]))
                {
                    distinct[j + 1] = distinct[j];
                    j--;
                }
                distinct[j + 1] = key;
            }

            var jobs = new VideoJob[count];
            int jobCount = 0;
            int start = 0;
            while (start < count)
            {
                long from = distinct[start].From.ReceiptTick;
                long to = distinct[start].To.ReceiptTick;
                int end = start + 1;
                while (end < count && SameGroup(distinct[start], distinct[end]) && distinct[end].From.ReceiptTick <= to)
                {
                    if (distinct[end].To.ReceiptTick > to) to = distinct[end].To.ReceiptTick;
                    end++;
                }
                jobs[jobCount] = BuildJob(distinct, start, end, from, to);
                jobCount++;
                start = end;
            }

            var trimmed = new VideoJob[jobCount];
            for (int i = 0; i < jobCount; i++) trimmed[i] = jobs[i];
            return ImmutableArray.Create(trimmed);
        }

        private static ObservationTime Derived(ObservationTime basis, long receiptTick)
        {
            return new ObservationTime(basis.ClockDomain, false, 0, receiptTick, Disposition.Unavailable,
                default(DateTimeOffset), default(DateTimeOffset), basis.Shape, basis.Precision);
        }

        private static WindowDecision Unestablished(ProtectionSpec protection)
        {
            ObservationTime basis = protection == null ? null : protection.From;
            return new WindowDecision(WindowDecisionKind.Unestablished, basis, basis, false);
        }

        private static bool ValidWindow(WindowFact window)
        {
            if (window == null) return false;
            if (string.IsNullOrEmpty(window.WindowId)) return false;
            if (window.From == null || window.To == null) return false;
            if (string.IsNullOrEmpty(window.From.ClockDomain)) return false;
            if (window.From.ClockDomain != window.To.ClockDomain) return false;
            if (window.To.ReceiptTick < window.From.ReceiptTick) return false;
            return true;
        }

        private static bool SameGroup(WindowFact a, WindowFact b)
        {
            return a.ProfileDigest == b.ProfileDigest && a.From.ClockDomain == b.From.ClockDomain;
        }

        private static bool SameInterval(WindowFact a, WindowFact b)
        {
            return a.ProfileDigest == b.ProfileDigest
                && a.From.ClockDomain == b.From.ClockDomain && a.From.ReceiptTick == b.From.ReceiptTick
                && a.To.ClockDomain == b.To.ClockDomain && a.To.ReceiptTick == b.To.ReceiptTick
                && a.Clamped == b.Clamped;
        }

        private static int IndexOfWindowId(WindowFact[] items, int count, string windowId)
        {
            for (int i = 0; i < count; i++) if (items[i].WindowId == windowId) return i;
            return -1;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hand-write the stable order by profile, domain, From, To and window id.
        //◇   Because:    MEGA012 excludes the library sort for this pure kind; one execution's window set is small.
        private static bool Less(WindowFact a, WindowFact b)
        {
            int profile = string.Compare(a.ProfileDigest, b.ProfileDigest, StringComparison.Ordinal);
            if (profile != 0) return profile < 0;
            int domain = string.Compare(a.From.ClockDomain, b.From.ClockDomain, StringComparison.Ordinal);
            if (domain != 0) return domain < 0;
            if (a.From.ReceiptTick != b.From.ReceiptTick) return a.From.ReceiptTick < b.From.ReceiptTick;
            if (a.To.ReceiptTick != b.To.ReceiptTick) return a.To.ReceiptTick < b.To.ReceiptTick;
            return string.Compare(a.WindowId, b.WindowId, StringComparison.Ordinal) < 0;
        }

        private static VideoJob BuildJob(WindowFact[] sorted, int start, int end, long from, long to)
        {
            string profile = sorted[start].ProfileDigest;
            string domain = sorted[start].From.ClockDomain;
            int idCount = end - start;
            var combined = new string[3 + idCount];
            combined[0] = "job";
            combined[1] = profile;
            combined[2] = domain;
            for (int i = 0; i < idCount; i++) combined[3 + i] = sorted[start + i].WindowId;
            string jobId = ValueDigest.Of(ImmutableArray.Create(combined));
            var ids = new string[idCount];
            for (int i = 0; i < idCount; i++) ids[i] = combined[3 + i];
            return new VideoJob(jobId, profile, domain, from, to, ImmutableArray.Create(ids));
        }
    }
}
