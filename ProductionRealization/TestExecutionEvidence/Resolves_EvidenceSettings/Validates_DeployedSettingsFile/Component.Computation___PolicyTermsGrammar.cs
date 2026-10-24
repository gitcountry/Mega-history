// ◆ Validates exact bytes into complete finite terms or a typed failure; no defaults.
using System;

namespace Mega.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile
{
    internal static class PolicyTermsGrammar
    {
        // [Constraint] trigger classes are read only from the fixed TriggerClass vocabulary; an unknown name is
        //   Invalid(Malformed), never ignored. A FailureVideo obligation for EvidenceDegradation is refused as
        //   Invalid(Malformed): a disclosed limit of the current footage contract, which is anchored to authored
        //   operations, not a product rule. A ResourceSeries obligation that is Optional or class-scoped is
        //   Invalid(Malformed) (O75: the series is Required for every run, so terms cannot opt out). A BrowserFrames
        //   obligation is Invalid(Malformed): frames are buffered only for windows and stills, so raw full-run frames
        //   are a disclosed unsupported configuration, never silently accepted. An absent sample cadence is O75's
        //   stated once a second; no other value is defaulted.
        internal static PolicyResolutionResult Validate(SettingsSnapshot snapshot, PolicyResolutionRequest request) { throw new NotImplementedException(); }
    }
}
