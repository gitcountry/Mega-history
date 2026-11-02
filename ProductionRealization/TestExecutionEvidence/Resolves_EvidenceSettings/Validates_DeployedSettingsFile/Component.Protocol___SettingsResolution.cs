//◆ Resolves a deployed snapshot into frozen evidence terms or typed failure.
//◆ Best-known arts: snapshot validation; explicit failure results.
//◇ Minimal sufficiency: one read and one grammar; no partial or cached policy.
using System;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile
{
    internal sealed class SettingsResolution : IPolicyResolutionRead
    {
        private readonly ISettingsFile _file;
        private readonly TimeProvider _time;

        internal SettingsResolution(ISettingsFile file, TimeProvider time)
        {
            _file = file;
            _time = time;
        }

        //◆ Resolve one snapshot under the offered policy contract; final expiry precedes withdrawal.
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
