//◆ Scope: Check complete-pass prerequisites over the retirement activity and local ports.
using System;
using System.Collections.Immutable;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.TestExecution.Controls_OwnedProcesses;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    public sealed class BrowserRetirementObservationUnitTest
    {
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the activity's first pass in the provider's retirement until Request has returned.
        //◇   Because:    Request wakes a pause it finds armed, which would add a pass and an arming that no clock
        //◇               advance caused. Held, the first pass arms the only pause, so the second arming is the pass
        //◇               that follows the changed provider outcome.
        [Fact]
        public void Retirement_ReportsProviderBeforePartialMembership_WithZeroCounts_ThenJoinsWithoutAnotherRequest()
        {
            var resources = new PageLifecycleCaseResources();
            var world = resources.World();
            var peer = resources.World();
            using (var removed = new ManualResetEventSlim(false))
            using (var requested = new ManualResetEventSlim(false))
            {
                Thread activity = null;
                Exception failure = null;
                try
                {
                    world.Established();
                    peer.Established();
                    world.Chrome.RetireOutcome = new ProviderCloseOutcome(ProviderStatus.Expired, 0);
                    world.Chrome.Containment = BrowserLaunchContainment.Partial;
                    world.Chrome.OnRetire = (cut, token) =>
                    {
                        if (!requested.IsSet && !requested.Wait(ArmedTimerClock.Watchdog))
                            throw new TimeoutException("the case never released the first retirement pass");
                        return world.Chrome.RetireOutcome;
                    };
                    world.Chrome.OnRemoveProfiles = () =>
                    {
                        Volatile.Write(ref activity, Thread.CurrentThread);
                        removed.Set();
                        return ImmutableArray<BrowserProfileCleanup>.Empty;
                    };
                    long ticket = world.Cleanup.Request(world.Binding, world.Scope);
                    requested.Set();
                    world.Clock.AwaitArmed(TimeSpan.FromMilliseconds(100), 1);
                    BrowserRetireAnswer provider = world.Cleanup.Await(ticket, world.Cut(PageLifecycleWorld.Budget), CancellationToken.None, false);
                    BrowserRetireAnswer peerRetired = peer.Cleanup.Retire(peer.Cut(PageLifecycleWorld.Budget), CancellationToken.None);
                    Assert.Equal(BrowserRetireStatus.Owed, provider.Status);
                    Assert.Empty(provider.StillOwned);
                    Assert.Equal(0, provider.PageUsesActing);
                    Assert.Equal(0, provider.OutstandingOperations);
                    Assert.NotNull(provider.CurrentPrerequisite);
                    Assert.Equal(BrowserRetirementPrerequisite.Provider, provider.CurrentPrerequisite.FirstUnmet);
                    Assert.Null(provider.LastFault);
                    Assert.Equal(BrowserRetireStatus.Retired, peerRetired.Status);
                    Assert.NotNull(peerRetired.CurrentPrerequisite);
                    Assert.Equal(BrowserRetirementPrerequisite.None, peerRetired.CurrentPrerequisite.FirstUnmet);
                    Assert.Null(peerRetired.LastFault);

                    world.Chrome.RetireOutcome = new ProviderCloseOutcome(ProviderStatus.Done, 0);
                    world.Clock.Advance(TimeSpan.FromMilliseconds(100));
                    world.Clock.AwaitArmed(TimeSpan.FromMilliseconds(100), 2);
                    BrowserRetireAnswer membership = world.Cleanup.Await(ticket, world.Cut(PageLifecycleWorld.Budget), CancellationToken.None, false);
                    Assert.Equal(BrowserRetireStatus.Owed, membership.Status);
                    Assert.NotNull(membership.CurrentPrerequisite);
                    Assert.Equal(BrowserRetirementPrerequisite.Membership, membership.CurrentPrerequisite.FirstUnmet);
                    Assert.Null(membership.LastFault);
                    Assert.False(removed.IsSet);

                    world.Chrome.Containment = BrowserLaunchContainment.Contained;
                    world.Clock.Advance(TimeSpan.FromMilliseconds(100));
                    Assert.True(removed.Wait(ArmedTimerClock.Watchdog));
                    Thread retained = Volatile.Read(ref activity);
                    Assert.NotNull(retained);
                    Assert.True(retained.Join(ArmedTimerClock.Watchdog));
                    using (var cancelled = new CancellationTokenSource())
                    {
                        cancelled.Cancel();
                        BrowserRetireAnswer retired = world.Cleanup.Retire(world.Cut(TimeSpan.Zero), cancelled.Token);
                        Assert.Equal(BrowserRetireStatus.Retired, retired.Status);
                        Assert.NotNull(retired.CurrentPrerequisite);
                        Assert.Equal(BrowserRetirementPrerequisite.None, retired.CurrentPrerequisite.FirstUnmet);
                        Assert.Null(retired.LastFault);
                        Assert.False(retained.IsAlive);
                    }
                }
                catch (Exception primary) { failure = primary; }
                finally
                {
                    try { resources.Dispose(); }
                    catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("retirement observation and cleanup failed", failure, cleanup); }
                }
                if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
            }
        }

        [Fact]
        public void Retirement_ProviderThrow_KeepsUnknownCatchTimeAndCategory_ThenHealthyAutonomousWorkJoins()
        {
            foreach (bool clockThrows in new[] { false, true })
            {
                var resources = new PageLifecycleCaseResources();
                var world = resources.World();
                using (var removed = new ManualResetEventSlim(false))
                {
                    Thread activity = null;
                    int healthy = 0;
                    Exception failure = null;
                    try
                    {
                        world.Established();
                        world.Chrome.OnRetire = (cut, token) =>
                        {
                            if (Volatile.Read(ref healthy) != 0) return new ProviderCloseOutcome(ProviderStatus.Done, 0);
                            if (cut.Bound <= TimeSpan.Zero) return new ProviderCloseOutcome(ProviderStatus.Expired, 0);
                            world.Host.ThrowOnRead = clockThrows;
                            if (!clockThrows) world.Host.Unreadable = reading => true;
                            throw new InvalidOperationException("unexported provider detail");
                        };
                        world.Chrome.OnRemoveProfiles = () =>
                        {
                            Volatile.Write(ref activity, Thread.CurrentThread);
                            removed.Set();
                            return ImmutableArray<BrowserProfileCleanup>.Empty;
                        };
                        long ticket = world.Cleanup.Request(world.Binding, world.Scope);
                        world.Clock.AwaitArmed(TimeSpan.FromMilliseconds(100), 1);
                        BrowserRetireAnswer owed = world.Cleanup.Await(ticket, world.Cut(PageLifecycleWorld.Budget), CancellationToken.None, false);
                        Assert.Equal(BrowserRetireStatus.Owed, owed.Status);
                        Assert.NotNull(owed.CurrentPrerequisite);
                        Assert.Equal(BrowserRetirementPrerequisite.Provider, owed.CurrentPrerequisite.FirstUnmet);
                        Assert.NotNull(owed.LastFault);
                        Assert.Equal(BrowserRetirementFaultStep.ProviderRetirement, owed.LastFault.Step);
                        Assert.Equal(BrowserRetirementFaultCategory.InvalidOperation, owed.LastFault.Category);
                        Assert.Null(owed.LastFault.Observed);
                        Assert.False(removed.IsSet);

                        world.Host.ThrowOnRead = false;
                        world.Host.Unreadable = null;
                        Volatile.Write(ref healthy, 1);
                        world.Clock.Advance(TimeSpan.FromMilliseconds(100));
                        Assert.True(removed.Wait(ArmedTimerClock.Watchdog));
                        Thread retained = Volatile.Read(ref activity);
                        Assert.NotNull(retained);
                        Assert.True(retained.Join(ArmedTimerClock.Watchdog));
                        BrowserRetireAnswer retired = world.Cleanup.Retire(world.Cut(PageLifecycleWorld.Budget), CancellationToken.None);
                        Assert.Equal(BrowserRetireStatus.Retired, retired.Status);
                        Assert.NotNull(retired.CurrentPrerequisite);
                        Assert.Equal(BrowserRetirementPrerequisite.None, retired.CurrentPrerequisite.FirstUnmet);
                        Assert.Same(owed.LastFault, retired.LastFault);
                        Assert.Null(retired.LastFault.Observed);
                        Assert.False(retained.IsAlive);
                    }
                    catch (Exception primary) { failure = primary; }
                    finally
                    {
                        Volatile.Write(ref healthy, 1);
                        try { resources.Dispose(); }
                        catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("provider fault assertion and cleanup failed", failure, cleanup); }
                    }
                    if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
                }
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Distinguish the catch reading from request and retry time.
        //◇   Because:    The latest fault carries the catch’s own observation.
        [Fact]
        public void Retirement_ThrownMembershipRead_ClearsPriorPassObservation_StampsOnce_AndHealthyWorkJoins()
        {
            var resources = new PageLifecycleCaseResources();
            var world = resources.World();
            using (var removed = new ManualResetEventSlim(false))
            {
                Thread activity = null;
                Exception failure = null;
                try
                {
                    world.Established();
                    world.Chrome.RetireOutcome = new ProviderCloseOutcome(ProviderStatus.Expired, 0);
                    long ticket = world.Cleanup.Request(world.Binding, world.Scope);
                    world.Clock.AwaitArmed(TimeSpan.FromMilliseconds(100), 1);
                    BrowserRetireAnswer earlier = world.Cleanup.Await(ticket, world.Cut(PageLifecycleWorld.Budget), CancellationToken.None, false);
                    Assert.NotNull(earlier.CurrentPrerequisite);
                    Assert.Equal(BrowserRetirementPrerequisite.Provider, earlier.CurrentPrerequisite.FirstUnmet);
                    var before = world.Host.Now();
                    Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime atThrow = null;
                    int readingsAtThrow = 0;
                    world.Chrome.RetireOutcome = new ProviderCloseOutcome(ProviderStatus.Done, 0);
                    world.Chrome.OnReadBrowserLaunchContainment = () =>
                    {
                        world.Clock.Advance(TimeSpan.FromSeconds(2));
                        atThrow = world.Host.Now();
                        readingsAtThrow = world.Host.Readings;
                        throw new ArgumentException("unexported membership detail");
                    };
                    world.Clock.Advance(TimeSpan.FromMilliseconds(100));
                    world.Clock.AwaitArmed(TimeSpan.FromMilliseconds(100), 2);
                    BrowserRetireAnswer incomplete = world.Cleanup.Await(ticket, world.Cut(PageLifecycleWorld.Budget), CancellationToken.None, false);
                    Assert.Equal(BrowserRetireStatus.Owed, incomplete.Status);
                    Assert.Null(incomplete.CurrentPrerequisite);
                    Assert.NotNull(incomplete.LastFault);
                    Assert.Equal(BrowserRetirementFaultStep.MembershipRead, incomplete.LastFault.Step);
                    Assert.Equal(BrowserRetirementFaultCategory.Argument, incomplete.LastFault.Category);
                    Assert.NotNull(incomplete.LastFault.Observed);
                    Assert.Equal(atThrow.ClockDomain, incomplete.LastFault.Observed.ClockDomain);
                    Assert.Equal(atThrow.ReceiptTick, incomplete.LastFault.Observed.ReceiptTick);
                    Assert.True(incomplete.LastFault.Observed.ReceiptTick > before.ReceiptTick);
                    Assert.Equal(readingsAtThrow + 1, world.Host.Readings);

                    world.Chrome.OnReadBrowserLaunchContainment = null;
                    world.Chrome.OnRemoveProfiles = () =>
                    {
                        Volatile.Write(ref activity, Thread.CurrentThread);
                        removed.Set();
                        return ImmutableArray<BrowserProfileCleanup>.Empty;
                    };
                    world.Clock.Advance(TimeSpan.FromMilliseconds(100));
                    Assert.True(removed.Wait(ArmedTimerClock.Watchdog));
                    Thread retained = Volatile.Read(ref activity);
                    Assert.NotNull(retained);
                    Assert.True(retained.Join(ArmedTimerClock.Watchdog));
                    BrowserRetireAnswer retired = world.Cleanup.Retire(world.Cut(PageLifecycleWorld.Budget), CancellationToken.None);
                    Assert.Equal(BrowserRetireStatus.Retired, retired.Status);
                    Assert.NotNull(retired.CurrentPrerequisite);
                    Assert.Equal(BrowserRetirementPrerequisite.None, retired.CurrentPrerequisite.FirstUnmet);
                    Assert.Same(incomplete.LastFault, retired.LastFault);
                    Assert.Equal(atThrow.ReceiptTick, retired.LastFault.Observed.ReceiptTick);
                }
                catch (Exception primary) { failure = primary; }
                finally
                {
                    try { resources.Dispose(); }
                    catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("membership assertion and cleanup failed", failure, cleanup); }
                }
                if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
            }
        }

        //◆ Scope:
        //◆   Covers:     Independent containment and provider completion controls.
        //◆   Excludes:   Native custody proof. The provider and scope answers are scripted.
        [Fact]
        public void Retirement_PartialLaunchContainmentStaysOwed_EvenWhenTheProviderJoinedAndTheOwnedScopeRetiredEmpty()
        {
            var resources = new PageLifecycleCaseResources();
            var world = resources.World();
            using (var removed = new ManualResetEventSlim(false))
            {
                Thread activity = null;
                Exception failure = null;
                try
                {
                    world.Established();
                    world.Chrome.RetireOutcome = new ProviderCloseOutcome(ProviderStatus.Done, 0);
                    world.Processes.RetireResult = new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty);
                    world.Chrome.Containment = BrowserLaunchContainment.Partial;
                    world.Chrome.OnRemoveProfiles = () =>
                    {
                        Volatile.Write(ref activity, Thread.CurrentThread);
                        removed.Set();
                        return ImmutableArray<BrowserProfileCleanup>.Empty;
                    };
                    long ticket = world.Cleanup.Request(world.Binding, world.Scope);
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Await the pause arming.
                    //◇   Because:    Only an unfinished completed pass reaches Pause.
                    world.Clock.AwaitArmed(TimeSpan.FromMilliseconds(100), 1);
                    BrowserRetireAnswer owed = world.Cleanup.Await(ticket, world.Cut(PageLifecycleWorld.Budget), CancellationToken.None, false);
                    Assert.Equal(BrowserRetireStatus.Owed, owed.Status);
                    Assert.NotNull(owed.CurrentPrerequisite);
                    Assert.Equal(BrowserRetirementPrerequisite.Membership, owed.CurrentPrerequisite.FirstUnmet);
                    Assert.Empty(owed.StillOwned);
                    Assert.Null(owed.LastFault);
                    Assert.NotEmpty(world.Processes.Retires());

                    world.Chrome.Containment = BrowserLaunchContainment.Contained;
                    world.Clock.Advance(TimeSpan.FromMilliseconds(100));
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Await actual removal and activity join on the healthy leg.
                    //◇   Because:    A terminal pass never arms another pause.
                    Assert.True(removed.Wait(ArmedTimerClock.Watchdog), "the ready pass never reached its owned-profile removal");
                    Thread retained = Volatile.Read(ref activity);
                    Assert.NotNull(retained);
                    Assert.True(retained.Join(ArmedTimerClock.Watchdog), "the retirement activity did not end after its terminal pass");
                    BrowserRetireAnswer retired = world.Cleanup.Await(ticket, world.Cut(PageLifecycleWorld.Budget), CancellationToken.None, false);
                    Assert.Equal(BrowserRetireStatus.Retired, retired.Status);
                    Assert.NotNull(retired.CurrentPrerequisite);
                    Assert.Equal(BrowserRetirementPrerequisite.None, retired.CurrentPrerequisite.FirstUnmet);
                }
                catch (Exception primary) { failure = primary; }
                finally
                {
                    try { resources.Dispose(); }
                    catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("partial containment assertion and cleanup failed", failure, cleanup); }
                }
                if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
            }
        }

        [Fact]
        public void Retirement_UnjoinedDriverKeepsTheProviderPrerequisite_WhateverTheLaunchContainmentAndOwnedScopeSay()
        {
            foreach (ProviderStatus unjoined in new[] { ProviderStatus.Unknown, ProviderStatus.Expired })
            {
                var resources = new PageLifecycleCaseResources();
                var world = resources.World();
                using (var removed = new ManualResetEventSlim(false))
                {
                    Thread activity = null;
                    Exception failure = null;
                    try
                    {
                        world.Established();
                        world.Chrome.Containment = BrowserLaunchContainment.Contained;
                        world.Processes.RetireResult = new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty);
                        world.Chrome.RetireOutcome = new ProviderCloseOutcome(unjoined, 0);
                        world.Chrome.OnRemoveProfiles = () =>
                        {
                            Volatile.Write(ref activity, Thread.CurrentThread);
                            removed.Set();
                            return ImmutableArray<BrowserProfileCleanup>.Empty;
                        };
                        long ticket = world.Cleanup.Request(world.Binding, world.Scope);
                        world.Clock.AwaitArmed(TimeSpan.FromMilliseconds(100), 1);
                        BrowserRetireAnswer owed = world.Cleanup.Await(ticket, world.Cut(PageLifecycleWorld.Budget), CancellationToken.None, false);
                        Assert.Equal(BrowserRetireStatus.Owed, owed.Status);
                        Assert.NotNull(owed.CurrentPrerequisite);
                        Assert.Equal(BrowserRetirementPrerequisite.Provider, owed.CurrentPrerequisite.FirstUnmet);
                        Assert.Null(owed.LastFault);

                        world.Chrome.RetireOutcome = new ProviderCloseOutcome(ProviderStatus.Done, 0);
                        world.Clock.Advance(TimeSpan.FromMilliseconds(100));
                        Assert.True(removed.Wait(ArmedTimerClock.Watchdog), "the ready pass never reached its owned-profile removal");
                        Thread retained = Volatile.Read(ref activity);
                        Assert.NotNull(retained);
                        Assert.True(retained.Join(ArmedTimerClock.Watchdog), "the retirement activity did not end after its terminal pass");
                        BrowserRetireAnswer retired = world.Cleanup.Await(ticket, world.Cut(PageLifecycleWorld.Budget), CancellationToken.None, false);
                        Assert.Equal(BrowserRetireStatus.Retired, retired.Status);
                        Assert.Equal(BrowserRetirementPrerequisite.None, retired.CurrentPrerequisite.FirstUnmet);
                    }
                    catch (Exception primary) { failure = primary; }
                    finally
                    {
                        try { resources.Dispose(); }
                        catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("unjoined driver assertion and cleanup failed", failure, cleanup); }
                    }
                    if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
                }
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Require the exact answer and scope references, including a null answer when retirement throws.
        //◇   Because:    Reconstructing or defaulting the relay can manufacture a driver-exit fact.
        [Fact]
        public void Retirement_RelaysTheActualOwnedScopeAnswerAndItsScopeToTheProvider_AndNeverInventsOne()
        {
            var resources = new PageLifecycleCaseResources();
            var world = resources.World();
            Exception failure = null;
            try
            {
                world.Established();
                world.Chrome.Containment = BrowserLaunchContainment.Contained;
                world.Chrome.RetireOutcome = new ProviderCloseOutcome(ProviderStatus.Done, 0);
                var answered = new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty);
                world.Processes.RetireResult = answered;
                long ticket = world.Cleanup.Request(world.Binding, world.Scope);
                BrowserRetireAnswer retired = world.Cleanup.Await(ticket, world.Cut(PageLifecycleWorld.Budget), CancellationToken.None, false);
                Assert.Equal(BrowserRetireStatus.Retired, retired.Status);
                Assert.Same(answered, world.Chrome.LastRelayedResult);
                Assert.Same(world.Scope, world.Chrome.LastRelayedScope);
                Assert.Equal(1, world.Chrome.Relays);
                Assert.InRange(world.Log.IndexOf("CloseOwnPages"), 0, world.Log.IndexOf("Retire") - 1);
            }
            catch (Exception primary) { failure = primary; }
            finally
            {
                try { resources.Dispose(); }
                catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("relay assertion and cleanup failed", failure, cleanup); }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();

            var faulted = new PageLifecycleCaseResources();
            var scopeless = faulted.World();
            Exception second = null;
            try
            {
                scopeless.Established();
                scopeless.Chrome.Containment = BrowserLaunchContainment.Contained;
                scopeless.Chrome.RetireOutcome = new ProviderCloseOutcome(ProviderStatus.Done, 0);
                scopeless.Processes.OnRetire = (request, token) => { throw new InvalidOperationException("the owned scope could not be retired"); };
                long ticket = scopeless.Cleanup.Request(scopeless.Binding, scopeless.Scope);
                scopeless.Clock.AwaitArmed(TimeSpan.FromMilliseconds(100), 1);
                BrowserRetireAnswer owed = scopeless.Cleanup.Await(ticket, scopeless.Cut(PageLifecycleWorld.Budget), CancellationToken.None, false);
                Assert.Equal(BrowserRetireStatus.Owed, owed.Status);
                Assert.NotNull(owed.LastFault);
                Assert.Equal(BrowserRetirementFaultStep.OwnedProcessRetirement, owed.LastFault.Step);
                Assert.Null(scopeless.Chrome.LastRelayedResult);
                Assert.Same(scopeless.Scope, scopeless.Chrome.LastRelayedScope);
            }
            catch (Exception primary) { second = primary; }
            finally
            {
                try { faulted.Dispose(); }
                catch (Exception cleanup) { second = second == null ? cleanup : new AggregateException("faulted relay assertion and cleanup failed", second, cleanup); }
            }
            if (second != null) ExceptionDispatchInfo.Capture(second).Throw();
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep scope ownership after provider Done.
        //◇   Because:    This separates driver join from the independent ownership prerequisite.
        [Fact]
        public void Retirement_JoinedDriverAndContainedLaunch_ProgressOnlyAfterTheOwnedScopeAlsoRetiredEmpty()
        {
            var resources = new PageLifecycleCaseResources();
            var world = resources.World();
            using (var removed = new ManualResetEventSlim(false))
            {
                Thread activity = null;
                Exception failure = null;
                try
                {
                    world.Established();
                    var lingering = new ProcessRef(4321, DateTimeOffset.FromUnixTimeMilliseconds(1700000000000), world.Scope);
                    world.Chrome.RetireOutcome = new ProviderCloseOutcome(ProviderStatus.Done, 0);
                    world.Chrome.Containment = BrowserLaunchContainment.Contained;
                    world.Processes.RetireResult = new RetireOwnedResult(RetireOwnedStatus.Owed, ImmutableArray.Create(lingering));
                    world.Chrome.OnRemoveProfiles = () =>
                    {
                        Volatile.Write(ref activity, Thread.CurrentThread);
                        removed.Set();
                        return ImmutableArray<BrowserProfileCleanup>.Empty;
                    };
                    long ticket = world.Cleanup.Request(world.Binding, world.Scope);
                    world.Clock.AwaitArmed(TimeSpan.FromMilliseconds(100), 1);
                    BrowserRetireAnswer owed = world.Cleanup.Await(ticket, world.Cut(PageLifecycleWorld.Budget), CancellationToken.None, false);
                    Assert.Equal(BrowserRetireStatus.Owed, owed.Status);
                    Assert.NotNull(owed.CurrentPrerequisite);
                    Assert.Equal(BrowserRetirementPrerequisite.OwnedProcesses, owed.CurrentPrerequisite.FirstUnmet);
                    Assert.Same(lingering, Assert.Single(owed.StillOwned));
                    Assert.Null(owed.LastFault);

                    world.Processes.RetireResult = new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty);
                    world.Clock.Advance(TimeSpan.FromMilliseconds(100));
                    Assert.True(removed.Wait(ArmedTimerClock.Watchdog), "the ready pass never reached its owned-profile removal");
                    Thread retained = Volatile.Read(ref activity);
                    Assert.NotNull(retained);
                    Assert.True(retained.Join(ArmedTimerClock.Watchdog), "the retirement activity did not end after its terminal pass");
                    BrowserRetireAnswer retired = world.Cleanup.Await(ticket, world.Cut(PageLifecycleWorld.Budget), CancellationToken.None, false);
                    Assert.Equal(BrowserRetireStatus.Retired, retired.Status);
                    Assert.NotNull(retired.CurrentPrerequisite);
                    Assert.Equal(BrowserRetirementPrerequisite.None, retired.CurrentPrerequisite.FirstUnmet);
                    Assert.Empty(retired.StillOwned);
                }
                catch (Exception primary) { failure = primary; }
                finally
                {
                    try { resources.Dispose(); }
                    catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("joined driver assertion and cleanup failed", failure, cleanup); }
                }
                if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
            }
        }

        [Fact]
        public void Retirement_ReportsProfilesWhileTheirRealActivityIsHeld_ThenRetiredRequiresItsJoin()
        {
            var resources = new PageLifecycleCaseResources();
            var world = resources.World();
            var removal = new Hold();
            Thread activity = null;
            Exception failure = null;
            try
            {
                world.Established();
                world.Chrome.Profiles = ImmutableArray.Create(new BrowserProfileCleanup("owned-test-leaf", BrowserProfileCleanupStatus.Pending, null));
                world.Chrome.OnRemoveProfiles = () =>
                {
                    Volatile.Write(ref activity, Thread.CurrentThread);
                    removal.Enter(CancellationToken.None, false);
                    return ImmutableArray.Create(new BrowserProfileCleanup("owned-test-leaf", BrowserProfileCleanupStatus.Removed, null));
                };
                long ticket = world.Cleanup.Request(world.Binding, world.Scope);
                removal.AwaitEntered();
                BrowserRetireAnswer pending = world.Cleanup.Await(ticket, world.Cut(TimeSpan.Zero), CancellationToken.None, false);
                Assert.Equal(BrowserRetireStatus.Expired, pending.Status);
                Assert.NotNull(pending.CurrentPrerequisite);
                Assert.Equal(BrowserRetirementPrerequisite.Profiles, pending.CurrentPrerequisite.FirstUnmet);
                Assert.Equal(BrowserProfileCleanupStatus.Pending, Assert.Single(pending.Profiles).Status);
                Assert.Null(pending.LastFault);
                Thread retained = Volatile.Read(ref activity);
                Assert.NotNull(retained);
                Assert.True(retained.IsAlive);
                removal.Release();
                BrowserRetireAnswer retired = world.Cleanup.Await(ticket, world.Cut(PageLifecycleWorld.Budget), CancellationToken.None, false);
                Assert.Equal(BrowserRetireStatus.Retired, retired.Status);
                Assert.False(retained.IsAlive);
                Assert.NotNull(retired.CurrentPrerequisite);
                Assert.Equal(BrowserRetirementPrerequisite.None, retired.CurrentPrerequisite.FirstUnmet);
                Assert.Equal(BrowserProfileCleanupStatus.Removed, Assert.Single(retired.Profiles).Status);
            }
            catch (Exception primary) { failure = primary; }
            finally
            {
                removal.Release();
                try { resources.Dispose(); }
                catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("profile assertion and cleanup failed", failure, cleanup); }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }
}
