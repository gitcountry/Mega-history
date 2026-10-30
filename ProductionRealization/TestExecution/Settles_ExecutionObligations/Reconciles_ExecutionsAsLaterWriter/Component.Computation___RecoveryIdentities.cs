// ◆ The deterministic identities a later writer presents: its adoption scope, its Cleanup fact and each lost
//   producer's final gap.
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    internal static class RecoveryIdentities
    {
        internal const string ProducerLostStage = "producer-lost";
        internal const string ProducerLostDiagnostics = "final producer reports unavailable";

        // [Constraint] one adoption scope per cohort: the ASCII-lower execution id, the Recovery epoch and this
        //   process's cohort number for the binding, so a scope closed by Retire is never reached again by a later
        //   cohort. Only new scopes are named here; a retained scope keeps its exact id until retired.
        internal static OwnedScope AdoptionScope(string executionId, long epoch, long cohort)
        {
            return new OwnedScope(AsciiLower(executionId) + "/recovery-" + epoch.ToString(CultureInfo.InvariantCulture) + "-" + cohort.ToString(CultureInfo.InvariantCulture), OwnedScopeKind.Execution);
        }

        // [Constraint] the key of one execution binding: its exact root identity, ASCII-lower execution id and exact
        //   activation id, length delimited.
        internal static string BindingKey(ExecutionBinding binding)
        {
            return ValueDigest.Of(ImmutableArray.Create(binding.Root == null ? null : binding.Root.Identity, AsciiLower(binding.ExecutionId), binding.ActivationId));
        }

        // [Constraint] one Cleanup fact identity per Recovery epoch and effect: an equal retry names the same fact
        //   and a changed effect a new one.
        internal static string CleanupFactIdentity(long epoch, ObservedEffect effect)
        {
            return "recovered-cleanup:" + epoch.ToString(CultureInfo.InvariantCulture) + ":" + EffectName(effect);
        }

        // [Constraint] shared producer vocabulary: exact role/PID/UTC birth/kind, execution's ASCII-case identity.
        //   Finding/source time and Recovery epoch are content, never part of this neutral fact's stable identity.
        internal static string ProcessObservationIdentity(string executionId, ParticipantIdentity process, BoundaryObservationKind kind)
        {
            string name = kind == BoundaryObservationKind.ProcessIdentityObserved ? "ProcessIdentityObserved"
                : kind == BoundaryObservationKind.ProcessExitObserved ? "ProcessExitObserved" : "ProcessNotPresent";
            return ValueDigest.Of(ImmutableArray.Create(AsciiLower(executionId), "process-observation", process.Role,
                process.Pid.ToString(CultureInfo.InvariantCulture), process.StartTime.UtcTicks.ToString(CultureInfo.InvariantCulture), name));
        }

        // [Constraint] the final gap a later writer records when it retires a producer whose host can no longer report:
        //   every field derives from the ProducerRef alone (its execution id in ASCII-lower spelling, every other value
        //   exact), so a retry after a lost reply, an alias spelling and any other later writer present equal content.
        //   GapId follows the producer prefix of EvidenceGap's frame-loss convention with the kind token
        //   "producer-lost"; Optional per-run obligation of the producer's source, since the loss of its unreported
        //   state claims no missing Required item (the seal judges Required coverage from accepted items); From and To
        //   unestablished. It discloses provenance only: it never downgrades a Required fact and never satisfies the
        //   O75 baseline. Stage and Diagnostics are persisted identity vocabulary (SameGap).
        internal static EvidenceGap ProducerLost(ProducerRef producer)
        {
            string gapId = ValueDigest.Of(ImmutableArray.Create(AsciiLower(producer.ExecutionId), producer.ProducerId, SourceName(producer.Source), producer.Generation.ToString(CultureInfo.InvariantCulture), "producer-lost"));
            var obligation = new EvidenceObligation(producer.Source, EvidenceRequirement.Optional, null);
            return new EvidenceGap(gapId, obligation, EvidenceRequirement.Optional, GapKind.ProducerLost, ProducerLostStage, null, null, ProducerLostDiagnostics);
        }

        // [Constraint] ExecutionIds differing only in ASCII case name one execution: identities derived from one use
        //   its ASCII-lower spelling. Root and activation ids, scope ids already issued and stored bytes keep theirs.
        internal static string AsciiLower(string executionId)
        {
            if (executionId == null) return null;
            char[] folded = new char[executionId.Length];
            for (int i = 0; i < executionId.Length; i++)
            {
                char c = executionId[i];
                folded[i] = c >= 'A' && c <= 'Z' ? (char)(c + 32) : c;
            }
            return new string(folded);
        }

        // [Constraint] the declared enum names, spelled out (here and in EffectName): they are persisted identity
        //   text, so a later rename of a member never silently changes an identity.
        private static string SourceName(EvidenceSourceKind source)
        {
            switch (source)
            {
                case EvidenceSourceKind.BrowserFrames: return "BrowserFrames";
                case EvidenceSourceKind.BrowserDiagnostics: return "BrowserDiagnostics";
                case EvidenceSourceKind.LifecycleObservations: return "LifecycleObservations";
                case EvidenceSourceKind.ResourceSeries: return "ResourceSeries";
                case EvidenceSourceKind.VerificationStills: return "VerificationStills";
                case EvidenceSourceKind.FailureVideo: return "FailureVideo";
                default: return "Unknown";
            }
        }

        private static string EffectName(ObservedEffect effect)
        {
            switch (effect)
            {
                case ObservedEffect.Observed: return "Observed";
                case ObservedEffect.Failed: return "Failed";
                case ObservedEffect.Unknown: return "Unknown";
                default: return "None";
            }
        }
    }
}
