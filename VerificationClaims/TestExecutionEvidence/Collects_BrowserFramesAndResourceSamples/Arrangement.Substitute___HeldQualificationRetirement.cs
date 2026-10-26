// ◆ The Pair teardown cases' qualification retirement: it answers the case's chosen unjoined status (Owed or Expired)
//   until released, then delegates to the real inert qualifier's own retirement and records whether it Retired.
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples
{
    internal sealed class HeldQualificationRetirement : IQualificationRetirement
    {
        private readonly IQualificationRetirement _actual;
        private readonly QualificationRetirement _answer;
        internal bool Release;
        internal int Calls;
        internal bool ActuallyRetired;

        internal HeldQualificationRetirement(IQualificationRetirement actual, QualificationRetirement answer)
        {
            _actual = actual;
            _answer = answer;
        }

        public QualificationRetirement Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            Calls++;
            if (!Release) return _answer;
            QualificationRetirement result = _actual.Retire(cut, cancellation);
            ActuallyRetired = result == QualificationRetirement.Retired;
            return result;
        }
    }
}
