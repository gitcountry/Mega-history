//◆ Derives represented intervals and compares them with decoded samples.
//◆ Best-known arts: interval partitioning; pure reduction.
//◇ Minimal sufficiency: one union timeline; no per-window duplicate output.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal static class EncodeTimeline
    {
        //◆ Coordinate union, once per clock domain, split at accepted membership, image and Missing
        //◆  boundaries. Domains keep first-encounter presentation order; no cross-domain duration is invented.
        //◆  Latest applicable ReceiptTick supplies the image ONLY inside its original clipped window/sample span.
        //◆  All covering windows and equal-tick alternatives remain compact source indices. Equal coordinates use
        //◆  last recorded array order for rendering, never as inferred occurrence chronology. Nonidentical candidates
        //◆  within combined precision disclose image-selection uncertainty independently of timing uncertainty.
        //◆  Unrequested separations beyond bound precision are Between; shorter separations have no invented duration
        //◆  and mark the next displayed interval. Missing/invalid within-window time or unrepresentable duration is
        //◆  default, so Begin follows its existing pre-native Failed path (with original cut precedence).
        //◆ Borrow immutable source graphs instead of copying them per cell; bound interval/contributor allocation.
        internal static ImmutableArray<TimelineInterval> Represented(ImmutableArray<WindowFact> windows)
        { throw new System.NotImplementedException(); }

        //◆ the represented intervals quantized to the decoded container's TimescaleHz with the one
        //◆  observed conversion model below, then compared sample by sample on presentation and duration, interior and
        //◆  accumulated timing included; equal count and total with different interior timing is TimingDiffers. No
        //◆  tolerance, per-rate table or total-only comparison.
        //◆ Current conversion model: each sample's duration is round-half-up(d_i x TimescaleHz / 10^7),
        //◆  d_i its represented duration in 100 ns units. Correct by one unit when the running written total would
        //◆  otherwise differ from the exact running total by strictly more than one unit: one less ahead, one more
        //◆  behind. Exactly one unit is kept. The last sample is never corrected and keeps plain round-half-up;
        //◆  presentations sum earlier written durations.
        //◇ This conversion model is observed behavior of this host's software H.264 baseline/NV12 MPEG-4 provider,
        //◇  not a universal provider/profile guarantee. Saved observations cover the product 960x600 at 4 fps and
        //◇  320x200 at 1/4/10/30 fps, with targeted drift and held-out product-shaped series. Exact experiment inputs,
        //◇  output tables, counts and raw evidence belong to the freeze evidence, not this rule.
        //◆ A mismatch disproves verification under this model; it does not prove irrecoverable accepted work.
        //◆  ExcessSamples answers an ExcessSamples decode; a decoded sample or decoded frame count unequal to
        //◆  the intervals answers CountDiffers. Unestablished answers whatever no comparison can be made for, so
        //◆  nothing is verified or contradicted: a missing timeline or decode, a decode that is not Decoded (nothing
        //◆  was counted), missing samples, a non-positive timescale, an empty timeline with no decoded sample (nothing
        //◆  to compare), a missing or empty interval or sample, or a running total x TimescaleHz the exact integer
        //◆  arithmetic cannot represent. Any sample that differs from the conversion answers TimingDiffers.
        internal static TimelineVerdict Compare(ImmutableArray<TimelineInterval> represented, DecodeBackOutcome decoded)
        {
            if (decoded != null && decoded.Status == DecodeBackStatus.ExcessSamples) return TimelineVerdict.ExcessSamples;
            if (represented.IsDefault || decoded == null || decoded.Status != DecodeBackStatus.Decoded || decoded.Samples.IsDefault || decoded.TimescaleHz <= 0) return TimelineVerdict.Unestablished;
            if (decoded.Samples.Length != represented.Length || decoded.DecodedFrames != represented.Length) return TimelineVerdict.CountDiffers;
            if (represented.Length == 0) return TimelineVerdict.Unestablished;
            long timescale = decoded.TimescaleHz;
            long total = 0;
            for (int i = 0; i < represented.Length; i++)
            {
                TimelineInterval interval = represented[i];
                if (interval == null || interval.End <= interval.Start) return TimelineVerdict.Unestablished;
                if (interval.End - interval.Start > long.MaxValue - total) return TimelineVerdict.Unestablished;
                total += interval.End - interval.Start;
            }
            if (timescale > long.MaxValue / ObservedDuration.UnitsPerSecond || total / ObservedDuration.UnitsPerSecond + 1 > long.MaxValue / timescale) return TimelineVerdict.Unestablished;
            long point = 0;
            long cumulative = 0;
            for (int i = 0; i < represented.Length; i++)
            {
                TimelineInterval interval = represented[i];
                DecodedSample sample = decoded.Samples[i];
                if (interval == null || sample == null || interval.End <= interval.Start) return TimelineVerdict.Unestablished;
                long units = interval.End - interval.Start;
                long duration = Rounded(units, timescale);
                cumulative += units;
                long whole = cumulative / ObservedDuration.UnitsPerSecond * timescale + cumulative % ObservedDuration.UnitsPerSecond * timescale / ObservedDuration.UnitsPerSecond;
                bool fractional = cumulative % ObservedDuration.UnitsPerSecond * timescale % ObservedDuration.UnitsPerSecond != 0;
                long ahead = point + duration - whole;
                if (i < represented.Length - 1)
                {
                    if (ahead >= 2) duration -= 1;
                    else if (ahead <= (fractional ? -1 : -2)) duration += 1;
                }
                if (sample.Presentation != point || sample.Duration != duration) return TimelineVerdict.TimingDiffers;
                point += duration;
            }
            return TimelineVerdict.Matches;
        }

        //◆ round-half-up(units x timescale / 10^7) for positive units, without intermediate overflow.
        private static long Rounded(long units, long timescale)
        {
            return units / ObservedDuration.UnitsPerSecond * timescale + (units % ObservedDuration.UnitsPerSecond * timescale + ObservedDuration.UnitsPerSecond / 2) / ObservedDuration.UnitsPerSecond;
        }

    }
}
