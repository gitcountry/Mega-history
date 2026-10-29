// ◆ Compact sealed spine, content selection and one original coverage disclosure at a time.
using System;
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation
{
    internal sealed class ProjectionRules : IProjectionRules
    {
        public ImmutableArray<int> OrderRun(ImmutableArray<TimelineOrderKey> keys, int maxItems)
        {
            if (keys.IsDefault || maxItems < 1 || keys.Length > maxItems)
                throw new ArgumentException("A present run must fit its admitted row bound.", nameof(keys));
            for (int at = 0; at < keys.Length; at++) ValidateKey(keys[at]);
            var order = new int[keys.Length];
            var scratch = new int[keys.Length];
            for (int at = 0; at < order.Length; at++) order[at] = at;
            bool inOrder = true;
            for (long width = 1; width < order.Length; width *= 2)
            {
                for (long start = 0; start < order.Length; start += width * 2)
                {
                    int left = (int)start, middle = (int)Math.Min(start + width, order.Length);
                    int right = middle, end = (int)Math.Min(start + width * 2, order.Length);
                    for (int into = left; into < end; into++)
                    {
                        int first = left < middle ? inOrder ? order[left] : scratch[left] : 0;
                        int second = right < end ? inOrder ? order[right] : scratch[right] : 0;
                        bool takeLeft = right == end || left < middle && CompareKnown(keys[first], keys[second]) <= 0;
                        int selected = takeLeft ? first : second;
                        if (takeLeft) left++; else right++;
                        if (inOrder) scratch[into] = selected; else order[into] = selected;
                    }
                }
                inOrder = !inOrder;
            }
            return inOrder ? ImmutableArray.Create(order) : ImmutableArray.Create(scratch);
        }

        public int CompareTimelineOrder(TimelineOrderKey first, TimelineOrderKey second)
        {
            ValidateKey(first); ValidateKey(second);
            return CompareKnown(first, second);
        }
        private static int CompareKnown(TimelineOrderKey first, TimelineOrderKey second)
        {
            if (first.Revision != second.Revision) return first.Revision < second.Revision ? -1 : 1;
            if (first.Kind != second.Kind) return first.Kind == TimelineEntryKind.Command ? -1 : 1;
            if (first.SourceOrdinal != second.SourceOrdinal) return first.SourceOrdinal < second.SourceOrdinal ? -1 : 1;
            return 0;
        }

        private static void ValidateKey(TimelineOrderKey key)
        {
            if (key == null || key.SourceOrdinal < 0 || key.Kind != TimelineEntryKind.Command && key.Kind != TimelineEntryKind.Lifecycle)
                throw new ArgumentException("An ordering key needs its actual kind and original ordinal.", nameof(key));
        }

        public ExecutionSpine ProjectSpine(SourceManifest source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (source.Reference == null || source.Reference.Binding == null || string.IsNullOrEmpty(source.Reference.ManifestDigest) || source.Policy == null || source.Execution == null)
                throw new ArgumentException("A sealed descriptor retains its reference, policy and execution header.", nameof(source));
            SealedExecution execution = source.Execution;
            ExternalReferences references;
            TerminalSnapshot terminal;
            if (execution.Storage == SealedExecutionStorage.LegacyEmbedded && execution.Legacy != null)
            {
                references = execution.Legacy.ExternalReferences;
                terminal = execution.Legacy.Terminal;
            }
            else if (execution.Storage == SealedExecutionStorage.PinnedHistory && execution.Pin != null && execution.Summary != null && execution.Summary.Activation != null)
            {
                references = execution.Summary.Activation.ExternalReferences;
                terminal = execution.Summary.Terminal;
            }
            else throw new ArgumentException("The sealed execution header has no established storage arm.", nameof(source));
            SelectContent(terminal);
            return new ExecutionSpine(source.Reference.Binding.ExecutionId, references, terminal, source.Series, source.Policy, source.Completeness);
        }

        public ContentKind SelectContent(TerminalSnapshot terminal)
        {
            if (terminal == null) throw new ArgumentNullException(nameof(terminal));
            return ContentOf(terminal.Outcome);
        }

        public string PolicyLimit(FrozenPolicyResolution policy)
        {
            if (policy == null) throw new ArgumentNullException(nameof(policy));
            if (policy.Kind == FrozenPolicyKind.Resolved) return null;
            return policy.Kind == FrozenPolicyKind.Invalid
                ? "Policy " + Name(policy.Kind) + " reason=" + Name(policy.InvalidReason)
                : "Policy " + Name(policy.Kind);
        }

        public string GapLimit(EvidenceGap gap)
        {
            if (gap == null) throw new ArgumentNullException(nameof(gap));
            return "Gap " + Name(gap.Kind)
                + " source=" + (gap.Obligation == null ? "unavailable" : Name(gap.Obligation.Source))
                + " requirement=" + Name(gap.Requirement)
                + " from=" + Moment(gap.From)
                + " to=" + Moment(gap.To);
        }

        private static ContentKind ContentOf(TerminalOutcome outcome)
        {
            if (outcome == TerminalOutcome.Succeeded) return ContentKind.Success;
            if (outcome == TerminalOutcome.Failed || outcome == TerminalOutcome.Interrupted) return ContentKind.FailureOrInterruption;
            throw new ArgumentException("The terminal outcome is not one the record defines.", nameof(outcome));
        }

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
