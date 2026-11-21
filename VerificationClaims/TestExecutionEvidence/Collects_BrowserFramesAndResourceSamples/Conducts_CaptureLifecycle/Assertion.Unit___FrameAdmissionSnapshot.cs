//◆ Scope: Checks capture's frame-admission propagation and still fallback when the pool reports an open tail.
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    public sealed class FrameAdmissionCaptureTest
    {
        //◆ Scope:        One End reads the source once and carries both values to window and still selection.
        [Fact]
        public void EndBoundary_CarriesOneAdmissionReadToBothTheWindowAndTheStill()
        {
            var owner = new CaptureLifecycleArrangement("one-frame-admission");
            owner.Run(() =>
            {
                ICaptureControl capture = owner.Capture();
                owner.Rules.AnswerOnStart(owner.Protection(1000L, 9000L));
                owner.Rules.AnswerOnEnd(owner.Window(1000L, 3000L, false));
                owner.Stream.AnswerAdmission(new FrameAdmissionSnapshot(42L, true));
                owner.Pool.AnswerSelect(new WindowFrames(ProtectionStanding.Selected,
                    ImmutableArray.Create(owner.Frame(42L, 3000L)), ImmutableArray.Create(new MissingExtent(
                        owner.Derived(1000L), owner.Derived(3000L), "an arrival remains unnumbered"))));
                var activation = owner.Activation(8, CaptureLifecycleArrangement.Stills(EvidenceRequirement.Optional),
                    new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional,
                        TriggerClass.BlockingFailure));
                Assert.Equal(CaptureStanding.Started, capture.StartCapture(activation, owner.Cut(), owner.Cut(),
                    CancellationToken.None).Standing);
                CommandReference row = owner.Command("row", 1L);
                capture.RecordCommandBoundary(row, BoundaryPhase.Start, null, true, owner.Sample(1500L),
                    owner.Cut(), CancellationToken.None);
                CaptureAnswer ended = capture.RecordCommandBoundary(row, BoundaryPhase.EndFailed,
                    TriggerClass.BlockingFailure, true, owner.Sample(3000L), owner.Cut(), CancellationToken.None);
                Assert.Equal(CaptureStanding.Recorded, ended.Standing);
                Assert.Equal(1, owner.Stream.AdmissionReads);
                Assert.Equal(2, owner.Pool.Admissions.Count);
                Assert.All(owner.Pool.Admissions, read =>
                {
                    Assert.Equal(42L, read.AdmittedThrough);
                    Assert.True(read.UnnumberedImageMayRemain);
                });
            });
        }

        //◆ Scope:        Pool tail uncertainty requests a screenshot even when the stream has no unnumbered work.
        [Fact]
        public void VerificationStill_RequestsAnImageOnlyWhenThePoolsSelectionHasAnOpenTail()
        {
            foreach (bool open in new[] { false, true })
            {
                var owner = new CaptureLifecycleArrangement("still-tail-" + open);
                owner.Run(() =>
                {
                    ICaptureControl capture = owner.Capture();
                    owner.Rules.AnswerOnStart(owner.Protection(1000L, 9000L));
                    owner.Stream.AnswerAdmitted(2L);
                    var lead = new MissingExtent(owner.Derived(1000L), owner.Derived(1999L),
                        "no image covers the lead-in");
                    ImmutableArray<MissingExtent> missing = open
                        ? ImmutableArray.Create(lead, new MissingExtent(owner.Derived(2000L), owner.Derived(3000L),
                            "a numbered image could not be borrowed")) : ImmutableArray.Create(lead);
                    owner.Pool.AnswerSelect(new WindowFrames(ProtectionStanding.Selected,
                        ImmutableArray.Create(owner.Frame(1L, 2000L)), missing));
                    var activation = owner.Activation(8,
                        CaptureLifecycleArrangement.Stills(EvidenceRequirement.Optional));
                    Assert.Equal(CaptureStanding.Started, capture.StartCapture(activation, owner.Cut(), owner.Cut(),
                        CancellationToken.None).Standing);
                    CommandReference row = owner.Command("row", 1L);
                    capture.RecordCommandBoundary(row, BoundaryPhase.Start, null, true, owner.Sample(1500L),
                        owner.Cut(), CancellationToken.None);
                    CaptureAnswer ended = capture.RecordCommandBoundary(row, BoundaryPhase.EndSucceeded, null, true,
                        owner.Sample(3000L), owner.Cut(), CancellationToken.None);
                    if (open)
                    {
                        Assert.NotNull(ended.StillNeed);
                        Assert.Empty(owner.Record.Stills);
                    }
                    else
                    {
                        Assert.Null(ended.StillNeed);
                        Assert.Single(owner.Record.Stills);
                    }
                });
            }
        }
    }
}
