// ◆ Request and closed answer of the one resolution.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Resolves_EvidenceSettings
{
    public sealed class PolicyResolutionRequest
    {
        public PolicyResolutionRequest(string requiredSchema, ImmutableArray<string> runtimeCapabilities, MonotonicCut cut) { RequiredSchema = requiredSchema; RuntimeCapabilities = runtimeCapabilities; Cut = cut; }
        public string RequiredSchema { get; }
        public ImmutableArray<string> RuntimeCapabilities { get; }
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
