// ◆ Unit cases for DecoderFailure: which failed platform statuses are defects of the bytes; pure, literal statuses.
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    public sealed class DecoderFailureUnitTest
    {
        // [Constraint] the GDI+ status values (GdiPlusTypes.h) written out: only InvalidParameter (2) is a data
        //   defect; every other failure status, and an unexpected exception, says nothing about the bytes.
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
