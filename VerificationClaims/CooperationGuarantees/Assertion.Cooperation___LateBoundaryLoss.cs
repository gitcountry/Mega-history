//◆ Scope: Joins a late retained browser loss through real Live, Record, Capture and public completeness assessment.
using System;
using System.Linq;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Xunit;

namespace Mega.Tests.CooperationGuarantees
{
    //◆ Scope:
    //◆   Covers:     Real foreground ending, durable facts, CaptureClosed and public Review over the same bytes.
    //◆   Excludes:   Native callback admission, footage, encoding and losses received after the final read.
    public sealed class LateBoundaryLossCooperationTest
    {
        [Fact]
        public void LossDuringCaptureJoin_PreservesTheAcceptedTerminal_AndRequiredFootageIsMissing()
        { Check("late-loss-required", EvidenceRequirement.Required, false); }

        [Fact]
        public void LossDuringCaptureJoin_LeavesOptionalFootageDegraded()
        { Check("late-loss-optional", EvidenceRequirement.Optional, false); }

        [Fact]
        public void LossDuringCaptureJoin_WithoutTheClassObligation_OwesNoFootage()
        { Check("late-loss-unconfigured", null, false); }

        [Fact]
        public void LossDuringOwnBrowserRetirement_IsRetainedWithoutAnOriginalLossFootageObligation()
        { Check("late-loss-own-closure", EvidenceRequirement.Required, true); }

        private static void Check(string name, EvidenceRequirement? requirement, bool ownClosure)
        {
            var course = new ReadSelectionRecordCourse(name);
            course.Run(c => new LateBoundaryCourse(c, requirement, ownClosure).Run(live =>
            {
                live.Start();
                var ended = live.End();
                Assert.NotNull(ended.Terminal);
                Assert.Equal(TerminalOutcome.Succeeded, ended.Terminal.Outcome);
                Assert.False(ended.ReleaseOwed);
                Assert.NotNull(live.Browser.Loss);
                Assert.Equal(1L, live.Browser.Loss.Sequence);
                RecordedCommand[] rows = live.Commands().ToArray();
                LifecycleFact loss = Assert.Single(rows.Where(row => row.Lifecycle != null
                    && row.Lifecycle.Boundary == BoundaryKind.Chrome)).Lifecycle;
                BrowserLoss original = live.Browser.Loss;
                Assert.Equal(original.Received.ReceiptTick, loss.Observed.ReceiptTick);
                Assert.Equal(original.Session.SessionId, loss.Session.SessionId);
                Assert.Equal(original.Session.Occurrence, loss.Session.Occurrence);
                Assert.Equal(ownClosure ? OwnClosureScope.Execution : OwnClosureScope.None, loss.ClosureScope);
                Assert.Null(loss.Command);
                RecordedCommand firstTerminal = rows.First(row => row.Terminal != null);
                Assert.Equal(ended.Terminal.Identity, firstTerminal.Terminal.Identity);
                Assert.Equal(ended.Terminal.Outcome, firstTerminal.Terminal.Outcome);
                Assert.True(firstTerminal.Sequence < rows.Single(row => row.Lifecycle == loss).Sequence);
                Assert.True(rows.Single(row => row.Lifecycle == loss).Sequence
                    < rows.Single(row => row.RecordingClosed != null).Sequence);

                ReviewAnswer review = live.Overview();
                Assert.Equal(ReviewStatus.Found, review.Status);
                Assert.Equal(ended.Terminal.Identity, review.Overview.Terminal.Identity);
                CoverageItem[] matching = review.Overview.Completeness.Items.Where(item =>
                    item.Source == EvidenceSourceKind.FailureVideo
                    && item.TriggerClass == TriggerClass.InterruptionOrBoundaryLoss).ToArray();
                if (!requirement.HasValue) Assert.Empty(matching);
                else
                {
                    CoverageItem video = Assert.Single(matching);
                    Assert.Equal(ownClosure ? 0L : 1L, video.Expected);
                    Assert.Equal(0L, video.Present);
                    Assert.Equal(ownClosure ? 0L : 1L, video.Missing);
                    Assert.Equal(0L, video.Pending);
                    Assert.Equal(0L, video.Unknown);
                    if (!ownClosure)
                        Assert.Equal(requirement == EvidenceRequirement.Required ? CoverageStanding.Missing
                            : CoverageStanding.Degraded, video.Standing);
                }
            }));
            Assert.False(System.IO.Directory.Exists(course.OwnedRoot));
        }
    }
}
