// ◆ Current complete-pass prerequisites and historical faults over the actual retirement activity and local ports.
using System;
using System.Collections.Immutable;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    public sealed class BrowserRetirementObservationUnitTest
    {
        // [Constraint] zero exposed counts do not establish provider completion or containment. Preserve the actual
        //   first-unmet order, a healthy peer, and autonomous progress through the same activity's actual Join.
        [Fact]
        public void Retirement_ReportsProviderBeforePartialMembership_WithZeroCounts_ThenJoinsWithoutAnotherRequest()
        {
            var resources = new PageLifecycleCaseResources();
            var world = resources.World();
            var peer = resources.World();
            using (var removed = new ManualResetEventSlim(false))
            {
                Thread activity = null;
                Exception failure = null;
                try
                {
                    world.Established();
                    peer.Established();
                    world.Chrome.RetireOutcome = new ProviderCloseOutcome(ProviderStatus.Expired, 0);
                    world.Chrome.Membership = ProcessMembership.Partial;
                    world.Chrome.OnRemoveProfiles = () =>
                    {
                        Volatile.Write(ref activity, Thread.CurrentThread);
                        removed.Set();
                        return ImmutableArray<BrowserProfileCleanup>.Empty;
                    };
                    long ticket = world.Cleanup.Request(world.Binding, world.Scope);
                    world.Clock.AwaitArmed(TimeSpan.FromMilliseconds(100), 1);
                    BrowserRetireAnswer provider = world.Cleanup.Await(ticket, world.Cut(PageLifecycleWorld.Budget), CancellationToken.None);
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
                    BrowserRetireAnswer membership = world.Cleanup.Await(ticket, world.Cut(PageLifecycleWorld.Budget), CancellationToken.None);
                    Assert.Equal(BrowserRetireStatus.Owed, membership.Status);
                    Assert.NotNull(membership.CurrentPrerequisite);
                    Assert.Equal(BrowserRetirementPrerequisite.Membership, membership.CurrentPrerequisite.FirstUnmet);
                    Assert.Null(membership.LastFault);
                    Assert.False(removed.IsSet);

                    world.Chrome.Membership = ProcessMembership.Contained;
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

        // [Constraint] a genuine throwing provider port records the original fault even when the catch-time clock
        //   is null or throws. That history never becomes a permanent prerequisite after a healthy retained retry.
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
                        BrowserRetireAnswer owed = world.Cleanup.Await(ticket, world.Cut(PageLifecycleWorld.Budget), CancellationToken.None);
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

        // [Constraint] an incomplete new pass cannot reuse the previous complete prerequisite observation. The
        //   fault's actual later reading is one catch read, not the earlier request or a later healthy retry time.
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
                    BrowserRetireAnswer earlier = world.Cleanup.Await(ticket, world.Cut(PageLifecycleWorld.Budget), CancellationToken.None);
                    Assert.NotNull(earlier.CurrentPrerequisite);
                    Assert.Equal(BrowserRetirementPrerequisite.Provider, earlier.CurrentPrerequisite.FirstUnmet);
                    var before = world.Host.Now();
                    Mega.SharedPrimitives.Derives_ObservationTiming.ObservationTime atThrow = null;
                    int readingsAtThrow = 0;
                    world.Chrome.RetireOutcome = new ProviderCloseOutcome(ProviderStatus.Done, 0);
                    world.Chrome.OnReadMembership = () =>
                    {
                        world.Clock.Advance(TimeSpan.FromSeconds(2));
                        atThrow = world.Host.Now();
                        readingsAtThrow = world.Host.Readings;
                        throw new ArgumentException("unexported membership detail");
                    };
                    world.Clock.Advance(TimeSpan.FromMilliseconds(100));
                    world.Clock.AwaitArmed(TimeSpan.FromMilliseconds(100), 2);
                    BrowserRetireAnswer incomplete = world.Cleanup.Await(ticket, world.Cut(PageLifecycleWorld.Budget), CancellationToken.None);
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

                    world.Chrome.OnReadMembership = null;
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

        // [Constraint] a complete physical pass is still insufficient while the actual profile activity is held.
        //   Only the real activity's subsequent join establishes None/Retired, including for a zero-budget caller.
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
                BrowserRetireAnswer pending = world.Cleanup.Await(ticket, world.Cut(TimeSpan.Zero), CancellationToken.None);
                Assert.Equal(BrowserRetireStatus.Expired, pending.Status);
                Assert.NotNull(pending.CurrentPrerequisite);
                Assert.Equal(BrowserRetirementPrerequisite.Profiles, pending.CurrentPrerequisite.FirstUnmet);
                Assert.Equal(BrowserProfileCleanupStatus.Pending, Assert.Single(pending.Profiles).Status);
                Assert.Null(pending.LastFault);
                Thread retained = Volatile.Read(ref activity);
                Assert.NotNull(retained);
                Assert.True(retained.IsAlive);
                removal.Release();
                BrowserRetireAnswer retired = world.Cleanup.Await(ticket, world.Cut(PageLifecycleWorld.Budget), CancellationToken.None);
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
