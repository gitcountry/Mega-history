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
                Assert.Equal("videos/job-7-attempt-3.mp4", answer.RelativePath);
                //◇ The same binding instance, not an equal one: the candidate's accepted bytes are handed back
                //◇ and nothing is re-hashed, so this unit cannot invent a second verification.
                Assert.Same(accepted, answer.Content);
                Assert.Equal(bytes, File.ReadAllBytes(root.Published("job-7-attempt-3.mp4")));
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
                root.WritePublished("job-7-attempt-3.mp4", existing);
                string scratch = root.WriteScratch("scratch-01.mp4", fresh);
                var accepted = new ContentBinding(fresh.Length, "digest-of-the-verified-scratch");
                OutputPublicationAnswer answer = new WorkFiles(root.Root, TimeProvider.System).PublishNoReplace(
                    root.Activation, Job("job-7"), "attempt-3", new VerifiedVideoCandidate(scratch, accepted),
                    Healthy(), CancellationToken.None);
                Assert.Equal(OutputPublicationStanding.AlreadyPresent, answer.Standing);
                Assert.Equal("videos/job-7-attempt-3.mp4", answer.RelativePath);
                //◇ A binding here would let a caller treat the existing file as verified and skip the
                //◇ verify-existing course it still owes.
                Assert.Null(answer.Content);
                Assert.Equal(existing, File.ReadAllBytes(root.Published("job-7-attempt-3.mp4")));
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
                Assert.Equal("videos/job-7-attempt-3.mp4", retry.RelativePath);
                Assert.Null(retry.Content);
                Assert.Equal(bytes, File.ReadAllBytes(root.Published("job-7-attempt-3.mp4")));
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
                    Payload("videos/job-7-attempt-3.mp4", accepted, RepresentationRules.Mp4V1RuleId),
                    root.StageRoot, Healthy(), CancellationToken.None);
                Assert.Equal(OutputPublicationStanding.Published, answer.Standing);
                Assert.Equal("videos/job-7-attempt-3.mp4", answer.RelativePath);
                Assert.Same(accepted, answer.Content);
                Assert.Equal(bytes, File.ReadAllBytes(root.Staged("videos/job-7-attempt-3.mp4")));
                //◆ A copy, not a move: the retained artifact stays where the execution owns it.
                Assert.Equal(bytes, File.ReadAllBytes(source));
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

        //◇ An unadmitted rule is how a temporary frame or an unqualified still is kept out: only the
        //◇ qualifier's own declared Jpeg and Mp4 rule ids are copied as retained payloads.
        [Fact]
        public void CopyRetainedArtifact_RefusesUnqualifiedForeignOrEscapingPayloads_AndThenCopiesAHealthyOne()
        {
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
                    files.CopyRetainedArtifact(root.Foreign, Payload(relative, accepted, RepresentationRules.Mp4V1RuleId), root.StageRoot, Healthy(), CancellationToken.None),
                    files.CopyRetainedArtifact(root.Activation, Payload("../escape.mp4", accepted, RepresentationRules.Mp4V1RuleId), root.StageRoot, Healthy(), CancellationToken.None),
                    files.CopyRetainedArtifact(root.Activation, Payload(relative, null, RepresentationRules.Mp4V1RuleId), root.StageRoot, Healthy(), CancellationToken.None),
                    files.CopyRetainedArtifact(root.Activation, Payload(relative, accepted, RepresentationRules.Mp4V1RuleId), root.ForeignStageRoot, Healthy(), CancellationToken.None),
                    files.CopyRetainedArtifact(root.Activation, Payload(relative, accepted, RepresentationRules.Mp4V1RuleId), null, Healthy(), CancellationToken.None),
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
                    Payload(relative, accepted, RepresentationRules.Mp4V1RuleId), root.StageRoot, Healthy(),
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
                    new ContentBinding(bytes.Length, Sha256(bytes)), RepresentationRules.Mp4V1RuleId);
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
                Assert.False(Directory.Exists(root.StagePath));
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
                Foreign = Snapshot(new StorageRoot(System.IO.Path.Combine(_output, Prefix + "foreign")));
            }

            internal string Path { get; }
            internal StorageRoot Root { get; }
            internal ActivationSnapshot Activation { get; }
            internal ActivationSnapshot Foreign { get; }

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

            internal string Staged(string relativePath)
            {
                return System.IO.Path.Combine(StagePath, relativePath.Replace('/', '\\'));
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

            private static string IsolatedOutput()
            {
                string output = System.IO.Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd('\\');
                var folder = new DirectoryInfo(output);
                bool shared = folder.Name == "bin" && folder.Parent != null
                    && folder.Parent.Name.StartsWith("out-", StringComparison.Ordinal);
                bool perProject = folder.Parent != null && folder.Parent.Name == "bin"
                    && folder.Parent.Parent != null
                    && folder.Parent.Parent.Name.StartsWith("out-", StringComparison.Ordinal);
                if (!shared && !perProject)
                    throw new InvalidOperationException("the test assembly is not running from an isolated "
                        + "out-*\\bin output: " + output);
                return output;
            }
        }
    }
}
