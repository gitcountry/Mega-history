// ◆ Capture startup stops new sources on an actually returned stale registration; ordinary degradation still progresses.
using System;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Submits_CapturedEvidence;
using Xunit;
using static Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle.LifecycleValues;

namespace Mega.Tests.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    public sealed class CaptureRegistrationUnitTest
    {
        [Fact]
        public void StartCapture_StartsNoNewSourceAfterAReachedStaleRegistration_AndAQualifiedRetryProgresses()
        {
            foreach (EvidenceSourceKind stale in new[] { EvidenceSourceKind.ResourceSeries, EvidenceSourceKind.BrowserFrames })
            {
                var submission = new RecordingGapSubmission { StaleRegistration = stale };
                var protection = new UnstartedProtection();
                var series = new ScriptedSeriesStart(0);
                var frames = new JoinedFrameStream();
                CaptureLifecycle subject = Subject(submission, protection, series, frames);
                try
                {
                    CaptureAnswer answer = Start(subject);
                    Assert.Equal(CaptureStatus.StaleAuthority, answer.Status);
                    Assert.Equal(stale, submission.Registrations.Last().Source);
                    Assert.Equal(stale == EvidenceSourceKind.ResourceSeries ? 1 : 2, submission.Registrations.Length);
                    Assert.Equal(0, protection.BeginAttempts);
                    Assert.Equal(0, frames.StartAttempts);
                    Assert.Equal(0, series.Attempts);
                    submission.StaleRegistration = null;
                    CaptureAnswer progressed = Start(subject);
                    Assert.Equal(CaptureStatus.Degraded, progressed.Status);
                    Assert.Equal("frames", progressed.DegradedStage);
                    Assert.Equal(1, protection.BeginAttempts);
                    Assert.Equal(0, frames.StartAttempts);
                    Assert.Equal(1, series.Attempts);
                    Assert.Equal(1, series.Started);
                    Start(subject);
                    Assert.Equal(1, series.Started);
                }
                finally { Stop(subject); }
                Assert.True(series.Stops > 0);
                Assert.Equal(2, submission.Retirements);
            }
        }

        [Fact]
        public void StartCapture_PreservesIndependentSeriesProgress_WhenRegistrationIsOwedAndProtectionDoesNotBegin()
        {
            var submission = new RecordingGapSubmission { RegistrationStatus = SubmissionStatus.Owed };
            var protection = new UnstartedProtection();
            var series = new ScriptedSeriesStart(0);
            var frames = new JoinedFrameStream();
            CaptureLifecycle subject = Subject(submission, protection, series, frames);
            try
            {
                CaptureAnswer answer = Start(subject);
                Assert.Equal(CaptureStatus.Degraded, answer.Status);
                Assert.Equal("registration", answer.DegradedStage);
                Assert.Equal(new[] { EvidenceSourceKind.ResourceSeries, EvidenceSourceKind.BrowserFrames }, submission.Registrations.Select(p => p.Source));
                Assert.Equal(1, protection.BeginAttempts);
                Assert.Equal(0, frames.StartAttempts);
                Assert.Equal(1, series.Started);
                submission.RegistrationStatus = SubmissionStatus.Done;
                Assert.Equal("frames", Start(subject).DegradedStage);
                Assert.Equal(1, series.Started);
            }
            finally { Stop(subject); }
            Assert.True(series.Stops > 0);
            Assert.Equal(2, submission.Retirements);
        }

        private static CaptureLifecycle Subject(RecordingGapSubmission submission, UnstartedProtection protection,
            ScriptedSeriesStart series, JoinedFrameStream frames)
        {
            PolicyTerms terms = Terms(Obligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null),
                Obligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Optional, null));
            return new CaptureLifecycle(protection, null, null, null, submission, series, frames,
                new FrozenActivation(Activation(terms)), new ValidAuthority(), "sample-root", TimeProvider.System);
        }

        private static MonotonicCut Cut() { return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30)); }
        private static CaptureAnswer Start(CaptureLifecycle subject)
        {
            return subject.StartCapture(new StartCaptureRequest(Grant, new OwnedScope("registration-scope", OwnedScopeKind.Execution),
                new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromMinutes(10)), Cut()), CancellationToken.None);
        }
        private static void Stop(CaptureLifecycle subject)
        {
            subject.StopCaptureSources(new StopCaptureSourcesRequest(Binding, At(20)));
            subject.RetireCapture(new RetireCaptureRequest(Grant, At(20), null, null, Cut()), CancellationToken.None);
        }
    }
}
