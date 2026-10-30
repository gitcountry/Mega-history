//◆ A scripted qualification for the box cases: echoes the request's binding and rule as qualified unless told to
//◆  refuse or fail, records what it was asked, and can move the controlled clock as it returns.
using System;
using System.Threading;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory
{
    //◆ not Qualifies_EvidenceBytes: it decodes nothing and cannot prove the real qualifier
    //◆  (Assertion.Pair___Qualifies_EvidenceBytes does). Echo answers Qualified with the request's kind, binding and
    //◆  RuleId; Answer and Refusal override it;
    //◆  RuleIdOverride and LengthDelta forge a qualified answer that disagrees with the request.
    internal sealed class ScriptedQualification : IRepresentationQualification
    {
        private int _calls;

        internal QualificationStatus Answer { get; set; } = QualificationStatus.Qualified;
        internal QualificationRefusal Refusal { get; set; } = QualificationRefusal.None;
        internal string RuleIdOverride { get; set; }
        internal long LengthDelta { get; set; }
        internal int Calls { get { return Volatile.Read(ref _calls); } }
        internal QualificationRequest Last { get; private set; }
        internal Action AfterQualify { get; set; }

        public QualificationResult QualifyRepresentation(QualificationRequest request, CancellationToken cancellation)
        {
            Interlocked.Increment(ref _calls);
            Last = request;
            QualificationResult result;
            if (Answer == QualificationStatus.Qualified)
            {
                var qualified = new QualifiedRepresentation(request.Kind, request.Binding.Length + LengthDelta, request.Binding.Sha256, 960, 600, RuleIdOverride ?? request.RuleId);
                result = new QualificationResult(QualificationStatus.Qualified, qualified, QualificationRefusal.None);
            }
            else result = new QualificationResult(Answer, null, Refusal);
            Action after = AfterQualify;
            if (after != null) after();
            return result;
        }
    }
}
