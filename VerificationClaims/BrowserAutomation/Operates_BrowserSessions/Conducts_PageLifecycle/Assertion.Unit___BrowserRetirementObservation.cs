//◆ Tests complete-pass prerequisites over the retirement activity and local ports.
//◆ Best-known arts: causal regression controls; explicit completion observations.
//◇ Minimal sufficiency: Local ports isolate retirement observations without a browser course.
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
                    world.Chrome.Containment = BrowserLaunchContainment.Partial;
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

        //◇ The fault's actual later reading is one catch read, not the earlier request or a later healthy retry time.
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
                    world.Chrome.OnReadBrowserLaunchContainment = () =>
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

        //◆ The two retirement duties are separate and both required after the containment split: the
        //◆  launched Chrome tree answers through BrowserLaunchContainment, and the SDK driver answers only through
        //◆  ProviderCloseOutcome.Done. Neither value rescues the other.
        //◇ These discriminate the split itself, so they script the provider's answer and the owned scope's
        //◇  answer independently; the operations, page-use and clock joins keep their own cases above.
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
                    //◇ Everything except the launch containment is joined: the provider answers Done, which
                    //◇ after the split already carries the registered driver's observed exit, and the owned scope
                    //◇ answers Retired with nothing still owned, so every known process ended.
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
                    //◆ this arming is the premise this leg does need: the pass is not ready, so the
                    //◆  activity really does reach Pause, and waiting for it waits for one completed pass.
                    world.Clock.AwaitArmed(TimeSpan.FromMilliseconds(100), 1);
                    BrowserRetireAnswer owed = world.Cleanup.Await(ticket, world.Cut(PageLifecycleWorld.Budget), CancellationToken.None);
                    Assert.Equal(BrowserRetireStatus.Owed, owed.Status);
                    Assert.NotNull(owed.CurrentPrerequisite);
                    Assert.Equal(BrowserRetirementPrerequisite.Membership, owed.CurrentPrerequisite.FirstUnmet);
                    Assert.Empty(owed.StillOwned);
                    Assert.Null(owed.LastFault);
                    Assert.NotEmpty(world.Processes.Retires());

                    world.Chrome.Containment = BrowserLaunchContainment.Contained;
                    world.Clock.Advance(TimeSpan.FromMilliseconds(100));
                    //◆ the next pass is ready, so it settles and the activity returns without ever
                    //◆  reaching Pause again: no second arming exists to wait for, and waiting for one was a
                    //◆  premise no healthy terminal pass can meet. The completion itself is what this leg waits
                    //◆  on instead -- the removal the terminal pass actually performed, and the activity thread's
                    //◆  own end -- after which Await reads the published terminal rather than racing it.
                    Assert.True(removed.Wait(ArmedTimerClock.Watchdog), "the ready pass never reached its owned-profile removal");
                    Thread retained = Volatile.Read(ref activity);
                    Assert.NotNull(retained);
                    Assert.True(retained.Join(ArmedTimerClock.Watchdog), "the retirement activity did not end after its terminal pass");
                    BrowserRetireAnswer retired = world.Cleanup.Await(ticket, world.Cut(PageLifecycleWorld.Budget), CancellationToken.None);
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

        //◇ An unidentified or unjoined SDK driver is exactly what the provider reports as a non-Done close;
        //◇ a contained launch and an emptied owned scope must not let retirement past it.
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
                        //◆ the unjoined-provider pass is not ready, so it really does reach Pause and
                        //◆  this arming is the completed-pass premise this leg needs.
                        world.Clock.AwaitArmed(TimeSpan.FromMilliseconds(100), 1);
                        BrowserRetireAnswer owed = world.Cleanup.Await(ticket, world.Cut(PageLifecycleWorld.Budget), CancellationToken.None);
                        Assert.Equal(BrowserRetireStatus.Owed, owed.Status);
                        Assert.NotNull(owed.CurrentPrerequisite);
                        Assert.Equal(BrowserRetirementPrerequisite.Provider, owed.CurrentPrerequisite.FirstUnmet);
                        Assert.Null(owed.LastFault);

                        world.Chrome.RetireOutcome = new ProviderCloseOutcome(ProviderStatus.Done, 0);
                        world.Clock.Advance(TimeSpan.FromMilliseconds(100));
                        //◆ once the provider joins, the next pass settles and the activity returns
                        //◆  without reaching Pause again, so no second arming is ever made. This waits on the
                        //◆  terminal pass's own removal and the activity's end instead of on a timer.
                        Assert.True(removed.Wait(ArmedTimerClock.Watchdog), "the ready pass never reached its owned-profile removal");
                        Thread retained = Volatile.Read(ref activity);
                        Assert.NotNull(retained);
                        Assert.True(retained.Join(ArmedTimerClock.Watchdog), "the retirement activity did not end after its terminal pass");
                        BrowserRetireAnswer retired = world.Cleanup.Await(ticket, world.Cut(PageLifecycleWorld.Budget), CancellationToken.None);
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

        //◆ The composition relays the owned-process retirement answer it actually received, together with
        //◆  the exact scope it asked for, into the provider's own retirement. The provider is the party that
        //◆  decides whether that answer bears on its driver, so what this case pins is only that the real typed
        //◆  answer and the matching scope reach it unaltered, by reference and not by reconstruction.
        //◆ The second leg is the one that matters for honesty: when the owned retirement throws there is no
        //◆  answer, and a null must be relayed rather than an invented Retired. A composition that supplied a
        //◆  cheerful default here would hand the provider the strongest fact there is at the exact moment it knows
        //◆  least, and this case fails if it ever does.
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
                //◆ every prerequisite is already healthy, so the first pass settles and the activity
                //◆  returns without ever calling Pause: no 100 ms timer is armed on this leg, and an AwaitArmed
                //◆  premise here would be invalid, not merely unnecessary. Await itself is the genuine wait: it
                //◆  blocks on the activity thread's own Join until _terminal is actually published, bounded by
                //◆  the cut, which is the real completion signal and not a poll or a sleep.
                long ticket = world.Cleanup.Request(world.Binding, world.Scope);
                BrowserRetireAnswer retired = world.Cleanup.Await(ticket, world.Cut(PageLifecycleWorld.Budget), CancellationToken.None);
                Assert.Equal(BrowserRetireStatus.Retired, retired.Status);
                //◆ the provider was handed that exact answer object and that exact scope.
                Assert.Same(answered, world.Chrome.LastRelayedResult);
                Assert.Same(world.Scope, world.Chrome.LastRelayedScope);
                //◆ and the stop fan-out, which runs before any scope retirement, was a retirement of its
                //◆  own, so more than one was asked for and only the one with an answer carried it.
                Assert.True(world.Chrome.Relays >= 2, "the stop fan-out and the pass retirement were expected as separate calls, saw " + world.Chrome.Relays);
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
                //◆ unlike the healthy leg above, this pass is not ready (OwnedProcesses stays unmet), so
                //◆  Run() does call Pause before looping, and _attemptsFinished is incremented under the same
                //◆  lock before Pause arms its timer. Waiting for that arming is therefore waiting for one
                //◆  controlled completed pass, not a timing guess: it is the premise this leg actually needs
                //◆  before Owed can mean anything, and it holds here unlike on the terminal-success leg.
                long ticket = scopeless.Cleanup.Request(scopeless.Binding, scopeless.Scope);
                scopeless.Clock.AwaitArmed(TimeSpan.FromMilliseconds(100), 1);
                BrowserRetireAnswer owed = scopeless.Cleanup.Await(ticket, scopeless.Cut(PageLifecycleWorld.Budget), CancellationToken.None);
                Assert.Equal(BrowserRetireStatus.Owed, owed.Status);
                Assert.NotNull(owed.LastFault);
                Assert.Equal(BrowserRetirementFaultStep.OwnedProcessRetirement, owed.LastFault.Step);
                //◆ no answer existed, so none was relayed; the scope still was, because it is known.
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

        //◇ A provider Done after the split already means the registered driver's exit was observed; this
        //◇ discriminates that it still buys no progress while another join is outstanding.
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
                    //◆ a scope that still owns a process keeps the pass unready, so it really does reach
                    //◆  Pause and this arming is the completed-pass premise this leg needs.
                    world.Clock.AwaitArmed(TimeSpan.FromMilliseconds(100), 1);
                    BrowserRetireAnswer owed = world.Cleanup.Await(ticket, world.Cut(PageLifecycleWorld.Budget), CancellationToken.None);
                    Assert.Equal(BrowserRetireStatus.Owed, owed.Status);
                    Assert.NotNull(owed.CurrentPrerequisite);
                    Assert.Equal(BrowserRetirementPrerequisite.OwnedProcesses, owed.CurrentPrerequisite.FirstUnmet);
                    Assert.Same(lingering, Assert.Single(owed.StillOwned));
                    Assert.Null(owed.LastFault);

                    world.Processes.RetireResult = new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty);
                    world.Clock.Advance(TimeSpan.FromMilliseconds(100));
                    //◆ once the scope retires empty, the next pass settles and the activity returns
                    //◆  without reaching Pause again, so no second arming is ever made. This waits on the
                    //◆  terminal pass's own removal and the activity's end instead of on a timer.
                    Assert.True(removed.Wait(ArmedTimerClock.Watchdog), "the ready pass never reached its owned-profile removal");
                    Thread retained = Volatile.Read(ref activity);
                    Assert.NotNull(retained);
                    Assert.True(retained.Join(ArmedTimerClock.Watchdog), "the retirement activity did not end after its terminal pass");
                    BrowserRetireAnswer retired = world.Cleanup.Await(ticket, world.Cut(PageLifecycleWorld.Budget), CancellationToken.None);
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
