//◆ Scope:        Derive recovery's stable names: one worker process, one media attempt, artifacts and inputs.
//◆ Best-known arts: deterministic domain-separated identity; functional core; content-addressed convergence.
//◇ Minimal sufficiency: bounded pure derivations over values the caller already holds; no catalog or registry.
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    //◆ Scope:
    //◆   Owns:       Pure, domain-tagged derivations of recovery identities and source digests.
    //◆   Excludes:   Reading a clock, a file or a record.
    internal static class MediaIdentity
    {
        //◆ Invariant:    An exact retry by the same worker and binding reproduces the attempt key. A different process
        //◆               cannot inherit a dead worker's key or native attempt.
        internal static string Attempt(ExecutionBinding binding, VideoJob job, ProcessRef worker)
        {
            if (binding == null || job == null || string.IsNullOrEmpty(job.JobId) || worker == null) return null;
            if (string.IsNullOrEmpty(binding.ExecutionId) || string.IsNullOrEmpty(binding.ActivationId))
                return null;
            return "attempt-" + ValueDigest.Of(ImmutableArray.Create(new[]
            {
                "mega-media-attempt-v1",
                binding.ExecutionId,
                binding.ActivationId,
                job.JobId,
                worker.Pid.ToString(CultureInfo.InvariantCulture),
                worker.StartTime.UtcTicks.ToString(CultureInfo.InvariantCulture)
            }));
        }

        internal static string WorkerIdentity(ExecutionBinding binding, ProcessRef worker)
        {
            if (binding == null || worker == null) return null;
            if (string.IsNullOrEmpty(binding.ExecutionId) || string.IsNullOrEmpty(binding.ActivationId))
                return null;
            return "worker-" + ValueDigest.Of(ImmutableArray.Create(new[]
            {
                "mega-media-worker-identity-v1",
                binding.ExecutionId,
                binding.ActivationId,
                worker.Pid.ToString(CultureInfo.InvariantCulture),
                worker.StartTime.UtcTicks.ToString(CultureInfo.InvariantCulture)
            }));
        }

        //◆ Invariant:    Video artifact identity binds the execution, job, attempt and accepted output digest for an
        //◆               exact retry.
        internal static string VideoArtifact(ExecutionBinding binding, VideoJob job, string attemptId,
            ContentBinding content)
        {
            if (binding == null || job == null || string.IsNullOrEmpty(attemptId) || content == null
                || string.IsNullOrEmpty(content.Sha256))
                return null;
            return "artifact-" + ValueDigest.Of(ImmutableArray.Create(new[]
            {
                "mega-media-video-artifact-v1",
                binding.ExecutionId,
                job.JobId,
                attemptId,
                content.Sha256
            }));
        }

        internal static string StillArtifact(ExecutionBinding binding, FrameReference frame)
        {
            if (binding == null || frame == null || string.IsNullOrEmpty(frame.Identity) || frame.Content == null
                || string.IsNullOrEmpty(frame.Content.Sha256))
                return null;
            return "artifact-" + ValueDigest.Of(ImmutableArray.Create(new[]
            {
                "mega-media-still-artifact-v1",
                binding.ExecutionId,
                frame.Identity,
                frame.Content.Sha256
            }));
        }

        //◆ Invariant:    The source digest binds ordered producer frame identities and digests. An unbound input gives
        //◆               no digest; an established empty set has a digest.
        internal static string SourceInputs(ImmutableArray<WindowFact> selected)
        {
            if (selected.IsDefault) return null;
            int frames = 0;
            for (int i = 0; i < selected.Length; i++)
            {
                if (selected[i] == null || selected[i].Frames.IsDefault) return null;
                frames += selected[i].Frames.Length;
            }
            var parts = new string[1 + (2 * frames)];
            parts[0] = InputsTag;
            int at = 1;
            for (int i = 0; i < selected.Length; i++)
            {
                for (int f = 0; f < selected[i].Frames.Length; f++)
                {
                    FrameReference frame = selected[i].Frames[f];
                    if (!Bound(frame)) return null;
                    parts[at] = frame.Identity;
                    parts[at + 1] = frame.Content.Sha256;
                    at += 2;
                }
            }
            return ValueDigest.Of(ImmutableArray.Create(parts));
        }

        //◆ Invariant:    Use the same framed source digest for a single still input as for a one-frame set.
        internal static string SourceInputs(FrameReference frame)
        {
            return Bound(frame)
                ? ValueDigest.Of(ImmutableArray.Create(new[]
                    { InputsTag, frame.Identity, frame.Content.Sha256 }))
                : null;
        }

        private static bool Bound(FrameReference frame)
        {
            return frame != null && !string.IsNullOrEmpty(frame.Identity) && frame.Content != null
                && !string.IsNullOrEmpty(frame.Content.Sha256);
        }

        private const string InputsTag = "mega-media-source-inputs-v1";
    }
}
