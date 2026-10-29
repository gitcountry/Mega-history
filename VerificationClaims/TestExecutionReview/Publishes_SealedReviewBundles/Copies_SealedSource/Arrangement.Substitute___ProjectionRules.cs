// ◆ Case-supplied descriptor and ordering answers; no whole-source derivation or alternate projection body.
using System;
using System.Collections.Immutable;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation;
namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed class ScriptedProjectionRules : IProjectionRules
    {
        internal Func<SourceManifest, ExecutionSpine> OnSpine;
        internal Func<ImmutableArray<TimelineOrderKey>, ImmutableArray<int>> OnOrder;
        internal Func<TimelineOrderKey, TimelineOrderKey, int> OnCompare;
        internal Func<TerminalSnapshot, ContentKind> OnContent;
        internal Func<FrozenPolicyResolution, string> OnPolicy;
        internal Func<EvidenceGap, string> OnGap;
        internal int Calls;
        public ExecutionSpine ProjectSpine(SourceManifest source) { Calls++; return OnSpine(source); }
        public ImmutableArray<int> OrderRun(ImmutableArray<TimelineOrderKey> keys, int maxItems)
        { Calls++; if (keys.IsDefault || keys.Length > maxItems) throw new ArgumentException("The scripted run exceeded admission."); return OnOrder(keys); }
        public int CompareTimelineOrder(TimelineOrderKey first, TimelineOrderKey second) { Calls++; return OnCompare(first, second); }
        public ContentKind SelectContent(TerminalSnapshot terminal) { Calls++; return OnContent(terminal); }
        public string PolicyLimit(FrozenPolicyResolution policy) { Calls++; return OnPolicy(policy); }
        public string GapLimit(EvidenceGap gap) { Calls++; return OnGap(gap); }
    }
}
