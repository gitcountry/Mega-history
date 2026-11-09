//◆ Scope:        Checks which literal platform failure statuses identify defective bytes.
//◆ Best-known arts: decision-table tests against declared outcomes.
//◇ Minimal sufficiency: no platform decoder or generalized error taxonomy.
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    public sealed class DecoderFailureUnitTest
    {
        //◇ Assumption:
        //◇   Source:     GdiPlusTypes.h.
        //◇   Fact:       The literal status values below are the GDI+ values declared in that header.
        [Fact]
        public void OfStatus_IsUndecodable_OnlyForInvalidParameter()
        {
            Assert.Equal(ImageDecodeStatus.Undecodable, DecoderFailure.OfStatus(2));
            int[] silent = { 1, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, -1, 255 };
            foreach (int status in silent)
            {
                Assert.True(DecoderFailure.OfStatus(status) == ImageDecodeStatus.Unavailable, "status " + status + " answered " + DecoderFailure.OfStatus(status));
            }
        }

        [Fact]
        public void OfException_IsUnavailable_NeverAPermanentDefect()
        {
            Assert.Equal(ImageDecodeStatus.Unavailable, DecoderFailure.OfException());
        }
    }
}
