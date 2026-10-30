// ◆ Full retained binding and frozen-policy graph accounting and equality for the one recent policy memo.
using System;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] conservative local Framework graph charges include each object, reference array and UTF-16 string,
    //   even when inputs share references. They are not encoded lengths or a measured universal managed-heap bound.
    internal static class FrozenPolicyMemory
    {
        internal static long Charge(ExecutionBinding binding, FrozenPolicyResolution policy)
        {
            if (binding == null || policy == null) return 0;
            long bytes = 48 + Text(binding.ExecutionId) + Text(binding.ActivationId);
            if (binding.Root != null) bytes += 32 + Text(binding.Root.Identity);
            bytes += 64 + Text(policy.Digest);
            PolicyTerms terms = policy.Terms;
            if (terms == null) return bytes;
            bytes += 64 + Text(terms.SchemaVersion);
            if (!terms.Obligations.IsDefault)
            {
                bytes += 32 + 8L * terms.Obligations.Length;
                for (int i = 0; i < terms.Obligations.Length; i++) if (terms.Obligations[i] != null) bytes += 48;
            }
            if (terms.Capture != null) bytes += 160;
            if (terms.Video != null) bytes += 80;
            if (terms.Admission != null) bytes += 64 + Text(terms.Admission.ExclusionScope);
            return bytes;
        }

        private static long Text(string value) { return value == null ? 0 : 32 + 2L * value.Length; }

        internal static bool Same(FrozenPolicyResolution a, FrozenPolicyResolution b)
        {
            if (a == null || b == null) return a == null && b == null;
            return a.Kind == b.Kind && a.InvalidReason == b.InvalidReason &&
                string.Equals(a.Digest, b.Digest, StringComparison.Ordinal) && SameTerms(a.Terms, b.Terms);
        }

        private static bool SameTerms(PolicyTerms a, PolicyTerms b)
        {
            if (a == null || b == null) return a == null && b == null;
            if (!string.Equals(a.SchemaVersion, b.SchemaVersion, StringComparison.Ordinal) ||
                a.Obligations.IsDefault != b.Obligations.IsDefault) return false;
            if (!a.Obligations.IsDefault)
            {
                if (a.Obligations.Length != b.Obligations.Length) return false;
                for (int i = 0; i < a.Obligations.Length; i++)
                {
                    EvidenceObligation x = a.Obligations[i], y = b.Obligations[i];
                    if (x == null || y == null) { if (x != null || y != null) return false; }
                    else if (x.Source != y.Source || x.Requirement != y.Requirement || x.TriggerClass != y.TriggerClass) return false;
                }
            }
            return SameCapture(a.Capture, b.Capture) && SameVideo(a.Video, b.Video) && SameAdmission(a.Admission, b.Admission);
        }

        private static bool SameCapture(CaptureTerms a, CaptureTerms b)
        {
            if (a == null || b == null) return a == null && b == null;
            return a.FrameCadence == b.FrameCadence && a.FrameWidth == b.FrameWidth && a.FrameHeight == b.FrameHeight &&
                a.JpegQuality == b.JpegQuality && a.MaxJpegBytes == b.MaxJpegBytes && a.LeadIn == b.LeadIn &&
                a.ActiveProtectionMaximum == b.ActiveProtectionMaximum && a.MaxFramesPerWindow == b.MaxFramesPerWindow &&
                a.MaxWindows == b.MaxWindows && a.MaxExecutionFrames == b.MaxExecutionFrames &&
                a.EvidenceByteBound == b.EvidenceByteBound && a.RequiredReserveBytes == b.RequiredReserveBytes &&
                a.SampleCadence == b.SampleCadence && a.MaxOwedRecords == b.MaxOwedRecords;
        }

        private static bool SameVideo(VideoSpecification a, VideoSpecification b)
        {
            if (a == null || b == null) return a == null && b == null;
            return a.Width == b.Width && a.Height == b.Height && a.FramesPerSecond == b.FramesPerSecond &&
                a.TargetBitsPerSecond == b.TargetBitsPerSecond && a.MaxVideoBytes == b.MaxVideoBytes &&
                a.QueueFrames == b.QueueFrames && a.QueueBytes == b.QueueBytes && a.MaxVideoJobs == b.MaxVideoJobs;
        }

        private static bool SameAdmission(AdmissionTerms a, AdmissionTerms b)
        {
            if (a == null || b == null) return a == null && b == null;
            return a.StartBelowCpuPercent == b.StartBelowCpuPercent && a.PauseAtCpuPercent == b.PauseAtCpuPercent &&
                string.Equals(a.ExclusionScope, b.ExclusionScope, StringComparison.Ordinal) && a.WorkerIdleBound == b.WorkerIdleBound;
        }
    }
}
