//◆ Derive recovery's stable names: one worker process, one media attempt, its artifacts and their inputs.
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
    //◆ Why this exists here: recovery must name the worker process it is, an attempt, an artifact and the
    //◆  inputs an artifact was built from, and each name must be a pure function of facts it already holds so
    //◆  an exact retry reproduces it and the record converges instead of conflicting. No existing owner
    //◆  derives any of them: ExecutionIdentity
    //◆  binds an invocation only, and the record's own identity grammar keys rows it is given rather than
    //◆  authoring their ids. Integral text also has no place in the calling Protocol.
    //◆ Every value is domain-separated by its own leading tag, so one derivation's digest can never be read as
    //◆  another's, and nothing here reads a clock, a file or a record.
    internal static class MediaIdentity
    {
        //◆ One attempt of one job by ONE worker process. The worker's exact pid and start time are part of it, so
        //◆  a new worker never inherits a dead worker's attempt key and never resumes its native work by name;
        //◆  the same worker asking again for the same job reproduces this exact key, which is what lets the
        //◆  encoder resume that one attempt on its own retained inputs and scratch.
        //◆ Null only when an input this identity is made of is missing: an unestablished worker identity names no
        //◆  attempt, and no substitute worker is invented for it.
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

        //◆ ONE worker process within one activation, by its exact pid and birth and no job or attempt: the same
        //◆  worker derives this one key for every job it handles, and no other worker can reproduce it.
        //◆ Null when an input it is made of is missing: an unestablished worker identity names nothing.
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

        //◆ The artifact id of exactly these bytes for this job and attempt. It is content-addressed, so recording
        //◆  the same accepted output twice converges on one row, and a different attempt's different bytes can
        //◆  never land under an id another attempt's bytes already hold.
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

        //◆ The artifact id of one qualified still: the exact frame it is, by its own identity and its producer's
        //◆  own digest. A still belongs to no video job, so none is named here.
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

        //◆ The digest of the EXACT producer inputs one media artifact was built from: the selected windows' own
        //◆  promised frames, each by its identity and its producer's digest, in the order those windows name them.
        //◆ It binds the inputs, not the profile: two jobs of the same profile over different frames differ here,
        //◆  and the same frames in the same order reproduce it.
        //◆ Null where an input's own binding is unestablished, so a partial input set never digests as a whole
        //◆  one. An established empty frame set has its own digest and is not null.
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

        //◆ The same derivation over the one producer input a still artifact was built from: the same tag, the
        //◆  same identity-then-digest framing, and the same null for an unbound input. It is that derivation at
        //◆  one input, not a fifth name, so a still's source digest and a job's are read in one space and
        //◆  neither is an unframed concatenation.
        internal static string SourceInputs(FrameReference frame)
        {
            return Bound(frame)
                ? ValueDigest.Of(ImmutableArray.Create(new[]
                    { InputsTag, frame.Identity, frame.Content.Sha256 }))
                : null;
        }

        //◆ Whether one producer input actually carries the identity and digest a source digest is made of.
        private static bool Bound(FrameReference frame)
        {
            return frame != null && !string.IsNullOrEmpty(frame.Identity) && frame.Content != null
                && !string.IsNullOrEmpty(frame.Content.Sha256);
        }

        private const string InputsTag = "mega-media-source-inputs-v1";
    }
}
