// ◆ Closed activation requests for the unit's own tests, with one-field variants of their frozen meaning.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.ActivatesAndIndexes_Executions
{
    internal static class ActivationSpecimen
    {
        // [Constraint] Finite own-unit construction values; these count cases do not establish a K/provider or
        //   shipping profile. MaxScans is the count under test, not a new catalog configuration default.
        internal static ExecutionReadAdmissionLimits CatalogReadLimits(int maxReads)
        {
            return new ExecutionReadAdmissionLimits(maxReads, 8L * 1024 * 1024, maxReads * 8L * 1024 * 1024,
                64 * 1024, 128 * 1024, TimeSpan.FromMinutes(1));
        }

        internal static ObservationTime Time(long tick)
        {
            return new ObservationTime("boot-a", true, tick, tick + 1, Disposition.Observed, new DateTimeOffset(2026, 10, 24, 12, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 10, 24, 12, 0, 1, TimeSpan.Zero), TimeShape.Point, TimeSpan.FromTicks(1));
        }

        internal static WriterGrant Grant(ExecutionBinding binding, long epoch)
        {
            return new WriterGrant(binding, "holder-1", epoch, "fence-" + epoch, GrantPurpose.Live);
        }

        internal static FrozenPolicyResolution Policy(string digest)
        {
            var terms = new PolicyTerms("schema-1", ImmutableArray.Create(new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null)), null, null, null);
            return new FrozenPolicyResolution(FrozenPolicyKind.Resolved, digest, terms, InvalidSettingsReason.None);
        }

        // [Constraint] the baseline request; each optional argument replaces exactly one input.
        internal static ActivateRequest Request(WriterGrant grant, string invocationId, MonotonicCut cut, LifecycleSettings settings = null, FrozenPolicyResolution policy = null, ExternalReferences references = null, DeadlineCoordinates deadline = null, ObservationTime observed = null)
        {
            return new ActivateRequest(grant, invocationId, references ?? new ExternalReferences("run-1", "test-1", "attempt-1"), settings ?? new LifecycleSettings(TimeSpan.FromMinutes(20), false, 4, false),
                policy ?? Policy("settings-digest-1"), deadline ?? new DeadlineCoordinates(1000, "boot-a", TimeSpan.FromMinutes(20)), observed ?? Time(1000), cut);
        }

        // [Constraint] the activation the record would hold for a request: built from the request's own inputs, its
        //   epoch and the given digest.
        internal static ActivationSnapshot Frozen(ActivateRequest request, ExecutionBinding binding, string meaningDigest, long liveEpoch)
        {
            return new ActivationSnapshot(binding, request.InvocationId, request.ExternalReferences, request.Settings, request.Policy, request.Deadline, request.Observed, 1, meaningDigest, liveEpoch);
        }
    }
}
