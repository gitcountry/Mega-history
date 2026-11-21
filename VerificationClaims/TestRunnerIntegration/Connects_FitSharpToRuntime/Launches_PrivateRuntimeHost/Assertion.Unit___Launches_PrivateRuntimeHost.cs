//◆ Scope: Checks private-host launch and case cleanup over controlled process contracts and an owned clock.
using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Threading;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Launches_PrivateRuntimeHost;
using Xunit;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Launches_PrivateRuntimeHost
{
    public sealed class Launches_PrivateRuntimeHostUnitTest
    {
        [Fact]
        public void CaseCleanup_KeepsThePrimaryDeliveryAndTimerFailures_RetiresIndependently_AndCanRetry()
        {
            LaunchCase owned = null;
            ITimer stray = null;
            var primary = new InvalidOperationException("the launch case failed");
            var delivery = new ApplicationException("the arranged timer callback failed");
            Exception observed = Record.Exception(() => LaunchCase.Run(test =>
            {
                owned = test;
                Assert.Equal(RuntimeLaunchStatus.Started, test.Start().Status);
                stray = test.Clock.CreateTimer(_ => { throw delivery; }, null,
                    TimeSpan.Zero, Timeout.InfiniteTimeSpan);
                test.BeginDelivery(TimeSpan.Zero);
                throw primary;
            }));
            int joined = owned == null ? -1 : owned.Clock.Joined;
            int active = owned == null ? -1 : owned.Clock.ActiveTimers;
            var cleanup = new System.Collections.Generic.List<Exception>();
            try { if (stray != null) stray.DisposeAsync().GetAwaiter().GetResult(); }
            catch (Exception error) { cleanup.Add(error); }
            try { owned?.Dispose(); }
            catch (Exception error) { cleanup.Add(error); }
            if (cleanup.Count != 0)
            {
                if (observed != null) cleanup.Insert(0, observed);
                throw new AggregateException("the cleanup control could not drain its stray timer", cleanup);
            }
            Assert.NotNull(owned);
            AggregateException failures = Assert.IsType<AggregateException>(observed);
            Assert.Same(primary, failures.InnerExceptions[0]);
            Assert.Contains(delivery, failures.Flatten().InnerExceptions);
            Assert.Contains("undisposed timer", failures.ToString());
            Assert.Equal(1, joined);
            Assert.Equal(1, active);
            Assert.Equal(0, owned.Clock.ActiveTimers);
        }

        [Fact]
        public void Start_FailsWithoutCreation_WhenExactSelfIsUnavailable()
        {
            using (var test = new LaunchCase())
            {
                test.Host.SelfAvailable = false;
                RuntimeLaunchAnswer answer = test.Start();
                Assert.Equal(RuntimeLaunchStatus.Failed, answer.Status);
                Assert.Null(answer.Host);
                Assert.Null(answer.Binding);
                Assert.Null(answer.Runner);
                Assert.Equal(0, test.Host.LaunchCalls);
                Assert.Equal(0, test.Host.RetireCalls);
            }
        }

        [Fact]
        public void Start_ElapsedCallerPrecedesLateUnavailableSelf_WithoutCreatingAChild()
        {
            using (var test = new LaunchCase())
            {
                test.Host.SelfAvailable = false;
                test.Host.AllowRead.Reset();
                StartCall caller = test.BeginStart(test.Cut(), CancellationToken.None);
                Assert.True(test.Host.ReadEntered.Wait(TimeSpan.FromSeconds(10)));
                test.Clock.Advance(TimeSpan.FromSeconds(11));
                test.Host.AllowRead.Set();
                RuntimeLaunchAnswer answer = caller.Answer();
                Assert.Equal(RuntimeLaunchStatus.Expired, answer.Status);
                Assert.Null(answer.Host);
                Assert.Null(answer.Binding);
                Assert.Null(answer.Runner);
                Assert.Equal(0, test.Host.LaunchCalls);
                Assert.Equal(0, test.Host.RetireCalls);
            }
        }

        [Fact]
        public void Start_PublishesActualHostWithExactBootstrapArgumentsAndOriginalCut()
        {
            using (var test = new LaunchCase())
            {
                var cut = test.Cut();
                RuntimeLaunchAnswer answer = test.Subject.Start(test.Bootstrap, cut, CancellationToken.None);
                Assert.Equal(RuntimeLaunchStatus.Started, answer.Status);
                Assert.Same(test.Host.ReturnedHost, answer.Host);
                Assert.Same(answer.Host, answer.Binding.Host);
                Assert.Same(test.Bootstrap, answer.Binding.Bootstrap);
                LaunchRequest request = test.Host.Request;
                Assert.Equal(2718, answer.Runner.Pid);
                Assert.Equal(request.Arguments[LaunchBootstrap.ArgumentRunnerPid], answer.Runner.Pid.ToString(CultureInfo.InvariantCulture));
                Assert.Equal(request.Arguments[LaunchBootstrap.ArgumentRunnerStartUtcTicks], answer.Runner.StartTime.UtcTicks.ToString(CultureInfo.InvariantCulture));
                Assert.Equal("C:\\Runtime\\host.exe", request.Image);
                Assert.Same(test.Host.ReadScope, request.Scope);
                Assert.Equal(test.Bootstrap.Endpoint, request.Scope.ScopeId);
                Assert.Equal(OwnedScopeKind.Execution, request.Scope.Kind);
                Assert.Equal(StdioInheritance.Disabled, request.Stdio);
                Assert.Equal(ConsoleAttachment.Detached, request.Console);
                Assert.Equal(ImmutableArray<EnvironmentEntry>.Empty, request.Environment);
                Assert.Equal(cut.EntryTimestamp, request.Cut.EntryTimestamp);
                Assert.Equal(cut.Bound, request.Cut.Bound);
                Assert.Equal(new[] { "pipe-private-47", "2718",
                    new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(-4)).UtcTicks.ToString(CultureInfo.InvariantCulture),
                    "entry-digest" }, request.Arguments);
                Assert.DoesNotContain(test.Bootstrap.Credential, request.Arguments);
            }
        }

        [Fact]
        public void Retire_ClosesUnusedLaunchWithoutStartingActivity()
        {
            using (var test = new LaunchCase())
            {
                Assert.Equal(RuntimeLaunchRetireAnswer.Retired, test.Subject.Retire(test.Cut(), CancellationToken.None));
                Assert.Equal(RuntimeLaunchStatus.Failed, test.Start().Status);
                Assert.Equal(0, test.Host.LaunchCalls);
                Assert.False(test.Clock.CreateEntered.IsSet);
            }
        }

        [Fact]
        public void Start_LosesPublicationToRetire_WhileActualLaunchIsHeld()
        {
            using (var test = new LaunchCase())
            {
                test.Host.AllowLaunch.Reset();
                StartCall caller = test.BeginStart(test.Cut(), CancellationToken.None);
                Assert.True(test.Host.LaunchEntered.Wait(TimeSpan.FromSeconds(10)));
                Assert.Equal(RuntimeLaunchRetireAnswer.Owed, test.Subject.Retire(test.EndedCut(), CancellationToken.None));
                test.Host.AllowLaunch.Set();
                RuntimeLaunchAnswer answer = caller.Answer();
                Assert.Equal(RuntimeLaunchStatus.Failed, answer.Status);
                Assert.Null(answer.Host);
                Assert.Null(answer.Binding);
                Assert.Null(answer.Runner);
                LaunchCase.Until(() => test.Host.RetireCalls > 0, "unpublished exact scope cleanup");
                Assert.Same(test.Host.Request.Scope, test.Host.RetiredScope);
                Assert.Equal(0, test.Host.ReleaseCalls);
            }
        }

        [Fact]
        public void Start_LosesPublicationToElapsedCutBeforeCancellation_AfterDelayedLaunch()
        {
            using (var test = new LaunchCase())
            using (var cancellation = new CancellationTokenSource())
            {
                test.Host.AllowLaunch.Reset();
                var cut = test.Cut();
                StartCall caller = test.BeginStart(cut, cancellation.Token);
                Assert.True(test.Host.LaunchEntered.Wait(TimeSpan.FromSeconds(10)));
                test.Clock.Advance(TimeSpan.FromSeconds(11));
                cancellation.Cancel();
                test.Host.AllowLaunch.Set();
                Assert.Equal(RuntimeLaunchStatus.Expired, caller.Answer().Status);
                LaunchCase.Until(() => test.Host.RetireCalls > 0, "expired launch cleanup");
                Assert.Equal(cut.EntryTimestamp, test.Host.Request.Cut.EntryTimestamp);
                Assert.Equal(cut.Bound, test.Host.Request.Cut.Bound);
                Assert.True(test.Host.RetireCuts[0].EntryTimestamp > cut.EntryTimestamp);
                Assert.Equal(TimeSpan.FromSeconds(2), test.Host.RetireCuts[0].Bound);
            }
        }

        [Fact]
        public void Start_LosesPublicationToWithdrawal_AndKeepsOwnScopeCleanup()
        {
            using (var test = new LaunchCase())
            using (var cancellation = new CancellationTokenSource())
            {
                test.Host.AllowLaunch.Reset();
                StartCall caller = test.BeginStart(test.Cut(), cancellation.Token);
                Assert.True(test.Host.LaunchEntered.Wait(TimeSpan.FromSeconds(10)));
                cancellation.Cancel();
                test.Host.AllowLaunch.Set();
                Assert.Equal(RuntimeLaunchStatus.Cancelled, caller.Answer().Status);
                LaunchCase.Until(() => test.Host.RetireCalls > 0, "withdrawn own-scope cleanup");
                Assert.Same(test.Host.Request.Scope, test.Host.RetiredScope);
            }
        }

        [Fact]
        public void FailedUnknownCreation_RetainsNullProcessScopeUntilActualCleanupAndDisposalJoin()
        {
            using (var test = new LaunchCase())
            {
                test.Host.Status = LaunchStatus.Unknown;
                test.Host.UnknownIdentity = true;
                test.Host.ScopeSettled = false;
                test.Clock.HoldDispose = true;
                RuntimeLaunchAnswer answer = test.Start();
                Assert.Equal(RuntimeLaunchStatus.Failed, answer.Status);
                Assert.Null(answer.Host);
                LaunchCase.Until(() => test.Clock.Arms > 0, "paced owed unknown cleanup");
                Assert.Equal(1, test.Host.RetireCalls);
                Assert.Equal(0, test.Clock.DisposeCalls);
                Assert.Equal(RuntimeLaunchRetireAnswer.Owed, test.Subject.Retire(test.EndedCut(), CancellationToken.None));
                Assert.Same(test.Host.Request.Scope, test.Host.RetiredScope);
                test.Host.ScopeSettled = true;
                test.Clock.Advance(TimeSpan.FromSeconds(1));
                LaunchCase.Until(() => test.Clock.DisposeCalls > 0, "joined wake disposal entry");
                Assert.Equal(2, test.Host.RetireCalls);
                Assert.Equal(RuntimeLaunchRetireAnswer.Owed, test.Subject.Retire(test.EndedCut(), CancellationToken.None));
                Assert.Equal(0, test.Clock.Joined);
                test.Clock.AllowDispose();
                LaunchCase.Until(() => test.Clock.Joined == 1, "actual wake disposal completion");
                Assert.Equal(RuntimeLaunchRetireAnswer.Retired, test.Subject.Retire(test.Cut(), CancellationToken.None));
                Assert.Equal(0, test.Host.ReleaseCalls);
            }
        }

        [Fact]
        public void FailedKnownCreation_RetiresOnlyItsEndpointScopeWithFreshPacedCuts()
        {
            using (var test = new LaunchCase())
            using (var cancellation = new CancellationTokenSource())
            {
                test.Host.AfterLaunch = cancellation.Cancel;
                test.Host.ScopeSettled = false;
                Assert.Equal(RuntimeLaunchStatus.Cancelled,
                    test.Subject.Start(test.Bootstrap, test.Cut(), cancellation.Token).Status);
                LaunchCase.Until(() => test.Clock.Arms > 0, "first owed cleanup pace");
                var first = test.Host.RetireCuts[0];
                test.Clock.Advance(TimeSpan.FromMilliseconds(500));
                Assert.Equal(1, test.Host.RetireCalls);
                test.Host.ScopeSettled = true;
                test.Clock.Advance(TimeSpan.FromMilliseconds(500));
                LaunchCase.Until(() => test.Clock.Joined == 1, "known child cleanup completion");
                Assert.Equal(2, test.Host.RetireCalls);
                Assert.True(test.Host.RetireCuts[1].EntryTimestamp > first.EntryTimestamp);
                Assert.Equal(TimeSpan.FromSeconds(2), test.Host.RetireCuts[1].Bound);
                Assert.Same(test.Host.Request.Scope, test.Host.RetiredScope);
                Assert.NotNull(test.Host.ReturnedHost);
                Assert.Equal(0, test.Host.ReleaseCalls);
            }
        }

        [Fact]
        public void PublishedLastFixture_PassivelyReleasesExactPinWithoutAnyLaterFixtureCall()
        {
            using (var test = new LaunchCase())
            {
                RuntimeLaunchAnswer answer = test.Start();
                LaunchCase.Until(() => test.Clock.Arms > 0, "live host passive observation");
                Assert.Equal(1, test.Host.ReleaseCalls);
                Assert.Same(answer.Host, test.Host.ReleasedHost);
                test.Host.Exited = true;
                test.Clock.Advance(TimeSpan.FromSeconds(1));
                LaunchCase.Until(() => test.Clock.Joined == 1, "autonomous final exact-pin release and wake join");
                Assert.Equal(2, test.Host.ReleaseCalls);
                Assert.Same(answer.Host, test.Host.ReleasedHost);
                Assert.True(test.Host.ReleaseCuts[1].EntryTimestamp > test.Host.ReleaseCuts[0].EntryTimestamp);
                Assert.Equal(TimeSpan.FromSeconds(2), test.Host.ReleaseCuts[1].Bound);
                Assert.Equal(0, test.Host.RetireCalls);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the published host's exit across three paces before any Retire, then let it exit.
        //◇   Because:    After a confirmed release the fixture leaves this owner unjoined, so passive exact-pin
        //◇               release must keep its pace and finish alone. A later Retire then finds nothing owed.
        [Fact]
        public void PublishedHost_WhoseExitIsHeld_KeepsReleasingItsExactPinUntilItExits_WithoutAnyRetire()
        {
            using (var test = new LaunchCase())
            {
                RuntimeLaunchAnswer answer = test.Start();
                for (int held = 1; held <= 3; held++)
                {
                    LaunchCase.Until(() => test.Clock.Arms == held, "held-exit pace");
                    Assert.Equal(held, test.Host.ReleaseCalls);
                    Assert.Same(answer.Host, test.Host.ReleasedHost);
                    Assert.Equal(0, test.Clock.Joined);
                    test.Clock.Advance(TimeSpan.FromSeconds(1));
                }
                LaunchCase.Until(() => test.Clock.Arms == 4, "held-exit pace");
                test.Host.Exited = true;
                test.Clock.Advance(TimeSpan.FromSeconds(1));
                LaunchCase.Until(() => test.Clock.Joined == 1, "passive exact-pin release after the held exit");
                Assert.Equal(5, test.Host.ReleaseCalls);
                Assert.Same(answer.Host, test.Host.ReleasedHost);
                for (int at = 1; at < 5; at++)
                {
                    Assert.True(test.Host.ReleaseCuts[at].EntryTimestamp > test.Host.ReleaseCuts[at - 1].EntryTimestamp);
                    Assert.Equal(TimeSpan.FromSeconds(2), test.Host.ReleaseCuts[at].Bound);
                }
                Assert.Equal(0, test.Host.RetireCalls);
                Assert.Equal(RuntimeLaunchRetireAnswer.Retired, test.Subject.Retire(test.Cut(), CancellationToken.None));
            }
        }

        [Fact]
        public void PublishedUnknownHost_StaysUnkilledWhileAnotherLaunchProgresses()
        {
            using (var test = new LaunchCase())
            {
                RuntimeLaunchAnswer first = test.Start();
                LaunchCase.Until(() => test.Clock.Arms > 0, "first live pin observation");
                Assert.Equal(RuntimeLaunchRetireAnswer.Owed, test.Subject.Retire(test.EndedCut(), CancellationToken.None));
                IRuntimeLaunch second = UnitFactory.Create(test.Host, test.Host, "C:\\Runtime\\host.exe", test.Clock);
                try
                {
                    var bootstrap = new LaunchBootstrap("pipe-private-48", "second-credential", "second-digest");
                    RuntimeLaunchAnswer next = second.Start(bootstrap, test.Cut(), CancellationToken.None);
                    Assert.Equal(RuntimeLaunchStatus.Started, next.Status);
                    Assert.NotEqual(first.Host.Scope.ScopeId, next.Host.Scope.ScopeId);
                    Assert.NotEqual(first.Host.Pid, next.Host.Pid);
                    Assert.NotEqual(first.Host.StartTime, next.Host.StartTime);
                    Assert.Equal(2, test.Host.LaunchCalls);
                    Assert.Equal(0, test.Host.RetireCalls);
                }
                finally
                {
                    test.Host.Exited = true;
                    test.JoinRetirement(second);
                }
            }
        }

        [Fact]
        public void PublishedPin_NoPinClosesOnlyPassiveDuty()
        {
            using (var test = new LaunchCase())
            {
                test.Host.PinAbsent = true;
                Assert.Equal(RuntimeLaunchStatus.Started, test.Start().Status);
                LaunchCase.Until(() => test.Clock.Joined == 1, "NoPin duty completion");
                Assert.False(test.Host.Exited);
                Assert.Equal(1, test.Host.ReleaseCalls);
                Assert.Equal(0, test.Host.RetireCalls);
            }
        }

        [Fact]
        public void PublishedHost_CallerWithdrawalDoesNotWithdrawPassiveRelease()
        {
            using (var test = new LaunchCase())
            using (var cancellation = new CancellationTokenSource())
            {
                Assert.Equal(RuntimeLaunchStatus.Started,
                    test.Subject.Start(test.Bootstrap, test.Cut(), cancellation.Token).Status);
                LaunchCase.Until(() => test.Clock.Arms > 0, "first passive observation");
                cancellation.Cancel();
                Assert.Equal(RuntimeLaunchRetireAnswer.Owed, test.Subject.Retire(test.EndedCut(), cancellation.Token));
                test.Host.Exited = true;
                test.Clock.Advance(TimeSpan.FromSeconds(1));
                LaunchCase.Until(() => test.Clock.Joined == 1, "passive release after caller withdrawal");
                Assert.False(test.Host.ReleaseCancellation.CanBeCanceled);
                Assert.Equal(2, test.Host.ReleaseCalls);
                Assert.Equal(0, test.Host.RetireCalls);
            }
        }

        [Fact]
        public void Retire_StaysOwedWhilePublishedExactPinControlIsActing()
        {
            using (var test = new LaunchCase())
            {
                test.Host.Exited = true;
                test.Host.AllowRelease.Reset();
                Assert.Equal(RuntimeLaunchStatus.Started, test.Start().Status);
                Assert.True(test.Host.ReleaseEntered.Wait(TimeSpan.FromSeconds(10)));
                Assert.Equal(RuntimeLaunchRetireAnswer.Owed, test.Subject.Retire(test.EndedCut(), CancellationToken.None));
                Assert.Equal(0, test.Clock.DisposeCalls);
                test.Host.AllowRelease.Set();
                LaunchCase.Until(() => test.Clock.Joined == 1, "control then disposal join");
                Assert.Equal(RuntimeLaunchRetireAnswer.Retired, test.Subject.Retire(test.Cut(), CancellationToken.None));
            }
        }

        [Fact]
        public void Retire_StaysOwedUntilAnActingWakeCallbackActuallyJoins()
        {
            using (var test = new LaunchCase())
            {
                Assert.Equal(RuntimeLaunchStatus.Started, test.Start().Status);
                LaunchCase.Until(() => test.Clock.Arms > 0, "live host pace before callback hold");
                test.Host.Exited = true;
                test.Clock.HoldCallback = true;
                test.Clock.AllowCallback.Reset();
                test.BeginDelivery(TimeSpan.FromSeconds(1));
                Assert.True(test.Clock.CallbackEntered.Wait(TimeSpan.FromSeconds(10)));
                LaunchCase.Until(() => test.Clock.DisposeCalls > 0, "wake disposal while callback acts");
                Assert.Equal(2, test.Host.ReleaseCalls);
                Assert.Equal(0, test.Clock.Joined);
                Assert.Equal(RuntimeLaunchRetireAnswer.Owed, test.Subject.Retire(test.EndedCut(), CancellationToken.None));
                test.Clock.AllowCallback.Set();
                LaunchCase.Until(() => test.Clock.Joined == 1, "actual held callback join");
                Assert.Equal(RuntimeLaunchRetireAnswer.Retired, test.Subject.Retire(test.Cut(), CancellationToken.None));
            }
        }

        [Fact]
        public void Retire_CompletedResourcesStillRespectExpiredAndWithdrawnCalls_ThenValidRetryRetires()
        {
            using (var test = new LaunchCase())
            using (var cancellation = new CancellationTokenSource())
            {
                test.Host.Exited = true;
                Assert.Equal(RuntimeLaunchStatus.Started, test.Start().Status);
                LaunchCase.Until(() => test.Clock.Joined == 1, "completed resource healthy twin");
                Assert.Equal(RuntimeLaunchRetireAnswer.Retired, test.Subject.Retire(test.Cut(), CancellationToken.None));
                Assert.Equal(RuntimeLaunchRetireAnswer.Owed, test.Subject.Retire(test.EndedCut(), CancellationToken.None));
                cancellation.Cancel();
                Assert.Equal(RuntimeLaunchRetireAnswer.Owed, test.Subject.Retire(test.Cut(), cancellation.Token));
                Assert.Equal(RuntimeLaunchRetireAnswer.Retired, test.Subject.Retire(test.Cut(), CancellationToken.None));
                Assert.Equal(1, test.Host.ReleaseCalls);
                Assert.Equal(1, test.Clock.Joined);
            }
        }

        [Fact]
        public void Retire_FinalAnswerLosesToElapsedTimeAfterActualJoin_ThenValidRetryRetires()
        {
            using (var test = new LaunchCase())
            {
                test.Host.Exited = true;
                Assert.Equal(RuntimeLaunchStatus.Started, test.Start().Status);
                LaunchCase.Until(() => test.Clock.Joined == 1, "completed resource before final reading");
                Assert.Equal(RuntimeLaunchRetireAnswer.Retired, test.Subject.Retire(test.Cut(), CancellationToken.None));
                var cut = test.Cut();
                test.Clock.LapseAfterNextRead = true;
                Assert.Equal(RuntimeLaunchRetireAnswer.Owed, test.Subject.Retire(cut, CancellationToken.None));
                Assert.Equal(RuntimeLaunchRetireAnswer.Retired, test.Subject.Retire(test.Cut(), CancellationToken.None));
                Assert.Equal(1, test.Clock.Joined);
            }
        }

        [Fact]
        public void WakeSetupFailure_LaunchesNothing_AndRetiresWithoutResource()
        {
            using (var test = new LaunchCase())
            {
                test.Clock.ThrowCreate = true;
                Assert.Equal(RuntimeLaunchStatus.Failed, test.Start().Status);
                Assert.True(test.Clock.CreateEntered.IsSet);
                Assert.Equal(0, test.Host.LaunchCalls);
                Assert.Equal(RuntimeLaunchRetireAnswer.Retired, test.Subject.Retire(test.Cut(), CancellationToken.None));
            }
        }

        [Fact]
        public void EndedStart_LaunchesNothing_WithElapsedPrecedingWithdrawal()
        {
            using (var test = new LaunchCase())
            using (var cancellation = new CancellationTokenSource())
            {
                cancellation.Cancel();
                Assert.Equal(RuntimeLaunchStatus.Expired,
                    test.Subject.Start(test.Bootstrap, test.EndedCut(), cancellation.Token).Status);
                Assert.Equal(0, test.Host.LaunchCalls);
            }
            using (var test = new LaunchCase())
            using (var cancellation = new CancellationTokenSource())
            {
                cancellation.Cancel();
                Assert.Equal(RuntimeLaunchStatus.Cancelled,
                    test.Subject.Start(test.Bootstrap, test.Cut(), cancellation.Token).Status);
                Assert.Equal(0, test.Host.LaunchCalls);
            }
        }

        [Fact]
        public void RefusedAndFailedLaunches_PreserveFailedVocabularyWithoutPublishingAHost()
        {
            var refusals = new[] { OwnedRefusal.AcquisitionBusy, OwnedRefusal.AcquisitionClosed, OwnedRefusal.InvalidImage };
            foreach (OwnedRefusal refusal in refusals)
            {
                using (var test = new LaunchCase())
                {
                    test.Host.Status = LaunchStatus.Refused;
                    test.Host.Refusal = refusal;
                    RuntimeLaunchAnswer answer = test.Start();
                    Assert.Equal(RuntimeLaunchStatus.Failed, answer.Status);
                    Assert.Null(answer.Host);
                    Assert.Null(answer.Binding);
                    Assert.Null(answer.Runner);
                    Assert.Equal(1, test.Host.LaunchCalls);
                    LaunchCase.Until(() => test.Clock.Joined == 1, "refused launch local join");
                    Assert.Equal(0, test.Host.ReleaseCalls);
                }
            }
            using (var test = new LaunchCase())
            {
                test.Host.Status = LaunchStatus.Failed;
                Assert.Equal(RuntimeLaunchStatus.Failed, test.Start().Status);
                LaunchCase.Until(() => test.Clock.Joined == 1, "failed launch local join");
                Assert.Equal(1, test.Host.LaunchCalls);
            }
        }

        [Fact]
        public void SelfReadException_LaunchesNothingAndJoinsEstablishedWake()
        {
            using (var test = new LaunchCase())
            {
                test.Host.ThrowRead = true;
                Assert.Throws<InvalidOperationException>(() => test.Start());
                LaunchCase.Until(() => test.Clock.Joined == 1, "read-failure wake join");
                Assert.Equal(0, test.Host.LaunchCalls);
                Assert.Equal(0, test.Host.RetireCalls);
            }
        }

        [Fact]
        public void EarlyWake_RearmsRemainingPaceWithoutAnotherCleanupAttempt()
        {
            using (var test = new LaunchCase())
            {
                test.Host.Status = LaunchStatus.Unknown;
                test.Host.ScopeSettled = false;
                Assert.Equal(RuntimeLaunchStatus.Failed, test.Start().Status);
                LaunchCase.Until(() => test.Clock.Arms == 1, "first paced cleanup wake");
                test.Clock.DeliverEarly();
                LaunchCase.Until(() => test.Clock.Arms == 2, "remaining pace rearmed after early callback");
                Assert.Equal(1, test.Host.RetireCalls);
                test.Host.ScopeSettled = true;
                test.Clock.Advance(TimeSpan.FromSeconds(1));
                LaunchCase.Until(() => test.Clock.Joined == 1, "paced cleanup after real logical interval");
                Assert.Equal(2, test.Host.RetireCalls);
            }
        }

        [Fact]
        public void WakeArmingException_KeepsPassiveDutyAndUsesFailureBackoff()
        {
            using (var test = new LaunchCase())
            {
                test.Clock.ThrowChangeOnce = true;
                test.Clock.ArmFailureEffect = () => test.Host.Exited = true;
                Assert.Equal(RuntimeLaunchStatus.Started, test.Start().Status);
                LaunchCase.Until(() => test.Clock.ArmFailures == 1, "wake arming fault");
                Assert.Equal(RuntimeLaunchRetireAnswer.Owed, test.Subject.Retire(test.EndedCut(), CancellationToken.None));
                LaunchCase.Until(() => test.Clock.Joined == 1, "autonomous retry after wake failure backoff");
                Assert.Equal(2, test.Host.ReleaseCalls);
                Assert.Equal(0, test.Host.RetireCalls);
                Assert.Equal(RuntimeLaunchRetireAnswer.Retired, test.Subject.Retire(test.Cut(), CancellationToken.None));
            }
        }

        [Fact]
        public void FalseWakeArming_KeepsPassiveDutyAndProgressesThroughExistingFailureBackoff()
        {
            using (var test = new LaunchCase())
            {
                test.Clock.FalseChangeOnce = true;
                test.Clock.ArmFailureEffect = () => test.Host.Exited = true;
                Assert.Equal(RuntimeLaunchStatus.Started, test.Start().Status);
                LaunchCase.Until(() => test.Clock.FalseArms == 1, "unarmed wake refusal");
                Assert.Equal(RuntimeLaunchRetireAnswer.Owed, test.Subject.Retire(test.EndedCut(), CancellationToken.None));
                Assert.Equal(0, test.Clock.Arms);
                LaunchCase.Until(() => test.Clock.Joined == 1, "autonomous cleanup after unarmed wake backoff");
                Assert.Equal(2, test.Host.ReleaseCalls);
                Assert.Equal(0, test.Host.RetireCalls);
                Assert.Equal(RuntimeLaunchRetireAnswer.Retired, test.Subject.Retire(test.Cut(), CancellationToken.None));
            }
        }

        [Fact]
        public void HeldWakeSetup_LosesToRetireAndNeverCreatesAChild()
        {
            using (var test = new LaunchCase())
            {
                test.Clock.AllowCreate.Reset();
                StartCall caller = test.BeginStart(test.Cut(), CancellationToken.None);
                Assert.True(test.Clock.CreateEntered.Wait(TimeSpan.FromSeconds(10)));
                Assert.Equal(RuntimeLaunchRetireAnswer.Owed, test.Subject.Retire(test.EndedCut(), CancellationToken.None));
                Assert.Equal(RuntimeLaunchStatus.Failed, caller.Answer().Status);
                test.Clock.AllowCreate.Set();
                LaunchCase.Until(() => test.Clock.Joined == 1, "late setup disposal");
                Assert.Equal(0, test.Host.LaunchCalls);
            }
        }

        [Fact]
        public void LaunchException_AfterPossibleCreationKeepsAutonomousScopeCleanup()
        {
            using (var test = new LaunchCase())
            {
                test.Host.ThrowLaunch = true;
                Assert.Throws<InvalidOperationException>(() => test.Start());
                LaunchCase.Until(() => test.Clock.Joined == 1, "exceptional launch cleanup");
                Assert.Equal(1, test.Host.LaunchCalls);
                Assert.Equal(1, test.Host.RetireCalls);
                Assert.Same(test.Host.Request.Scope, test.Host.RetiredScope);
            }
        }

        [Fact]
        public void FinalClockException_DoesNotOrphanTheCreatedUnpublishedHost()
        {
            using (var test = new LaunchCase())
            {
                test.Host.AfterLaunch = () => test.Clock.ThrowTimestampOnce = true;
                Assert.Throws<InvalidOperationException>(() => test.Start());
                LaunchCase.Until(() => test.Clock.Joined == 1, "final-check exception cleanup");
                Assert.Equal(1, test.Host.RetireCalls);
                Assert.Equal(0, test.Host.ReleaseCalls);
            }
        }

        [Fact]
        public void ScopeControlException_RetainsDutyAndRetriesAutonomouslyAfterPace()
        {
            using (var test = new LaunchCase())
            {
                test.Host.Status = LaunchStatus.Unknown;
                test.Host.UnknownIdentity = true;
                test.Host.ThrowRetireOnce = true;
                Assert.Equal(RuntimeLaunchStatus.Failed, test.Start().Status);
                LaunchCase.Until(() => test.Clock.Arms > 0, "faulted scope cleanup pace");
                Assert.Equal(RuntimeLaunchRetireAnswer.Owed, test.Subject.Retire(test.EndedCut(), CancellationToken.None));
                test.Clock.Advance(TimeSpan.FromSeconds(1));
                LaunchCase.Until(() => test.Clock.Joined == 1, "scope retry completion");
                Assert.Equal(2, test.Host.RetireCalls);
            }
        }

        [Fact]
        public void PassiveControlException_RetainsExactPinWithoutTurningItIntoKill()
        {
            using (var test = new LaunchCase())
            {
                test.Host.Exited = true;
                test.Host.ThrowReleaseOnce = true;
                Assert.Equal(RuntimeLaunchStatus.Started, test.Start().Status);
                LaunchCase.Until(() => test.Clock.Arms > 0, "faulted passive cleanup pace");
                Assert.Equal(RuntimeLaunchRetireAnswer.Owed, test.Subject.Retire(test.EndedCut(), CancellationToken.None));
                test.Clock.Advance(TimeSpan.FromSeconds(1));
                LaunchCase.Until(() => test.Clock.Joined == 1, "passive retry completion");
                Assert.Equal(2, test.Host.ReleaseCalls);
                Assert.Equal(0, test.Host.RetireCalls);
            }
        }

        [Fact]
        public void FaultedWakeDisposal_RetainsUnjoinedStandingWithoutASecondDisposalCertificate()
        {
            using (var test = new LaunchCase())
            {
                test.Host.Exited = true;
                test.Clock.ThrowDisposeOnce = true;
                test.ExpectUnjoinedWake = true;
                Assert.Equal(RuntimeLaunchStatus.Started, test.Start().Status);
                LaunchCase.Until(() => test.Clock.DisposalFaults == 1, "faulted original wake disposal completion");
                Assert.Equal(RuntimeLaunchRetireAnswer.Owed, test.Subject.Retire(test.Cut(), CancellationToken.None));
                Assert.Equal(RuntimeLaunchRetireAnswer.Owed, test.Subject.Retire(test.Cut(), CancellationToken.None));
                Assert.Equal(1, test.Clock.DisposeCalls);
                Assert.Equal(0, test.Clock.Joined);
                Assert.Equal(0, test.Clock.ActiveTimers);
                Assert.Equal(1, test.Host.ReleaseCalls);
            }
        }
    }
}
