//◆ Reads one whole snapshot of the settings file and applies the terms policy.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile
{
    //◆ Protocol: ResolvePolicy, in order:
    //◆  0 a null request or a null or empty RequiredSchema is refused as a caller defect before any read;
    //◆  1 one whole read of the file under the request's original cut and token;
    //◆  2 classification of that one snapshot: Absent is NoConfiguredCoverage (no file deployed); TornReplacement or
    //◆    Unavailable is Unavailable; Expired is Expired; Read goes to PolicyTermsGrammar.Validate with exactly
    //◆    those bytes;
    //◆  3 the answer is decided elapsed first after the read returned: a lapsed cut is Expired, else a withdrawn
    //◆    caller is Cancelled, else the classification. Only a Resolved answer carries terms, and only an answer
    //◆    from read bytes carries their digest; no answer is ever partial terms or a default, except the grammar's
    //◆    omitted sample cadence.
    internal sealed class SettingsResolution : IPolicyResolutionRead
    {
        private readonly ISettingsFile _file;
        private readonly TimeProvider _time;

        internal SettingsResolution(ISettingsFile file, TimeProvider time)
        {
            _file = file;
            _time = time;
        }

        public PolicyResolutionResult ResolvePolicy(PolicyResolutionRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (string.IsNullOrEmpty(request.RequiredSchema)) throw new ArgumentException("a required schema must be supplied", nameof(request));
            MonotonicCut cut = request.Cut;
            SettingsSnapshot snapshot = _file.Read(cut, cancellation);
            PolicyResolutionResult classified = Classify(snapshot, request);
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return Without(PolicyResolutionStatus.Expired, InvalidSettingsReason.None);
            if (end == CutEnd.Withdrawn) return Without(PolicyResolutionStatus.Cancelled, InvalidSettingsReason.None);
            return classified;
        }

        private static PolicyResolutionResult Classify(SettingsSnapshot snapshot, PolicyResolutionRequest request)
        {
            if (snapshot == null) return Without(PolicyResolutionStatus.Unavailable, InvalidSettingsReason.None);
            switch (snapshot.Status)
            {
                case SettingsReadStatus.Read:
                    if (snapshot.Bytes == null) return Without(PolicyResolutionStatus.Unavailable, InvalidSettingsReason.None);
                    return PolicyTermsGrammar.Validate(snapshot, request);
                case SettingsReadStatus.Absent:
                    return Without(PolicyResolutionStatus.NoConfiguredCoverage, InvalidSettingsReason.None);
                case SettingsReadStatus.Expired:
                    return Without(PolicyResolutionStatus.Expired, InvalidSettingsReason.None);
                default:
                    return Without(PolicyResolutionStatus.Unavailable, InvalidSettingsReason.None);
            }
        }

        private static PolicyResolutionResult Without(PolicyResolutionStatus status, InvalidSettingsReason reason)
        {
            return new PolicyResolutionResult(status, null, null, reason);
        }
    }
}
