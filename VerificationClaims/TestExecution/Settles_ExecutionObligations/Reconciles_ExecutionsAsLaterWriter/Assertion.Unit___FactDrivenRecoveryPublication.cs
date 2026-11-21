//◆ Scope: Checks recovery publication of a configured namespace against controlled Record and file offers.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    public sealed partial class FactDrivenRecoveryTest
    {

        //◆ Scope:
        //◆   Covers:     A later pass over a finalized, published record whose visible Evidence prefix is exactly
        //◆               the extent its Finalized fact sealed. It authors only its handoff, answers Settled and gives
        //◆               its course back with one close, opening no Evidence cursor and asking no completeness
        //◆               assessment.
        //◆   Excludes:   A finalized record that still owes publication, which folds Evidence to stage its payloads.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Count Evidence cursor opens and assessor requests, not only the answer.
        //◇   Because:    Deciding settlement only after the Evidence fold gives the same answer while paying both.
        [Fact]
        public void ReconcileExecution_OpensNoEvidenceCursorAndAsksNoAssessment_WhenAlreadyPublished()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            ScriptedCompleteness completeness = Assessed();
            var video = new ScriptedVideo();
            var files = new ScriptedWorkFiles();
            offers.ScriptActivationHost(new ParticipantIdentity(777, HostBirth, "runtime-host"));
            Published(read, 6);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), completeness, video, files);
            ReconcileAnswer again = recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None);
            Assert.True(again.Status == ReconcileStatus.Settled, again.Status + ": " + again.Reason);
            Assert.False(again.NativeCustodyOwed);
            Assert.Empty(read.Opened);
            Assert.Empty(completeness.Asked);
            Assert.Equal(1, read.SourceReads);
            Assert.Single(read.OpenedCommands);
            Assert.Equal(Handed(), offers.Created[0].Appends);
            Assert.Equal(1, offers.Created[0].Closes);
            Assert.Empty(files.Staged);
            Assert.Empty(files.Verified);
            Assert.Empty(files.Published);
            Assert.Empty(video.Encodes);
            Assert.Empty(video.Verifications);
        }

        //◆ Scope:        Check staging asks for every qualified retained payload named by the accepted pair before the
        //◆               configured seal.
        [Fact]
        public void ReconcileExecution_StagesEveryRetainedPayloadTheAcceptedPairNames_BeforeSealingIt()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var files = new ScriptedWorkFiles();
            Staging(read);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), files);
            Assert.Equal(ReconcileStatus.Settled, recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None).Status);
            Assert.Equal(new[] { "videos/job-1.mp4", "stills/still-1.jpg" }, files.Staged);
            Assert.Equal(new[] { "recording-closed:recovered-recording-closed-exec-01",
                "handoff:recovered-handoff-exec-01",
                "finalized:recovered-finalized-exec-01",
                "publication:Local/Verified", "publication:Configured/Verified" }, offers.Created[0].Appends);
            Assert.Equal(new[] { Destination }, files.Published);
        }

        //◆ BoundInference:
        //◆   From:       A scripted retained-payload copy cannot establish verification.
        //◆   Warrants:   Recovery stays Pending, requests no publication fact and leaves the configured namespace
        //◆               unsealed.
        [Fact]
        public void ReconcileExecution_PublishesNoConfiguredNamespace_WhenARetainedPayloadCannotBeStaged()
        {
            foreach (OutputPublicationStanding unusable in new[]
                { OutputPublicationStanding.Refused, OutputPublicationStanding.Unknown,
                    OutputPublicationStanding.AlreadyPresent })
            {
                var offers = new RecordCourseOffers();
                var read = new ScriptedRecordRead();
                var files = new ScriptedWorkFiles();
                files.ScriptStagedPayloads(OutputPublicationStanding.Published, unusable);
                Staging(read);
                IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                    new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), files);
                ReconcileAnswer answer = recovery.ReconcileExecution(
                    Request(Binding("exec-01", "activation-01")), CancellationToken.None);
                Assert.True(answer.Status == ReconcileStatus.Pending,
                    unusable + " answered " + answer.Status + ": " + answer.Reason);
                Assert.Equal(new[] { "videos/job-1.mp4", "stills/still-1.jpg" }, files.Staged);
                Assert.Equal(new[] { "recording-closed:recovered-recording-closed-exec-01",
                    "handoff:recovered-handoff-exec-01",
                    "finalized:recovered-finalized-exec-01" }, offers.Created[0].Appends);
                Assert.Empty(offers.Created[0].Publications);
                Assert.Empty(files.Published);
                Assert.Equal(new[] { "C:\\published\\.staging-exec-01" }, files.RemovedStages);
            }
        }

        //◆ Scope:
        //◆   Covers:     Recover from a scripted lost configured-rename reply by verifying the exact finalized pair and
        //◆               its payloads read-only. Only configured standing is newly recorded.
        //◆   Excludes:   Actual rename or file verification.
        [Fact]
        public void ReconcileExecution_ConvergesOnItsOwnConfiguredNamespace_WhenTheRenameReplyWasLost()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var files = new ScriptedWorkFiles();
            Staging(read);
            Staged(read);
            read.ScriptPublishedNamespace(read.PublishedPair(Binding("exec-01", "activation-01")));
            files.ScriptPublishedPayloads(Disposition.Observed);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), files);
            Assert.Equal(ReconcileStatus.Settled, recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None).Status);
            Assert.Empty(files.Published);
            Assert.True(read.NamespaceReads > 0, "the namespace must be established by its own public read");
            Assert.Equal(new[] { "videos/job-1.mp4", "stills/still-1.jpg" }, files.Verified);
            Assert.Empty(files.Staged);
            Assert.Equal(Handed("publication:Configured/Verified"), offers.Created[0].Appends);
            Assert.Single(files.RemovedStages);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Return AlreadyPresent with a namespace that differs from this execution's finished work.
        //◇   Because:    Recovery must neither bless it nor repair it by copying, replacing or removing it.
        [Fact]
        public void ReconcileExecution_PublishesNothing_WhenTheConfiguredNamespaceIsNotItsOwnWork()
        {
            foreach (Disposition unusable in new[] { Disposition.Absent, Disposition.Unavailable })
            {
                var offers = new RecordCourseOffers();
                var read = new ScriptedRecordRead();
                var files = new ScriptedWorkFiles();
                Staging(read);
                Staged(read);
                read.ScriptPublishedNamespace(read.PublishedPair(Binding("exec-01", "activation-01")));
                files.ScriptPublishedPayloads(unusable);
                files.ScriptNamespace(OutputPublicationStanding.AlreadyPresent);
                IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                    new ScriptedOutcomePolicy(), Assessed(), new ScriptedVideo(), files);
                ReconcileAnswer answer = recovery.ReconcileExecution(
                    Request(Binding("exec-01", "activation-01")), CancellationToken.None);
                Assert.True(answer.Status == ReconcileStatus.Pending,
                    unusable + " answered " + answer.Status + ": " + answer.Reason);
                Assert.Equal(new[] { "videos/job-1.mp4" }, files.Verified);
                Assert.Contains(unusable == Disposition.Absent ? "is not there or is not those bytes"
                    : "could not be established", answer.Reason);
                Assert.Empty(offers.Created[0].Publications);
                Assert.DoesNotContain("publication:Configured/Verified", offers.Created[0].Appends);
                Assert.Empty(files.Staged);
                Assert.Empty(files.RemovedStages);
            }
        }

        //◆ Scope:        Check the partial stage is released after a failed copy, and a later pass starts an empty
        //◆               stage without another encode.
        [Fact]
        public void ReconcileExecution_ReleasesItsOwnPartialStage_SoTheNextPassCanCopyAndSettle()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var files = new ScriptedWorkFiles();
            var video = new ScriptedVideo();
            Staging(read);
            files.ScriptStagedPayloads(OutputPublicationStanding.Published, OutputPublicationStanding.Refused);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, files);
            ExecutionBinding binding = Binding("exec-01", "activation-01");
            ReconcileAnswer owed = recovery.ReconcileExecution(Request(binding), CancellationToken.None);
            Assert.Equal(ReconcileStatus.Pending, owed.Status);
            Assert.Single(files.RemovedStages);
            Assert.Contains("released", owed.Reason);
            Assert.Empty(files.Published);
            Assert.Empty(offers.Created[0].Publications);

            files.ScriptStagedPayloads(OutputPublicationStanding.Published);
            Assert.Equal(ReconcileStatus.Settled,
                recovery.ReconcileExecution(Request(binding), CancellationToken.None).Status);
            Assert.Empty(video.Encodes);
            Assert.Equal(new[] { Destination }, files.Published);
            Assert.Equal(new[] { PublicationScope.Local, PublicationScope.Configured },
                Scoped(offers.Created[1].Publications));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Pair a durable local Verified fact with a missing transient stage and no configured namespace.
        //◇   Because:    Past local verification does not witness that the stage still exists. A bounded rebuild stages
        //◇               the exact retained payloads without another local fact or encode.
        [Fact]
        public void ReconcileExecution_RebuildsItsOwnStage_WhenAPastLocalFactOutlivedIt()
        {
            var offers = new RecordCourseOffers();
            var read = new ScriptedRecordRead();
            var files = new ScriptedWorkFiles();
            var video = new ScriptedVideo();
            Staging(read);
            Staged(read);
            files.ScriptNamespaces(OutputPublicationStanding.Refused, OutputPublicationStanding.Published);
            IRecovery recovery = Recovery(offers, new RecoveryCustody(), read, Union(),
                new ScriptedOutcomePolicy(), Assessed(), video, files);
            Assert.Equal(ReconcileStatus.Settled, recovery.ReconcileExecution(
                Request(Binding("exec-01", "activation-01")), CancellationToken.None).Status);
            Assert.Equal(new[] { "videos/job-1.mp4", "stills/still-1.jpg" }, files.Staged);
            Assert.Empty(video.Encodes);
            Assert.Equal(2, files.Published.Count);
            Assert.Equal(Handed("publication:Configured/Verified"), offers.Created[0].Appends);
            //◆ Invariant:    The rebuild in this case is one bounded step; the origin prefix pair is folded once, not
            //◆               on every configured probe.
            Assert.True(read.NamespaceReads <= 3,
                "a rebuild must stay a small bounded cost, not an unbounded retry loop: "
                    + read.NamespaceReads + " namespace reads");
            Assert.Equal(1, read.SourceReads - read.NamespaceReads);
        }
    }
}
