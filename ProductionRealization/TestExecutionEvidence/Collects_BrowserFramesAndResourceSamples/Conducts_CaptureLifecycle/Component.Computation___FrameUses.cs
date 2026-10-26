// ◆ Which frozen frame uses apply: whether media is requested, a line's pre-outcome protection priority, the
//   FailureVideo obligation of a class, a verification line's still obligation and the series' requirement.
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    // [Constraint] pure functions of the frozen terms; no obligation is invented and no class's requirement upgrades
    //   another's.
    internal static class FrameUses
    {
        // [Constraint] media is requested exactly when the terms hold a FailureVideo or VerificationStills obligation.
        internal static bool Media(PolicyTerms terms)
        {
            if (terms == null || terms.Obligations.IsDefault) return false;
            foreach (EvidenceObligation o in terms.Obligations)
            {
                if (o != null && (o.Source == EvidenceSourceKind.FailureVideo || o.Source == EvidenceSourceKind.VerificationStills)) return true;
            }
            return false;
        }

        // [Constraint] footage is requested exactly when the terms hold a FailureVideo obligation (of any class).
        internal static bool Footage(PolicyTerms terms)
        {
            if (terms == null || terms.Obligations.IsDefault) return false;
            foreach (EvidenceObligation o in terms.Obligations)
            {
                if (o != null && o.Source == EvidenceSourceKind.FailureVideo) return true;
            }
            return false;
        }

        // [Constraint] the strongest requirement among the uses that can still apply before the outcome is known: any
        //   class's FailureVideo, and for a verification line any VerificationStills; null when none applies (no
        //   protection).
        internal static EvidenceRequirement? Priority(PolicyTerms terms, bool verification)
        {
            if (terms == null || terms.Obligations.IsDefault) return null;
            EvidenceRequirement? strongest = null;
            foreach (EvidenceObligation o in terms.Obligations)
            {
                if (o == null) continue;
                bool applies = o.Source == EvidenceSourceKind.FailureVideo || (verification && o.Source == EvidenceSourceKind.VerificationStills);
                if (!applies) continue;
                if (o.Requirement == EvidenceRequirement.Required) return EvidenceRequirement.Required;
                strongest = EvidenceRequirement.Optional;
            }
            return strongest;
        }

        // [Constraint] the frozen class-scoped FailureVideo obligation of `triggerClass`; null when the terms request
        //   no footage for it.
        internal static EvidenceObligation Video(PolicyTerms terms, TriggerClass? triggerClass)
        {
            if (terms == null || terms.Obligations.IsDefault || !triggerClass.HasValue) return null;
            foreach (EvidenceObligation o in terms.Obligations)
            {
                if (o != null && o.Source == EvidenceSourceKind.FailureVideo && o.TriggerClass.HasValue && o.TriggerClass.Value == triggerClass.Value) return o;
            }
            return null;
        }

        // [Constraint] a verification line's still at EndSucceeded or EndFailed: on EndFailed the obligation of its
        //   class when the terms scope one, otherwise the per-run obligation; on EndSucceeded the per-run obligation
        //   only. Null for any other line or phase, or when the terms hold none.
        internal static EvidenceObligation Still(PolicyTerms terms, bool verification, BoundaryPhase phase, TriggerClass? triggerClass)
        {
            if (terms == null || terms.Obligations.IsDefault || !verification) return null;
            if (phase != BoundaryPhase.EndSucceeded && phase != BoundaryPhase.EndFailed) return null;
            EvidenceObligation perRun = null;
            foreach (EvidenceObligation o in terms.Obligations)
            {
                if (o == null || o.Source != EvidenceSourceKind.VerificationStills) continue;
                if (!o.TriggerClass.HasValue)
                {
                    if (perRun == null) perRun = o;
                    continue;
                }
                if (phase == BoundaryPhase.EndFailed && triggerClass.HasValue && o.TriggerClass.Value == triggerClass.Value) return o;
            }
            return perRun;
        }

        // [Constraint] the requirement of the frozen per-run resource-series obligation; Required when the terms carry
        //   none (O75 makes the series Required for every run).
        internal static EvidenceRequirement Samples(PolicyTerms terms)
        {
            if (terms == null || terms.Obligations.IsDefault) return EvidenceRequirement.Required;
            foreach (EvidenceObligation o in terms.Obligations)
            {
                if (o != null && o.Source == EvidenceSourceKind.ResourceSeries && !o.TriggerClass.HasValue) return o.Requirement;
            }
            return EvidenceRequirement.Required;
        }
    }
}
