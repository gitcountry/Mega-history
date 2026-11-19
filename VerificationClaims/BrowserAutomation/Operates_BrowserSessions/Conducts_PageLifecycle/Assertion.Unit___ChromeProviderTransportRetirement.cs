//◆ Scope: Checks retirement after a blocked SDK send, with exact driver loss and resumed-driver controls.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    public sealed partial class ChromeProviderUnitTest
    {
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the peer suspended while a large navigation and retirement closes are outstanding.
        //◇   Because:    Driver loss must not leave those closes blocking retirement after exact native exit.
        //◆ Scope:
        //◆   Covers:     A real suspended driver with an unresolved write before its exact owned termination.
        //◆   Excludes:   A guarantee that every run reaches the same internal SDK queue interleaving.
        [Fact]
        public void ChromeProvider_Retires_WhenItsExactDriverEndsWithAWriteAndRetirementClosesOutstanding()
        {
            DriverWithOutstandingWrite(true);
        }

        [Fact]
        public void ChromeProvider_KeepsItsLiveSuspendedDriverOwed_ThenRetiresWhenThatDriverResumes()
        {
            DriverWithOutstandingWrite(false);
        }

        [Fact]
        public void ChromeProvider_RetiresWithoutInventingAPicture_WhenItsDriverEndsWithAVerificationImageQueued()
        {
            DriverWithOutstandingWrite(true, true);
        }

        private void DriverWithOutstandingWrite(bool endDriver, bool captureImage = false)
        {
            var launcher = new JobLaunchedChrome();
            var ingress = new RecordingIngress();
            ChromeProvider provider = null;
            bool suspended = false;
            var failures = new List<Exception>();
            try
            {
                provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System),
                    ingress, TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                    GreetingPage(), null, Cut(Budget), CancellationToken.None).Status);
                Assert.True(launcher.DriverPinHeld, provider.ReadRetirementDiagnosis());
                ProcessRef driver = launcher.Driver;
                Assert.NotNull(driver);
                if (captureImage)
                {
                    Assert.Equal(ProviderStatus.Done, page.Subscribe(Bounds, Session, Cut(Budget), CancellationToken.None).Status);
                    AssertFrameForSession(ingress.AwaitFrame());
                }
                Assert.True(launcher.SuspendDriver(), "the exact registered driver could not be suspended");
                suspended = true;

                ProviderOperationOutcome held = page.Execute(CommandIntent.Navigate,
                    "data:text/html," + new string('m', 1024 * 1024), null,
                    Cut(NeverActionableBudget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Expired, held.Status);
                Assert.Equal("call:Expired", held.ProviderCode);
                Assert.NotEqual("0", Field(provider.ReadRetirementDiagnosis(), "pending"));
                if (captureImage)
                {
                    VerificationImageAnswer image = page.CaptureVerificationImage(Cut(NeverActionableBudget), CancellationToken.None);
                    Assert.Equal(VerificationImageStanding.Expired, image.Standing);
                    Assert.True(image.Jpeg.IsDefaultOrEmpty);
                    Assert.Contains("CaptureVerificationImage", provider.ReadRetirementDiagnosis());
                }

                ProviderCloseOutcome beforeExit = provider.Retire(null, null, Cut(PassBudget), CancellationToken.None);
                string pending = provider.ReadRetirementDiagnosis();
                _output.WriteLine("retirement with the exact driver still suspended: " + pending);
                Assert.NotEqual(ProviderStatus.Done, beforeExit.Status);
                Assert.True(beforeExit.CallbacksStillRunning > 0);
                Assert.Equal("false", Field(pending, "exitObserved"));
                Assert.Equal("0", Field(pending, "sdkCallsLeft"));
                Assert.Equal("browser-close-awaiting", Field(pending, "cutPhase"));

                if (endDriver)
                {
                    RetireOwnedResult stopped = StopDriverAndScope(provider, launcher, driver);
                    suspended = false;
                    ProviderCloseOutcome afterExit = provider.Retire(Scope, stopped, Cut(PassBudget), CancellationToken.None);
                    string after = provider.ReadRetirementDiagnosis();
                    _output.WriteLine("retirement after the exact driver's exit: " + afterExit.Status + "; " + after);
                    Assert.Equal(ProviderStatus.Done, afterExit.Status);
                    Assert.Equal("true", Field(after, "exitObserved"));
                }
                else
                {
                    Assert.True(launcher.ResumeDriver(), "the exact suspended driver could not be resumed");
                    suspended = false;
                }
            }
            catch (Exception failure) { failures.Add(failure); }
            finally
            {
                if (suspended)
                {
                    try { Assert.True(launcher.ResumeDriver(), "the suspended driver could not be resumed for cleanup"); }
                    catch (Exception failure) { failures.Add(failure); }
                }
                try { RetiredWithAccountedCleanup(provider, launcher); }
                catch (Exception failure) { failures.Add(failure); }
                try { launcher.Dispose(); }
                catch (Exception failure) { failures.Add(failure); }
            }
            if (failures.Count == 1) ExceptionDispatchInfo.Capture(failures[0]).Throw();
            if (failures.Count > 1) throw new AggregateException("the outstanding write and owned cleanup failed", failures);
            if (!endDriver) Assert.Equal("0", Field(provider.ReadRetirementDiagnosis(), "sdkCallsLeft"));
            if (captureImage)
            {
                Assert.Equal(1, ingress.Ends);
                Assert.Equal(0, ingress.LateEnqueues);
            }
        }
    }
}
