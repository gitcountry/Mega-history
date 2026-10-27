// ◆ Request and closed answer of the one resolution.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Resolves_EvidenceSettings
{
    // [Constraint] the typed-terms schema identities. A deployed file whose validated terms name another schema than
    //   the request's RequiredSchema is Incompatible. The file's first line names the text representation; this names
    //   the typed terms version. Each id keeps its meaning: changed terms get a new id.
    public sealed class EvidenceSettingsSchema
    {
        private EvidenceSettingsSchema() { }
        public const string Current = "mega-evidence-terms/v1";
    }

    public sealed class PolicyResolutionRequest
    {
        public PolicyResolutionRequest(string requiredSchema, MonotonicCut cut) { RequiredSchema = requiredSchema; Cut = cut; }
        // [Constraint] the schema the caller can apply, normally EvidenceSettingsSchema.Current; null or empty is a
        //   caller defect, refused before any read.
        public string RequiredSchema { get; }
        public MonotonicCut Cut { get; }
    }

    public enum PolicyResolutionStatus { Resolved, NoConfiguredCoverage, Invalid, Incompatible, Unavailable, Expired, Cancelled }
    public enum InvalidSettingsReason { None, Malformed, OldFormat }

    public sealed class PolicyResolutionResult
    {
        public PolicyResolutionResult(PolicyResolutionStatus status, string digest, PolicyTerms terms, InvalidSettingsReason invalidReason)
        { Status = status; Digest = digest; Terms = terms; InvalidReason = invalidReason; }
        public PolicyResolutionStatus Status { get; }
        public string Digest { get; }
        public PolicyTerms Terms { get; }
        public InvalidSettingsReason InvalidReason { get; }
    }
}
