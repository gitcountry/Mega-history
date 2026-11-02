//◆ Construct pure JPEG framing and native representation qualification.
//◆ Best-known arts: interface segregation; explicit composition.
//◇ Minimal sufficiency: capture gets pure framing without constructing native decoders.
using System;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes
{
    public sealed class EvidenceBytesOptions
    {
        public EvidenceBytesOptions(string allowedCandidateRoot, TimeProvider time) { AllowedCandidateRoot = allowedCandidateRoot; Time = time; }
        public string AllowedCandidateRoot { get; }
        public TimeProvider Time { get; }
    }

    //◆ qualification for its callers, and the retirement of its native tail for the process root that
    //◆  composed the box only.
    public sealed class EvidenceBytesOffer
    {
        public EvidenceBytesOffer(IRepresentationQualification qualification, IQualificationRetirement retirement) { Qualification = qualification; Retirement = retirement; }
        public IRepresentationQualification Qualification { get; }
        public IQualificationRetirement Retirement { get; }
    }

    public static class EvidenceBytesBox
    {
        public static IJpegFramingRules CreateJpegRules()
        {
            return Checks_JpegFraming.UnitFactory.Create();
        }
        public static EvidenceBytesOffer Create(EvidenceBytesOptions options, IJpegFramingRules jpeg)
        {
            IRepresentationQualification qualification;
            IQualificationRetirement retirement;
            Checks_ExactRepresentation.UnitFactory.Create(options.AllowedCandidateRoot, jpeg, options.Time,
                out qualification, out retirement);
            return new EvidenceBytesOffer(qualification, retirement);
        }
    }
}
