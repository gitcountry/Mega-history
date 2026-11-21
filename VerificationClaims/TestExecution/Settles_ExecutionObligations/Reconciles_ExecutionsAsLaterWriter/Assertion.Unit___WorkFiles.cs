//◆ Scope: Checks payload staging, verification, no-replace publication, selective cleanup and case ownership.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    //◆ Scope:
    //◆   Covers:     Actual candidate naming, retained-payload copying, output verification, no-replace publication
    //◆               and eligible cleanup.
    //◆   Excludes:   Raw-prefix authentication and the full recovery course.
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Use an isolated case-owned root and zero-bound cuts.
    //◇   Because:    No other case supplies files or timing, and the elapsed state is established at entry.
    public sealed class WorkFilesUnitTest
    {
        [Fact]
        public void CaseCleanup_KeepsThePrimaryAndHeldSiblingFailure_RemovesIndependentRoots_AndCanRetry()
        {
            OwnedWorkRoot owned = null;
            FileStream held = null;
            var primary = new InvalidOperationException("the work-files case failed");
            Exception observed = Record.Exception(() => OwnedWorkRoot.Run(root =>
            {
                owned = root;
                Directory.CreateDirectory(root.Sibling);
                held = File.Open(Path.Combine(root.Sibling, "held.bin"), FileMode.Create,
                    FileAccess.ReadWrite, FileShare.None);
                Directory.CreateDirectory(root.MissingPath);
                throw primary;
            }));
            bool siblingRetained = owned != null && Directory.Exists(owned.Sibling);
            bool missingRemoved = owned != null && !Directory.Exists(owned.MissingPath);
            bool rootRemoved = owned != null && !Directory.Exists(owned.Path);
            var cleanup = new List<Exception>();
            try { held?.Dispose(); }
            catch (Exception error) { cleanup.Add(error); }
            try { owned?.End(); }
            catch (Exception error) { cleanup.Add(error); }
            if (cleanup.Count != 0)
            {
                if (observed != null) cleanup.Insert(0, observed);
                throw new AggregateException("the cleanup control could not release its held input", cleanup);
            }
            Assert.NotNull(owned);
            AggregateException failures = Assert.IsType<AggregateException>(observed);
            Assert.Same(primary, failures.InnerExceptions[0]);
            Assert.Contains(owned.Sibling, failures.ToString());
            Assert.True(siblingRetained);
            Assert.True(missingRemoved && rootRemoved, "a refused sibling skipped independent root cleanup");
            Assert.False(Directory.Exists(owned.Sibling));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Derive the expected private leaf independently from the length-framed job and attempt tuple.
        //◇   Because:    The subject's returned name cannot serve as its own oracle or hide a tuple collision.
        private static string Leaf(string jobId, string attemptId)
        {
            return ValueDigest.Of(ImmutableArray.Create("mega-media-attempt-file-v1", jobId, attemptId)) + ".mp4";
        }

        private static string Relative(string jobId, string attemptId)
        {
            return "videos/" + Leaf(jobId, attemptId);
        }

        [Fact]
        public void PublishNoReplace_PublishesTheVerifiedScratchUnderItsExecutionJobAndAttempt()
        {
            OwnedWorkRoot.Run(root =>
            {
                byte[] bytes = Pattern(4096);
                string scratch = root.WriteScratch("scratch-01.mp4", bytes);
                var accepted = new ContentBinding(bytes.Length, "digest-of-the-verified-scratch");
                OutputPublicationAnswer answer = new WorkFiles(root.Root, TimeProvider.System).PublishNoReplace(
                    root.Activation, Job("job-7"), "attempt-3", new VerifiedVideoCandidate(scratch, accepted),
                    Healthy(), CancellationToken.None);
                Assert.Equal(OutputPublicationStanding.Published, answer.Standing);
                Assert.Equal(Relative("job-7", "attempt-3"), answer.RelativePath);
                //◆ Scope:        Check the public videos location, removal of scratch after the move and return of the
                //◆               exact accepted binding instance.
                Assert.StartsWith("videos/", answer.RelativePath, StringComparison.Ordinal);
                Assert.NotEqual("videos/job-7-attempt-3.mp4", answer.RelativePath);
                Assert.Same(accepted, answer.Content);
                Assert.Equal(bytes, File.ReadAllBytes(root.Published(Leaf("job-7", "attempt-3"))));
                Assert.False(File.Exists(scratch));
            });
        }

        [Fact]
        public void PublishNoReplace_AnswersAlreadyPresentWithoutReplacingOrConsumingTheScratch()
        {
            OwnedWorkRoot.Run(root =>
            {
                byte[] existing = Pattern(64);
                byte[] fresh = Pattern(4096);
                root.WritePublished(Leaf("job-7", "attempt-3"), existing);
                string scratch = root.WriteScratch("scratch-01.mp4", fresh);
                var accepted = new ContentBinding(fresh.Length, "digest-of-the-verified-scratch");
                OutputPublicationAnswer answer = new WorkFiles(root.Root, TimeProvider.System).PublishNoReplace(
                    root.Activation, Job("job-7"), "attempt-3", new VerifiedVideoCandidate(scratch, accepted),
                    Healthy(), CancellationToken.None);
                Assert.Equal(OutputPublicationStanding.AlreadyPresent, answer.Standing);
                Assert.Equal(Relative("job-7", "attempt-3"), answer.RelativePath);
                //◆ BoundInference:
                //◆   From:       AlreadyPresent, null Content, and both files' unchanged bytes.
                //◆   Warrants:   The collision preserves the published file and scratch and supplies no binding.
                //◆   LeavesOpen: Whether the published bytes qualify.
                Assert.Null(answer.Content);
                Assert.Equal(existing, File.ReadAllBytes(root.Published(Leaf("job-7", "attempt-3"))));
                Assert.Equal(fresh, File.ReadAllBytes(scratch));
            });
        }

        [Fact]
        public void PublishNoReplace_AnswersAlreadyPresent_WhenAnExactRetryFindsItsScratchAlreadyPublished()
        {
            OwnedWorkRoot.Run(root =>
            {
                byte[] bytes = Pattern(512);
                string scratch = root.WriteScratch("scratch-01.mp4", bytes);
                var accepted = new ContentBinding(bytes.Length, "digest-of-the-verified-scratch");
                var candidate = new VerifiedVideoCandidate(scratch, accepted);
                var files = new WorkFiles(root.Root, TimeProvider.System);
                Assert.Equal(OutputPublicationStanding.Published, files.PublishNoReplace(root.Activation,
                    Job("job-7"), "attempt-3", candidate, Healthy(), CancellationToken.None).Standing);
                OutputPublicationAnswer retry = files.PublishNoReplace(root.Activation, Job("job-7"), "attempt-3",
                    candidate, Healthy(), CancellationToken.None);
                Assert.Equal(OutputPublicationStanding.AlreadyPresent, retry.Standing);
                Assert.Equal(Relative("job-7", "attempt-3"), retry.RelativePath);
                Assert.Null(retry.Content);
                Assert.Equal(bytes, File.ReadAllBytes(root.Published(Leaf("job-7", "attempt-3"))));
            });
        }

        [Fact]
        public void PublishNoReplace_RefusesForeignOrUncontainedRequests_AndThenPublishesAHealthyOne()
        {
            OwnedWorkRoot.Run(root =>
            {
                byte[] bytes = Pattern(256);
                string scratch = root.WriteScratch("scratch-01.mp4", bytes);
                string outside = root.WriteBeside("outside.mp4", bytes);
                var accepted = new ContentBinding(bytes.Length, "digest-of-the-verified-scratch");
                var candidate = new VerifiedVideoCandidate(scratch, accepted);
                var files = new WorkFiles(root.Root, TimeProvider.System);
                var refused = new[]
                {
                    files.PublishNoReplace(root.Foreign, Job("job-7"), "attempt-3", candidate, Healthy(), CancellationToken.None),
                    files.PublishNoReplace(root.Activation, Job("job/7"), "attempt-3", candidate, Healthy(), CancellationToken.None),
                    files.PublishNoReplace(root.Activation, Job("job-7"), "../attempt", candidate, Healthy(), CancellationToken.None),
                    files.PublishNoReplace(root.Activation, Job("job-7"), "attempt-3", new VerifiedVideoCandidate(outside, accepted), Healthy(), CancellationToken.None),
                    files.PublishNoReplace(root.Activation, Job("job-7"), "attempt-3", new VerifiedVideoCandidate(scratch, null), Healthy(), CancellationToken.None),
                    files.PublishNoReplace(root.Activation, null, "attempt-3", candidate, Healthy(), CancellationToken.None),
                    files.PublishNoReplace(null, Job("job-7"), "attempt-3", candidate, Healthy(), CancellationToken.None),
                };
                for (int i = 0; i < refused.Length; i++)
                {
                    Assert.True(refused[i].Standing == OutputPublicationStanding.Refused,
                        "refusal " + i + " answered " + refused[i].Standing);
                    Assert.Null(refused[i].Content);
                }
                Assert.False(Directory.Exists(root.PublishedFolder));
                Assert.Equal(bytes, File.ReadAllBytes(scratch));
                Assert.Equal(bytes, File.ReadAllBytes(outside));
                Assert.Equal(OutputPublicationStanding.Published, files.PublishNoReplace(root.Activation,
                    Job("job-7"), "attempt-3", candidate, Healthy(), CancellationToken.None).Standing);
            });
        }

        [Fact]
        public void PublishNoReplace_SubmitsNothing_WhenTheCutHasAlreadyEnded()
        {
            OwnedWorkRoot.Run(root =>
            {
                byte[] bytes = Pattern(256);
                string scratch = root.WriteScratch("scratch-01.mp4", bytes);
                var candidate = new VerifiedVideoCandidate(scratch,
                    new ContentBinding(bytes.Length, "digest-of-the-verified-scratch"));
                var files = new WorkFiles(root.Root, TimeProvider.System);
                Assert.Equal(OutputPublicationStanding.Expired, files.PublishNoReplace(root.Activation,
                    Job("job-7"), "attempt-3", candidate, Lapsed, CancellationToken.None).Standing);
                using (var withdrawn = new CancellationTokenSource())
                {
                    withdrawn.Cancel();
                    Assert.Equal(OutputPublicationStanding.Cancelled, files.PublishNoReplace(root.Activation,
                        Job("job-7"), "attempt-3", candidate, Healthy(), withdrawn.Token).Standing);
                }
                Assert.False(Directory.Exists(root.PublishedFolder));
                Assert.Equal(bytes, File.ReadAllBytes(scratch));
                Assert.Equal(OutputPublicationStanding.Published, files.PublishNoReplace(root.Activation,
                    Job("job-7"), "attempt-3", candidate, Healthy(), CancellationToken.None).Standing);
            });
        }

        //◆ Scope:        Observe the exact contained scratch locator and the publication that accepts it. The
        //◆               preparation creates only its parent.
        [Fact]
        public void VideoScratch_NamesAContainedAttemptScratchItsOwnPublicationThenAccepts()
        {
            OwnedWorkRoot.Run(root =>
            {
                var files = new WorkFiles(root.Root, TimeProvider.System);
                string locator = files.VideoScratch(root.Activation, Job("job-7"), "attempt-3", Healthy(),
                    CancellationToken.None);
                Assert.NotNull(locator);
                Assert.True(Path.IsPathRooted(locator), "the locator must be absolute: " + locator);
                Assert.StartsWith(root.Path + "\\", locator, StringComparison.OrdinalIgnoreCase);
                Assert.Equal(Path.GetPathRoot(root.Published(Leaf("job-7", "attempt-3"))),
                    Path.GetPathRoot(locator));
                Assert.True(Directory.Exists(Path.GetDirectoryName(locator)), "the parent folder must stand");
                Assert.False(File.Exists(locator));
                byte[] encoded = Pattern(1024);
                File.WriteAllBytes(locator, encoded);
                var accepted = new ContentBinding(encoded.Length, "digest-of-the-verified-scratch");
                OutputPublicationAnswer answer = files.PublishNoReplace(root.Activation, Job("job-7"),
                    "attempt-3", new VerifiedVideoCandidate(locator, accepted), Healthy(),
                    CancellationToken.None);
                Assert.Equal(OutputPublicationStanding.Published, answer.Standing);
                Assert.Equal(Relative("job-7", "attempt-3"), answer.RelativePath);
                Assert.Equal(encoded, File.ReadAllBytes(root.Published(Leaf("job-7", "attempt-3"))));
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use one attempt id for two different jobs and a second differently split tuple.
        //◇   Because:    Each distinct framed tuple needs its own scratch leaf and later no-replace publication.
        [Fact]
        public void VideoScratch_NamesADifferentFileForEachJob_WhenTwoJobsShareOneAttemptId()
        {
            OwnedWorkRoot.Run(root =>
            {
                var files = new WorkFiles(root.Root, TimeProvider.System);
                string first = files.VideoScratch(root.Activation, Job("job-7"), "attempt-3", Healthy(),
                    CancellationToken.None);
                string second = files.VideoScratch(root.Activation, Job("job-8"), "attempt-3", Healthy(),
                    CancellationToken.None);
                Assert.NotNull(first);
                Assert.NotNull(second);
                Assert.NotEqual(first, second);
                Assert.Equal(Leaf("job-7", "attempt-3"), Path.GetFileName(first));
                Assert.Equal(Leaf("job-8", "attempt-3"), Path.GetFileName(second));
                Assert.Equal(root.ScratchFolder, Path.GetDirectoryName(first));
                Assert.Equal(root.ScratchFolder, Path.GetDirectoryName(second));
                Assert.NotEqual(Leaf("job-7", "attempt-3"), Leaf("job-7-", "attempt-3"));
                Assert.NotEqual(Leaf("job-7", "attempt-3"), Leaf("job", "7-attempt-3"));
                byte[] bytes = Pattern(256);
                File.WriteAllBytes(first, bytes);
                File.WriteAllBytes(second, bytes);
                var accepted = new ContentBinding(bytes.Length, "digest-of-the-verified-scratch");
                OutputPublicationAnswer seven = files.PublishNoReplace(root.Activation, Job("job-7"), "attempt-3",
                    new VerifiedVideoCandidate(first, accepted), Healthy(), CancellationToken.None);
                OutputPublicationAnswer eight = files.PublishNoReplace(root.Activation, Job("job-8"), "attempt-3",
                    new VerifiedVideoCandidate(second, accepted), Healthy(), CancellationToken.None);
                Assert.Equal(OutputPublicationStanding.Published, seven.Standing);
                Assert.Equal(OutputPublicationStanding.Published, eight.Standing);
                Assert.Equal(Relative("job-7", "attempt-3"), seven.RelativePath);
                Assert.Equal(Relative("job-8", "attempt-3"), eight.RelativePath);
            });
        }

        //◆ Scope:
        //◆   Covers:     Check the finite no-long-path-opt-in profile by bracketing the composed path and requiring an
        //◆               overlong request to refuse before scratch or publication effects.
        //◆   Excludes:   Universal path length or a production deployment floor inferred from this shorter specimen ID.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a 180-character and 170-character root around the composed file limit of 259.
        //◇   Because:    This fixture adds 84 characters. Production's 64-character execution id consumes more of the
        //◇               path budget.
        [Fact]
        public void VideoScratch_EstablishesNothing_WhenTheOwnedRootComposesPastThePlatformsPathLimit()
        {
            OwnedWorkRoot.Run(root =>
            {
                string deep = root.CreateRootOfLength(180);
                ActivationSnapshot activation = root.ActivationFor(deep);
                var files = new WorkFiles(new StorageRoot(deep), TimeProvider.System);
                Assert.Null(files.VideoScratch(activation, Job("job-7"), "attempt-3", Healthy(),
                    CancellationToken.None));
                Assert.False(Directory.Exists(Path.Combine(deep, "exec-01", ".video")));
                byte[] bytes = Pattern(128);
                string scratch = root.WriteAt(Path.Combine(deep, "exec-01", "scratch", "s.mp4"), bytes);
                OutputPublicationAnswer answer = files.PublishNoReplace(activation, Job("job-7"), "attempt-3",
                    new VerifiedVideoCandidate(scratch, new ContentBinding(bytes.Length, "digest-of-the-scratch")),
                    Healthy(), CancellationToken.None);
                Assert.Equal(OutputPublicationStanding.Refused, answer.Standing);
                Assert.Null(answer.Content);
                Assert.False(Directory.Exists(Path.Combine(deep, "exec-01", "videos")));
                Assert.Equal(bytes, File.ReadAllBytes(scratch));
                Assert.NotNull(new WorkFiles(root.Root, TimeProvider.System).VideoScratch(root.Activation,
                    Job("job-7"), "attempt-3", Healthy(), CancellationToken.None));
                string realistic = root.CreateRootOfLength(170);
                string served = new WorkFiles(new StorageRoot(realistic), TimeProvider.System).VideoScratch(
                    root.ActivationFor(realistic), Job("job-7"), "attempt-3", Healthy(), CancellationToken.None);
                Assert.NotNull(served);
                Assert.True(served.Length <= 259,
                    "a served locator must lie inside the platform bound, not past it: " + served.Length);
                Assert.True(Directory.Exists(Path.GetDirectoryName(served)),
                    "the parent of a served locator must stand");
                Assert.False(File.Exists(served));
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a root whose qualified path fits even though its raw spelling does not.
        //◇   Because:    The real submission uses normalized text. Raw length can refuse a supported path or admit a
        //◇               path that grows when qualified.
        [Fact]
        public void PublishNoReplace_ServesARootWhoseTextIsLongerThanThePathItNames()
        {
            OwnedWorkRoot.Run(root =>
            {
                string plain = root.CreateRootOfLength(174);
                string noisy = Path.Combine(plain, ".", ".");
                Assert.True(noisy.Length > Path.GetFullPath(noisy).Length,
                    "this control needs a root whose own text is longer than the path it names");
                ActivationSnapshot activation = root.ActivationFor(noisy);
                var files = new WorkFiles(new StorageRoot(noisy), TimeProvider.System);
                string locator = files.VideoScratch(activation, Job("job-7"), "attempt-3", Healthy(),
                    CancellationToken.None);
                Assert.NotNull(locator);
                Assert.Equal(Path.GetFullPath(locator), locator);
                Assert.True(locator.Length <= 259, "the served locator must lie inside the bound: " + locator);
                Assert.StartsWith(Path.GetFullPath(noisy), locator, StringComparison.OrdinalIgnoreCase);
                byte[] encoded = Pattern(512);
                File.WriteAllBytes(locator, encoded);
                var accepted = new ContentBinding(encoded.Length, "digest-of-the-verified-scratch");
                OutputPublicationAnswer answer = files.PublishNoReplace(activation, Job("job-7"), "attempt-3",
                    new VerifiedVideoCandidate(locator, accepted), Healthy(), CancellationToken.None);
                Assert.Equal(OutputPublicationStanding.Published, answer.Standing);
                Assert.Equal(Relative("job-7", "attempt-3"), answer.RelativePath);
                Assert.Null(files.VideoScratch(activation, Job("job-8"), "attempt-9", Lapsed,
                    CancellationToken.None));
                Assert.False(File.Exists(Path.Combine(Path.GetFullPath(noisy), "exec-01", ".video",
                    Leaf("job-8", "attempt-9"))));
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Retain a native attempt's own scratch path and ask again for the same binding, job and
        //◇               attempt.
        //◇   Because:    The retry must return that exact locator without replacing the file. A different attempt needs
        //◇               a different path.
        [Fact]
        public void VideoScratch_RepeatsTheSameLocator_WithoutTouchingARetainedAttemptsBytes()
        {
            OwnedWorkRoot.Run(root =>
            {
                var files = new WorkFiles(root.Root, TimeProvider.System);
                string first = files.VideoScratch(root.Activation, Job("job-7"), "attempt-3", Healthy(),
                    CancellationToken.None);
                byte[] partial = Pattern(777);
                File.WriteAllBytes(first, partial);
                string again = files.VideoScratch(root.Activation, Job("job-7"), "attempt-3", Healthy(),
                    CancellationToken.None);
                Assert.Equal(first, again);
                Assert.Equal(partial, File.ReadAllBytes(again));
                Assert.NotEqual(first, files.VideoScratch(root.Activation, Job("job-7"), "attempt-4", Healthy(),
                    CancellationToken.None));
            });
        }

        [Fact]
        public void VideoScratch_EstablishesNothing_ForForeignRootsUncontainedNamesOrAnEndedCut()
        {
            OwnedWorkRoot.Run(root =>
            {
                var files = new WorkFiles(root.Root, TimeProvider.System);
                Assert.Null(files.VideoScratch(root.Foreign, Job("job-7"), "attempt-3", Healthy(),
                    CancellationToken.None));
                Assert.Null(files.VideoScratch(root.Activation, Job("job/7"), "attempt-3", Healthy(),
                    CancellationToken.None));
                Assert.Null(files.VideoScratch(root.Activation, Job("job-7"), "..", Healthy(),
                    CancellationToken.None));
                Assert.Null(files.VideoScratch(root.Activation, null, "attempt-3", Healthy(),
                    CancellationToken.None));
                Assert.Null(files.VideoScratch(root.Activation, Job("job-7"), "attempt-3", Lapsed,
                    CancellationToken.None));
                using (var withdrawn = new CancellationTokenSource())
                {
                    withdrawn.Cancel();
                    Assert.Null(files.VideoScratch(root.Activation, Job("job-7"), "attempt-3", Healthy(),
                        withdrawn.Token));
                }
                Assert.False(Directory.Exists(root.ScratchFolder));
                Assert.False(Directory.Exists(root.ForeignPath));
                Assert.NotNull(files.VideoScratch(root.Activation, Job("job-7"), "attempt-3", Healthy(),
                    CancellationToken.None));
                Assert.True(Directory.Exists(root.ScratchFolder));
            });
        }

        [Fact]
        public void VideoScratch_RefusesAnOwnedRootThatIsNotThere_AndCreatesNothingBeneathIt()
        {
            OwnedWorkRoot.Run(root =>
            {
                Assert.False(Directory.Exists(root.MissingPath));
                Assert.Null(new WorkFiles(root.MissingRoot, TimeProvider.System).VideoScratch(
                    root.MissingActivation, Job("job-7"), "attempt-3", Healthy(), CancellationToken.None));
                Assert.False(Directory.Exists(root.MissingPath));
            });
        }

        [Fact]
        public void RemoveCompletedInput_RemovesOnlyThatOneInputFile_LeavingSiblingsAndItsFolder()
        {
            OwnedWorkRoot.Run(root =>
            {
                string reclaimed = root.WriteInput("frames/frame-000000000001.jpg", Pattern(32));
                string sibling = root.WriteInput("frames/frame-000000000002.jpg", Pattern(48));
                string still = root.WriteInput("stills/still-000000000001.jpg", Pattern(16));
                InputAbsence absence = new WorkFiles(root.Root, TimeProvider.System).RemoveCompletedInput(
                    root.Activation, Frame("frame-1", "frames/frame-000000000001.jpg"), Completed("job-7"),
                    Healthy(), CancellationToken.None);
                Assert.Equal(Disposition.Absent, absence.Absence);
                Assert.Equal("frame-1", absence.FrameId);
                Assert.Equal("frames/frame-000000000001.jpg", absence.RelativePath);
                Assert.Equal("job-7", absence.CompletedJobId);
                Assert.False(File.Exists(reclaimed));
                //◆ Scope:        Exercise selective eligible reclamation while retained still and unnamed frame bytes
                //◆               remain.
                Assert.True(File.Exists(sibling));
                Assert.True(File.Exists(still));
                Assert.True(Directory.Exists(root.InputFolder));
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Include a Completed standing without a qualified output and one naming another job.
        //◇   Because:    Neither may authorize removal of this input.
        [Fact]
        public void RemoveCompletedInput_KeepsTheInput_WhenNoCompletedJobWithAQualifiedOutputStandsInForIt()
        {
            OwnedWorkRoot.Run(root =>
            {
                string input = root.WriteInput("frames/frame-000000000001.jpg", Pattern(32));
                FrameReference frame = Frame("frame-1", "frames/frame-000000000001.jpg");
                var files = new WorkFiles(root.Root, TimeProvider.System);
                var ineligible = new[]
                {
                    files.RemoveCompletedInput(root.Activation, frame, Progress("job-7", JobStanding.Processing, Artifact("job-7")), Healthy(), CancellationToken.None),
                    files.RemoveCompletedInput(root.Activation, frame, Progress("job-7", JobStanding.Pending, Artifact("job-7")), Healthy(), CancellationToken.None),
                    files.RemoveCompletedInput(root.Activation, frame, Progress("job-7", JobStanding.Irrecoverable, Artifact("job-7")), Healthy(), CancellationToken.None),
                    files.RemoveCompletedInput(root.Activation, frame, Progress("job-7", JobStanding.Completed, null), Healthy(), CancellationToken.None),
                    files.RemoveCompletedInput(root.Activation, frame, Progress("job-7", JobStanding.Completed, Artifact("job-other")), Healthy(), CancellationToken.None),
                    files.RemoveCompletedInput(root.Activation, frame, null, Healthy(), CancellationToken.None),
                };
                for (int i = 0; i < ineligible.Length; i++)
                    Assert.True(ineligible[i].Absence == Disposition.Unavailable,
                        "ineligible completion " + i + " answered " + ineligible[i].Absence);
                Assert.True(File.Exists(input));
                Assert.Equal(Disposition.Absent, files.RemoveCompletedInput(root.Activation, frame,
                    Completed("job-7"), Healthy(), CancellationToken.None).Absence);
                Assert.False(File.Exists(input));
            });
        }

        [Fact]
        public void RemoveCompletedInput_RefusesEscapingForeignOrFolderPaths_AndThenRemovesAHealthyInput()
        {
            OwnedWorkRoot.Run(root =>
            {
                string input = root.WriteInput("frames/frame-000000000001.jpg", Pattern(32));
                string outside = root.WriteBeside("outside.jpg", Pattern(8));
                var files = new WorkFiles(root.Root, TimeProvider.System);
                string[] rejected = { "../outside.jpg", "frames/../../outside.jpg", "frames/", "frames", outside, null, "" };
                for (int i = 0; i < rejected.Length; i++)
                {
                    InputAbsence answer = files.RemoveCompletedInput(root.Activation, Frame("frame-1", rejected[i]),
                        Completed("job-7"), Healthy(), CancellationToken.None);
                    Assert.True(answer.Absence == Disposition.Unavailable,
                        "relative path " + (rejected[i] ?? "null") + " answered " + answer.Absence);
                }
                Assert.Equal(Disposition.Unavailable, files.RemoveCompletedInput(root.Foreign,
                    Frame("frame-1", "frames/frame-000000000001.jpg"), Completed("job-7"), Healthy(),
                    CancellationToken.None).Absence);
                //◆ Scope:        Observe refusal to remove paths outside the execution or the execution directory
                //◆               itself.
                Assert.True(File.Exists(outside));
                Assert.True(Directory.Exists(root.InputFolder));
                Assert.True(File.Exists(input));
                Assert.Equal(Disposition.Absent, files.RemoveCompletedInput(root.Activation,
                    Frame("frame-1", "frames/frame-000000000001.jpg"), Completed("job-7"), Healthy(),
                    CancellationToken.None).Absence);
                Assert.False(File.Exists(input));
            });
        }

        [Fact]
        public void RemoveCompletedInput_LeavesTheInputAndTheAbsenceUnestablished_WhenTheCutHasAlreadyEnded()
        {
            OwnedWorkRoot.Run(root =>
            {
                string input = root.WriteInput("frames/frame-000000000001.jpg", Pattern(32));
                FrameReference frame = Frame("frame-1", "frames/frame-000000000001.jpg");
                var files = new WorkFiles(root.Root, TimeProvider.System);
                Assert.Equal(Disposition.Unavailable, files.RemoveCompletedInput(root.Activation, frame,
                    Completed("job-7"), Lapsed, CancellationToken.None).Absence);
                using (var withdrawn = new CancellationTokenSource())
                {
                    withdrawn.Cancel();
                    Assert.Equal(Disposition.Unavailable, files.RemoveCompletedInput(root.Activation, frame,
                        Completed("job-7"), Healthy(), withdrawn.Token).Absence);
                }
                Assert.True(File.Exists(input));
                Assert.Equal(Disposition.Absent, files.RemoveCompletedInput(root.Activation, frame,
                    Completed("job-7"), Healthy(), CancellationToken.None).Absence);
            });
        }

        //◆ BoundInference:
        //◆   From:       An eligible input was already absent.
        //◆   Warrants:   The retry observes the same established absence.
        [Fact]
        public void RemoveCompletedInput_EstablishesAbsence_WhenTheEligibleInputIsAlreadyGone()
        {
            OwnedWorkRoot.Run(root =>
            {
                root.WriteInput("frames/frame-000000000002.jpg", Pattern(16));
                InputAbsence absence = new WorkFiles(root.Root, TimeProvider.System).RemoveCompletedInput(
                    root.Activation, Frame("frame-1", "frames/frame-000000000001.jpg"), Completed("job-7"),
                    Healthy(), CancellationToken.None);
                Assert.Equal(Disposition.Absent, absence.Absence);
                Assert.Equal("frames/frame-000000000001.jpg", absence.RelativePath);
            });
        }

        [Fact]
        public void CandidateLocator_NamesTheExactFrameBeneathTheSameExecution_AndObservesNothing()
        {
            OwnedWorkRoot.Run(root =>
            {
                var files = new WorkFiles(root.Root, TimeProvider.System);
                string written = root.WriteInput("frames/frame-1.jpg", Pattern(64));
                Assert.Equal(written, files.CandidateLocator(root.Activation, Frame("frame-1",
                    "frames/frame-1.jpg")), StringComparer.OrdinalIgnoreCase);
                //◆ Scope:        Check the candidate's deterministic location, including a candidate absent from disk,
                //◆               and its agreement with reclamation containment.
                string absent = files.CandidateLocator(root.Activation, Frame("frame-9",
                    "frames/frame-9.jpg"));
                Assert.NotNull(absent);
                Assert.False(File.Exists(absent));
                Assert.Equal(Disposition.Absent, files.RemoveCompletedInput(root.Activation, Frame("frame-1",
                    "frames/frame-1.jpg"), Completed("job-7"), Healthy(), CancellationToken.None).Absence);
                Assert.False(File.Exists(written));
            });
        }

        [Fact]
        public void CandidateLocator_NamesNothing_ForForeignRootsEscapingOrIncompleteReferences()
        {
            OwnedWorkRoot.Run(root =>
            {
                var files = new WorkFiles(root.Root, TimeProvider.System);
                Assert.Null(files.CandidateLocator(root.Foreign, Frame("frame-1", "frames/frame-1.jpg")));
                Assert.Null(files.CandidateLocator(root.Activation, Frame("frame-1", "../outside.jpg")));
                Assert.Null(files.CandidateLocator(root.Activation, Frame("frame-1", "frames/../../outside.jpg")));
                Assert.Null(files.CandidateLocator(root.Activation,
                    Frame("frame-1", Path.Combine(root.Sibling, "outside.jpg"))));
                Assert.Null(files.CandidateLocator(root.Activation, Frame("", "frames/frame-1.jpg")));
                Assert.Null(files.CandidateLocator(root.Activation, Frame("frame-1", "frames/")));
                Assert.Null(files.CandidateLocator(root.Activation, null));
                Assert.Null(files.CandidateLocator(null, Frame("frame-1", "frames/frame-1.jpg")));
                Assert.NotNull(files.CandidateLocator(root.Activation, Frame("frame-1", "frames/frame-1.jpg")));
            });
        }

        [Fact]
        public void WorkFiles_RefusesConstruction_WithoutATimeProvider()
        {
            Assert.Throws<ArgumentNullException>(
                () => { _ = new WorkFiles(new StorageRoot("C:\\unreached-work-root"), null); });
        }

        //◆ Scope:
        //◆   Covers:     Check exact source and destination bytes, the accepted binding and retained source
        //◆               preservation for a 200 KiB payload.
        //◆   Excludes:   Whether the mechanism used bounded streaming rather than one whole-payload operation.
        [Fact]
        public void CopyRetainedArtifact_CopiesTheExactQualifiedBytesIntoTheStage_AndBindsTheAcceptedContent()
        {
            OwnedWorkRoot.Run(root =>
            {
                byte[] bytes = Pattern(200 * 1024);
                string source = root.WriteInput("videos/job-7-attempt-3.mp4", bytes);
                root.CreateStage();
                var accepted = new ContentBinding(bytes.Length, Sha256(bytes));
                OutputPublicationAnswer answer = new WorkFiles(root.Root, TimeProvider.System).CopyRetainedArtifact(
                    root.Activation,
                    Payload("videos/job-7-attempt-3.mp4", accepted, VideoRules.Mp4V2RuleId),
                    root.StageRoot, Healthy(), CancellationToken.None);
                Assert.Equal(OutputPublicationStanding.Published, answer.Standing);
                Assert.Equal("videos/job-7-attempt-3.mp4", answer.RelativePath);
                Assert.Same(accepted, answer.Content);
                Assert.Equal(bytes, File.ReadAllBytes(root.Staged("videos/job-7-attempt-3.mp4")));
                Assert.Equal(bytes, File.ReadAllBytes(source));
            });
        }

        //◆ Scope:        Check the configured destination's finite path profile and pre-effect refusal of an overlong
        //◆               staged file, with a healthy shorter control.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Bracket the composed file while keeping the staged directory within its separate limit.
        //◇   Because:    The fixture's shorter id and relative path add 52 characters. The production 64-character id
        //◇               and digest leaf add 215, giving the supported 44-character destination profile.
        [Fact]
        public void CopyRetainedArtifact_RefusesAnOverLongDestination_BeforeAnyEffect_AndServesAShortOne()
        {
            OwnedWorkRoot.Run(root =>
            {
                byte[] bytes = Pattern(2048);
                string source = root.WriteInput("videos/job-7-attempt-3.mp4", bytes);
                var accepted = new ContentBinding(bytes.Length, Sha256(bytes));
                QualifiedArtifact payload = Payload("videos/job-7-attempt-3.mp4", accepted,
                    VideoRules.Mp4V2RuleId);
                var files = new WorkFiles(root.Root, TimeProvider.System);
                string distant = root.CreateRootOfLength(212);
                StorageRoot overLong = files.PublicationStage(root.Activation, distant);
                Assert.NotNull(overLong);
                OutputPublicationAnswer refused = files.CopyRetainedArtifact(root.Activation, payload, overLong,
                    Healthy(), CancellationToken.None);
                Assert.Equal(OutputPublicationStanding.Refused, refused.Standing);
                Assert.Null(refused.Content);
                Assert.False(Directory.Exists(overLong.Identity),
                    "an over-long destination must establish no stage: " + overLong.Identity);
                Assert.Equal(bytes, File.ReadAllBytes(source));
                root.CreateStage();
                Assert.Equal(OutputPublicationStanding.Published, files.CopyRetainedArtifact(root.Activation,
                    payload, root.StageRoot, Healthy(), CancellationToken.None).Standing);
                Assert.Equal(bytes, File.ReadAllBytes(root.Staged("videos/job-7-attempt-3.mp4")));
            });
        }

        //◆ Scope:
        //◆   Covers:     The shipping video paths at the producing root limits. A 64-character execution ID under a
        //◆               118-character root gets a real scratch and published output, and under a distinct
        //◆               44-character destination a real staged video and published namespace. One more character
        //◆               on either root establishes no locator, directory or payload.
        //◆   Excludes:   The encoder. A direct write at the issued locator stands in for its output.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Expect the scratch, local output and staged video at exactly 259 characters.
        //◇   Because:    They add 141, 141 and 215 characters to their roots, so 118 and 44 are the longest roots
        //◇               whose files stay inside the platform bound. A shorter specimen ID would test another bound.
        [Fact]
        public void WorkFiles_CreatesTheShippingVideoPaths_AtRootsOf118And44_AndNothingOneCharacterBeyond()
        {
            OwnedWorkRoot.Run(root =>
            {
                string data = AtLength(root.CreateRootOfLength(118), 118);
                string beyond = AtLength(root.CreateRootOfLength(119), 119);
                string destination = AtLength(root.CreateDestinationOfLength(44), 44);
                string far = AtLength(root.CreateDestinationOfLength(45), 45);
                string execution = ExecutionIdentity.BindInvocation(new StorageRoot(data), "invocation-limits")
                    .ExecutionId.ToLowerInvariant();
                Assert.Equal(64, execution.Length);
                ActivationSnapshot activation = root.ActivationFor(data, execution);
                var files = new WorkFiles(new StorageRoot(data), TimeProvider.System);
                string leaf = Leaf("job-7", "attempt-3");

                string scratch = files.VideoScratch(activation, Job("job-7"), "attempt-3", Healthy(),
                    CancellationToken.None);
                Assert.Equal(Path.Combine(data, execution, ".video", leaf), scratch);
                Assert.Equal(259, scratch.Length);
                byte[] bytes = Pattern(4096);
                File.WriteAllBytes(scratch, bytes);
                var accepted = new ContentBinding(bytes.Length, Sha256(bytes));
                OutputPublicationAnswer output = files.PublishNoReplace(activation, Job("job-7"), "attempt-3",
                    new VerifiedVideoCandidate(scratch, accepted), Healthy(), CancellationToken.None);
                Assert.Equal(OutputPublicationStanding.Published, output.Standing);
                Assert.Equal(Relative("job-7", "attempt-3"), output.RelativePath);
                string local = Path.Combine(data, execution, "videos", leaf);
                Assert.Equal(259, local.Length);
                Assert.Equal(bytes, File.ReadAllBytes(local));

                QualifiedArtifact video = Payload(output.RelativePath, accepted, VideoRules.Mp4V2RuleId);
                StorageRoot stage = files.PublicationStage(activation, destination);
                Assert.Equal(OutputPublicationStanding.Published, files.CopyRetainedArtifact(activation, video, stage,
                    Healthy(), CancellationToken.None).Standing);
                string staged = Path.Combine(stage.Identity, execution, "videos", leaf);
                Assert.Equal(259, staged.Length);
                Assert.Equal(bytes, File.ReadAllBytes(staged));
                Assert.Equal(OutputPublicationStanding.Published, files.PublishStagedNamespace(activation, stage,
                    destination, Healthy(), CancellationToken.None).Standing);
                Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(destination, execution, "videos", leaf)));

                Assert.Null(new WorkFiles(new StorageRoot(beyond), TimeProvider.System).VideoScratch(
                    root.ActivationFor(beyond, execution), Job("job-7"), "attempt-3", Healthy(),
                    CancellationToken.None));
                Assert.False(Directory.Exists(Path.Combine(beyond, execution)));
                StorageRoot farStage = files.PublicationStage(activation, far);
                OutputPublicationAnswer refused = files.CopyRetainedArtifact(activation, video, farStage, Healthy(),
                    CancellationToken.None);
                Assert.Equal(OutputPublicationStanding.Refused, refused.Standing);
                Assert.False(Directory.Exists(farStage.Identity), "a 45-character destination established a stage");
                Assert.Equal(bytes, File.ReadAllBytes(local));
            });
        }

        //◆ Invariant:    The decisive root length is asserted on the canonical text, not taken from the arrangement.
        private static string AtLength(string rootPath, int length)
        {
            Assert.Equal(length, Path.GetFullPath(rootPath).TrimEnd('\\').Length);
            return rootPath;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Discard the partial copied file before retry.
        //◇   Because:    A stale file would make a healthy retry appear to collide with itself.
        [Fact]
        public void CopyRetainedArtifact_RefusesAChangedPayload_LeavesNoPartialStageFile_AndThenCopiesIt()
        {
            OwnedWorkRoot.Run(root =>
            {
                byte[] bytes = Pattern(100 * 1024);
                root.WriteInput("stills/still-1.jpg", bytes);
                root.CreateStage();
                var files = new WorkFiles(root.Root, TimeProvider.System);
                var changed = new[]
                {
                    new ContentBinding(bytes.Length, Sha256(Pattern(64))),
                    new ContentBinding(bytes.Length - 1, Sha256(bytes)),
                    new ContentBinding(bytes.Length + 1, Sha256(bytes)),
                };
                for (int i = 0; i < changed.Length; i++)
                {
                    OutputPublicationAnswer answer = files.CopyRetainedArtifact(root.Activation,
                        Payload("stills/still-1.jpg", changed[i], RepresentationRules.JpegV1RuleId),
                        root.StageRoot, Healthy(), CancellationToken.None);
                    Assert.True(answer.Standing == OutputPublicationStanding.Refused,
                        "changed binding " + i + " answered " + answer.Standing);
                    Assert.Null(answer.Content);
                    Assert.False(File.Exists(root.Staged("stills/still-1.jpg")));
                }
                var accepted = new ContentBinding(bytes.Length, Sha256(bytes));
                Assert.Equal(OutputPublicationStanding.Published, files.CopyRetainedArtifact(root.Activation,
                    Payload("stills/still-1.jpg", accepted, RepresentationRules.JpegV1RuleId), root.StageRoot,
                    Healthy(), CancellationToken.None).Standing);
                Assert.Equal(bytes, File.ReadAllBytes(root.Staged("stills/still-1.jpg")));
            });
        }

        //◆ Scope:
        //◆   Covers:     Refuse unadmitted rules, including the retired layout id, foreign or escaping inputs, and
        //◆               missing content or stage bindings, each with the retained input still in place. Verify an
        //◆               admitted copy and the exact JPEG and MP4 identifiers.
        //◆   Excludes:   Detection of semantic changes that keep the same identifier.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Spell the retired layout id as a literal, with an otherwise valid binding and stage.
        //◇   Because:    No constant names it any more, and a prefix written before it was retired can still record
        //◇               it. This gate is reachable through the public copy with a recorded artifact, whose
        //◇               constructor restricts no rule, so the encoder's own refusal cannot stand for this one.
        [Fact]
        public void CopyRetainedArtifact_RefusesUnqualifiedForeignOrEscapingPayloads_AndThenCopiesAHealthyOne()
        {
            Assert.Equal("jpeg-decoded-facts-v1", RepresentationRules.JpegV1RuleId);
            Assert.Equal("mp4-mega-encoder-layout-v2", VideoRules.Mp4V2RuleId);
            OwnedWorkRoot.Run(root =>
            {
                byte[] bytes = Pattern(512);
                string source = root.WriteInput("videos/job-7-attempt-3.mp4", bytes);
                root.CreateStage();
                var accepted = new ContentBinding(bytes.Length, Sha256(bytes));
                var files = new WorkFiles(root.Root, TimeProvider.System);
                string relative = "videos/job-7-attempt-3.mp4";
                var refused = new[]
                {
                    files.CopyRetainedArtifact(root.Activation, Payload(relative, accepted, "frame-not-qualified"), root.StageRoot, Healthy(), CancellationToken.None),
                    files.CopyRetainedArtifact(root.Activation, Payload(relative, accepted, null), root.StageRoot, Healthy(), CancellationToken.None),
                    files.CopyRetainedArtifact(root.Activation, Payload(relative, accepted, "mp4-mega-encoder-layout-v1"), root.StageRoot, Healthy(), CancellationToken.None),
                    files.CopyRetainedArtifact(root.Foreign, Payload(relative, accepted, VideoRules.Mp4V2RuleId), root.StageRoot, Healthy(), CancellationToken.None),
                    files.CopyRetainedArtifact(root.Activation, Payload("../escape.mp4", accepted, VideoRules.Mp4V2RuleId), root.StageRoot, Healthy(), CancellationToken.None),
                    files.CopyRetainedArtifact(root.Activation, Payload(relative, null, VideoRules.Mp4V2RuleId), root.StageRoot, Healthy(), CancellationToken.None),
                    files.CopyRetainedArtifact(root.Activation, Payload(relative, accepted, VideoRules.Mp4V2RuleId), root.ForeignStageRoot, Healthy(), CancellationToken.None),
                    files.CopyRetainedArtifact(root.Activation, Payload(relative, accepted, VideoRules.Mp4V2RuleId), null, Healthy(), CancellationToken.None),
                };
                for (int i = 0; i < refused.Length; i++)
                {
                    Assert.True(refused[i].Standing == OutputPublicationStanding.Refused,
                        "refusal " + i + " answered " + refused[i].Standing);
                    Assert.Null(refused[i].Content);
                }
                Assert.Empty(Directory.GetFileSystemEntries(root.StagePath));
                Assert.False(Directory.Exists(root.ForeignStagePath));
                //◆ Invariant:    A refused copy leaves the retained input exactly where it stands: no refusal above
                //◆               may pass by withdrawing the bytes it would not copy.
                Assert.True(File.Exists(source));
                Assert.Equal(bytes, File.ReadAllBytes(source));
                Assert.Equal(OutputPublicationStanding.Published, files.CopyRetainedArtifact(root.Activation,
                    Payload(relative, accepted, VideoRules.Mp4V2RuleId), root.StageRoot, Healthy(),
                    CancellationToken.None).Standing);
            });
        }

        [Fact]
        public void CopyRetainedArtifact_SubmitsNothing_WhenTheCutHasAlreadyEnded()
        {
            OwnedWorkRoot.Run(root =>
            {
                byte[] bytes = Pattern(512);
                root.WriteInput("videos/job-7-attempt-3.mp4", bytes);
                root.CreateStage();
                QualifiedArtifact payload = Payload("videos/job-7-attempt-3.mp4",
                    new ContentBinding(bytes.Length, Sha256(bytes)), VideoRules.Mp4V2RuleId);
                var files = new WorkFiles(root.Root, TimeProvider.System);
                Assert.Equal(OutputPublicationStanding.Expired, files.CopyRetainedArtifact(root.Activation,
                    payload, root.StageRoot, Lapsed, CancellationToken.None).Standing);
                using (var withdrawn = new CancellationTokenSource())
                {
                    withdrawn.Cancel();
                    Assert.Equal(OutputPublicationStanding.Cancelled, files.CopyRetainedArtifact(root.Activation,
                        payload, root.StageRoot, Healthy(), withdrawn.Token).Standing);
                }
                Assert.Empty(Directory.GetFileSystemEntries(root.StagePath));
                Assert.Equal(OutputPublicationStanding.Published, files.CopyRetainedArtifact(root.Activation,
                    payload, root.StageRoot, Healthy(), CancellationToken.None).Standing);
            });
        }

        //◆ Scope:        Check one execution-directory rename makes the staged payloads visible together. Releasing the
        //◆               emptied stage shell preserves the publication.
        [Fact]
        public void PublishStagedNamespace_MakesTheWholeFilledStageVisibleAtOnce()
        {
            OwnedWorkRoot.Run(root =>
            {
                root.CreateStage();
                root.WriteStaged("videos/job-7-attempt-3.mp4", Pattern(128));
                root.WriteStaged("commands.mrf", Pattern(64));
                Assert.False(Directory.Exists(root.NamespacePath));
                OutputPublicationAnswer answer = new WorkFiles(root.Root, TimeProvider.System)
                    .PublishStagedNamespace(root.Activation, root.StageRoot, root.Destination, Healthy(),
                        CancellationToken.None);
                Assert.Equal(OutputPublicationStanding.Published, answer.Standing);
                Assert.Equal("exec-01", answer.RelativePath);
                Assert.Null(answer.Content);
                Assert.Equal(Pattern(128),
                    File.ReadAllBytes(Path.Combine(root.NamespacePath, "videos", "job-7-attempt-3.mp4")));
                Assert.Equal(Pattern(64), File.ReadAllBytes(Path.Combine(root.NamespacePath, "commands.mrf")));
                Assert.True(Directory.Exists(root.StagePath),
                    "the emptied stage shell belongs to the caller, so publication must not remove it");
                Assert.Empty(Directory.GetFileSystemEntries(root.StagePath));
                Assert.Equal(Disposition.Absent, new WorkFiles(root.Root, TimeProvider.System)
                    .RemovePublicationStage(root.Activation, root.StageRoot, root.Destination, Healthy(),
                        CancellationToken.None));
                Assert.False(Directory.Exists(root.StagePath));
                Assert.Equal(Pattern(64), File.ReadAllBytes(Path.Combine(root.NamespacePath, "commands.mrf")));
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Arrange the staged payload's own filename as after a lost copy acknowledgement.
        //◇   Because:    The exact accepted bytes converge while differing bytes are refused and preserved.
        [Fact]
        public void CopyRetainedArtifact_ConvergesOnItsOwnAlreadyStagedPayload_AndRefusesADifferentOne()
        {
            OwnedWorkRoot.Run(root =>
            {
                byte[] bytes = Pattern(4096);
                root.WriteInput("videos/job-7-attempt-3.mp4", bytes);
                var accepted = new ContentBinding(bytes.Length, Sha256(bytes));
                QualifiedArtifact payload = Payload("videos/job-7-attempt-3.mp4", accepted,
                    VideoRules.Mp4V2RuleId);
                var files = new WorkFiles(root.Root, TimeProvider.System);
                root.CreateStage();
                root.WriteStaged("videos/job-7-attempt-3.mp4", bytes);
                OutputPublicationAnswer converged = files.CopyRetainedArtifact(root.Activation, payload,
                    root.StageRoot, Healthy(), CancellationToken.None);
                Assert.Equal(OutputPublicationStanding.Published, converged.Standing);
                Assert.Same(accepted, converged.Content);
                Assert.Equal(bytes, File.ReadAllBytes(root.Staged("videos/job-7-attempt-3.mp4")));

                byte[] foreign = Pattern(777);
                root.WriteStaged("stills/still-1.jpg", foreign);
                OutputPublicationAnswer refused = files.CopyRetainedArtifact(root.Activation,
                    Payload("stills/still-1.jpg", new ContentBinding(bytes.Length, Sha256(bytes)),
                        RepresentationRules.JpegV1RuleId),
                    root.StageRoot, Healthy(), CancellationToken.None);
                Assert.Equal(OutputPublicationStanding.Refused, refused.Standing);
                Assert.Null(refused.Content);
                Assert.Equal(foreign, File.ReadAllBytes(root.Staged("stills/still-1.jpg")));
            });
        }

        //◆ Scope:        Clean up the partial stage, then copy all payloads into a fresh stage and publish without
        //◆               modifying the previous namespace during stage release.
        [Fact]
        public void RemovePublicationStage_ClearsItsOwnPartialStage_SoAFreshCopyCompletesAndPublishes()
        {
            OwnedWorkRoot.Run(root =>
            {
                byte[] video = Pattern(2048);
                byte[] still = Pattern(512);
                root.WriteInput("videos/job-7-attempt-3.mp4", video);
                root.WriteInput("stills/still-1.jpg", still);
                var files = new WorkFiles(root.Root, TimeProvider.System);
                root.CreateStage();
                root.WriteStaged("commands.mrf", Pattern(64));
                root.WriteStaged("videos/job-7-attempt-3.mp4", video);
                Assert.True(File.Exists(root.Staged("videos/job-7-attempt-3.mp4")));

                Assert.Equal(Disposition.Absent, files.RemovePublicationStage(root.Activation, root.StageRoot,
                    root.Destination, Healthy(), CancellationToken.None));
                Assert.False(Directory.Exists(root.StagePath));

                root.CreateStage();
                root.WriteStaged("commands.mrf", Pattern(64));
                Assert.Equal(OutputPublicationStanding.Published, files.CopyRetainedArtifact(root.Activation,
                    Payload("videos/job-7-attempt-3.mp4", new ContentBinding(video.Length, Sha256(video)),
                        VideoRules.Mp4V2RuleId),
                    root.StageRoot, Healthy(), CancellationToken.None).Standing);
                Assert.Equal(OutputPublicationStanding.Published, files.CopyRetainedArtifact(root.Activation,
                    Payload("stills/still-1.jpg", new ContentBinding(still.Length, Sha256(still)),
                        RepresentationRules.JpegV1RuleId),
                    root.StageRoot, Healthy(), CancellationToken.None).Standing);
                Assert.Equal(OutputPublicationStanding.Published, files.PublishStagedNamespace(root.Activation,
                    root.StageRoot, root.Destination, Healthy(), CancellationToken.None).Standing);
                Assert.Equal(video, File.ReadAllBytes(Path.Combine(root.NamespacePath, "videos",
                    "job-7-attempt-3.mp4")));
                Assert.Equal(still, File.ReadAllBytes(Path.Combine(root.NamespacePath, "stills",
                    "still-1.jpg")));
                Assert.Equal(Disposition.Absent, files.RemovePublicationStage(root.Activation, root.StageRoot,
                    root.Destination, Healthy(), CancellationToken.None));
                Assert.True(Directory.Exists(root.NamespacePath));
            });
        }

        //◆ Scope:        Check read-only observation of exact published bytes. Missing paths, different binding or
        //◆               elapsed cuts supply no binding.
        [Fact]
        public void VerifyPublishedPayload_ObservesTheExactBytes_AndEstablishesNothingItCannotRead()
        {
            OwnedWorkRoot.Run(root =>
            {
                byte[] bytes = Pattern(8192);
                var accepted = new ContentBinding(bytes.Length, Sha256(bytes));
                QualifiedArtifact payload = Payload("videos/job-7-attempt-3.mp4", accepted,
                    VideoRules.Mp4V2RuleId);
                var files = new WorkFiles(root.Root, TimeProvider.System);
                Assert.Equal(Disposition.Absent, files.VerifyPublishedPayload(root.Activation, payload,
                    root.Destination, Healthy(), CancellationToken.None));
                Assert.False(Directory.Exists(root.NamespacePath));
                root.WriteNamespace("videos\\job-7-attempt-3.mp4", bytes);
                Assert.Equal(Disposition.Observed, files.VerifyPublishedPayload(root.Activation, payload,
                    root.Destination, Healthy(), CancellationToken.None));
                Assert.Equal(Disposition.Absent, files.VerifyPublishedPayload(root.Activation,
                    Payload("videos/job-7-attempt-3.mp4", new ContentBinding(bytes.Length, Sha256(Pattern(64))),
                        VideoRules.Mp4V2RuleId),
                    root.Destination, Healthy(), CancellationToken.None));
                Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(root.NamespacePath, "videos",
                    "job-7-attempt-3.mp4")));
                Assert.Equal(Disposition.Unavailable, files.VerifyPublishedPayload(root.Activation, payload,
                    root.Destination, Lapsed, CancellationToken.None));
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Leave a payload absent from an already-present namespace.
        //◇   Because:    No-replace publication must preserve that namespace rather than merging or repairing it.
        [Fact]
        public void PublishStagedNamespace_AnswersAlreadyPresent_AndKeepsBothTheNamespaceAndTheStage()
        {
            OwnedWorkRoot.Run(root =>
            {
                root.CreateStage();
                root.WriteStaged("videos/job-7-attempt-3.mp4", Pattern(128));
                root.WriteNamespace("already-there.txt", Pattern(16));
                OutputPublicationAnswer answer = new WorkFiles(root.Root, TimeProvider.System)
                    .PublishStagedNamespace(root.Activation, root.StageRoot, root.Destination, Healthy(),
                        CancellationToken.None);
                Assert.Equal(OutputPublicationStanding.AlreadyPresent, answer.Standing);
                Assert.Null(answer.Content);
                Assert.Equal(Pattern(16), File.ReadAllBytes(Path.Combine(root.NamespacePath, "already-there.txt")));
                Assert.False(File.Exists(Path.Combine(root.NamespacePath, "videos", "job-7-attempt-3.mp4")));
                Assert.True(File.Exists(root.Staged("videos/job-7-attempt-3.mp4")));
            });
        }

        [Fact]
        public void PublishStagedNamespace_RefusesAnyStageThatIsNotThisExecutionsSiblingUnderTheDestination()
        {
            OwnedWorkRoot.Run(root =>
            {
                root.CreateStage();
                root.WriteStaged("videos/job-7-attempt-3.mp4", Pattern(128));
                var files = new WorkFiles(root.Root, TimeProvider.System);
                var refused = new[]
                {
                    files.PublishStagedNamespace(root.Activation, root.ForeignStageRoot, root.Destination, Healthy(), CancellationToken.None),
                    files.PublishStagedNamespace(root.Activation, new StorageRoot(root.NamespacePath), root.Destination, Healthy(), CancellationToken.None),
                    files.PublishStagedNamespace(root.Activation, root.StageRoot, root.Path, Healthy(), CancellationToken.None),
                    files.PublishStagedNamespace(root.Activation, root.StageRoot, null, Healthy(), CancellationToken.None),
                    files.PublishStagedNamespace(root.Foreign, root.StageRoot, root.Destination, Healthy(), CancellationToken.None),
                };
                for (int i = 0; i < refused.Length; i++)
                    Assert.True(refused[i].Standing == OutputPublicationStanding.Refused,
                        "refusal " + i + " answered " + refused[i].Standing);
                Assert.False(Directory.Exists(root.NamespacePath));
                Assert.True(File.Exists(root.Staged("videos/job-7-attempt-3.mp4")));
                Assert.Equal(OutputPublicationStanding.Expired, files.PublishStagedNamespace(root.Activation,
                    root.StageRoot, root.Destination, Lapsed, CancellationToken.None).Standing);
                Assert.False(Directory.Exists(root.NamespacePath));
                Assert.Equal(OutputPublicationStanding.Published, files.PublishStagedNamespace(root.Activation,
                    root.StageRoot, root.Destination, Healthy(), CancellationToken.None).Standing);
            });
        }

        [Fact]
        public void RemovePublicationStage_RemovesOnlyItsOwnStage_KeepingEverySibling()
        {
            OwnedWorkRoot.Run(root =>
            {
                root.CreateStage();
                root.WriteStaged("videos/job-7-attempt-3.mp4", Pattern(128));
                string otherStage = root.WriteBesideDestination(".staging-exec-02", "payload.mp4", Pattern(8));
                string published = root.WriteNamespace("already-there.txt", Pattern(16));
                Disposition absence = new WorkFiles(root.Root, TimeProvider.System).RemovePublicationStage(
                    root.Activation, root.StageRoot, root.Destination, Healthy(), CancellationToken.None);
                Assert.Equal(Disposition.Absent, absence);
                Assert.False(Directory.Exists(root.StagePath));
                //◆ Scope:        Check stage cleanup preserves another execution's stage and this execution's published
                //◆               namespace.
                Assert.True(File.Exists(otherStage));
                Assert.True(File.Exists(published));
            });
        }

        [Fact]
        public void RemovePublicationStage_RefusesForeignOrUncontainedFolders_AndConvergesOnItsOwnAbsentStage()
        {
            OwnedWorkRoot.Run(root =>
            {
                root.CreateStage();
                root.WriteStaged("videos/job-7-attempt-3.mp4", Pattern(128));
                string otherStage = root.WriteBesideDestination(".staging-exec-02", "payload.mp4", Pattern(8));
                string published = root.WriteNamespace("already-there.txt", Pattern(16));
                var files = new WorkFiles(root.Root, TimeProvider.System);
                var refused = new[]
                {
                    files.RemovePublicationStage(root.Activation, root.ForeignStageRoot, root.Destination, Healthy(), CancellationToken.None),
                    files.RemovePublicationStage(root.Activation, new StorageRoot(root.NamespacePath), root.Destination, Healthy(), CancellationToken.None),
                    files.RemovePublicationStage(root.Activation, new StorageRoot(root.Destination), root.Destination, Healthy(), CancellationToken.None),
                    files.RemovePublicationStage(root.Activation, root.StageRoot, root.Path, Healthy(), CancellationToken.None),
                    files.RemovePublicationStage(root.Foreign, root.StageRoot, root.Destination, Healthy(), CancellationToken.None),
                    files.RemovePublicationStage(root.Activation, root.StageRoot, root.Destination, Lapsed, CancellationToken.None),
                };
                for (int i = 0; i < refused.Length; i++)
                    Assert.True(refused[i] == Disposition.Unavailable,
                        "refusal " + i + " answered " + refused[i]);
                Assert.True(File.Exists(root.Staged("videos/job-7-attempt-3.mp4")));
                Assert.True(File.Exists(otherStage));
                Assert.True(File.Exists(published));
                Assert.True(Directory.Exists(root.Destination));
                Assert.Equal(Disposition.Absent, files.RemovePublicationStage(root.Activation, root.StageRoot,
                    root.Destination, Healthy(), CancellationToken.None));
                Assert.Equal(Disposition.Absent, files.RemovePublicationStage(root.Activation, root.StageRoot,
                    root.Destination, Healthy(), CancellationToken.None));
            });
        }

        private static QualifiedArtifact Payload(string relativePath, ContentBinding content,
            string qualificationRule)
        {
            return new QualifiedArtifact("artifact-1", "job-7", null, "retained", qualificationRule, relativePath,
                content, "source-digest", null);
        }

        //◆ Invariant:    The case computes the digest independently from the bytes it wrote.
        private static string Sha256(byte[] bytes)
        {
            const string digits = "0123456789abcdef";
            byte[] hash;
            using (var sha = new SHA256Managed()) { hash = sha.ComputeHash(bytes, 0, bytes.Length); }
            char[] text = new char[hash.Length * 2];
            for (int i = 0; i < hash.Length; i++)
            {
                text[2 * i] = digits[hash[i] >> 4];
                text[2 * i + 1] = digits[hash[i] & 0xF];
            }
            return new string(text);
        }

        private static MonotonicCut Healthy()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30));
        }

        private static readonly MonotonicCut Lapsed = new MonotonicCut(0, TimeSpan.Zero);

        private static VideoJob Job(string jobId)
        {
            return new VideoJob(jobId, "profile-digest", "clock-domain-1", 10, 20, ImmutableArray<string>.Empty);
        }

        private static FrameReference Frame(string identity, string relativePath)
        {
            return new FrameReference(identity, relativePath, new ContentBinding(32, "frame-digest"), null, null,
                null, FrameRepresentation.Observed, 1);
        }

        private static JobProgress Completed(string jobId)
        {
            return Progress(jobId, JobStanding.Completed, Artifact(jobId));
        }

        private static JobProgress Progress(string jobId, JobStanding standing, QualifiedArtifact output)
        {
            return new JobProgress(jobId, "attempt-3", standing, null, null, null, output, null);
        }

        private static QualifiedArtifact Artifact(string jobId)
        {
            return new QualifiedArtifact("artifact-1", jobId, null, "video", "qualification-rule-1",
                "videos/" + jobId + "-attempt-3.mp4", new ContentBinding(4096, "output-digest"), "source-digest",
                null);
        }

        private static byte[] Pattern(int length)
        {
            byte[] bytes = new byte[length];
            for (int i = 0; i < length; i++) bytes[i] = (byte)(i * 31 + (i >> 8));
            return bytes;
        }

        //◆ Scope:
        //◆   Covers:     Own one isolated TEMP tree and its named siblings. Keep primary and independent cleanup
        //◆               faults together.
        //◆   Excludes:   Writing to the build output.
        private sealed class OwnedWorkRoot
        {
            internal static void Run(Action<OwnedWorkRoot> body)
            {
                var root = new OwnedWorkRoot();
                Exception primary = null;
                try { body(root); }
                catch (Exception error) { primary = error; }
                try { root.End(); }
                catch (Exception cleanup)
                {
                    if (primary != null) throw new AggregateException(primary, cleanup);
                    throw;
                }
                if (primary != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(primary).Throw();
            }

            private const string Prefix = "workfiles-";
            private const string DestinationPrefix = "wf";
            private const string ExecutionId = "exec-01";
            private readonly string _output;
            private readonly List<string> _destinations = new List<string>();
            private bool _disposed;

            internal OwnedWorkRoot()
            {
                _output = IsolatedOutput();
                string identity = Guid.NewGuid().ToString("N").Substring(0, 12);
                Path = System.IO.Path.Combine(_output, Prefix + identity);
                Root = new StorageRoot(Path);
                Activation = Snapshot(Root);
                ForeignPath = System.IO.Path.Combine(_output, Prefix + "foreign-" + identity);
                Foreign = Snapshot(new StorageRoot(ForeignPath));
                MissingPath = System.IO.Path.Combine(_output, Prefix + "absent-" + identity);
                MissingRoot = new StorageRoot(MissingPath);
                MissingActivation = Snapshot(MissingRoot);
                foreach (string path in new[] { Path, Sibling, ForeignPath, MissingPath })
                    if (Directory.Exists(path) || File.Exists(path))
                        throw new InvalidOperationException("owned work path already exists: " + path);
                Directory.CreateDirectory(Path);
            }

            internal string Path { get; }
            internal StorageRoot Root { get; }
            internal ActivationSnapshot Activation { get; }
            internal ActivationSnapshot Foreign { get; }
            internal string ForeignPath { get; }
            internal string MissingPath { get; }
            internal StorageRoot MissingRoot { get; }
            internal ActivationSnapshot MissingActivation { get; }

            internal string ScratchFolder
            {
                get { return System.IO.Path.Combine(Path, ExecutionId, ".video"); }
            }

            internal string Sibling { get { return Path + "x"; } }

            internal string Destination { get { return System.IO.Path.Combine(Sibling, "configured"); } }

            internal string StagePath { get { return System.IO.Path.Combine(Destination, ".staging-" + ExecutionId); } }

            internal string NamespacePath { get { return System.IO.Path.Combine(Destination, ExecutionId); } }

            internal StorageRoot StageRoot { get { return new StorageRoot(StagePath); } }

            internal string ForeignStagePath { get { return System.IO.Path.Combine(Destination, ".staging-exec-99"); } }

            internal StorageRoot ForeignStageRoot { get { return new StorageRoot(ForeignStagePath); } }

            internal void CreateStage() { Directory.CreateDirectory(StagePath); }

            //◆ Invariant:    A staged relative path is rooted in this execution's own directory inside its private
            //◆               stage.
            internal string Staged(string relativePath)
            {
                return System.IO.Path.Combine(StagePath, ExecutionId, relativePath.Replace('/', '\\'));
            }

            internal string WriteStaged(string relativePath, byte[] bytes)
            {
                return Write(Staged(relativePath), bytes);
            }

            internal string WriteNamespace(string name, byte[] bytes)
            {
                return Write(System.IO.Path.Combine(NamespacePath, name), bytes);
            }

            internal string WriteBesideDestination(string folder, string name, byte[] bytes)
            {
                return Write(System.IO.Path.Combine(Destination, folder, name), bytes);
            }

            internal string PublishedFolder { get { return System.IO.Path.Combine(Path, ExecutionId, "videos"); } }

            internal string InputFolder { get { return System.IO.Path.Combine(Path, ExecutionId, "frames"); } }

            internal string Published(string name) { return System.IO.Path.Combine(PublishedFolder, name); }

            internal string WriteScratch(string name, byte[] bytes)
            {
                return Write(System.IO.Path.Combine(Path, ExecutionId, "scratch", name), bytes);
            }

            internal string WritePublished(string name, byte[] bytes) { return Write(Published(name), bytes); }

            internal string WriteInput(string relativePath, byte[] bytes)
            {
                return Write(System.IO.Path.Combine(Path, ExecutionId, relativePath.Replace('/', '\\')), bytes);
            }

            internal string WriteBeside(string name, byte[] bytes)
            {
                return Write(System.IO.Path.Combine(Sibling, name), bytes);
            }

            internal string WriteAt(string file, byte[] bytes) { return Write(file, bytes); }

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Create exact-length roots inside the case-owned tree.
            //◇   Because:    The path-bound cases can bracket the composed length without naming ambient files.
            internal string CreateRootOfLength(int length)
            {
                int pad = length - Path.Length - 1;
                if (pad < 1)
                    throw new InvalidOperationException("this case's own root is already that long: " + Path);
                string deep = System.IO.Path.Combine(Path, new string('d', pad));
                Directory.CreateDirectory(deep);
                return deep;
            }

            internal ActivationSnapshot ActivationFor(string rootPath)
            {
                return Snapshot(new StorageRoot(rootPath));
            }

            internal ActivationSnapshot ActivationFor(string rootPath, string executionId)
            {
                return Snapshot(new StorageRoot(rootPath), executionId);
            }

            //◆ Precondition:
            //◆   Requires:   Process TEMP leaves room for a fresh leaf at the requested full length.
            //◆   By:         Fail the arrangement instead of shortening the destination.
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Create a destination directly under process TEMP, owned and removed by this case.
            //◇   Because:    This case tree is too deep for a 44-character destination under an ordinary profile TEMP.
            internal string CreateDestinationOfLength(int length)
            {
                string temp = TempParent();
                int pad = length - temp.Length - 1 - DestinationPrefix.Length;
                if (pad < 1)
                    throw new InvalidOperationException("process TEMP leaves no " + length + "-character destination: "
                        + temp);
                string leaf = (Guid.NewGuid().ToString("N") + new string('p', pad)).Substring(0, pad);
                string destination = System.IO.Path.Combine(temp, DestinationPrefix + leaf);
                if (Directory.Exists(destination) || File.Exists(destination))
                    throw new InvalidOperationException("the fresh destination already exists: " + destination);
                _destinations.Add(destination);
                Directory.CreateDirectory(destination);
                return destination;
            }

            private static string Write(string file, byte[] bytes)
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
                File.WriteAllBytes(file, bytes);
                return file;
            }

            private static ActivationSnapshot Snapshot(StorageRoot root)
            {
                return Snapshot(root, ExecutionId);
            }

            private static ActivationSnapshot Snapshot(StorageRoot root, string executionId)
            {
                return new ActivationSnapshot(new ExecutionBinding(root, executionId, "activation-01"),
                    "invocation-01", null, null, null, null, null, null, null, 1, "meaning-digest");
            }

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Retry removal of the owned paths before marking disposal complete.
            //◇   Because:    A transient refusal can leave the directory present. Report it if it remains after the
            //◇               cleanup bound.
            internal void End()
            {
                if (_disposed) return;
                var failures = new List<Exception>();
                foreach (string destination in _destinations)
                    TryRemove(destination, TempParent(), DestinationPrefix, failures);
                foreach (string path in new[] { Sibling, ForeignPath, MissingPath, Path })
                    TryRemove(path, _output, Prefix, failures);
                if (failures.Count != 0) throw new AggregateException("owned work cleanup remains incomplete", failures);
                _disposed = true;
            }

            private static void TryRemove(string directory, string parent, string prefix, List<Exception> failures)
            {
                try { Remove(directory, parent, prefix); }
                catch (Exception error) { failures.Add(error); }
            }

            private static void Remove(string directory, string parent, string prefix)
            {
                if (!string.Equals(System.IO.Path.GetDirectoryName(directory), parent,
                        StringComparison.OrdinalIgnoreCase)
                    || !System.IO.Path.GetFileName(directory).StartsWith(prefix, StringComparison.Ordinal))
                    throw new InvalidOperationException("refusing to remove a directory outside the owned boundary: "
                        + directory);
                if (!Directory.Exists(directory)) return;
                if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidOperationException("owned work root became a reparse point; not removed: "
                        + directory);
                Exception refused = null;
                for (int attempt = 0; attempt < 40; attempt++)
                {
                    try { Directory.Delete(directory, true); }
                    catch (IOException failure) { refused = failure; }
                    catch (UnauthorizedAccessException failure) { refused = failure; }
                    if (!Directory.Exists(directory)) return;
                    Thread.Sleep(50);
                }
                throw new InvalidOperationException("owned work root was not removed; a handle still holds part of it: "
                    + directory, refused);
            }

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Use process TEMP and leave its shared parent in place.
            //◇   Because:    Mutable files under the build output can corrupt a concurrent run's output hash, and
            //◇               deleting the shared TEMP parent would race another case.
            private static string IsolatedOutput()
            {
                string owned = System.IO.Path.Combine(TempParent(), Prefix + "cases");
                Directory.CreateDirectory(owned);
                return owned;
            }

            private static string TempParent()
            {
                return System.IO.Path.GetFullPath(System.IO.Path.GetTempPath()).TrimEnd('\\');
            }
        }
    }
}
