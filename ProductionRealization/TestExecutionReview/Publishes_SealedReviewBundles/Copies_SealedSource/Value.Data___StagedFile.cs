// ◆ One file to publish: its bundle-relative path, its bytes and what they must be.
using System.Collections.Immutable;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    // [Constraint] ExpectedLength and ExpectedSha256 (lowercase hex) come from the sealed binding or the encoded file,
    //   never from the bytes being staged, so the store's verification can catch bytes that are not the sealed ones.
    internal sealed class StagedFile
    {
        internal StagedFile(string relativePath, ImmutableArray<byte> bytes, long expectedLength, string expectedSha256) { RelativePath = relativePath; Bytes = bytes; ExpectedLength = expectedLength; ExpectedSha256 = expectedSha256; }
        internal string RelativePath { get; }
        internal ImmutableArray<byte> Bytes { get; }
        internal long ExpectedLength { get; }
        internal string ExpectedSha256 { get; }
    }
}
