//◆ Checks real no-replace output, retained-payload staging, namespace publication and eligible cleanup.
//◆ Best-known arts: filesystem integration tests; no-replace rename; commit-before-reclamation ordering.
//◇ Minimal sufficiency: isolated owned directories per case; no record course, encoder or recovery composition.
using System;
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
    //◆ Proof scope: actual output and namespace publication, retained-payload copying and eligible cleanup.
    //◆ Raw-prefix authentication and the complete recovery/publication course belong to their own proofs.
    //◆ Each case owns its own isolated execution root and removes it, so no case depends on another.
    //◇ A lapsed cut is arranged as a zero bound, which MonotonicCut reports lapsed at once. That is exact, so
    //◇ these cases need no clock substitute and never infer a transition from how fast the host ran.
    public sealed class WorkFilesUnitTest
    {
        //◆ The private leaf this unit's own layout must answer for, derived HERE from the shared digest
        //◆  primitive over the same framed tuple rather than read back from the answer under test, so a layout
        //◆  that silently changed fails these cases instead of agreeing with whatever it returned.
        //◇ Both the job and the attempt enter it, length-framed, so these cases also state that the name is
        //◇ not a concatenation and that one attempt id cannot be made to serve two jobs.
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
            using (var root = new OwnedWorkRoot())
            {
                byte[] bytes = Pattern(4096);
                string scratch = root.WriteScratch("scratch-01.mp4", bytes);
                var accepted = new ContentBinding(bytes.Length, "digest-of-the-verified-scratch");
                OutputPublicationAnswer answer = new WorkFiles(root.Root, TimeProvider.System).PublishNoReplace(
                    root.Activation, Job("job-7"), "attempt-3", new VerifiedVideoCandidate(scratch, accepted),
                    Healthy(), CancellationToken.None);
                Assert.Equal(OutputPublicationStanding.Published, answer.Standing);
                Assert.Equal(Relative("job-7", "attempt-3"), answer.RelativePath);
                //◆ Published under this execution's own public videos folder, and NOT under the old readable
                //◆  concatenation, so the layout actually changed rather than being asserted by its own answer.
                Assert.StartsWith("videos/", answer.RelativePath, StringComparison.Ordinal);
                Assert.NotEqual("videos/job-7-attempt-3.mp4", answer.RelativePath);
                //◇ The same binding instance, not an equal one: the candidate's accepted bytes are handed back
                //◇ and nothing is re-hashed, so this unit cannot invent a second verification.
                Assert.Same(accepted, answer.Content);
                Assert.Equal(bytes, File.ReadAllBytes(root.Published(Leaf("job-7", "attempt-3"))));
                //◆ A move, not a copy: the scratch name is gone once the output holds the bytes.
                Assert.False(File.Exists(scratch));
            }
        }

        [Fact]
        public void PublishNoReplace_AnswersAlreadyPresentWithoutReplacingOrConsumingTheScratch()
        {
            using (var root = new OwnedWorkRoot())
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
                //◇ A binding here would let a caller treat the existing file as verified and skip the
                //◇ verify-existing course it still owes.
                Assert.Null(answer.Content);
                Assert.Equal(existing, File.ReadAllBytes(root.Published(Leaf("job-7", "attempt-3"))));
                Assert.Equal(fresh, File.ReadAllBytes(scratch));
            }
        }

        //◇ After a completed publication the scratch name is gone and the output is there. Answering Refused
        //◇ for the missing scratch would hide an established publication from an exact retry.
        [Fact]
        public void PublishNoReplace_AnswersAlreadyPresent_WhenAnExactRetryFindsItsScratchAlreadyPublished()
        {
            using (var root = new OwnedWorkRoot())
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
                //◆ The exact retry composed the SAME name again, which is why it found its own output present.
                Assert.Equal(Relative("job-7", "attempt-3"), retry.RelativePath);
                Assert.Null(retry.Content);
                Assert.Equal(bytes, File.ReadAllBytes(root.Published(Leaf("job-7", "attempt-3"))));
            }
        }

        [Fact]
        public void PublishNoReplace_RefusesForeignOrUncontainedRequests_AndThenPublishesAHealthyOne()
        {
            using (var root = new OwnedWorkRoot())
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
                //◆ A refusal submits nothing: no output folder appears and neither candidate file is touched.
                Assert.False(Directory.Exists(root.PublishedFolder));
                Assert.Equal(bytes, File.ReadAllBytes(scratch));
                Assert.Equal(bytes, File.ReadAllBytes(outside));
                Assert.Equal(OutputPublicationStanding.Published, files.PublishNoReplace(root.Activation,
                    Job("job-7"), "attempt-3", candidate, Healthy(), CancellationToken.None).Standing);
            }
        }

        [Fact]
        public void PublishNoReplace_SubmitsNothing_WhenTheCutHasAlreadyEnded()
        {
            using (var root = new OwnedWorkRoot())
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
            }
        }

        //◆ The whole purpose of this locator: the encoder writes there and THIS unit's own publication accepts
        //◆  it, as one same-volume rename. A scratch root in another namespace is refused at publication, so
        //◆  naming it here is what keeps the two settings from drifting apart.
        [Fact]
        public void VideoScratch_NamesAContainedAttemptScratchItsOwnPublicationThenAccepts()
        {
            using (var root = new OwnedWorkRoot())
            {
                var files = new WorkFiles(root.Root, TimeProvider.System);
                string locator = files.VideoScratch(root.Activation, Job("job-7"), "attempt-3", Healthy(),
                    CancellationToken.None);
                Assert.NotNull(locator);
                Assert.True(Path.IsPathRooted(locator), "the locator must be absolute: " + locator);
                //◇ Contained under the owned root, and on the one volume the published name also lives on.
                Assert.StartsWith(root.Path + "\\", locator, StringComparison.OrdinalIgnoreCase);
                Assert.Equal(Path.GetPathRoot(root.Published(Leaf("job-7", "attempt-3"))),
                    Path.GetPathRoot(locator));
                //◆ Only the parent was created. The name itself is free for the encoder to write.
                Assert.True(Directory.Exists(Path.GetDirectoryName(locator)), "the parent folder must stand");
                Assert.False(File.Exists(locator));
                //◆ And the publication this scratch exists for actually takes it.
                byte[] encoded = Pattern(1024);
                File.WriteAllBytes(locator, encoded);
                var accepted = new ContentBinding(encoded.Length, "digest-of-the-verified-scratch");
                OutputPublicationAnswer answer = files.PublishNoReplace(root.Activation, Job("job-7"),
                    "attempt-3", new VerifiedVideoCandidate(locator, accepted), Healthy(),
                    CancellationToken.None);
                Assert.Equal(OutputPublicationStanding.Published, answer.Standing);
                Assert.Equal(Relative("job-7", "attempt-3"), answer.RelativePath);
                Assert.Equal(encoded, File.ReadAllBytes(root.Published(Leaf("job-7", "attempt-3"))));
            }
        }

        //◆ The private leaf names BOTH the job and the attempt, so one attempt id serving two different jobs
        //◆  cannot collide onto one file and no caller precondition about how attempt ids are minted is relied
        //◆  on. Each job publishes to its own output name, so neither can take the other's.
        //◇ It is a FRAMED digest, not a joined string: ("job-7","attempt-3") and ("job-7-","attempt-3") share
        //◇ one concatenation, so this case states they are not one name.
        [Fact]
        public void VideoScratch_NamesADifferentFileForEachJob_WhenTwoJobsShareOneAttemptId()
        {
            using (var root = new OwnedWorkRoot())
            {
                var files = new WorkFiles(root.Root, TimeProvider.System);
                string first = files.VideoScratch(root.Activation, Job("job-7"), "attempt-3", Healthy(),
                    CancellationToken.None);
                string second = files.VideoScratch(root.Activation, Job("job-8"), "attempt-3", Healthy(),
                    CancellationToken.None);
                Assert.NotNull(first);
                Assert.NotNull(second);
                Assert.NotEqual(first, second);
                //◆ Each is the leaf this unit's own tuple derives, inside the one private scratch namespace.
                Assert.Equal(Leaf("job-7", "attempt-3"), Path.GetFileName(first));
                Assert.Equal(Leaf("job-8", "attempt-3"), Path.GetFileName(second));
                Assert.Equal(root.ScratchFolder, Path.GetDirectoryName(first));
                Assert.Equal(root.ScratchFolder, Path.GetDirectoryName(second));
                //◆ Framed, so a differently split tuple of the same joined text is a different name.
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
                //◆ Both published: the second was no-replace onto its OWN name, not refused by the first's.
                Assert.Equal(OutputPublicationStanding.Published, seven.Standing);
                Assert.Equal(OutputPublicationStanding.Published, eight.Standing);
                Assert.Equal(Relative("job-7", "attempt-3"), seven.RelativePath);
                Assert.Equal(Relative("job-8", "attempt-3"), eight.RelativePath);
            }
        }

        //◆ An owned root that composes past this platform's own path limit establishes NOTHING: the locator is
        //◆  refused here, before any folder is created and before any over-long name reaches the encoder,
        //◆  where it would surface only as a missing directory naming neither the cause nor its owner.
        //◇ This is the platform's MAX_PATH bound, not a quota this product chose, and no long-path opt-in is
        //◇ assumed anywhere. So the supported profile is a BOUNDED root, which this case states exactly
        //◇ rather than promising a root of any length.
        //◇ The lengths here are this case's own arithmetic: its execution id is short, so a composed name adds
        //◇ 84 characters to the root (separator, exec-01, separator, the private namespace, separator and the
        //◇ 64-character leaf with its suffix). 180 therefore overruns the 259 the platform allows and 170 does
        //◇ not. A production execution id is 64 characters, so the real deployment floor is lower; this case
        //◇ states the MECHANISM fails closed and is served either side of the bound, not that one number.
        [Fact]
        public void VideoScratch_EstablishesNothing_WhenTheOwnedRootComposesPastThePlatformsPathLimit()
        {
            using (var root = new OwnedWorkRoot())
            {
                string deep = root.CreateRootOfLength(180);
                ActivationSnapshot activation = root.ActivationFor(deep);
                var files = new WorkFiles(new StorageRoot(deep), TimeProvider.System);
                Assert.Null(files.VideoScratch(activation, Job("job-7"), "attempt-3", Healthy(),
                    CancellationToken.None));
                //◆ Fail closed: no private scratch namespace was created under that root at all.
                Assert.False(Directory.Exists(Path.Combine(deep, "exec-01", ".video")));
                //◆ A publication of that same over-long name is Refused and submits nothing, so the caller's
                //◆ own verified scratch still stands exactly where it was and no output folder appears.
                byte[] bytes = Pattern(128);
                string scratch = root.WriteAt(Path.Combine(deep, "exec-01", "scratch", "s.mp4"), bytes);
                OutputPublicationAnswer answer = files.PublishNoReplace(activation, Job("job-7"), "attempt-3",
                    new VerifiedVideoCandidate(scratch, new ContentBinding(bytes.Length, "digest-of-the-scratch")),
                    Healthy(), CancellationToken.None);
                Assert.Equal(OutputPublicationStanding.Refused, answer.Standing);
                Assert.Null(answer.Content);
                Assert.False(Directory.Exists(Path.Combine(deep, "exec-01", "videos")));
                Assert.Equal(bytes, File.ReadAllBytes(scratch));
                //◆ The SAME request under this case's own shorter root is served, so the refusals above are
                //◆ the composed length and nothing else about the request.
                Assert.NotNull(new WorkFiles(root.Root, TimeProvider.System).VideoScratch(root.Activation,
                    Job("job-7"), "attempt-3", Healthy(), CancellationToken.None));
                //◆ And the bound is bracketed from the other side: a root just INSIDE it is served normally,
                //◆ with only its parent created, so the refusal is a boundary and not a long root refusing
                //◆ everything. This is where an honest supported profile has to be stated from.
                string realistic = root.CreateRootOfLength(170);
                string served = new WorkFiles(new StorageRoot(realistic), TimeProvider.System).VideoScratch(
                    root.ActivationFor(realistic), Job("job-7"), "attempt-3", Healthy(), CancellationToken.None);
                Assert.NotNull(served);
                Assert.True(served.Length <= 259,
                    "a served locator must lie inside the platform bound, not past it: " + served.Length);
                Assert.True(Directory.Exists(Path.GetDirectoryName(served)),
                    "the parent of a served locator must stand");
                Assert.False(File.Exists(served));
            }
        }

        //◆ The path bound is measured on the NORMALIZED text, which is what is actually submitted. A root whose
        //◆ own text carries redundant segments is textually longer than the path it names, so measuring the raw
        //◆ combined text would refuse a request this platform can serve perfectly well.
        //◇ The reverse error is the dangerous one: drive-relative text passes a rooted check while qualifying
        //◇ LONGER, so a raw measurement would admit the very submission the bound exists to refuse. Both
        //◇ directions are closed by qualifying once, before admission, at each site that composes a path.
        [Fact]
        public void PublishNoReplace_ServesARootWhoseTextIsLongerThanThePathItNames()
        {
            using (var root = new OwnedWorkRoot())
            {
                //◆ Inside the bound once normalized (258), outside it if the raw text is measured (262).
                string plain = root.CreateRootOfLength(174);
                string noisy = Path.Combine(plain, ".", ".");
                Assert.True(noisy.Length > Path.GetFullPath(noisy).Length,
                    "this control needs a root whose own text is longer than the path it names");
                ActivationSnapshot activation = root.ActivationFor(noisy);
                var files = new WorkFiles(new StorageRoot(noisy), TimeProvider.System);
                //◆ The scratch is served, and what comes back is the qualified path rather than the noisy text.
                string locator = files.VideoScratch(activation, Job("job-7"), "attempt-3", Healthy(),
                    CancellationToken.None);
                Assert.NotNull(locator);
                Assert.Equal(Path.GetFullPath(locator), locator);
                Assert.True(locator.Length <= 259, "the served locator must lie inside the bound: " + locator);
                //◆ Containment still holds against the root this request actually named.
                Assert.StartsWith(Path.GetFullPath(noisy), locator, StringComparison.OrdinalIgnoreCase);
                byte[] encoded = Pattern(512);
                File.WriteAllBytes(locator, encoded);
                var accepted = new ContentBinding(encoded.Length, "digest-of-the-verified-scratch");
                //◆ And the publication that composes its own name from that same root is served too, which is
                //◆  the site a raw measurement would have refused.
                OutputPublicationAnswer answer = files.PublishNoReplace(activation, Job("job-7"), "attempt-3",
                    new VerifiedVideoCandidate(locator, accepted), Healthy(), CancellationToken.None);
                Assert.Equal(OutputPublicationStanding.Published, answer.Standing);
                Assert.Equal(Relative("job-7", "attempt-3"), answer.RelativePath);
                //◆ A lapsed cut is still read first, and a refusal still submits nothing native.
                Assert.Null(files.VideoScratch(activation, Job("job-8"), "attempt-9", Lapsed,
                    CancellationToken.None));
                Assert.False(File.Exists(Path.Combine(Path.GetFullPath(noisy), "exec-01", ".video",
                    Leaf("job-8", "attempt-9"))));
            }
        }

        //◇ A retained native attempt is still writing its own file, so a second request for the same binding,
        //◇ job and attempt must hand back that same name and leave its bytes exactly as they stand.
        [Fact]
        public void VideoScratch_RepeatsTheSameLocator_WithoutTouchingARetainedAttemptsBytes()
        {
            using (var root = new OwnedWorkRoot())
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
                //◆ A different attempt of the same job is a different file, so no attempt can land on another's.
                Assert.NotEqual(first, files.VideoScratch(root.Activation, Job("job-7"), "attempt-4", Healthy(),
                    CancellationToken.None));
            }
        }

        [Fact]
        public void VideoScratch_EstablishesNothing_ForForeignRootsUncontainedNamesOrAnEndedCut()
        {
            using (var root = new OwnedWorkRoot())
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
                //◆ Nothing was submitted for any of them: not even the parent folder stands yet.
                Assert.False(Directory.Exists(root.ScratchFolder));
                Assert.False(Directory.Exists(root.ForeignPath));
                //◆ And the healthy request that follows still establishes its own scratch.
                Assert.NotNull(files.VideoScratch(root.Activation, Job("job-7"), "attempt-3", Healthy(),
                    CancellationToken.None));
                Assert.True(Directory.Exists(root.ScratchFolder));
            }
        }

        //◆ A data root is startup's own fact. Creating it here would turn a misconfigured deployment into a
        //◆  working scratch under a folder nothing else uses, and hide the misconfiguration from its owner.
        [Fact]
        public void VideoScratch_RefusesAnOwnedRootThatIsNotThere_AndCreatesNothingBeneathIt()
        {
            using (var root = new OwnedWorkRoot())
            {
                Assert.False(Directory.Exists(root.MissingPath));
                Assert.Null(new WorkFiles(root.MissingRoot, TimeProvider.System).VideoScratch(
                    root.MissingActivation, Job("job-7"), "attempt-3", Healthy(), CancellationToken.None));
                Assert.False(Directory.Exists(root.MissingPath));
            }
        }

        [Fact]
        public void RemoveCompletedInput_RemovesOnlyThatOneInputFile_LeavingSiblingsAndItsFolder()
        {
            using (var root = new OwnedWorkRoot())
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
                //◆ Selective, never a sweep: a retained still and an unnamed frame of the same folder stay, and
                //◆  the folder itself is never removed.
                Assert.True(File.Exists(sibling));
                Assert.True(File.Exists(still));
                Assert.True(Directory.Exists(root.InputFolder));
            }
        }

        //◇ A Completed standing with no qualified output, or one naming another job, would reclaim an input
        //◇ that nothing stands in for; that is the ordering this case discriminates.
        [Fact]
        public void RemoveCompletedInput_KeepsTheInput_WhenNoCompletedJobWithAQualifiedOutputStandsInForIt()
        {
            using (var root = new OwnedWorkRoot())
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
            }
        }

        [Fact]
        public void RemoveCompletedInput_RefusesEscapingForeignOrFolderPaths_AndThenRemovesAHealthyInput()
        {
            using (var root = new OwnedWorkRoot())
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
                //◆ Nothing outside the owned execution folder is removed, and a path naming the folder itself
                //◆  removes no folder: the one eligible input is still the only thing a healthy call reclaims.
                Assert.True(File.Exists(outside));
                Assert.True(Directory.Exists(root.InputFolder));
                Assert.True(File.Exists(input));
                Assert.Equal(Disposition.Absent, files.RemoveCompletedInput(root.Activation,
                    Frame("frame-1", "frames/frame-000000000001.jpg"), Completed("job-7"), Healthy(),
                    CancellationToken.None).Absence);
                Assert.False(File.Exists(input));
            }
        }

        [Fact]
        public void RemoveCompletedInput_LeavesTheInputAndTheAbsenceUnestablished_WhenTheCutHasAlreadyEnded()
        {
            using (var root = new OwnedWorkRoot())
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
            }
        }

        //◆ An already absent eligible input is the same established absence, so a repeated reclamation of a
        //◆  completed job converges instead of reporting a failure its caller would have to resolve.
        [Fact]
        public void RemoveCompletedInput_EstablishesAbsence_WhenTheEligibleInputIsAlreadyGone()
        {
            using (var root = new OwnedWorkRoot())
            {
                root.WriteInput("frames/frame-000000000002.jpg", Pattern(16));
                InputAbsence absence = new WorkFiles(root.Root, TimeProvider.System).RemoveCompletedInput(
                    root.Activation, Frame("frame-1", "frames/frame-000000000001.jpg"), Completed("job-7"),
                    Healthy(), CancellationToken.None);
                Assert.Equal(Disposition.Absent, absence.Absence);
                Assert.Equal("frames/frame-000000000001.jpg", absence.RelativePath);
            }
        }

        //◆ Without a clock no cut could be judged, so the missing collaborator is refused at construction
        //◆  rather than left to produce an untruthful answer per operation.
        [Fact]
        public void CandidateLocator_NamesTheExactFrameBeneathTheSameExecution_AndObservesNothing()
        {
            using (var root = new OwnedWorkRoot())
            {
                var files = new WorkFiles(root.Root, TimeProvider.System);
                string written = root.WriteInput("frames/frame-1.jpg", Pattern(64));
                Assert.Equal(written, files.CandidateLocator(root.Activation, Frame("frame-1",
                    "frames/frame-1.jpg")), StringComparer.OrdinalIgnoreCase);
                //◆ It names, it does not look: a candidate that is not there yet still has its one place, and
                //◆  whether those bytes are the represented frame stays the qualification's own fact.
                string absent = files.CandidateLocator(root.Activation, Frame("frame-9",
                    "frames/frame-9.jpg"));
                Assert.NotNull(absent);
                Assert.False(File.Exists(absent));
                //◆ The locator and the reclamation agree about where one frame lives, so neither can reach a
                //◆  file the other would refuse.
                Assert.Equal(Disposition.Absent, files.RemoveCompletedInput(root.Activation, Frame("frame-1",
                    "frames/frame-1.jpg"), Completed("job-7"), Healthy(), CancellationToken.None).Absence);
                Assert.False(File.Exists(written));
            }
        }

        [Fact]
        public void CandidateLocator_NamesNothing_ForForeignRootsEscapingOrIncompleteReferences()
        {
            using (var root = new OwnedWorkRoot())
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
                //◆ And a contained reference still resolves afterwards.
                Assert.NotNull(files.CandidateLocator(root.Activation, Frame("frame-1", "frames/frame-1.jpg")));
            }
        }

        [Fact]
        public void WorkFiles_RefusesConstruction_WithoutATimeProvider()
        {
            Assert.Throws<ArgumentNullException>(
                () => { _ = new WorkFiles(new StorageRoot("C:\\unreached-work-root"), null); });
        }

        //◇ 200 KiB is several of the mechanism's copy steps, so the staged bytes prove streaming rather than
        //◇ one whole-payload write.
        [Fact]
        public void CopyRetainedArtifact_CopiesTheExactQualifiedBytesIntoTheStage_AndBindsTheAcceptedContent()
        {
            using (var root = new OwnedWorkRoot())
            {
                byte[] bytes = Pattern(200 * 1024);
                string source = root.WriteInput("videos/job-7-attempt-3.mp4", bytes);
                root.CreateStage();
                var accepted = new ContentBinding(bytes.Length, Sha256(bytes));
                OutputPublicationAnswer answer = new WorkFiles(root.Root, TimeProvider.System).CopyRetainedArtifact(
                    root.Activation,
                    Payload("videos/job-7-attempt-3.mp4", accepted, VideoRules.Mp4V1RuleId),
                    root.StageRoot, Healthy(), CancellationToken.None);
                Assert.Equal(OutputPublicationStanding.Published, answer.Standing);
                Assert.Equal("videos/job-7-attempt-3.mp4", answer.RelativePath);
                Assert.Same(accepted, answer.Content);
                Assert.Equal(bytes, File.ReadAllBytes(root.Staged("videos/job-7-attempt-3.mp4")));
                //◆ A copy, not a move: the retained artifact stays where the execution owns it.
                Assert.Equal(bytes, File.ReadAllBytes(source));
            }
        }

        //◆ The CONFIGURED DESTINATION has its own supported bound, because a staged payload path carries this
        //◆ execution's id twice — once in the stage name and once as the execution directory within it. A
        //◆ destination too long for this platform is refused BEFORE any effect: no stage directory for it, no
        //◆ partial payload, and the retained artifact untouched. A short destination is then served.
        //◇ This states the supported profile and the order of the refusal, not a universal path claim. The
        //◇ lengths are this case's own arithmetic: a short execution id and a short relative path add only 52
        //◇ characters to the destination here, so 212 overruns the 259 the platform allows while the staged
        //◇ directory stays inside its own tighter bound — the FILE bound is what refuses. A production
        //◇ 64-character id and digest leaf add 215, which is where the 44-character profile comes from.
        [Fact]
        public void CopyRetainedArtifact_RefusesAnOverLongDestination_BeforeAnyEffect_AndServesAShortOne()
        {
            using (var root = new OwnedWorkRoot())
            {
                byte[] bytes = Pattern(2048);
                string source = root.WriteInput("videos/job-7-attempt-3.mp4", bytes);
                var accepted = new ContentBinding(bytes.Length, Sha256(bytes));
                QualifiedArtifact payload = Payload("videos/job-7-attempt-3.mp4", accepted,
                    VideoRules.Mp4V1RuleId);
                var files = new WorkFiles(root.Root, TimeProvider.System);
                string distant = root.CreateRootOfLength(212);
                StorageRoot overLong = files.PublicationStage(root.Activation, distant);
                Assert.NotNull(overLong);
                OutputPublicationAnswer refused = files.CopyRetainedArtifact(root.Activation, payload, overLong,
                    Healthy(), CancellationToken.None);
                Assert.Equal(OutputPublicationStanding.Refused, refused.Standing);
                Assert.Null(refused.Content);
                //◆ Refused before any effect: that stage holds nothing at all, not even a folder for it.
                Assert.False(Directory.Exists(overLong.Identity),
                    "an over-long destination must establish no stage: " + overLong.Identity);
                Assert.Equal(bytes, File.ReadAllBytes(source));
                //◆ And this case's own short destination is served, so the refusal is the composed length and
                //◆ nothing else about the request.
                root.CreateStage();
                Assert.Equal(OutputPublicationStanding.Published, files.CopyRetainedArtifact(root.Activation,
                    payload, root.StageRoot, Healthy(), CancellationToken.None).Standing);
                Assert.Equal(bytes, File.ReadAllBytes(root.Staged("videos/job-7-attempt-3.mp4")));
            }
        }

        //◇ Discarding the partial copy is what lets the healthy retry succeed: a left-behind file would answer
        //◇ AlreadyPresent forever, and a kept partial could later be renamed in as if it were complete.
        [Fact]
        public void CopyRetainedArtifact_RefusesAChangedPayload_LeavesNoPartialStageFile_AndThenCopiesIt()
        {
            using (var root = new OwnedWorkRoot())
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
            }
        }

        //◇ An unadmitted rule is how a temporary frame or an unqualified still is kept out: only the two
        //◇ rule ids their own producers declare are copied as retained payloads.
        [Fact]
        public void CopyRetainedArtifact_RefusesUnqualifiedForeignOrEscapingPayloads_AndThenCopiesAHealthyOne()
        {
            //◆ Both admitted ids pinned as literals, so a rename or an edit under the same id fails here
            //◆  rather than moving this check and its subject together.
            Assert.Equal("jpeg-decoded-facts-v1", RepresentationRules.JpegV1RuleId);
            Assert.Equal("mp4-mega-encoder-layout-v1", VideoRules.Mp4V1RuleId);
            using (var root = new OwnedWorkRoot())
            {
                byte[] bytes = Pattern(512);
                root.WriteInput("videos/job-7-attempt-3.mp4", bytes);
                root.CreateStage();
                var accepted = new ContentBinding(bytes.Length, Sha256(bytes));
                var files = new WorkFiles(root.Root, TimeProvider.System);
                string relative = "videos/job-7-attempt-3.mp4";
                var refused = new[]
                {
                    files.CopyRetainedArtifact(root.Activation, Payload(relative, accepted, "frame-not-qualified"), root.StageRoot, Healthy(), CancellationToken.None),
                    files.CopyRetainedArtifact(root.Activation, Payload(relative, accepted, null), root.StageRoot, Healthy(), CancellationToken.None),
                    files.CopyRetainedArtifact(root.Foreign, Payload(relative, accepted, VideoRules.Mp4V1RuleId), root.StageRoot, Healthy(), CancellationToken.None),
                    files.CopyRetainedArtifact(root.Activation, Payload("../escape.mp4", accepted, VideoRules.Mp4V1RuleId), root.StageRoot, Healthy(), CancellationToken.None),
                    files.CopyRetainedArtifact(root.Activation, Payload(relative, null, VideoRules.Mp4V1RuleId), root.StageRoot, Healthy(), CancellationToken.None),
                    files.CopyRetainedArtifact(root.Activation, Payload(relative, accepted, VideoRules.Mp4V1RuleId), root.ForeignStageRoot, Healthy(), CancellationToken.None),
                    files.CopyRetainedArtifact(root.Activation, Payload(relative, accepted, VideoRules.Mp4V1RuleId), null, Healthy(), CancellationToken.None),
                };
                for (int i = 0; i < refused.Length; i++)
                {
                    Assert.True(refused[i].Standing == OutputPublicationStanding.Refused,
                        "refusal " + i + " answered " + refused[i].Standing);
                    Assert.Null(refused[i].Content);
                }
                Assert.Empty(Directory.GetFileSystemEntries(root.StagePath));
                Assert.False(Directory.Exists(root.ForeignStagePath));
                Assert.Equal(OutputPublicationStanding.Published, files.CopyRetainedArtifact(root.Activation,
                    Payload(relative, accepted, VideoRules.Mp4V1RuleId), root.StageRoot, Healthy(),
                    CancellationToken.None).Standing);
            }
        }

        [Fact]
        public void CopyRetainedArtifact_SubmitsNothing_WhenTheCutHasAlreadyEnded()
        {
            using (var root = new OwnedWorkRoot())
            {
                byte[] bytes = Pattern(512);
                root.WriteInput("videos/job-7-attempt-3.mp4", bytes);
                root.CreateStage();
                QualifiedArtifact payload = Payload("videos/job-7-attempt-3.mp4",
                    new ContentBinding(bytes.Length, Sha256(bytes)), VideoRules.Mp4V1RuleId);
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
            }
        }

        //◆ One rename makes every staged payload visible together; nothing is visible under the namespace
        //◆  before it, which is what keeps a stage from masquerading as finalized material.
        [Fact]
        public void PublishStagedNamespace_MakesTheWholeFilledStageVisibleAtOnce()
        {
            using (var root = new OwnedWorkRoot())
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
                //◆ What was renamed is the EXECUTION DIRECTORY the stage held, so the stage itself remains as
                //◆ an emptied shell. This call answers only for what it renamed and never for that shell's
                //◆ fate, so the shell is its CALLER's to release — which it then does, observably.
                Assert.True(Directory.Exists(root.StagePath),
                    "the emptied stage shell belongs to the caller, so publication must not remove it");
                Assert.Empty(Directory.GetFileSystemEntries(root.StagePath));
                Assert.Equal(Disposition.Absent, new WorkFiles(root.Root, TimeProvider.System)
                    .RemovePublicationStage(root.Activation, root.StageRoot, root.Destination, Healthy(),
                        CancellationToken.None));
                Assert.False(Directory.Exists(root.StagePath));
                //◆ And releasing the shell never touches the published namespace it was renamed out of.
                Assert.Equal(Pattern(64), File.ReadAllBytes(Path.Combine(root.NamespacePath, "commands.mrf")));
            }
        }

        //◆ This execution's OWN stage already holding that one expected payload name is what a lost copy
        //◆ acknowledgement leaves behind. The bytes standing there are verified read-only by the artifact's
        //◆ own accepted length and digest: equal converges as Published, and a DIFFERENT payload is refused
        //◆ and left exactly as it stands rather than repaired into agreement.
        [Fact]
        public void CopyRetainedArtifact_ConvergesOnItsOwnAlreadyStagedPayload_AndRefusesADifferentOne()
        {
            using (var root = new OwnedWorkRoot())
            {
                byte[] bytes = Pattern(4096);
                root.WriteInput("videos/job-7-attempt-3.mp4", bytes);
                var accepted = new ContentBinding(bytes.Length, Sha256(bytes));
                QualifiedArtifact payload = Payload("videos/job-7-attempt-3.mp4", accepted,
                    VideoRules.Mp4V1RuleId);
                var files = new WorkFiles(root.Root, TimeProvider.System);
                root.CreateStage();
                //◆ The exact accepted bytes already stand at that one staged name, as a lost acknowledgement
                //◆  of this same copy leaves them.
                root.WriteStaged("videos/job-7-attempt-3.mp4", bytes);
                OutputPublicationAnswer converged = files.CopyRetainedArtifact(root.Activation, payload,
                    root.StageRoot, Healthy(), CancellationToken.None);
                Assert.Equal(OutputPublicationStanding.Published, converged.Standing);
                Assert.Same(accepted, converged.Content);
                Assert.Equal(bytes, File.ReadAllBytes(root.Staged("videos/job-7-attempt-3.mp4")));

                //◆ A DIFFERENT payload at that same name is never accepted and never replaced.
                byte[] foreign = Pattern(777);
                root.WriteStaged("stills/still-1.jpg", foreign);
                OutputPublicationAnswer refused = files.CopyRetainedArtifact(root.Activation,
                    Payload("stills/still-1.jpg", new ContentBinding(bytes.Length, Sha256(bytes)),
                        RepresentationRules.JpegV1RuleId),
                    root.StageRoot, Healthy(), CancellationToken.None);
                Assert.Equal(OutputPublicationStanding.Refused, refused.Standing);
                Assert.Null(refused.Content);
                Assert.Equal(foreign, File.ReadAllBytes(root.Staged("stills/still-1.jpg")));
            }
        }

        //◆ The filesystem side of a healthy retry over a PARTIAL stage of this execution's own making: the
        //◆ stage is released and observed gone, a fresh copy then fills it completely, and the seal publishes
        //◆ it. Releasing a partial stage is what lets a retry proceed instead of meeting it for ever.
        [Fact]
        public void RemovePublicationStage_ClearsItsOwnPartialStage_SoAFreshCopyCompletesAndPublishes()
        {
            using (var root = new OwnedWorkRoot())
            {
                byte[] video = Pattern(2048);
                byte[] still = Pattern(512);
                root.WriteInput("videos/job-7-attempt-3.mp4", video);
                root.WriteInput("stills/still-1.jpg", still);
                var files = new WorkFiles(root.Root, TimeProvider.System);
                //◆ A partial stage: the record pair and one of the two payloads it names.
                root.CreateStage();
                root.WriteStaged("commands.mrf", Pattern(64));
                root.WriteStaged("videos/job-7-attempt-3.mp4", video);
                Assert.True(File.Exists(root.Staged("videos/job-7-attempt-3.mp4")));

                //◆ Released and observed gone, which is the precondition a fresh copy needs.
                Assert.Equal(Disposition.Absent, files.RemovePublicationStage(root.Activation, root.StageRoot,
                    root.Destination, Healthy(), CancellationToken.None));
                Assert.False(Directory.Exists(root.StagePath));

                //◆ A fresh complete copy into an empty stage, then one seal that publishes all of it.
                root.CreateStage();
                root.WriteStaged("commands.mrf", Pattern(64));
                Assert.Equal(OutputPublicationStanding.Published, files.CopyRetainedArtifact(root.Activation,
                    Payload("videos/job-7-attempt-3.mp4", new ContentBinding(video.Length, Sha256(video)),
                        VideoRules.Mp4V1RuleId),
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
                //◆ And the emptied shell this caller owns is released afterwards, leaving the namespace alone.
                Assert.Equal(Disposition.Absent, files.RemovePublicationStage(root.Activation, root.StageRoot,
                    root.Destination, Healthy(), CancellationToken.None));
                Assert.True(Directory.Exists(root.NamespacePath));
            }
        }

        //◆ Verifying an already-published payload is READ-ONLY by construction: it observes the exact accepted
        //◆ bytes, reports a different or missing one as absent, and creates, writes and removes nothing — so
        //◆ it can never fill in a payload a publication is missing.
        [Fact]
        public void VerifyPublishedPayload_ObservesTheExactBytes_AndEstablishesNothingItCannotRead()
        {
            using (var root = new OwnedWorkRoot())
            {
                byte[] bytes = Pattern(8192);
                var accepted = new ContentBinding(bytes.Length, Sha256(bytes));
                QualifiedArtifact payload = Payload("videos/job-7-attempt-3.mp4", accepted,
                    VideoRules.Mp4V1RuleId);
                var files = new WorkFiles(root.Root, TimeProvider.System);
                //◆ Nothing published yet: absent, and this call established nothing of its own.
                Assert.Equal(Disposition.Absent, files.VerifyPublishedPayload(root.Activation, payload,
                    root.Destination, Healthy(), CancellationToken.None));
                Assert.False(Directory.Exists(root.NamespacePath));
                //◆ The exact accepted bytes at the one path the artifact's own relative path names, beneath the
                //◆  configured PARENT and this execution.
                root.WriteNamespace("videos\\job-7-attempt-3.mp4", bytes);
                Assert.Equal(Disposition.Observed, files.VerifyPublishedPayload(root.Activation, payload,
                    root.Destination, Healthy(), CancellationToken.None));
                //◆ A different binding over those same bytes is absent, not observed, and nothing is rewritten.
                Assert.Equal(Disposition.Absent, files.VerifyPublishedPayload(root.Activation,
                    Payload("videos/job-7-attempt-3.mp4", new ContentBinding(bytes.Length, Sha256(Pattern(64))),
                        VideoRules.Mp4V1RuleId),
                    root.Destination, Healthy(), CancellationToken.None));
                Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(root.NamespacePath, "videos",
                    "job-7-attempt-3.mp4")));
                //◆ A lapsed cut establishes nothing at all.
                Assert.Equal(Disposition.Unavailable, files.VerifyPublishedPayload(root.Activation, payload,
                    root.Destination, Lapsed, CancellationToken.None));
            }
        }

        //◇ AlreadyPresent must not merge or repair: a published namespace missing a payload would otherwise be
        //◇ silently completed from a newer stage, and only the caller can compare prefixes and every binding.
        [Fact]
        public void PublishStagedNamespace_AnswersAlreadyPresent_AndKeepsBothTheNamespaceAndTheStage()
        {
            using (var root = new OwnedWorkRoot())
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
            }
        }

        [Fact]
        public void PublishStagedNamespace_RefusesAnyStageThatIsNotThisExecutionsSiblingUnderTheDestination()
        {
            using (var root = new OwnedWorkRoot())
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
            }
        }

        [Fact]
        public void RemovePublicationStage_RemovesOnlyItsOwnStage_KeepingEverySibling()
        {
            using (var root = new OwnedWorkRoot())
            {
                root.CreateStage();
                root.WriteStaged("videos/job-7-attempt-3.mp4", Pattern(128));
                string otherStage = root.WriteBesideDestination(".staging-exec-02", "payload.mp4", Pattern(8));
                string published = root.WriteNamespace("already-there.txt", Pattern(16));
                Disposition absence = new WorkFiles(root.Root, TimeProvider.System).RemovePublicationStage(
                    root.Activation, root.StageRoot, root.Destination, Healthy(), CancellationToken.None);
                Assert.Equal(Disposition.Absent, absence);
                Assert.False(Directory.Exists(root.StagePath));
                //◆ Another execution's stage and this execution's published namespace are never reached.
                Assert.True(File.Exists(otherStage));
                Assert.True(File.Exists(published));
            }
        }

        //◇ An already absent own stage is the same established absence, so a retry after a successful cleanup
        //◇ converges instead of reporting a failure the caller would have to resolve.
        [Fact]
        public void RemovePublicationStage_RefusesForeignOrUncontainedFolders_AndConvergesOnItsOwnAbsentStage()
        {
            using (var root = new OwnedWorkRoot())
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
            }
        }

        private static QualifiedArtifact Payload(string relativePath, ContentBinding content,
            string qualificationRule)
        {
            return new QualifiedArtifact("artifact-1", "job-7", null, "retained", qualificationRule, relativePath,
                content, "source-digest", null);
        }

        //◆ The independently computed digest of the bytes the case itself wrote, so the accepted binding does
        //◆  not come from the mechanism under test.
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

        //◆ A zero bound is lapsed at once for any elapsed reading, so the cut has ended before the call.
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

        //◆ Owns one isolated storage root holding one execution's folders, and removes only that root and its
        //◆  beside-the-root sibling. Teardown that cannot complete is reported, never ignored.
        //◇ Anything left under the isolated build output also fails the acceptance run, which hashes every file
        //◇ under out-x\bin before and after; this root reports it first, against the case that owned it.
        private sealed class OwnedWorkRoot : IDisposable
        {
            private const string Prefix = "workfiles-";
            private const string ExecutionId = "exec-01";
            private readonly string _output;
            private bool _disposed;

            internal OwnedWorkRoot()
            {
                _output = IsolatedOutput();
                Path = System.IO.Path.Combine(_output, Prefix + Guid.NewGuid().ToString("N").Substring(0, 12));
                if (Directory.Exists(Path) || File.Exists(Path))
                    throw new InvalidOperationException("owned work root already exists: " + Path);
                Directory.CreateDirectory(Path);
                Root = new StorageRoot(Path);
                Activation = Snapshot(Root);
                //◆ A root this unit does not own; it is never created, because no call may reach it.
                ForeignPath = System.IO.Path.Combine(_output, Prefix + "foreign");
                Foreign = Snapshot(new StorageRoot(ForeignPath));
                //◆ An OWNED root that is simply not there, for the rule that a data root is startup's fact:
                //◆  it is never created here either, and a case asserts that no call establishes it.
                MissingPath = System.IO.Path.Combine(_output,
                    Prefix + "absent-" + Guid.NewGuid().ToString("N").Substring(0, 12));
                MissingRoot = new StorageRoot(MissingPath);
                MissingActivation = Snapshot(MissingRoot);
            }

            internal string Path { get; }
            internal StorageRoot Root { get; }
            internal ActivationSnapshot Activation { get; }
            internal ActivationSnapshot Foreign { get; }
            internal string ForeignPath { get; }
            internal string MissingPath { get; }
            internal StorageRoot MissingRoot { get; }
            internal ActivationSnapshot MissingActivation { get; }

            //◆ this execution's own scratch folder, the one parent a scratch request may create.
            internal string ScratchFolder
            {
                get { return System.IO.Path.Combine(Path, ExecutionId, ".video"); }
            }

            //◆ the beside-the-root sibling whose name extends the root's, for the containment cases; created
            //◆  under the same isolated output and removed with this root.
            internal string Sibling { get { return Path + "x"; } }

            //◆ the configured destination root: a different root from the owned storage root, on the same
            //◆  volume as its own stage so the publishing rename is same-volume, and removed with this root.
            internal string Destination { get { return System.IO.Path.Combine(Sibling, "configured"); } }

            internal string StagePath { get { return System.IO.Path.Combine(Destination, ".staging-" + ExecutionId); } }

            internal string NamespacePath { get { return System.IO.Path.Combine(Destination, ExecutionId); } }

            internal StorageRoot StageRoot { get { return new StorageRoot(StagePath); } }

            //◆ a stage name belonging to another execution; created only where a case needs it to stay intact.
            internal string ForeignStagePath { get { return System.IO.Path.Combine(Destination, ".staging-exec-99"); } }

            internal StorageRoot ForeignStageRoot { get { return new StorageRoot(ForeignStagePath); } }

            internal void CreateStage() { Directory.CreateDirectory(StagePath); }

            //◆ Where a staged execution-relative path actually lives: under this execution's OWN directory
            //◆  inside the stage, because a stage is a physical storage root. That is where the record's own
            //◆  stable copy puts its two streams and where the retained payload copy puts its payloads, and it
            //◆  is the one directory the seal renames.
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

            //◆ a scratch beside the published folder and inside the owned root, as a verified candidate of this
            //◆  execution actually is before publication.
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

            //◆ An owned root of exactly this many characters, created INSIDE this case's own boundary so it is
            //◆  removed with it. A real deployment reaches this length without trying: a default user TEMP, a
            //◆  service folder and an execution namespace already spend most of the platform's own budget.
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

            private static string Write(string file, byte[] bytes)
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
                File.WriteAllBytes(file, bytes);
                return file;
            }

            private static ActivationSnapshot Snapshot(StorageRoot root)
            {
                return new ActivationSnapshot(new ExecutionBinding(root, ExecutionId, "activation-01"),
                    "invocation-01", null, null, null, null, null, null, null, 1, "meaning-digest");
            }

            //◇ Windows finishes deleting a file only when its last handle closes (a scanner can hold one for a
            //◇ moment), so removal is retried for at most 2 s; a hold that outlasts it is reported.
            public void Dispose()
            {
                if (_disposed) return;
                Remove(Sibling);
                Remove(MissingPath);
                Remove(Path);
                _disposed = true;
            }

            private void Remove(string directory)
            {
                if (!string.Equals(System.IO.Path.GetDirectoryName(directory), _output,
                        StringComparison.OrdinalIgnoreCase)
                    || !System.IO.Path.GetFileName(directory).StartsWith(Prefix, StringComparison.Ordinal))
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

            //◆ One process-local base for this case's own mutable files, under this process's own TEMP.
            //◇ These roots are created and deleted while a case runs. The build output is NEVER written,
            //◇ because an acceptance run hashes every file under out-*\bin before and after: a root appearing
            //◇ and vanishing there fails a CONCURRENT run of another assembly, which is a tangle between
            //◇ unrelated cases rather than a fact about this unit. That is exactly what was observed.
            //◇ The former out-*\bin shape check is gone with it: its only purpose was to prove the output this
            //◇ writes into is an isolated build output, and the build provenance already binds the actual
            //◇ assembly these cases ran from.
            //◇ The shared parent is left standing. Removing it would race a concurrent case under the same
            //◇ TEMP, and each case still removes its own uniquely named roots below.
            private static string IsolatedOutput()
            {
                string temp = System.IO.Path.GetFullPath(System.IO.Path.GetTempPath()).TrimEnd('\\');
                string owned = System.IO.Path.Combine(temp, Prefix + "cases");
                Directory.CreateDirectory(owned);
                return owned;
            }
        }
    }
}
