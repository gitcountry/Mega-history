// ◆ Recording IProjectionRules: every derivation is recorded and refused, so construction cases see any call.
using System;
using System.Collections.Generic;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed class RecordingProjectionRules : IProjectionRules
    {
        internal readonly List<SourceManifest> Derived = new List<SourceManifest>();

        public ReviewFoundation Derive(SourceManifest source)
        {
            Derived.Add(source);
            throw new InvalidOperationException("Derive was not arranged.");
        }
    }
}
