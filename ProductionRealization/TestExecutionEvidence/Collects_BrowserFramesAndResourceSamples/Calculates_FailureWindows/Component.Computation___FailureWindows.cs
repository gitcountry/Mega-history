//◆ Calculate bounded protection and canonical merged jobs over closed passive window facts.
//◆ Best-known arts: functional core; interval union; lossless timing provenance.
//◇ Minimal sufficiency: no scheduler, copied frame catalog or duplicate live/recovery implementation.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Calculates_FailureWindows
{
    internal sealed class FailureWindows : IWindowRules, IWindowUnion
    {
        //◆ From=operationStart.ReceiptTick-LeadIn; Cap=LeadIn+min(lineTimeout,ActiveProtectionMaximum). From is a
        //◆  derived mathematical coordinate, not an observation: SourceKnown false, UtcDisposition Unavailable, same
        //◆  domain/shape/precision as operationStart. No capture-start or zero-origin assumption.
        public ProtectionSpec OnStart(CaptureTerms terms, TimeSpan lineTimeout, ObservationTime operationStart)
        {
            TimeSpan maximum = terms.ActiveProtectionMaximum;
            TimeSpan activePart = lineTimeout < maximum ? lineTimeout : maximum;
            TimeSpan cap = terms.LeadIn + activePart;
            long fromTick = operationStart.ReceiptTick - terms.LeadIn.Ticks;
            ObservationTime from = Derived(operationStart, fromTick);
            return new ProtectionSpec(from, cap);
        }

        //◆ EndSucceeded releases; EndFailed and NotPerformed yield a candidate Window (qualifying whether footage is
        //◆  actually requested is the caller's job, using trigger and obligation this rule never sees). To is
        //◆  min(end, From+Cap): never a trail past the actual end, clamped only by the protection budget, never by a
        //◆  capture-start assumption. A missing end/From/protection, a mismatched or empty domain, or a cap addition
        //◆  that cannot fit a long coordinate is Unestablished rather than a null dereference or a guessed bound.
        //◆  An unclamped To is the original end observation unchanged
        //◆  (its own SourceKnown/Utc truth retained); a clamped To is a new derived coordinate (SourceKnown false,
        //◆  UtcDisposition Unavailable) in From's domain/shape/precision.
        public WindowDecision OnEnd(CaptureTerms terms,
            ProtectionSpec protection,
            BoundaryPhase phase,
            ObservationTime end)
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
            ObservationTime to = capBinds ? Derived(from, cappedTick) : end;
            bool released = phase == BoundaryPhase.EndSucceeded;
            WindowDecisionKind kind = released ? WindowDecisionKind.Release : WindowDecisionKind.Window;
            return new WindowDecision(kind, from, to, capBinds);
        }

        //◆ The extent of an execution-level boundary no authored command caused: the recent lead-in before the
        //◆  caller's own observation, extended earlier only to a physically held same-domain protection whose
        //◆  own From+Cap still covers that observation. No execution start is fabricated and none is needed, so
        //◆  a twenty-minute run's deadline extent is its last lead-in, never its first hundred seconds.
        //◆ To is the caller's observation unchanged, as the unclamped OnEnd already answers, and Clamped is
        //◆  false: nothing here is bounded by a protection budget. An extended From is that protection's OWN
        //◆  recorded coordinate, so its provenance travels; an unextended From is a derived coordinate.
        //◆ The resulting tick extent is order-independent. Where several held protections share the earliest
        //◆  tick, From keeps the first such protection's own recorded coordinate as this call received them,
        //◆  which is a truthful provenance of one actually held extent and NOT a claim that the whole
        //◆  ObservationTime is canonical across tied input orders. No tie-breaking identity exists here.
        //◆ A missing observation or empty domain, and a lead-in subtraction no tick coordinate can carry, are
        //◆  Unestablished rather than a guessed bound.
        public WindowDecision OnExecutionBoundary(CaptureTerms terms, ImmutableArray<ProtectionSpec> held,
            ObservationTime observed)
        {
            if (terms == null || observed == null || string.IsNullOrEmpty(observed.ClockDomain))
                return BoundaryUnestablished(observed);
            long leadInTicks = terms.LeadIn.Ticks;
            bool underflow = leadInTicks > 0 ? observed.ReceiptTick < long.MinValue + leadInTicks
                : leadInTicks < 0 && observed.ReceiptTick > long.MaxValue + leadInTicks;
            if (underflow) return BoundaryUnestablished(observed);
            long fromTick = observed.ReceiptTick - leadInTicks;
            ObservationTime from = Derived(observed, fromTick);
            //◇ The earliest covering protection wins, so the answer does not depend on the order Capture
            //◇ happens to hold them in; a later or equal one adds nothing already covered.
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

        //◆ A protection is applicable only where it physically covers this observation in the observation's own
        //◆  clock: the same domain, a cap one tick coordinate can carry, a start at or before the observation
        //◆  and an end at or after it. Ticks of another domain are never measured against it, and a stale
        //◆  extent whose own coverage already ended covers nothing.
        private static bool Covers(ProtectionSpec spec, ObservationTime observed)
        {
            if (spec == null || spec.From == null || string.IsNullOrEmpty(spec.From.ClockDomain)) return false;
            if (spec.From.ClockDomain != observed.ClockDomain) return false;
            long capTicks = spec.Cap.Ticks;
            if (capTicks < 0 || spec.From.ReceiptTick > long.MaxValue - capTicks) return false;
            if (spec.From.ReceiptTick > observed.ReceiptTick) return false;
            return spec.From.ReceiptTick + capTicks >= observed.ReceiptTick;
        }

        //◆ An unestablished boundary carries the caller's own observation, however missing, rather than
        //◆  dereferencing it or inventing a numeric stand-in.
        private static WindowDecision BoundaryUnestablished(ObservationTime observed)
        {
            return new WindowDecision(WindowDecisionKind.Unestablished, observed, observed, false);
        }

        //◆ Caller precondition: closedWindows is one execution's complete closed-window set from its owning Capture
        //◆  or Recovery record; a legal null-Command global failure window participates in the same per-record
        //◆  profile/domain union. Detectably mixed non-null ExecutionIds, invalid/incomparable timing or a
        //◆  conflicting duplicate WindowId return default (unestablished), never a healthy Empty; a genuinely empty
        //◆  input returns Empty. Grouped by profile+domain, touching/overlapping/contained windows union once into a
        //◆  job whose WindowIds are the original raw identifiers and whose JobId is a ValueDigest over a canonical
        //◆  (reorder/retry-stable) ordering, so neither depends on input order or copied frame data.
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

            //◇ In-place insertion sort over the fresh local array: a pure body may only write a fresh local
            //◇  array's elements (CHECKS MEGA012), not a parameter's, so this cannot be a separate helper.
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

        //◆ A missing protection or From is itself an unestablished basis: the decision carries that same
        //◆  missing coordinate (possibly null) rather than dereferencing it or inventing a numeric stand-in.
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

        //◇ Order key: (profile, domain, from, to, windowId). Inputs are small by construction (one execution's
        //◇  windows); ComponentGuard admits no Array.Sort/Comparer/LINQ target for this pure kind (CHECKS
        //◇  MEGA012: only ImmutableArray reads/Create, admitted corlib members and pure-kind calls), so the one
        //◇  stable order is hand-written rather than a library sort.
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
