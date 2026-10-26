// ◆ The identities and missing-footage gaps one window submission derives: its exact job id and JobWindow.Missing's
//   CaptureMissing gaps.
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence
{
    // [Constraint] pure functions of their inputs, so every retry of one window sends the same job id and gaps. The
    //   job id spells the execution id with ASCII letters lowered; JobWindow.Missing ids spell it exactly as the
    //   FrameProducer's ProducerRef does, the convention the inventory checks.
    internal static class WindowJobRecords
    {
        // [Constraint] the window's job: ValueDigest.Of([execution id, "job", triggerId, WindowId]); one decided window
        //   has one job.
        internal static string JobId(string executionId, string triggerId, string windowId)
        {
            return ValueDigest.Of(ImmutableArray.Create(Lower(executionId), "job", triggerId, windowId));
        }

        // [Constraint] JobWindow.Missing: one CaptureMissing gap per frozen read extent in its order, GapId =
        //   ValueDigest.Of([the producer's execution id as spelled, "window-missing", WindowId, ordinal]) with ordinal
        //   1 for the first as invariant base-10 text, From/To the extent's unchanged, of `video` and its frozen
        //   requirement. Stage and Diagnostics add no count, cause or meaning.
        internal static ImmutableArray<EvidenceGap> Missing(string executionId, string windowId, ImmutableArray<FrameWindow> extents, EvidenceObligation video)
        {
            if (extents.IsDefault) return ImmutableArray<EvidenceGap>.Empty;
            EvidenceGap[] gaps = new EvidenceGap[extents.Length];
            for (int i = 0; i < gaps.Length; i++)
            {
                string ordinal = (i + 1).ToString(CultureInfo.InvariantCulture);
                string id = ValueDigest.Of(ImmutableArray.Create(executionId, "window-missing", windowId, ordinal));
                gaps[i] = new EvidenceGap(id, video, video.Requirement, GapKind.CaptureMissing, "WindowMissing", extents[i].From, extents[i].To, "");
            }
            return ImmutableArray.Create(gaps);
        }

        private static string Lower(string executionId)
        {
            if (executionId == null) return null;
            char[] folded = new char[executionId.Length];
            for (int i = 0; i < folded.Length; i++)
            {
                char c = executionId[i];
                folded[i] = c >= 'A' && c <= 'Z' ? (char)(c + ('a' - 'A')) : c;
            }
            return new string(folded);
        }
    }
}
