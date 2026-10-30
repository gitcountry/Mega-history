//◆ Cases for ReadinessRules.Derive over contract-valid read answers: publication precedence, indexed absence versus
//◆  running, changing and failed reads, typed refusals, terminal with and without an inventory, and every pending
//◆  reason. Pure values in, one Readiness out; no collaborator, clock or file is involved.
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Derives_ExecutionReadiness
{
    public sealed class Derives_ExecutionReadinessUnitTest
    {
        private static readonly TerminalOutcome[] Outcomes = { TerminalOutcome.Succeeded, TerminalOutcome.Failed, TerminalOutcome.Interrupted };

        private static Readiness Derive(ReadExecutionResult history, ReadAnswers.InventoryRead evidence, PublicationAnswer publication)
        {
            return new ReadinessRules().Derive(history, evidence == null ? null : evidence.Answer, publication,
                evidence == null ? default(ImmutableArray<PendingJob>) : evidence.PendingJobs);
        }

        private static void AssertKind(string label, ReadinessKind kind, Readiness actual)
        {
            Assert.True(kind == actual.Kind, label + ": expected " + kind + " but was " + actual.Kind + "/" + actual.Unavailable);
            Assert.Equal(ReadinessUnavailable.None, actual.Unavailable);
            Assert.Empty(actual.Pending);
            Assert.Empty(actual.PendingJobs);
            Assert.Null(actual.Failure);
        }

        private static void AssertUnavailable(string label, ReadinessUnavailable reason, Readiness actual)
        {
            Assert.True(ReadinessKind.Unavailable == actual.Kind, label + ": expected Unavailable(" + reason + ") but was " + actual.Kind + "/" + actual.Unavailable);
            Assert.True(reason == actual.Unavailable, label + ": expected " + reason + " but was " + actual.Unavailable);
            Assert.False(string.IsNullOrEmpty(actual.UnavailableWhat), label + ": an Unavailable readiness says what is unavailable");
            Assert.Empty(actual.Pending);
            Assert.Empty(actual.PendingJobs);
            Assert.Null(actual.Failure);
        }


        //◇ Twins: the same terminal without a publication record is AcceptanceUnknown, and an observed incomplete
        //◇  publication is not Published.
        [Fact]
        public void Derive_AnswersPublished_WhenPublicationFound_EvenWithOriginalSourceAndInventoryAbsent()
        {
            Readiness published = Derive(ReadAnswers.HistoryTerminal(), ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent), ReadAnswers.PublicationFound());
            Readiness noRecord = Derive(ReadAnswers.HistoryTerminal(), ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent), ReadAnswers.PublicationRead(PublicationReadStatus.Absent));
            Readiness incomplete = Derive(ReadAnswers.HistoryTerminal(), ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent), ReadAnswers.PublicationRead(PublicationReadStatus.Incomplete));

            AssertKind("publication found", ReadinessKind.Published, published);
            AssertUnavailable("publication absent", ReadinessUnavailable.AcceptanceUnknown, noRecord);
            AssertUnavailable("publication incomplete", ReadinessUnavailable.PublicationIncomplete, incomplete);
        }

        [Fact]
        public void Derive_AnswersPublished_WhenPublicationFound_WhateverHistoryAndEvidenceReadsSay()
        {
            ReadExecutionResult[] histories =
            {
                ReadAnswers.HistoryRunning(),
                ReadAnswers.HistoryTerminal(TerminalOutcome.Interrupted),
                ReadAnswers.HistoryRead(ReadExecutionStatus.ExecutionAbsent),
                ReadAnswers.HistoryRead(ReadExecutionStatus.Changing),
                ReadAnswers.HistoryRead(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ExpectedRecordMissing),
                ReadAnswers.HistoryRead(ReadExecutionStatus.Refused, ReadUnavailableReason.None, RefusalExplanation.Corrupt),
                ReadAnswers.HistoryTerminal(TerminalOutcome.Failed, FrozenPolicyKind.Invalid),
            };
            ReadAnswers.InventoryRead[] evidences =
            {
                ReadAnswers.EvidenceRead(EvidenceReadStatus.Changing),
                ReadAnswers.EvidenceRead(EvidenceReadStatus.Unavailable),
                ReadAnswers.EvidenceFound(EvidenceStage.HandoffBound, ReadAnswers.Job("p", 7, JobDisposition.Pending, PendingReason.CpuBusy)),
            };

            for (int h = 0; h < histories.Length; h++)
                for (int e = 0; e < evidences.Length; e++)
                    AssertKind("history " + h + " evidence " + e, ReadinessKind.Published, Derive(histories[h], evidences[e], ReadAnswers.PublicationFound()));
        }

        [Fact]
        public void Derive_AnswersFinalizationFailed_WithRecordedFailure_ForEveryTestOutcome()
        {
            PublicationFailure failure = ReadAnswers.Failure();

            foreach (TerminalOutcome outcome in Outcomes)
            {
                Readiness readiness = Derive(ReadAnswers.HistoryTerminal(outcome), ReadAnswers.EvidenceFound(EvidenceStage.Sealed), ReadAnswers.PublicationFailed(failure));

                Assert.Equal(ReadinessKind.FinalizationFailed, readiness.Kind);
                Assert.Same(failure, readiness.Failure);
                Assert.Equal(PublicationFailureReason.SourcePayloadMismatch, readiness.Failure.Reason);
                Assert.Equal(ReadinessUnavailable.None, readiness.Unavailable);
                Assert.Empty(readiness.Pending);
                Assert.Empty(readiness.PendingJobs);
            }
        }

        [Fact]
        public void Derive_AnswersFinalizationFailed_WhenPublicationFailed_WithHistoryAbsentOrInventoryUnreadable()
        {
            PublicationFailure failure = ReadAnswers.Failure();

            Readiness noHistory = Derive(ReadAnswers.HistoryRead(ReadExecutionStatus.ExecutionAbsent), ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent), ReadAnswers.PublicationFailed(failure));
            Readiness noInventory = Derive(ReadAnswers.HistoryTerminal(), ReadAnswers.EvidenceRead(EvidenceReadStatus.Unavailable), ReadAnswers.PublicationFailed(failure));

            Assert.Equal(ReadinessKind.FinalizationFailed, noHistory.Kind);
            Assert.Same(failure, noHistory.Failure);
            Assert.Equal(ReadinessKind.FinalizationFailed, noInventory.Kind);
            Assert.Same(failure, noInventory.Failure);
        }


        [Fact]
        public void Derive_AnswersActivationAbsent_WhenHistoryAbsent_RegardlessOfInventory()
        {
            ReadAnswers.InventoryRead[] evidences =
            {
                ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent),
                ReadAnswers.EvidenceFound(EvidenceStage.HandoffBound, ReadAnswers.Job("p", 7, JobDisposition.Pending, PendingReason.CpuBusy)),
            };

            foreach (ReadAnswers.InventoryRead evidence in evidences)
                AssertKind("absent history", ReadinessKind.ActivationAbsent, Derive(ReadAnswers.HistoryRead(ReadExecutionStatus.ExecutionAbsent), evidence, ReadAnswers.PublicationRead(PublicationReadStatus.Absent)));
        }

        //◇ Twin: the same history with a terminal is not Running.
        [Fact]
        public void Derive_AnswersRunning_WhenHistoryHasNoTerminal_WhateverTheInventoryAndPublicationReads()
        {
            ReadAnswers.InventoryRead[] evidences =
            {
                ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent),
                ReadAnswers.EvidenceRead(EvidenceReadStatus.Unavailable),
                ReadAnswers.EvidenceFound(EvidenceStage.Open, ReadAnswers.Job("p", 7, JobDisposition.Pending, PendingReason.NotStarted)),
            };

            foreach (ReadAnswers.InventoryRead evidence in evidences)
                AssertKind("running", ReadinessKind.Running, Derive(ReadAnswers.HistoryRunning(), evidence, ReadAnswers.PublicationRead(PublicationReadStatus.Absent)));
            Readiness terminal = Derive(ReadAnswers.HistoryTerminal(), evidences[2], ReadAnswers.PublicationRead(PublicationReadStatus.Absent));
            Assert.NotEqual(ReadinessKind.Running, terminal.Kind);
        }

        [Fact]
        public void Derive_AnswersRunning_WhenFrozenPolicyFailedAndNoTerminalYet()
        {
            Readiness readiness = Derive(ReadAnswers.HistoryRunning(FrozenPolicyKind.Invalid), ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent), ReadAnswers.PublicationRead(PublicationReadStatus.Absent));

            AssertKind("running, failed policy", ReadinessKind.Running, readiness);
        }

        [Fact]
        public void Derive_AnswersChanging_WhenHistoryChanging_AndNeverRunning()
        {
            Readiness readiness = Derive(ReadAnswers.HistoryRead(ReadExecutionStatus.Changing), ReadAnswers.EvidenceFound(EvidenceStage.Open), ReadAnswers.PublicationRead(PublicationReadStatus.Absent));

            AssertUnavailable("history changing", ReadinessUnavailable.Changing, readiness);
        }

        [Fact]
        public void Derive_AnswersReadFailed_WhenHistoryUnavailableExpiredCancelledOrOtherwiseRefused()
        {
            ReadExecutionResult[] failed =
            {
                ReadAnswers.HistoryRead(ReadExecutionStatus.Unavailable, ReadUnavailableReason.Storage),
                ReadAnswers.HistoryRead(ReadExecutionStatus.Unavailable, ReadUnavailableReason.None),
                ReadAnswers.HistoryRead(ReadExecutionStatus.Expired),
                ReadAnswers.HistoryRead(ReadExecutionStatus.Cancelled),
                ReadAnswers.HistoryRead(ReadExecutionStatus.Refused, ReadUnavailableReason.None, RefusalExplanation.Foreign),
                ReadAnswers.HistoryRead(ReadExecutionStatus.Refused, ReadUnavailableReason.None, RefusalExplanation.DigestMismatch),
            };

            for (int i = 0; i < failed.Length; i++)
                AssertUnavailable("failed history read " + i, ReadinessUnavailable.ReadFailed, Derive(failed[i], ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent), ReadAnswers.PublicationRead(PublicationReadStatus.Absent)));
        }

        [Fact]
        public void Derive_AnswersTypedDamage_WhenHistoryRefusedAsCorruptOrIncompatibleFormat()
        {
            Readiness corrupt = Derive(ReadAnswers.HistoryRead(ReadExecutionStatus.Refused, ReadUnavailableReason.None, RefusalExplanation.Corrupt), ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent), ReadAnswers.PublicationRead(PublicationReadStatus.Absent));
            Readiness old = Derive(ReadAnswers.HistoryRead(ReadExecutionStatus.Refused, ReadUnavailableReason.None, RefusalExplanation.IncompatibleFormat), ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent), ReadAnswers.PublicationRead(PublicationReadStatus.Absent));

            AssertUnavailable("corrupt", ReadinessUnavailable.Corrupt, corrupt);
            AssertUnavailable("incompatible", ReadinessUnavailable.IncompatibleFormat, old);
        }

        //◇ Twins: a plain storage failure stays ReadFailed, and a missing inventory never produces
        //◇  ExpectedRecordMissing, with or without a terminal.
        [Fact]
        public void Derive_AnswersExpectedRecordMissing_OnlyForTheHistoryOwnersPinnedMissingRecord()
        {
            Readiness pinned = Derive(ReadAnswers.HistoryRead(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ExpectedRecordMissing), ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent), ReadAnswers.PublicationRead(PublicationReadStatus.Absent));
            Readiness storage = Derive(ReadAnswers.HistoryRead(ReadExecutionStatus.Unavailable, ReadUnavailableReason.Storage), ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent), ReadAnswers.PublicationRead(PublicationReadStatus.Absent));
            Readiness noInventory = Derive(ReadAnswers.HistoryTerminal(), ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent), ReadAnswers.PublicationRead(PublicationReadStatus.Absent));

            AssertUnavailable("pinned history", ReadinessUnavailable.ExpectedRecordMissing, pinned);
            AssertUnavailable("storage failure", ReadinessUnavailable.ReadFailed, storage);
            AssertUnavailable("absent inventory", ReadinessUnavailable.AcceptanceUnknown, noInventory);
        }


        [Fact]
        public void Derive_AnswersAcceptanceUnknown_WhenTerminalAndInventoryAbsent_ForEveryOutcome()
        {
            foreach (TerminalOutcome outcome in Outcomes)
                foreach (FrozenPolicyKind policy in new[] { FrozenPolicyKind.Resolved, FrozenPolicyKind.NoConfiguredCoverage })
                    AssertUnavailable(outcome + "/" + policy, ReadinessUnavailable.AcceptanceUnknown,
                        Derive(ReadAnswers.HistoryTerminal(outcome, policy), ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent), ReadAnswers.PublicationRead(PublicationReadStatus.Absent)));
        }

        //◇ the three terminal states share one history, so only their records can distinguish them.
        [Fact]
        public void Derive_DistinguishesAcceptanceUnknownFromPendingWorkAndFinalizationFailed()
        {
            Readiness unknown = Derive(ReadAnswers.HistoryTerminal(), ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent), ReadAnswers.PublicationRead(PublicationReadStatus.Absent));
            Readiness pending = Derive(ReadAnswers.HistoryTerminal(), ReadAnswers.EvidenceFound(EvidenceStage.Sealed), ReadAnswers.PublicationRead(PublicationReadStatus.Absent));
            Readiness failed = Derive(ReadAnswers.HistoryTerminal(), ReadAnswers.EvidenceFound(EvidenceStage.Sealed), ReadAnswers.PublicationFailed(ReadAnswers.Failure()));

            Assert.Equal(ReadinessKind.Unavailable, unknown.Kind);
            Assert.Equal(ReadinessUnavailable.AcceptanceUnknown, unknown.Unavailable);
            Assert.Equal(ReadinessKind.TerminalPendingWork, pending.Kind);
            Assert.Equal(ReadinessKind.FinalizationFailed, failed.Kind);
        }

        [Fact]
        public void Derive_DistinguishesUnknownFromPendingRunningCompletedFailedIncomplete()
        {
            PublicationAnswer none = ReadAnswers.PublicationRead(PublicationReadStatus.Absent);
            var answers = new Dictionary<string, Readiness>
            {
                { "running", Derive(ReadAnswers.HistoryRunning(), ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent), none) },
                { "activation absent", Derive(ReadAnswers.HistoryRead(ReadExecutionStatus.ExecutionAbsent), ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent), none) },
                { "pending work", Derive(ReadAnswers.HistoryTerminal(), ReadAnswers.EvidenceFound(EvidenceStage.Sealed), none) },
                { "published", Derive(ReadAnswers.HistoryTerminal(), ReadAnswers.EvidenceFound(EvidenceStage.Sealed), ReadAnswers.PublicationFound()) },
                { "finalization failed", Derive(ReadAnswers.HistoryTerminal(), ReadAnswers.EvidenceFound(EvidenceStage.Sealed), ReadAnswers.PublicationFailed(ReadAnswers.Failure())) },
                { "acceptance unknown", Derive(ReadAnswers.HistoryTerminal(), ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent), none) },
                { "publication incomplete", Derive(ReadAnswers.HistoryTerminal(), ReadAnswers.EvidenceFound(EvidenceStage.Sealed), ReadAnswers.PublicationRead(PublicationReadStatus.Incomplete)) },
                { "changing", Derive(ReadAnswers.HistoryRead(ReadExecutionStatus.Changing), ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent), none) },
                { "read failed", Derive(ReadAnswers.HistoryRead(ReadExecutionStatus.Expired), ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent), none) },
                { "corrupt", Derive(ReadAnswers.HistoryRead(ReadExecutionStatus.Refused, ReadUnavailableReason.None, RefusalExplanation.Corrupt), ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent), none) },
                { "incompatible", Derive(ReadAnswers.HistoryRead(ReadExecutionStatus.Refused, ReadUnavailableReason.None, RefusalExplanation.IncompatibleFormat), ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent), none) },
                { "expected record missing", Derive(ReadAnswers.HistoryRead(ReadExecutionStatus.Unavailable, ReadUnavailableReason.ExpectedRecordMissing), ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent), none) },
                { "policy failed", Derive(ReadAnswers.HistoryTerminal(TerminalOutcome.Failed, FrozenPolicyKind.Incompatible), ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent), none) },
            };

            var seen = new Dictionary<string, string>();
            foreach (KeyValuePair<string, Readiness> answer in answers)
            {
                string identity = answer.Value.Kind + "/" + answer.Value.Unavailable;
                string earlier;
                Assert.False(seen.TryGetValue(identity, out earlier), answer.Key + " collapses into " + earlier + " as " + identity);
                seen.Add(identity, answer.Key);
            }
        }

        [Fact]
        public void Derive_AnswersChanging_WhenTerminalAndInventoryChanging_AndNeverPendingWork()
        {
            Readiness readiness = Derive(ReadAnswers.HistoryTerminal(), ReadAnswers.EvidenceRead(EvidenceReadStatus.Changing), ReadAnswers.PublicationRead(PublicationReadStatus.Absent));

            AssertUnavailable("inventory changing", ReadinessUnavailable.Changing, readiness);
        }

        [Fact]
        public void Derive_AnswersReadFailed_WhenTerminalAndInventoryUnreadable_NotAcceptanceUnknown()
        {
            EvidenceReadStatus[] failed = { EvidenceReadStatus.Unavailable, EvidenceReadStatus.Refused, EvidenceReadStatus.Expired, EvidenceReadStatus.Cancelled };

            foreach (EvidenceReadStatus status in failed)
                AssertUnavailable("inventory " + status, ReadinessUnavailable.ReadFailed,
                    Derive(ReadAnswers.HistoryTerminal(), ReadAnswers.EvidenceRead(status, status == EvidenceReadStatus.Refused ? SourceReadIssue.Foreign : SourceReadIssue.None), ReadAnswers.PublicationRead(PublicationReadStatus.Absent)));
        }

        //◇ a publication that could not be read may be the record that outranks everything below it, so a
        //◇  terminal is never judged AcceptanceUnknown or pending work on its strength; Running, which needs no
        //◇  publication, is unaffected.
        [Fact]
        public void Derive_AnswersReadFailed_WhenTerminalAndPublicationUnreadable_NotAcceptanceUnknownNorPending()
        {
            PublicationReadStatus[] failed = { PublicationReadStatus.Unavailable, PublicationReadStatus.Expired, PublicationReadStatus.Cancelled };

            foreach (PublicationReadStatus status in failed)
            {
                AssertUnavailable("absent inventory, publication " + status, ReadinessUnavailable.ReadFailed, Derive(ReadAnswers.HistoryTerminal(), ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent), ReadAnswers.PublicationRead(status)));
                AssertUnavailable("present inventory, publication " + status, ReadinessUnavailable.ReadFailed, Derive(ReadAnswers.HistoryTerminal(), ReadAnswers.EvidenceFound(EvidenceStage.Sealed), ReadAnswers.PublicationRead(status)));
                AssertKind("running, publication " + status, ReadinessKind.Running, Derive(ReadAnswers.HistoryRunning(), ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent), ReadAnswers.PublicationRead(status)));
            }
        }

        [Fact]
        public void Derive_AnswersPublicationIncomplete_WhenTerminalAndPublicationIncomplete()
        {
            Readiness withInventory = Derive(ReadAnswers.HistoryTerminal(), ReadAnswers.EvidenceFound(EvidenceStage.Sealed), ReadAnswers.PublicationRead(PublicationReadStatus.Incomplete));
            Readiness withoutInventory = Derive(ReadAnswers.HistoryTerminal(), ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent), ReadAnswers.PublicationRead(PublicationReadStatus.Incomplete));

            AssertUnavailable("sealed inventory", ReadinessUnavailable.PublicationIncomplete, withInventory);
            AssertUnavailable("no inventory", ReadinessUnavailable.PublicationIncomplete, withoutInventory);
        }

        //◇ Twins: a deliberate NoConfiguredCoverage and a Resolved policy are not failures and keep the ordinary
        //◇  inventory derivation.
        [Fact]
        public void Derive_AnswersPolicyResolutionFailed_WhenTerminalAndFrozenPolicyFailed_ButNotForNoConfiguredCoverage()
        {
            FrozenPolicyKind[] failed = { FrozenPolicyKind.Invalid, FrozenPolicyKind.Incompatible, FrozenPolicyKind.Unavailable };
            PublicationAnswer none = ReadAnswers.PublicationRead(PublicationReadStatus.Absent);

            foreach (FrozenPolicyKind policy in failed)
            {
                AssertUnavailable("absent inventory, " + policy, ReadinessUnavailable.PolicyResolutionFailed, Derive(ReadAnswers.HistoryTerminal(TerminalOutcome.Succeeded, policy), ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent), none));
                AssertUnavailable("present inventory, " + policy, ReadinessUnavailable.PolicyResolutionFailed, Derive(ReadAnswers.HistoryTerminal(TerminalOutcome.Succeeded, policy), ReadAnswers.EvidenceFound(EvidenceStage.HandoffBound), none));
            }
            AssertUnavailable("no configured coverage", ReadinessUnavailable.AcceptanceUnknown, Derive(ReadAnswers.HistoryTerminal(TerminalOutcome.Succeeded, FrozenPolicyKind.NoConfiguredCoverage), ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent), none));
            Assert.Equal(ReadinessKind.TerminalPendingWork, Derive(ReadAnswers.HistoryTerminal(TerminalOutcome.Succeeded, FrozenPolicyKind.NoConfiguredCoverage), ReadAnswers.EvidenceFound(EvidenceStage.HandoffBound), none).Kind);
        }


        [Fact]
        public void Derive_AnswersHandoffNotBound_WhenTerminalAndOpenInventoryHasZeroJobs()
        {
            Readiness readiness = Derive(ReadAnswers.HistoryTerminal(), ReadAnswers.EvidenceFound(EvidenceStage.Open), ReadAnswers.PublicationRead(PublicationReadStatus.Absent));

            Assert.Equal(ReadinessKind.TerminalPendingWork, readiness.Kind);
            Assert.Equal(new[] { PendingWorkReason.HandoffNotBound }, readiness.Pending);
            Assert.Empty(readiness.PendingJobs);
            Assert.Equal(ReadinessUnavailable.None, readiness.Unavailable);
            Assert.Null(readiness.Failure);
        }

        [Fact]
        public void Derive_AnswersSealAndPublishOwed_WhenHandoffBoundWithZeroJobs_AndOnlyPublishOwedOnceSealed()
        {
            PublicationAnswer none = ReadAnswers.PublicationRead(PublicationReadStatus.Absent);

            Readiness bound = Derive(ReadAnswers.HistoryTerminal(), ReadAnswers.EvidenceFound(EvidenceStage.HandoffBound), none);
            Readiness sealedSource = Derive(ReadAnswers.HistoryTerminal(), ReadAnswers.EvidenceFound(EvidenceStage.Sealed), none);

            Assert.Equal(ReadinessKind.TerminalPendingWork, bound.Kind);
            Assert.Equal(new[] { PendingWorkReason.SealOwed, PendingWorkReason.PublishOwed }, bound.Pending);
            Assert.Empty(bound.PendingJobs);
            Assert.Equal(ReadinessKind.TerminalPendingWork, sealedSource.Kind);
            Assert.Equal(new[] { PendingWorkReason.PublishOwed }, sealedSource.Pending);
            Assert.Empty(sealedSource.PendingJobs);
        }

        [Fact]
        public void Derive_RetainsEachPendingJobsOwnReason_WhenHandoffBoundWithMixedJobs()
        {
            JobSummary busy = ReadAnswers.Job("busy", 7, JobDisposition.Pending, PendingReason.CpuBusy);
            JobSummary done = ReadAnswers.Job("done", 8, JobDisposition.Completed, PendingReason.None);
            JobSummary disk = ReadAnswers.Job("disk", 9, JobDisposition.Pending, PendingReason.DiskInsufficient);
            JobSummary lost = ReadAnswers.Job("lost", 10, JobDisposition.Irrecoverable, PendingReason.None);
            JobSummary working = ReadAnswers.Job("working", 11, JobDisposition.Processing, PendingReason.None);

            Readiness readiness = Derive(ReadAnswers.HistoryTerminal(), ReadAnswers.EvidenceFound(EvidenceStage.HandoffBound, busy, done, disk, lost, working), ReadAnswers.PublicationRead(PublicationReadStatus.Absent));

            Assert.Equal(ReadinessKind.TerminalPendingWork, readiness.Kind);
            Assert.Equal(new[] { PendingWorkReason.JobsPending, PendingWorkReason.SealOwed, PendingWorkReason.PublishOwed }, readiness.Pending);
            Assert.Equal(3, readiness.PendingJobs.Length);
            Assert.Same(busy.Job, readiness.PendingJobs[0].Job);
            Assert.Equal(PendingReason.CpuBusy, readiness.PendingJobs[0].Reason);
            Assert.Same(disk.Job, readiness.PendingJobs[1].Job);
            Assert.Equal(PendingReason.DiskInsufficient, readiness.PendingJobs[1].Reason);
            Assert.Same(working.Job, readiness.PendingJobs[2].Job);
            Assert.Equal(PendingReason.None, readiness.PendingJobs[2].Reason);
        }

        //◇ Twin of the mixed case: settled jobs alone never add JobsPending.
        [Fact]
        public void Derive_ReportsEveryApplicableReason_ForOpenWithPendingJobAndForSealedWithSettledJobs()
        {
            PublicationAnswer none = ReadAnswers.PublicationRead(PublicationReadStatus.Absent);
            JobSummary starting = ReadAnswers.Job("starting", 14, JobDisposition.Pending, PendingReason.EncoderBusy);

            Readiness open = Derive(ReadAnswers.HistoryTerminal(), ReadAnswers.EvidenceFound(EvidenceStage.Open, starting), none);
            Readiness settled = Derive(ReadAnswers.HistoryTerminal(), ReadAnswers.EvidenceFound(EvidenceStage.Sealed, ReadAnswers.Job("done", 8, JobDisposition.Completed, PendingReason.None), ReadAnswers.Job("lost", 10, JobDisposition.Irrecoverable, PendingReason.None)), none);

            Assert.Equal(new[] { PendingWorkReason.HandoffNotBound, PendingWorkReason.JobsPending }, open.Pending);
            Assert.Single(open.PendingJobs);
            Assert.Same(starting.Job, open.PendingJobs[0].Job);
            Assert.Equal(PendingReason.EncoderBusy, open.PendingJobs[0].Reason);
            Assert.Equal(new[] { PendingWorkReason.PublishOwed }, settled.Pending);
            Assert.Empty(settled.PendingJobs);
        }

        [Fact]
        public void Derive_AnswersTheSamePendingWork_ForEveryTerminalOutcome()
        {
            JobSummary busy = ReadAnswers.Job("busy", 7, JobDisposition.Pending, PendingReason.ResourcesUnknown);

            foreach (TerminalOutcome outcome in Outcomes)
            {
                Readiness readiness = Derive(ReadAnswers.HistoryTerminal(outcome), ReadAnswers.EvidenceFound(EvidenceStage.HandoffBound, busy), ReadAnswers.PublicationRead(PublicationReadStatus.Absent));

                Assert.Equal(ReadinessKind.TerminalPendingWork, readiness.Kind);
                Assert.Equal(new[] { PendingWorkReason.JobsPending, PendingWorkReason.SealOwed, PendingWorkReason.PublishOwed }, readiness.Pending);
                Assert.Equal(PendingReason.ResourcesUnknown, readiness.PendingJobs[0].Reason);
            }
        }


        [Fact]
        public void UnitFactoryCreate_BuildsNewWorkingRulesOnEachCall()
        {
            IReadinessRules first = UnitFactory.Create();
            IReadinessRules second = UnitFactory.Create();

            Assert.NotSame(first, second);
            Assert.Equal(ReadinessKind.Running, first.Derive(ReadAnswers.HistoryRunning(), ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent).Answer, ReadAnswers.PublicationRead(PublicationReadStatus.Absent), ImmutableArray<PendingJob>.Empty).Kind);
        }

        [Fact]
        public void Derive_RefusesAMissingAnswer_InsteadOfInventingReadiness()
        {
            ReadExecutionResult history = ReadAnswers.HistoryRunning();
            ReadAnswers.InventoryRead evidence = ReadAnswers.EvidenceRead(EvidenceReadStatus.Absent);
            PublicationAnswer publication = ReadAnswers.PublicationRead(PublicationReadStatus.Absent);

            Assert.Throws<System.ArgumentNullException>(() => Derive(null, evidence, publication));
            Assert.Throws<System.ArgumentNullException>(() => Derive(history, null, publication));
            Assert.Throws<System.ArgumentNullException>(() => Derive(history, evidence, null));
        }
    }
}
