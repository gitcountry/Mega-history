// ◆ Box Qualifies_EvidenceBytes. Owns fail-closed qualification of exact candidate evidence bytes against their binding
//   and the admitted representation. Hides byte reading, platform decoding and the MP4 and UTF-8 grammars. Changes for
//   admitted formats. Does not accept evidence. Construction is inert.
using System;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes
{
    public sealed class EvidenceBytesOptions
    {
        public EvidenceBytesOptions(string allowedCandidateRoot, TimeProvider time) { AllowedCandidateRoot = allowedCandidateRoot; Time = time; }
        public string AllowedCandidateRoot { get; }
        public TimeProvider Time { get; }
    }

    // [Constraint] qualification for its callers, and the retirement of its native tail for the process root that
    //   composed the box only.
    public sealed class EvidenceBytesOffer
    {
        public EvidenceBytesOffer(IRepresentationQualification qualification, IQualificationRetirement retirement) { Qualification = qualification; Retirement = retirement; }
        public IRepresentationQualification Qualification { get; }
        public IQualificationRetirement Retirement { get; }
    }

    public static class EvidenceBytesBox
    {
        public static EvidenceBytesOffer Create(EvidenceBytesOptions options)
        {
            IRepresentationQualification qualification;
            IQualificationRetirement retirement;
            Checks_ExactRepresentation.UnitFactory.Create(options.AllowedCandidateRoot, options.Time, out qualification, out retirement);
            return new EvidenceBytesOffer(qualification, retirement);
        }
    }
}
