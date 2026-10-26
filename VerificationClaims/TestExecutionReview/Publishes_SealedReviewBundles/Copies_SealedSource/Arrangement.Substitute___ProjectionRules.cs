// ◆ Scripted IProjectionRules: answers the case's foundation and records each manifest it was given; an unscripted
//   derivation throws.
using System;
using System.Collections.Generic;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed class ScriptedProjectionRules : IProjectionRules
    {
        internal readonly List<SourceManifest> Derived = new List<SourceManifest>();
        internal Func<SourceManifest, ReviewFoundation> OnDerive;

        public ReviewFoundation Derive(SourceManifest source)
        {
            Derived.Add(source);
            if (OnDerive == null) throw new InvalidOperationException("Derive was not arranged.");
            return OnDerive(source);
        }
    }
}
