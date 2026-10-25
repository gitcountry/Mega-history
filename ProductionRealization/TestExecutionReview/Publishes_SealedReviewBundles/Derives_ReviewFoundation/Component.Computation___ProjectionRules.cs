// ◆ Spine, complete command timeline and index; success or failure content selected by the outcome; no invented facts.
using System;
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation
{
    // [Constraint] a copy of the sealed facts and nothing else. The content is Success exactly for a Succeeded record
    //   terminal, otherwise FailureOrInterruption; the terminal, references, series, policy, completeness, jobs,
    //   triggers, gaps and the source manifest digest are carried unchanged, so no outcome is re-elected, no gap
    //   rederived, no clock domain retagged and no completeness upgraded. A source that is not a sealed whole is
    //   refused rather than completed: a missing digest (a proposal's placeholder), execution, terminal, policy or any
    //   missing (default) ledger is not an empty one. The timeline merges commands (at Admission.Revision) and
    //   lifecycle facts (at their own Revision) by that one key, each keeping its own Observed time; the key never
    //   comes from CommandFact.Revision (the delayed result). Equal keys keep the command first. Each input is read
    //   once in its given order when that order already follows the key (linear), and is stably ordered by the key
    //   first when it does not.
    internal sealed class ProjectionRules : IProjectionRules
    {
        public ReviewFoundation Derive(SourceManifest source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (string.IsNullOrEmpty(source.ManifestDigest)) throw new ArgumentException("A source without its sealed digest is not a sealed manifest.", nameof(source));
            SealedExecution execution = source.Execution;
            if (execution == null || execution.Terminal == null || source.Policy == null) throw new ArgumentException("A sealed manifest holds its execution, terminal and frozen policy.", nameof(source));
            if (source.Entries.IsDefault || source.Jobs.IsDefault || source.Triggers.IsDefault || source.Gaps.IsDefault || execution.Commands.IsDefault || execution.Events.IsDefault)
                throw new ArgumentException("A sealed manifest holds each of its ledgers; a missing one is not an empty one.", nameof(source));

            ExecutionSpine spine = new ExecutionSpine(
                source.ExecutionId, execution.ExternalReferences, execution.Terminal, source.Series, source.Policy, source.Completeness,
                CoverageLimits(source.Policy, source.Gaps));
            return new ReviewFoundation(
                ContentOf(execution.Terminal.Outcome), spine, Timeline(execution.Commands, execution.Events), Index(source.Entries),
                source.Jobs, source.Triggers, source.Gaps, source.ManifestDigest);
        }

        private static ContentKind ContentOf(TerminalOutcome outcome)
        {
            if (outcome == TerminalOutcome.Succeeded) return ContentKind.Success;
            if (outcome == TerminalOutcome.Failed || outcome == TerminalOutcome.Interrupted) return ContentKind.FailureOrInterruption;
            throw new ArgumentException("The terminal outcome is not one the record defines.", nameof(outcome));
        }

        private static ImmutableArray<IndexEntry> Index(ImmutableArray<ManifestEntry> entries)
        {
            IndexEntry[] index = new IndexEntry[entries.Length];
            for (int i = 0; i < index.Length; i++)
            {
                ManifestEntry e = entries[i];
                index[i] = new IndexEntry(e.Item, e.Producer, e.Occurrence, e.Uses, e.Payload, e.ReviewCopy);
            }
            return ImmutableArray.Create(index);
        }

        private static ImmutableArray<TimelineEntry> Timeline(ImmutableArray<CommandFact> commands, ImmutableArray<LifecycleFact> events)
        {
            long[] commandKeys = new long[commands.Length];
            for (int i = 0; i < commandKeys.Length; i++) commandKeys[i] = commands[i].Admission.Revision;
            long[] eventKeys = new long[events.Length];
            for (int i = 0; i < eventKeys.Length; i++) eventKeys[i] = events[i].Revision;
            int[] commandOrder = OrderOf(commandKeys);
            int[] eventOrder = OrderOf(eventKeys);

            TimelineEntry[] timeline = new TimelineEntry[commandKeys.Length + eventKeys.Length];
            int c = 0;
            int e = 0;
            for (int t = 0; t < timeline.Length; t++)
            {
                bool takeCommand = e == eventOrder.Length || (c < commandOrder.Length && commandKeys[commandOrder[c]] <= eventKeys[eventOrder[e]]);
                if (takeCommand)
                {
                    timeline[t] = new TimelineEntry(TimelineEntryKind.Command, commands[commandOrder[c]], null);
                    c++;
                }
                else
                {
                    timeline[t] = new TimelineEntry(TimelineEntryKind.Lifecycle, null, events[eventOrder[e]]);
                    e++;
                }
            }
            return ImmutableArray.Create(timeline);
        }

        // The positions of keys in non-decreasing key order, equal keys by position.
        private static int[] OrderOf(long[] keys)
        {
            bool ascending = true;
            for (int i = 1; i < keys.Length; i++)
                if (keys[i] < keys[i - 1]) ascending = false;
            if (!ascending) return Sorted(keys, 0, keys.Length);
            int[] identity = new int[keys.Length];
            for (int i = 0; i < identity.Length; i++) identity[i] = i;
            return identity;
        }

        private static int[] Sorted(long[] keys, int from, int to)
        {
            int[] merged = new int[to - from];
            if (merged.Length == 1)
            {
                merged[0] = from;
                return merged;
            }
            int middle = from + merged.Length / 2;
            int[] left = Sorted(keys, from, middle);
            int[] right = Sorted(keys, middle, to);
            int l = 0;
            int r = 0;
            for (int m = 0; m < merged.Length; m++)
            {
                bool takeLeft = r == right.Length || (l < left.Length && keys[left[l]] <= keys[right[r]]);
                if (takeLeft)
                {
                    merged[m] = left[l];
                    l++;
                }
                else
                {
                    merged[m] = right[r];
                    r++;
                }
            }
            return merged;
        }

        // The policy resolution's kind (and Invalid reason) when it is not Resolved, then each gap's kind, source,
        // requirement and interval, in source order; nothing the source does not hold.
        private static ImmutableArray<string> CoverageLimits(FrozenPolicyResolution policy, ImmutableArray<EvidenceGap> gaps)
        {
            bool resolutionLimit = policy.Kind != FrozenPolicyKind.Resolved;
            string[] limits = new string[gaps.Length + (resolutionLimit ? 1 : 0)];
            int next = 0;
            if (resolutionLimit)
            {
                limits[0] = policy.Kind == FrozenPolicyKind.Invalid
                    ? "Policy " + Name(policy.Kind) + " reason=" + Name(policy.InvalidReason)
                    : "Policy " + Name(policy.Kind);
                next = 1;
            }
            for (int i = 0; i < gaps.Length; i++)
            {
                EvidenceGap g = gaps[i];
                limits[next + i] = "Gap " + Name(g.Kind)
                    + " source=" + (g.Obligation == null ? "unavailable" : Name(g.Obligation.Source))
                    + " requirement=" + Name(g.Requirement)
                    + " from=" + Moment(g.From)
                    + " to=" + Moment(g.To);
            }
            return ImmutableArray.Create(limits);
        }

        // One interval end as the source holds it: its own clock domain and ticks, never a converted or invented time.
        private static string Moment(ObservationTime time)
        {
            if (time == null) return "unavailable";
            return time.ClockDomain
                + "/source=" + (time.SourceKnown ? time.SourceTick.ToString(CultureInfo.InvariantCulture) : "unknown")
                + "/receipt=" + time.ReceiptTick.ToString(CultureInfo.InvariantCulture)
                + "/utc=" + (time.UtcDisposition == Disposition.Observed
                    ? time.UtcBefore.UtcTicks.ToString(CultureInfo.InvariantCulture) + ".." + time.UtcAfter.UtcTicks.ToString(CultureInfo.InvariantCulture)
                    : Name(time.UtcDisposition));
        }

        // The declared enum names, spelled out: the text of a coverage limit does not follow a rename or an added member.
        private static string Name(FrozenPolicyKind kind)
        {
            switch (kind)
            {
                case FrozenPolicyKind.Resolved: return "Resolved";
                case FrozenPolicyKind.NoConfiguredCoverage: return "NoConfiguredCoverage";
                case FrozenPolicyKind.Invalid: return "Invalid";
                case FrozenPolicyKind.Incompatible: return "Incompatible";
                case FrozenPolicyKind.Unavailable: return "Unavailable";
                default: throw new ArgumentException("The frozen policy kind is not one the record defines.", nameof(kind));
            }
        }

        private static string Name(InvalidSettingsReason reason)
        {
            switch (reason)
            {
                case InvalidSettingsReason.None: return "None";
                case InvalidSettingsReason.Malformed: return "Malformed";
                case InvalidSettingsReason.OldFormat: return "OldFormat";
                default: throw new ArgumentException("The invalid-settings reason is not one the policy defines.", nameof(reason));
            }
        }

        private static string Name(GapKind kind)
        {
            switch (kind)
            {
                case GapKind.SourceNeverStarted: return "SourceNeverStarted";
                case GapKind.Degraded: return "Degraded";
                case GapKind.CandidateRefused: return "CandidateRefused";
                case GapKind.CaptureMissing: return "CaptureMissing";
                case GapKind.ExpectedRecordMissing: return "ExpectedRecordMissing";
                case GapKind.Omitted: return "Omitted";
                case GapKind.DeliveryUnconfirmed: return "DeliveryUnconfirmed";
                case GapKind.ProducerLost: return "ProducerLost";
                default: throw new ArgumentException("The gap kind is not one the inventory defines.", nameof(kind));
            }
        }

        private static string Name(EvidenceSourceKind source)
        {
            switch (source)
            {
                case EvidenceSourceKind.BrowserFrames: return "BrowserFrames";
                case EvidenceSourceKind.BrowserDiagnostics: return "BrowserDiagnostics";
                case EvidenceSourceKind.LifecycleObservations: return "LifecycleObservations";
                case EvidenceSourceKind.ResourceSeries: return "ResourceSeries";
                case EvidenceSourceKind.VerificationStills: return "VerificationStills";
                case EvidenceSourceKind.FailureVideo: return "FailureVideo";
                default: throw new ArgumentException("The evidence source is not one the policy defines.", nameof(source));
            }
        }

        private static string Name(EvidenceRequirement requirement)
        {
            switch (requirement)
            {
                case EvidenceRequirement.Required: return "Required";
                case EvidenceRequirement.Optional: return "Optional";
                default: throw new ArgumentException("The evidence requirement is not one the policy defines.", nameof(requirement));
            }
        }

        private static string Name(Disposition disposition)
        {
            switch (disposition)
            {
                case Disposition.Observed: return "Observed";
                case Disposition.Absent: return "Absent";
                case Disposition.Unavailable: return "Unavailable";
                default: throw new ArgumentException("The disposition is not one the observation defines.", nameof(disposition));
            }
        }
    }
}
