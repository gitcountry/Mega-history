//◆ Publish verified output and a staged execution namespace same-volume, and observe eligible deletion.
//◆ Best-known arts: no-replace publication; exact content binding; staged directory transaction.
//◇ Minimal sufficiency: direct files and one owned stage; no database, ledger or generic transaction.
using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    internal sealed class WorkFiles : IWorkFiles
    {
        //◇ Windows refuses a rename onto an existing name with these two system error codes; they are the only
        //◇ ones that establish a competing destination rather than an indeterminate failure.
        private const int ErrorFileExists = 80;
        private const int ErrorAlreadyExists = 183;

        //◆ One execution's own published output folder, and one file per exact job attempt within it.
        private const string VideoFolderName = "videos";
        private const string VideoSuffix = ".mp4";
        private const int MaximumNameLength = 128;
        private const int MaximumRelativeLength = 240;

        //◆ One deterministic stage per execution, a sibling of the namespace it becomes and outside the
        //◆  discoverable execution names, so the same writer exclusion that bounds one execution bounds it.
        private const string StagePrefix = ".staging-";
        //◆ One payload is copied in steps of this size, so no artifact is ever held whole in memory.
        private const int CopyStepBytes = 64 * 1024;
        private const string Digits = "0123456789abcdef";

        private readonly StorageRoot _root;
        private readonly TimeProvider _time;
        //◆ Nonzero while this unit's own stage copy or namespace rename has been submitted and has not
        //◆  returned, so no stage removal is claimed over a handle that may still be acting.
        private int _staging;

        //◆ Precondition: time is the one process TimeProvider. Nothing here could judge a cut without it, so a
        //◆  missing clock is refused at construction instead of answered untruthfully by every operation.
        //◆ A missing or foreign root is not refused here: each operation owns that truthful refusal.
        internal WorkFiles(StorageRoot root, TimeProvider time)
        {
            if (time == null) throw new ArgumentNullException("time");
            _root = root;
            _time = time;
        }

        //◆ Move the already verified scratch onto this unit's one name for that exact execution, job and
        //◆  attempt, and never replace a file that already holds the name.
        //◆ Outcomes:
        //◆   Published binds RelativePath to the candidate's own accepted ContentBinding; nothing is re-hashed.
        //◆   AlreadyPresent means a file already holds that name. It is NOT verified and carries no Content, so
        //◆    the caller resumes its own native verify-existing course on the returned RelativePath.
        //◆   Refused rejected the request itself: incomplete, uncontained, foreign root, or no scratch to move.
        //◆   Unknown means this call could not establish whether the published name holds the output, so no
        //◆    caller may conclude either that it was published or that it was not.
        //◆   Expired or Cancelled means the cut ended and nothing was submitted.
        //◆ Precondition: verifiedScratch.Locator names an existing file under the owned root, so the rename
        //◆  stays on one volume and is the filesystem's own no-replace operation rather than a copy.
        //◇ The published name is formed only here, and Published and AlreadyPresent both return it, so the
        //◇ caller never re-derives this layout and it has no second owner.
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
            string name = job.JobId + "-" + attemptId + VideoSuffix;
            string relative = VideoFolderName + "/" + name;
            string destination = Path.Combine(folder, name);
            if (!Within(_root.Identity, verifiedScratch.Locator))
                return Unpublished(OutputPublicationStanding.Refused, relative,
                    "the verified scratch does not lie under the owned storage root");
            //◆ Two separate native submissions, so the same original cut is checked before each one: creating
            //◆  the output folder and renaming the scratch onto its published name.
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

        //◆ Remove exactly the one named input file of an execution whose job actually completed with a
        //◆  qualified output standing in for it, so the output's commit always precedes the reclamation.
        //◆ Outcomes, as InputAbsence.Absence:
        //◆   Absent is the established fact that the file is gone: this call removed it, or it was already gone
        //◆    beneath an execution folder that is actually there.
        //◆   Unavailable leaves the absence unestablished and the reclamation owed: a refused request, an
        //◆    ineligible completion, an ended cut, or a denied or failed removal.
        //◆ Observed, meaning the input is still present, is never answered here: this mechanism does not probe
        //◆  for presence, and a retained still or another consumer's hold is the caller's own fact.
        //◆ Precondition: the caller owns which frame belongs to that completed job and which frames a still or
        //◆  a shared consumer still promises. No frame-to-job or retention membership is derived or kept here.
        //◇ Only the one supplied relative path is removed, under the owned execution folder, so no directory,
        //◇ pattern or sweep can follow from a foreign reference.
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
            //◆ The eligibility this mechanism can actually establish from its typed input: the job stands
            //◆  Completed and carries its own qualified output. Anything less leaves the input in place.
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
            //◇ File.Delete returns quietly for a name that is already gone, so an exact retry of a completed
            //◇ reclamation converges on the same established absence instead of inventing a failure.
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

        //◆ Copy one accepted qualified payload into this execution's stage, at the artifact's own relative
        //◆  location, and verify the copy against its accepted Length and SHA-256 while streaming it.
        //◆ Outcomes:
        //◆   Published bound exactly the artifact's accepted Content at the returned RelativePath in the stage.
        //◆   AlreadyPresent means a stage file holds that name; it is unverified, and a retry goes through
        //◆    RemovePublicationStage rather than through a replacement here.
        //◆   Refused rejected the request: incomplete, uncontained, foreign root or stage, an unadmitted
        //◆    qualification rule, or copied bytes that do not match the accepted binding.
        //◆   Unknown means the copy failed and this call could not establish what stands in the stage.
        //◆   Expired or Cancelled means the cut ended before the copy was submitted.
        //◆ This is a byte copy into a stage only. It is no configured-publication claim and no requalification.
        //◇ A partial or mismatched copy this call itself created is deleted as its own cleanup, so no orphan
        //◇ payload can later be renamed into a namespace as if it were complete.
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
            string target = Path.Combine(stage.Identity, artifact.RelativePath.Replace('/', '\\'));
            if (!Within(owned, source) || !Within(stage.Identity, target))
                return Unpublished(OutputPublicationStanding.Refused, artifact.RelativePath,
                    "the artifact's own path does not resolve inside the owned execution folder and its stage");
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

        //◆ Rename the whole filled stage to the execution's namespace under destination, in one submission, so
        //◆  every staged source and payload becomes visible together or not at all.
        //◆ Outcomes:
        //◆   Published renamed the stage; RelativePath is the namespace this execution now holds.
        //◆   AlreadyPresent means that namespace already exists. It is NOT verified and nothing was merged,
        //◆    overwritten or repaired: the caller compares the raw prefix pair and every required payload
        //◆    binding itself before any configured-publication claim.
        //◆   Refused rejected the request, a foreign root or a stage that is not this execution's own.
        //◆   Unknown means the rename failed and this call could not establish what the namespace holds.
        //◆   Expired or Cancelled means the cut ended before the rename was submitted.
        //◆ Precondition: the stage is the validated sibling under destination, so the rename is same-volume.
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
            CutEnd before = End(cut, cancellation);
            if (before != CutEnd.None)
                return Unpublished(Ended(before), name, "nothing was submitted: the cut ended first");
            Interlocked.Increment(ref _staging);
            try { Directory.Move(stage.Identity, published); }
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

        //◆ Remove exactly this execution's own sibling stage under destination, so a failed source or payload
        //◆  copy can be retried from an empty stage.
        //◆ Absent is the established gone stage: this call removed it, or it was already gone beneath a
        //◆  destination that is actually there. Observed means the stage is still present and was not removed.
        //◆ Unavailable leaves it unestablished: a refused request, an ended cut, a stage this unit is still
        //◆  writing, or an indeterminate removal.
        //◆ Nothing outside that one validated path is examined, and a stage that is a reparse point is left
        //◆  exactly as it is rather than followed.
        //◇ Removal is recursive within that one checked stage only. .NET Framework deletes a reparse entry
        //◇ beneath it as a link without descending through it; this is no filesystem security audit.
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
            //◆ A stage this unit has not finished writing keeps its custody: no removal is claimed over a
            //◆  native copy or rename whose handle has not been released.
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

        //◆ A failed rename whose scratch is gone while the published name is actually there is the already
        //◆  published fact, not a missing input: an exact retry after a completed publication answers it.
        //◇ The rename stays the only no-replace decision. This probe classifies a failure that already
        //◇ happened and never authorizes replacing anything.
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

        //◆ Stream the payload into the stage under a name this call creates, hashing and counting as it goes,
        //◆  and bind the copy only when the length and digest both equal the artifact's accepted Content.
        //◆ A copy this call created and did not bind is removed as its own cleanup, after the handles are
        //◆  released, so a later rename cannot publish a partial payload.
        //◇ The cut is checked once before the copy is submitted. After that the read, the write, the durable
        //◇ flush and the release are that submission's owned completion and run to their end, which keeps the
        //◇ stage's custody with this unit instead of leaving a half payload for a later caller.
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
                        return Unpublished(OutputPublicationStanding.AlreadyPresent, artifact.RelativePath,
                            "a stage file already holds this payload name and was not replaced or verified");
                    return Unpublished(OutputPublicationStanding.Unknown, artifact.RelativePath,
                        competing.Message);
                }
                catch (UnauthorizedAccessException failure)
                { return Unpublished(OutputPublicationStanding.Unknown, artifact.RelativePath, failure.Message); }
                catch (ArgumentException failure)
                { return Unpublished(OutputPublicationStanding.Refused, artifact.RelativePath, failure.Message); }
                string mismatch = Transferred(reading, writing, artifact.Content);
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

        //◆ Returns null once the staged bytes are durable and equal the accepted binding; a mismatch reason
        //◆  when the copy is definitely not those bytes; and the empty string when the copy itself failed, so
        //◆  what stands in the stage is unestablished.
        private static string Transferred(FileStream reading, FileStream writing, ContentBinding accepted)
        {
            long copied = 0;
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
                        copied += got;
                        if (copied > accepted.Length) break;
                        sha.TransformBlock(step, 0, got, null, 0);
                        writing.Write(step, 0, got);
                    }
                    sha.TransformFinalBlock(step, 0, 0);
                    digest = Hex(sha.Hash);
                }
                if (copied != accepted.Length)
                    return "the source holds " + copied.ToString(CultureInfo.InvariantCulture)
                        + " bytes, not the accepted " + accepted.Length.ToString(CultureInfo.InvariantCulture);
                if (!string.Equals(digest, accepted.Sha256, StringComparison.OrdinalIgnoreCase))
                    return "the copied bytes digest to " + digest + ", not the accepted " + accepted.Sha256;
                writing.Flush(true);
                return null;
            }
            catch (IOException) { return string.Empty; }
            catch (UnauthorizedAccessException) { return string.Empty; }
            catch (System.Security.Cryptography.CryptographicException) { return string.Empty; }
            finally { Release(writing); }
        }

        private static void Release(FileStream opened)
        {
            try { opened.Dispose(); }
            catch (IOException) { }
        }

        //◇ Removing a payload this call itself created, after its handle is released, is owned cleanup. A
        //◇ failed removal is not reported as a bound copy, so the stage stays visibly unfinished.
        private static void Discard(string target)
        {
            try { File.Delete(target); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private static string Hex(byte[] hash)
        {
            if (hash == null) return string.Empty;
            char[] text = new char[hash.Length * 2];
            for (int i = 0; i < hash.Length; i++)
            {
                text[2 * i] = Digits[hash[i] >> 4];
                text[2 * i + 1] = Digits[hash[i] & 0xF];
            }
            return new string(text);
        }

        //◆ The only admitted retained payloads are the exact qualification rules the qualifier declares for
        //◆  Jpeg and Mp4, so an unqualified still or a temporary frame has no rule here and is refused.
        private static bool Admitted(string qualificationRule)
        {
            return string.Equals(qualificationRule, RepresentationRules.JpegV1RuleId, StringComparison.Ordinal)
                || string.Equals(qualificationRule, RepresentationRules.Mp4V1RuleId, StringComparison.Ordinal);
        }

        //◆ The stage is exactly the one sibling this unit names for that execution under destination, so a
        //◆  rename is same-volume and a removal can never reach another execution or a foreign folder.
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

        //◆ Without a destination to compare, the stage is the caller's explicitly authorized root and is
        //◆  accepted only when its own final name is this unit's stage name for that exact execution.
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

        //◆ An absent stage is established only beneath a destination that is actually there; an unobservable
        //◆  destination leaves the removal unestablished instead of reporting a clean stage.
        private static Disposition Gone(string destination)
        {
            bool present;
            try { present = Directory.Exists(destination); }
            catch (IOException) { present = false; }
            catch (UnauthorizedAccessException) { present = false; }
            return present ? Disposition.Absent : Disposition.Unavailable;
        }

        //◆ A failed removal reports the stage as remaining only when it is actually still observed; otherwise
        //◆  the outcome stays unestablished.
        private static Disposition Remaining(string stage)
        {
            bool present;
            try { present = Directory.Exists(stage); }
            catch (IOException) { return Disposition.Unavailable; }
            catch (UnauthorizedAccessException) { return Disposition.Unavailable; }
            return present ? Disposition.Observed : Disposition.Unavailable;
        }

        //◆ An absence this call did not establish, reported with the reason it stays owed. The completed job
        //◆  identity is carried when the caller supplied one, so a refusal never invents a settlement.
        private InputAbsence Unremoved(FrameReference frame, JobProgress completion, string reason)
        {
            return new InputAbsence(frame == null ? null : frame.Identity,
                frame == null ? null : frame.RelativePath,
                completion == null ? null : completion.JobId,
                Disposition.Unavailable, reason, Moment());
        }

        //◆ Absence established beneath a reachable owned root; an unobservable root leaves it unestablished,
        //◆  because a vanished parent is not a proved reclamation of this input.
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

        //◆ Only this unit's own folder and file names are formed, so a separator, a drive, a dot segment or any
        //◆  other spelling is refused before a path is built from it.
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

        //◆ A relative location of one ordinary file beneath the execution folder: forward or backward
        //◆  separators between nonempty segments of letters, digits, '-', '_' or '.', no segment being '.' or
        //◆  '..', and no root, drive or trailing separator. The producing unit owns the names themselves.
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

        //◆ The resolved candidate lies strictly inside the resolved container; an unresolvable path is not
        //◆  contained. This is the containment check, never a claim that the candidate exists.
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

        //◆ This unit holds no clock-domain port, so its observations carry UTC coordinates only: no clock
        //◆  domain, no source occurrence and no persisted monotonic tick is claimed for them.
        private ObservationTime Moment()
        {
            DateTimeOffset now = _time.GetUtcNow();
            return new ObservationTime("", false, 0, 0, Disposition.Observed, now, now, TimeShape.Point,
                new TimeSpan(1));
        }

        //◆ The two reads that bracket one submission. A read after the submission that is earlier than the
        //◆  read before it is a clock step detected inside this one observation: UTC is then Unavailable.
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
