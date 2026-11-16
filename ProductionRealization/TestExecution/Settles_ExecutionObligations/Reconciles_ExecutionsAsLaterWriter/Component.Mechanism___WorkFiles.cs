//◆ Scope: Publish verified output and a staged execution namespace same-volume, and observe deletion.
using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    internal sealed class WorkFiles : IWorkFiles
    {
        //◇ CiteReliedOnFact:
        //◇   Source:     Windows rename error codes.
        //◇   Fact:       Only these two errors establish an existing destination.
        private const int ErrorFileExists = 80;
        private const int ErrorAlreadyExists = 183;

        private const string VideoFolderName = "videos";
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep .video short and beside the published folder.
        //◇   Because:    Publication stays on the same volume; a dot namespace is excluded from dispatch discovery.
        private const string VideoScratchFolderName = ".video";
        private const string VideoSuffix = ".mp4";
        private const int MaximumNameLength = 128;
        private const int MaximumRelativeLength = 240;
        private const string AttemptFileDomain = "mega-media-attempt-file-v1";

        //◇ CiteReliedOnFact:
        //◇   Source:     Windows MAX_PATH, Microsoft file-path limits.
        //◇   Fact:       The ordinary profile allows 259 path characters or 247 for directory creation, excluding the
        //◇               terminator. No long-path opt-in is assumed. See
        //◇               https://learn.microsoft.com/en-us/windows/win32/fileio/maximum-file-path-limitation.
        private const int MaximumFullPathLength = 259;
        private const int MaximumDirectoryPathLength = 247;

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     One deterministic sibling stage per execution.
        //◇   Because:    The same writer exclusion covers it, and the dot prefix keeps it outside dispatch discovery.
        private const string StagePrefix = ".staging-";
        private const int CopyStepBytes = 64 * 1024;

        private readonly StorageRoot _root;
        private readonly TimeProvider _time;
        //◆ Invariant:    Do not reclaim a stage while an owned copy or rename is still acting.
        private int _staging;

        internal WorkFiles(StorageRoot root, TimeProvider time)
        {
            if (time == null) throw new ArgumentNullException("time");
            _root = root;
            _time = time;
        }

        //◆ Precondition:
        //◆   Requires:   The owned root may be at most 118 characters for the production scratch shape.
        //◆   By:         The runtime's startup admission of a producing deployment.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Check the composed locator and parent before submitting.
        //◇   Because:    The scratch name adds 141 characters to the root. Refuse an overlong path here before it
        //◇               becomes a misleading missing-directory result at the encoder.
        public string VideoScratch(ActivationSnapshot activation, VideoJob job, string attemptId,
            MonotonicCut cut, CancellationToken cancellation)
        {
            if (activation == null || activation.Binding == null || activation.Binding.Root == null || job == null
                || !ContainedName(activation.Binding.ExecutionId) || !ContainedName(job.JobId)
                || !ContainedName(attemptId) || _root == null || string.IsNullOrEmpty(_root.Identity))
                return null;
            if (!string.Equals(activation.Binding.Root.Identity, _root.Identity, StringComparison.OrdinalIgnoreCase))
                return null;
            string folder = Path.Combine(_root.Identity, activation.Binding.ExecutionId.ToLowerInvariant(),
                VideoScratchFolderName);
            string locator = Path.Combine(folder, AttemptFileName(job, attemptId));
            if (!Within(_root.Identity, locator)) return null;
            string full;
            try { full = Path.GetFullPath(locator); }
            catch (ArgumentException) { return null; }
            catch (NotSupportedException) { return null; }
            catch (PathTooLongException) { return null; }
            if (!Admissible(full, MaximumFullPathLength)) return null;
            if (!Admissible(Path.GetDirectoryName(full), MaximumDirectoryPathLength)) return null;
            //◇ CiteReliedOnFact:
            //◇   Source:     Directory.Exists.
            //◇   Fact:       False includes an unobservable path as well as an absent one.
            if (!Directory.Exists(_root.Identity)) return null;
            //◆ Invariant:    Recheck the original cut after creating the scratch parent before issuing a usable
            //◆               locator.
            if (End(cut, cancellation) != CutEnd.None) return null;
            try { Directory.CreateDirectory(folder); }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (NotSupportedException) { return null; }
            catch (ArgumentException) { return null; }
            if (End(cut, cancellation) != CutEnd.None) return null;
            return full;
        }

        public OutputPublicationAnswer PublishNoReplace(ActivationSnapshot activation, VideoJob job, string attemptId,
            VerifiedVideoCandidate verifiedScratch, MonotonicCut cut, CancellationToken cancellation)
        {
            if (activation == null || activation.Binding == null || activation.Binding.Root == null || job == null
                || verifiedScratch == null || verifiedScratch.Content == null
                || !ContainedName(activation.Binding.ExecutionId) || !ContainedName(job.JobId)
                || !ContainedName(attemptId) || _root == null || string.IsNullOrEmpty(_root.Identity))
                return Unpublished(OutputPublicationStanding.Refused, null,
                    "this is not a complete publication request of one execution job attempt");
            if (!string.Equals(activation.Binding.Root.Identity, _root.Identity, StringComparison.OrdinalIgnoreCase))
                return Unpublished(OutputPublicationStanding.Refused, null,
                    "the request names another storage root than the owned one");
            string folder = Path.Combine(_root.Identity, activation.Binding.ExecutionId.ToLowerInvariant(),
                VideoFolderName);
            string name = AttemptFileName(job, attemptId);
            string relative = VideoFolderName + "/" + name;
            string destination = Path.Combine(folder, name);
            if (!Within(_root.Identity, verifiedScratch.Locator))
                return Unpublished(OutputPublicationStanding.Refused, relative,
                    "the verified scratch does not lie under the owned storage root");
            //◆ Invariant:    Validate the fully qualified output path and parent before creating a directory. Refused
            //◆               leaves the scratch untouched.
            if (!Admissible(Qualified(destination), MaximumFullPathLength)
                || !Admissible(Qualified(folder), MaximumDirectoryPathLength))
                return Unpublished(OutputPublicationStanding.Refused, relative,
                    "the composed published path is longer than this platform's own path limit");
            //◆ Invariant:    Check the original cut before each submission, directory creation and file rename.
            CutEnd beforeFolder = End(cut, cancellation);
            if (beforeFolder != CutEnd.None)
                return Unpublished(Ended(beforeFolder), relative, "nothing was submitted: the cut ended first");
            try { Directory.CreateDirectory(folder); }
            catch (IOException failure)
            { return Unpublished(OutputPublicationStanding.Unknown, relative, failure.Message); }
            catch (UnauthorizedAccessException failure)
            { return Unpublished(OutputPublicationStanding.Unknown, relative, failure.Message); }
            catch (NotSupportedException failure)
            { return Unpublished(OutputPublicationStanding.Refused, relative, failure.Message); }
            catch (ArgumentException failure)
            { return Unpublished(OutputPublicationStanding.Refused, relative, failure.Message); }
            CutEnd beforeMove = End(cut, cancellation);
            if (beforeMove != CutEnd.None)
                return Unpublished(Ended(beforeMove), relative, "nothing was submitted: the cut ended first");
            try { File.Move(verifiedScratch.Locator, destination); }
            catch (FileNotFoundException failure) { return Absent(relative, destination, failure.Message); }
            catch (DirectoryNotFoundException failure) { return Absent(relative, destination, failure.Message); }
            catch (IOException competing)
            {
                int code = competing.HResult & 0xFFFF;
                if (code == ErrorFileExists || code == ErrorAlreadyExists)
                    return Unpublished(OutputPublicationStanding.AlreadyPresent, relative,
                        "a file already holds the published name and was not replaced or verified");
                return Unpublished(OutputPublicationStanding.Unknown, relative, competing.Message);
            }
            catch (UnauthorizedAccessException failure)
            { return Unpublished(OutputPublicationStanding.Unknown, relative, failure.Message); }
            catch (NotSupportedException failure)
            { return Unpublished(OutputPublicationStanding.Refused, relative, failure.Message); }
            catch (ArgumentException failure)
            { return Unpublished(OutputPublicationStanding.Refused, relative, failure.Message); }
            return new OutputPublicationAnswer(OutputPublicationStanding.Published, relative,
                verifiedScratch.Content, null);
        }

        //◆ Duty:
        //◆   Actor:      WorkFiles.
        //◆   Do:         After the accepted qualified completion, remove just the named input beneath the owned
        //◆               execution folder. Preserve absence as owed when unestablished.
        //◆ Precondition: The caller owns exact frame-to-job membership, retained stills and shared consumers.
        public InputAbsence RemoveCompletedInput(ActivationSnapshot activation, FrameReference frame,
            JobProgress acceptedCompletion, MonotonicCut cut, CancellationToken cancellation)
        {
            if (activation == null || activation.Binding == null || activation.Binding.Root == null
                || frame == null || string.IsNullOrEmpty(frame.Identity)
                || !ContainedName(activation.Binding.ExecutionId) || !ContainedRelative(frame.RelativePath)
                || _root == null || string.IsNullOrEmpty(_root.Identity))
                return Unremoved(frame, acceptedCompletion,
                    "this is not a complete reclamation request of one contained execution input");
            if (!string.Equals(activation.Binding.Root.Identity, _root.Identity, StringComparison.OrdinalIgnoreCase))
                return Unremoved(frame, acceptedCompletion,
                    "the request names another storage root than the owned one");
            if (acceptedCompletion == null || acceptedCompletion.Standing != JobStanding.Completed
                || string.IsNullOrEmpty(acceptedCompletion.JobId) || acceptedCompletion.Output == null
                || !string.Equals(acceptedCompletion.Output.JobId, acceptedCompletion.JobId))
                return Unremoved(frame, acceptedCompletion,
                    "no accepted completion with a qualified output stands in for this input");
            string folder = Path.Combine(_root.Identity, activation.Binding.ExecutionId.ToLowerInvariant());
            string path = Path.Combine(folder, frame.RelativePath.Replace('/', '\\'));
            if (!Within(folder, path))
                return Unremoved(frame, acceptedCompletion,
                    "the input's own path does not resolve inside the owned execution folder");
            CutEnd before = End(cut, cancellation);
            if (before != CutEnd.None)
                return Unremoved(frame, acceptedCompletion, "nothing was submitted: the cut ended first");
            //◇ CiteReliedOnFact:
            //◇   Source:     File.Delete.
            //◇   Fact:       An already absent file does not make an exact retry fail.
            DateTimeOffset submitted = _time.GetUtcNow();
            try { File.Delete(path); }
            catch (DirectoryNotFoundException)
            { return Reclaimed(frame, acceptedCompletion, submitted, "the execution folder is already gone"); }
            catch (IOException failure) { return Unremoved(frame, acceptedCompletion, failure.Message); }
            catch (UnauthorizedAccessException failure)
            { return Unremoved(frame, acceptedCompletion, failure.Message); }
            return new InputAbsence(frame.Identity, frame.RelativePath, acceptedCompletion.JobId,
                Disposition.Absent, "removed by this reclamation", Bracket(submitted, _time.GetUtcNow()));
        }

        public string CandidateLocator(ActivationSnapshot activation, FrameReference frame)
        {
            if (activation == null || activation.Binding == null || activation.Binding.Root == null
                || frame == null || string.IsNullOrEmpty(frame.Identity)
                || !ContainedName(activation.Binding.ExecutionId) || !ContainedRelative(frame.RelativePath)
                || _root == null || string.IsNullOrEmpty(_root.Identity))
                return null;
            if (!string.Equals(activation.Binding.Root.Identity, _root.Identity, StringComparison.OrdinalIgnoreCase))
                return null;
            string folder = Path.Combine(_root.Identity, activation.Binding.ExecutionId.ToLowerInvariant());
            string candidate = Path.Combine(folder, frame.RelativePath.Replace('/', '\\'));
            if (!Within(folder, candidate)) return null;
            try { return Path.GetFullPath(candidate); }
            catch (ArgumentException) { return null; }
            catch (NotSupportedException) { return null; }
            catch (PathTooLongException) { return null; }
        }

        public OutputPublicationAnswer CopyRetainedArtifact(ActivationSnapshot activation,
            QualifiedArtifact artifact, StorageRoot stage, MonotonicCut cut, CancellationToken cancellation)
        {
            if (activation == null || activation.Binding == null || activation.Binding.Root == null
                || artifact == null || artifact.Content == null || artifact.Content.Length < 0
                || string.IsNullOrEmpty(artifact.Content.Sha256)
                || !ContainedName(activation.Binding.ExecutionId) || !ContainedRelative(artifact.RelativePath)
                || _root == null || string.IsNullOrEmpty(_root.Identity))
                return Unpublished(OutputPublicationStanding.Refused, null,
                    "this is not a complete copy request of one contained qualified artifact");
            if (!string.Equals(activation.Binding.Root.Identity, _root.Identity, StringComparison.OrdinalIgnoreCase))
                return Unpublished(OutputPublicationStanding.Refused, null,
                    "the request names another storage root than the owned one");
            if (!Admitted(artifact.QualificationRule))
                return Unpublished(OutputPublicationStanding.Refused, artifact.RelativePath,
                    "this artifact carries no admitted Jpeg or Mp4 qualification rule");
            if (stage == null || !StagedForExecution(stage.Identity, activation.Binding.ExecutionId))
                return Unpublished(OutputPublicationStanding.Refused, artifact.RelativePath,
                    "the supplied stage is not this execution's own staging root");
            string owned = Path.Combine(_root.Identity, activation.Binding.ExecutionId.ToLowerInvariant());
            string source = Path.Combine(owned, artifact.RelativePath.Replace('/', '\\'));
            string target = Path.Combine(stage.Identity, activation.Binding.ExecutionId.ToLowerInvariant(),
                artifact.RelativePath.Replace('/', '\\'));
            if (!Within(owned, source) || !Within(stage.Identity, target))
                return Unpublished(OutputPublicationStanding.Refused, artifact.RelativePath,
                    "the artifact's own path does not resolve inside the owned execution folder and its stage");
            //◆ Invariant:    Validate the stage path and parent before creating a directory or partial payload.
            if (!Admissible(Qualified(target), MaximumFullPathLength)
                || !Admissible(Qualified(Path.GetDirectoryName(target)), MaximumDirectoryPathLength))
                return Unpublished(OutputPublicationStanding.Refused, artifact.RelativePath,
                    "the composed stage path is longer than this platform's own path limit");
            CutEnd beforeFolder = End(cut, cancellation);
            if (beforeFolder != CutEnd.None)
                return Unpublished(Ended(beforeFolder), artifact.RelativePath,
                    "nothing was submitted: the cut ended first");
            Interlocked.Increment(ref _staging);
            try
            {
                string folder = Path.GetDirectoryName(target);
                try { Directory.CreateDirectory(folder); }
                catch (IOException failure)
                { return Unpublished(OutputPublicationStanding.Unknown, artifact.RelativePath, failure.Message); }
                catch (UnauthorizedAccessException failure)
                { return Unpublished(OutputPublicationStanding.Unknown, artifact.RelativePath, failure.Message); }
                catch (NotSupportedException failure)
                { return Unpublished(OutputPublicationStanding.Refused, artifact.RelativePath, failure.Message); }
                catch (ArgumentException failure)
                { return Unpublished(OutputPublicationStanding.Refused, artifact.RelativePath, failure.Message); }
                return Copied(artifact, source, target, cut, cancellation);
            }
            finally { Interlocked.Decrement(ref _staging); }
        }

        public OutputPublicationAnswer PublishStagedNamespace(ActivationSnapshot activation, StorageRoot stage,
            string destination, MonotonicCut cut, CancellationToken cancellation)
        {
            if (activation == null || activation.Binding == null || activation.Binding.Root == null
                || !ContainedName(activation.Binding.ExecutionId) || stage == null
                || _root == null || string.IsNullOrEmpty(_root.Identity))
                return Unpublished(OutputPublicationStanding.Refused, null,
                    "this is not a complete namespace publication request of one execution");
            if (!string.Equals(activation.Binding.Root.Identity, _root.Identity, StringComparison.OrdinalIgnoreCase))
                return Unpublished(OutputPublicationStanding.Refused, null,
                    "the request names another storage root than the owned one");
            string name = activation.Binding.ExecutionId.ToLowerInvariant();
            if (!ExpectedStage(stage.Identity, destination, name))
                return Unpublished(OutputPublicationStanding.Refused, name,
                    "the supplied stage is not this execution's own sibling stage under the destination");
            string published = Path.Combine(destination, name);
            string sealing = Path.Combine(stage.Identity, name);
            CutEnd before = End(cut, cancellation);
            if (before != CutEnd.None)
                return Unpublished(Ended(before), name, "nothing was submitted: the cut ended first");
            Interlocked.Increment(ref _staging);
            try { Directory.Move(sealing, published); }
            catch (DirectoryNotFoundException failure)
            { return Unpublished(OutputPublicationStanding.Refused, name, "no stage to publish: " + failure.Message); }
            catch (IOException competing)
            {
                int code = competing.HResult & 0xFFFF;
                if (code == ErrorFileExists || code == ErrorAlreadyExists)
                    return Unpublished(OutputPublicationStanding.AlreadyPresent, name,
                        "this execution's namespace already exists and was not replaced, merged or verified");
                return Unpublished(OutputPublicationStanding.Unknown, name, competing.Message);
            }
            catch (UnauthorizedAccessException failure)
            { return Unpublished(OutputPublicationStanding.Unknown, name, failure.Message); }
            catch (NotSupportedException failure)
            { return Unpublished(OutputPublicationStanding.Refused, name, failure.Message); }
            catch (ArgumentException failure)
            { return Unpublished(OutputPublicationStanding.Refused, name, failure.Message); }
            finally { Interlocked.Decrement(ref _staging); }
            return new OutputPublicationAnswer(OutputPublicationStanding.Published, name, null, null);
        }

        public Disposition VerifyPublishedPayload(ActivationSnapshot activation, QualifiedArtifact artifact,
            string destination, MonotonicCut cut, CancellationToken cancellation)
        {
            if (activation == null || activation.Binding == null || artifact == null
                || artifact.Content == null || artifact.Content.Length < 0
                || string.IsNullOrEmpty(artifact.Content.Sha256)
                || !ContainedName(activation.Binding.ExecutionId) || !ContainedRelative(artifact.RelativePath)
                || string.IsNullOrEmpty(destination) || !Path.IsPathRooted(destination))
                return Disposition.Unavailable;
            if (End(cut, cancellation) != CutEnd.None) return Disposition.Unavailable;
            string folder = Path.Combine(destination, activation.Binding.ExecutionId.ToLowerInvariant());
            string published = Path.Combine(folder, artifact.RelativePath.Replace('/', '\\'));
            if (!Within(folder, published)) return Disposition.Unavailable;
            if (!Admissible(Qualified(published), MaximumFullPathLength)) return Disposition.Unavailable;
            string standing = Standing(published, artifact.Content);
            return standing == null ? Disposition.Observed
                : standing.Length == 0 ? Disposition.Unavailable : Disposition.Absent;
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     .NET Framework directory removal.
        //◇   Fact:       A reparse entry beneath the validated stage is removed as a link without following it.
        //◆ Invariant:    Never follow a stage root that is itself a reparse point.
        public Disposition RemovePublicationStage(ActivationSnapshot activation, StorageRoot stage,
            string destination, MonotonicCut cut, CancellationToken cancellation)
        {
            if (activation == null || activation.Binding == null || activation.Binding.Root == null
                || !ContainedName(activation.Binding.ExecutionId) || stage == null
                || _root == null || string.IsNullOrEmpty(_root.Identity))
                return Disposition.Unavailable;
            if (!string.Equals(activation.Binding.Root.Identity, _root.Identity, StringComparison.OrdinalIgnoreCase))
                return Disposition.Unavailable;
            if (!ExpectedStage(stage.Identity, destination, activation.Binding.ExecutionId.ToLowerInvariant()))
                return Disposition.Unavailable;
            if (Interlocked.CompareExchange(ref _staging, 0, 0) != 0) return Disposition.Unavailable;
            if (End(cut, cancellation) != CutEnd.None) return Disposition.Unavailable;
            try
            {
                if ((File.GetAttributes(stage.Identity) & FileAttributes.ReparsePoint) != 0)
                    return Disposition.Observed;
            }
            catch (FileNotFoundException) { return Gone(destination); }
            catch (DirectoryNotFoundException) { return Gone(destination); }
            catch (IOException) { return Disposition.Unavailable; }
            catch (UnauthorizedAccessException) { return Disposition.Unavailable; }
            catch (ArgumentException) { return Disposition.Unavailable; }
            try { Directory.Delete(stage.Identity, true); }
            catch (DirectoryNotFoundException) { return Gone(destination); }
            catch (IOException) { return Remaining(stage.Identity); }
            catch (UnauthorizedAccessException) { return Remaining(stage.Identity); }
            return Disposition.Absent;
        }

        //◆ BoundInference:
        //◆   From:       The rename found no scratch and the exact destination is present.
        //◆   Warrants:   The name is AlreadyPresent. The caller still verifies it and has no authority to replace it.
        //◆   LeavesOpen: Whether the contents match the accepted binding.
        private static OutputPublicationAnswer Absent(string relative, string destination, string reason)
        {
            bool present;
            try { present = File.Exists(destination); }
            catch (IOException) { present = false; }
            catch (UnauthorizedAccessException) { present = false; }
            if (present)
                return Unpublished(OutputPublicationStanding.AlreadyPresent, relative,
                    "a file already holds the published name and was not replaced or verified");
            return Unpublished(OutputPublicationStanding.Refused, relative,
                "the verified scratch is not at its locator: " + reason);
        }

        private static OutputPublicationAnswer Unpublished(OutputPublicationStanding standing, string relative,
            string reason)
        {
            return new OutputPublicationAnswer(standing, relative, null, reason);
        }

        //◆ Invariant:    Check the cut before starting the copy. Read, write, flush and release as one owned
        //◆               submission, then discard any unbound copy this call created.
        private OutputPublicationAnswer Copied(QualifiedArtifact artifact, string source, string target,
            MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd before = End(cut, cancellation);
            if (before != CutEnd.None)
                return Unpublished(Ended(before), artifact.RelativePath,
                    "nothing was submitted: the cut ended first");
            FileStream reading;
            try { reading = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read); }
            catch (FileNotFoundException failure)
            { return Unpublished(OutputPublicationStanding.Refused, artifact.RelativePath, failure.Message); }
            catch (DirectoryNotFoundException failure)
            { return Unpublished(OutputPublicationStanding.Refused, artifact.RelativePath, failure.Message); }
            catch (IOException failure)
            { return Unpublished(OutputPublicationStanding.Unknown, artifact.RelativePath, failure.Message); }
            catch (UnauthorizedAccessException failure)
            { return Unpublished(OutputPublicationStanding.Unknown, artifact.RelativePath, failure.Message); }
            catch (ArgumentException failure)
            { return Unpublished(OutputPublicationStanding.Refused, artifact.RelativePath, failure.Message); }
            try
            {
                FileStream writing;
                try { writing = new FileStream(target, FileMode.CreateNew, FileAccess.Write, FileShare.Read); }
                catch (IOException competing)
                {
                    int code = competing.HResult & 0xFFFF;
                    if (code == ErrorFileExists || code == ErrorAlreadyExists)
                    {
                        //◆ Invariant:    An existing stage payload is read once under its accepted binding. A match
                        //◆               converges as Published; a mismatch or unreadable result leaves it untouched.
                        string standing = Standing(target, artifact.Content);
                        if (standing == null)
                            return new OutputPublicationAnswer(OutputPublicationStanding.Published,
                                artifact.RelativePath, artifact.Content,
                                "this exact payload already stood in the stage and was verified by its own"
                                    + " accepted length and digest");
                        return Unpublished(standing.Length == 0 ? OutputPublicationStanding.Unknown
                            : OutputPublicationStanding.Refused, artifact.RelativePath,
                            standing.Length == 0
                                ? "a stage file holds this payload name and could not be read to verify it"
                                : "a stage file already holds this payload name and " + standing);
                    }
                    return Unpublished(OutputPublicationStanding.Unknown, artifact.RelativePath,
                        competing.Message);
                }
                catch (UnauthorizedAccessException failure)
                { return Unpublished(OutputPublicationStanding.Unknown, artifact.RelativePath, failure.Message); }
                catch (ArgumentException failure)
                { return Unpublished(OutputPublicationStanding.Refused, artifact.RelativePath, failure.Message); }
                string mismatch = Streamed(reading, writing, artifact.Content);
                if (mismatch == null)
                    return new OutputPublicationAnswer(OutputPublicationStanding.Published,
                        artifact.RelativePath, artifact.Content, null);
                Discard(target);
                return Unpublished(mismatch.Length == 0 ? OutputPublicationStanding.Unknown
                    : OutputPublicationStanding.Refused, artifact.RelativePath,
                    mismatch.Length == 0 ? "the staged copy could not be established" : mismatch);
            }
            finally { Release(reading); }
        }

        private static string Standing(string path, ContentBinding accepted)
        {
            FileStream reading;
            try { reading = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read); }
            catch (FileNotFoundException) { return "no file stands at that name"; }
            catch (DirectoryNotFoundException) { return "no folder stands for that name"; }
            catch (IOException) { return string.Empty; }
            catch (UnauthorizedAccessException) { return string.Empty; }
            catch (ArgumentException) { return string.Empty; }
            catch (NotSupportedException) { return string.Empty; }
            try { return Streamed(reading, null, accepted); }
            finally { Release(reading); }
        }

        //◆ BoundInference:
        //◆   From:       The bounded stream check returns null, a nonempty reason or an empty reason.
        //◆   Warrants:   Exact accepted bytes, a definite mismatch, or unestablished standing, respectively. An
        //◆               optional copy is flushed only after a verified match.
        private static string Streamed(FileStream reading, FileStream copyTo, ContentBinding accepted)
        {
            long read = 0;
            string digest;
            try
            {
                byte[] step = new byte[CopyStepBytes];
                using (var sha = new SHA256Managed())
                {
                    while (true)
                    {
                        int got = reading.Read(step, 0, step.Length);
                        if (got == 0) break;
                        read += got;
                        if (read > accepted.Length) break;
                        sha.TransformBlock(step, 0, got, null, 0);
                        if (copyTo != null) copyTo.Write(step, 0, got);
                    }
                    sha.TransformFinalBlock(step, 0, 0);
                    digest = sha.Hash == null ? string.Empty : HexText.Of(sha.Hash);
                }
                if (read != accepted.Length)
                    return (copyTo != null ? "the source holds " : "holds ")
                        + read.ToString(CultureInfo.InvariantCulture)
                        + " bytes, not the accepted " + accepted.Length.ToString(CultureInfo.InvariantCulture);
                if (!string.Equals(digest, accepted.Sha256, StringComparison.OrdinalIgnoreCase))
                    return (copyTo != null ? "the copied bytes digest to " : "digests to ") + digest
                        + ", not the accepted " + accepted.Sha256;
                if (copyTo != null) copyTo.Flush(true);
                return null;
            }
            catch (IOException) { return string.Empty; }
            catch (UnauthorizedAccessException) { return string.Empty; }
            catch (System.Security.Cryptography.CryptographicException) { return string.Empty; }
            finally { if (copyTo != null) Release(copyTo); }
        }

        private static void Release(FileStream opened)
        {
            try { opened.Dispose(); }
            catch (IOException) { }
        }

        //◆ Invariant:    Release the payload handle before removing a failed copy. A failed removal does not establish
        //◆               a bound stage payload.
        private static void Discard(string target)
        {
            try { File.Delete(target); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static bool Admitted(string qualificationRule)
        {
            return string.Equals(qualificationRule, RepresentationRules.JpegV1RuleId, StringComparison.Ordinal)
                || string.Equals(qualificationRule, VideoRules.Mp4V1RuleId, StringComparison.Ordinal)
                || string.Equals(qualificationRule, VideoRules.Mp4V2RuleId, StringComparison.Ordinal);
        }

        public StorageRoot PublicationStage(ActivationSnapshot activation, string destination)
        {
            if (activation == null || activation.Binding == null
                || !ContainedName(activation.Binding.ExecutionId)
                || string.IsNullOrEmpty(destination) || !Path.IsPathRooted(destination))
                return null;
            try
            {
                return new StorageRoot(Path.Combine(Path.GetFullPath(destination),
                    StagePrefix + activation.Binding.ExecutionId.ToLowerInvariant()));
            }
            catch (ArgumentException) { return null; }
            catch (NotSupportedException) { return null; }
            catch (PathTooLongException) { return null; }
        }

        private static bool ExpectedStage(string stage, string destination, string executionName)
        {
            if (string.IsNullOrEmpty(destination) || !Path.IsPathRooted(destination)) return false;
            string expected;
            try { expected = Path.Combine(Path.GetFullPath(destination), StagePrefix + executionName); }
            catch (ArgumentException) { return false; }
            catch (NotSupportedException) { return false; }
            catch (PathTooLongException) { return false; }
            return Resolves(stage, expected);
        }

        //◆ Precondition: Without a destination to compare, the supplied stage is the caller's authorized root and its
        //◆               leaf must match this execution's stage name.
        private static bool StagedForExecution(string stage, string executionId)
        {
            if (string.IsNullOrEmpty(stage) || !Path.IsPathRooted(stage)) return false;
            try
            {
                string name = Path.GetFileName(Path.GetFullPath(stage).TrimEnd('\\', '/'));
                return string.Equals(name, StagePrefix + executionId.ToLowerInvariant(),
                    StringComparison.OrdinalIgnoreCase);
            }
            catch (ArgumentException) { return false; }
            catch (NotSupportedException) { return false; }
            catch (PathTooLongException) { return false; }
        }

        private static bool Resolves(string candidate, string expected)
        {
            if (string.IsNullOrEmpty(candidate) || !Path.IsPathRooted(candidate)) return false;
            try
            {
                return string.Equals(Path.GetFullPath(candidate).TrimEnd('\\', '/'),
                    expected.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
            }
            catch (ArgumentException) { return false; }
            catch (NotSupportedException) { return false; }
            catch (PathTooLongException) { return false; }
        }

        //◆ BoundInference:
        //◆   From:       A stage is absent beneath an observed destination.
        //◆   Warrants:   The stage is absent. An unobservable destination cannot establish that absence.
        private static Disposition Gone(string destination)
        {
            bool present;
            try { present = Directory.Exists(destination); }
            catch (IOException) { present = false; }
            catch (UnauthorizedAccessException) { present = false; }
            return present ? Disposition.Absent : Disposition.Unavailable;
        }

        private static Disposition Remaining(string stage)
        {
            bool present;
            try { present = Directory.Exists(stage); }
            catch (IOException) { return Disposition.Unavailable; }
            catch (UnauthorizedAccessException) { return Disposition.Unavailable; }
            return present ? Disposition.Observed : Disposition.Unavailable;
        }

        private InputAbsence Unremoved(FrameReference frame, JobProgress completion, string reason)
        {
            return new InputAbsence(frame == null ? null : frame.Identity,
                frame == null ? null : frame.RelativePath,
                completion == null ? null : completion.JobId,
                Disposition.Unavailable, reason, Moment());
        }

        //◆ Invariant:    An unobservable root cannot establish that this input was reclaimed.
        private InputAbsence Reclaimed(FrameReference frame, JobProgress completion, DateTimeOffset submitted,
            string reason)
        {
            bool rootPresent;
            try { rootPresent = Directory.Exists(_root.Identity); }
            catch (IOException) { rootPresent = false; }
            catch (UnauthorizedAccessException) { rootPresent = false; }
            if (!rootPresent)
                return Unremoved(frame, completion, "the owned storage root could not be observed");
            return new InputAbsence(frame.Identity, frame.RelativePath, completion.JobId, Disposition.Absent,
                reason, Bracket(submitted, _time.GetUtcNow()));
        }

        private static OutputPublicationStanding Ended(CutEnd end)
        {
            return end == CutEnd.Expired ? OutputPublicationStanding.Expired : OutputPublicationStanding.Cancelled;
        }

        //◆ Invariant:    Both scratch and publication use one private framed digest of the exact job and attempt.
        //◆               Caller-visible identity and publication layout do not depend on deriving the leaf again.
        private static string AttemptFileName(VideoJob job, string attemptId)
        {
            return ValueDigest.Of(ImmutableArray.Create(AttemptFileDomain, job.JobId, attemptId)) + VideoSuffix;
        }

        private static bool Admissible(string full, int budget)
        {
            return !string.IsNullOrEmpty(full) && full.Length <= budget;
        }

        private static string Qualified(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            try { return Path.GetFullPath(path); }
            catch (ArgumentException) { return null; }
            catch (NotSupportedException) { return null; }
            catch (PathTooLongException) { return null; }
        }

        private static bool ContainedName(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length > MaximumNameLength) return false;
            for (int i = 0; i < name.Length; i++)
            {
                char unit = name[i];
                bool ordinary = (unit >= '0' && unit <= '9') || (unit >= 'a' && unit <= 'z')
                    || (unit >= 'A' && unit <= 'Z') || unit == '-' || unit == '_';
                if (!ordinary) return false;
            }
            return true;
        }

        private static bool ContainedRelative(string relative)
        {
            if (string.IsNullOrEmpty(relative) || relative.Length > MaximumRelativeLength) return false;
            if (Path.IsPathRooted(relative)) return false;
            int segment = 0;
            bool dotsOnly = true;
            for (int i = 0; i < relative.Length; i++)
            {
                char unit = relative[i];
                if (unit == '/' || unit == '\\')
                {
                    if (segment == 0 || dotsOnly) return false;
                    segment = 0;
                    dotsOnly = true;
                    continue;
                }
                bool ordinary = (unit >= '0' && unit <= '9') || (unit >= 'a' && unit <= 'z')
                    || (unit >= 'A' && unit <= 'Z') || unit == '-' || unit == '_' || unit == '.';
                if (!ordinary) return false;
                if (unit != '.') dotsOnly = false;
                segment++;
            }
            return segment != 0 && !dotsOnly;
        }

        private static bool Within(string container, string candidate)
        {
            if (string.IsNullOrEmpty(container) || string.IsNullOrEmpty(candidate)
                || !Path.IsPathRooted(container) || !Path.IsPathRooted(candidate))
                return false;
            try
            {
                string enclosing = Path.GetFullPath(container).TrimEnd('\\', '/') + "\\";
                string full = Path.GetFullPath(candidate);
                return full.Length > enclosing.Length
                    && full.StartsWith(enclosing, StringComparison.OrdinalIgnoreCase);
            }
            catch (ArgumentException) { return false; }
            catch (NotSupportedException) { return false; }
            catch (PathTooLongException) { return false; }
            catch (System.Security.SecurityException) { return false; }
        }

        //◆ Invariant:    WorkFiles observations carry UTC coordinates only, with no source tick or occurrence claim.
        private ObservationTime Moment()
        {
            DateTimeOffset now = _time.GetUtcNow();
            return new ObservationTime("", false, 0, 0, Disposition.Observed, now, now, TimeShape.Point,
                new TimeSpan(1));
        }

        //◆ BoundInference:
        //◆   From:       The post-submission UTC read precedes the pre-submission read.
        //◆   Warrants:   A clock step makes the UTC bracket unavailable.
        private static ObservationTime Bracket(DateTimeOffset before, DateTimeOffset after)
        {
            if (after < before)
                return new ObservationTime("", false, 0, 0, Disposition.Unavailable, default(DateTimeOffset),
                    default(DateTimeOffset), TimeShape.Interval, new TimeSpan(1));
            TimeSpan spanned = after - before;
            return new ObservationTime("", false, 0, 0, Disposition.Observed, before, after, TimeShape.Interval,
                spanned.Ticks < 1 ? new TimeSpan(1) : spanned);
        }

        private CutEnd End(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }
    }
}
