// ◆ Cases for OwnedProcesses over its own-unit IProcessHost substitute: controlled ownership order, never OS or
//   handle behavior. Time is the ControlledClock: readings move only when a test moves them and no timer callback runs
//   unless a case delivers it.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    public sealed class OwnedProcessesUnitTest
    {
        [Fact]
        public void Construction_CallsNoPort()
        {
            var host = new ScriptedProcessHost();
            var clock = new ControlledClock();

            new ComposedOwnedProcesses(host, clock);
            new ComposedOwnedProcesses(host, clock, ControlledOwnedProcesses.Image);

            Assert.Empty(host.Calls);
            Assert.Equal(0, clock.ArmedTimers);
        }

        // [Constraint] An unused box retires Retired at once, even under a lapsed cut, without arming a wait; a later
        //   launch is refused AcquisitionClosed with nothing submitted and its reservation ended, and the box still
        //   retires without an activity. The twin: a used box's retirement arms its wait for the activity's join.
        [Fact]
        public void UnusedBox_RetiresWithoutAnActivity_AndThenRefusesAcquisitionClosed_WhileAUsedBoxWaitsForItsJoin()
        {
            var host = new ScriptedProcessHost();
            var clock = new ControlledClock();
            var scope = new OwnedScope("exec-1", OwnedScopeKind.Execution);
            var unused = new ComposedOwnedProcesses(host, clock);
            var used = new ControlledOwnedProcesses();
            Assert.Equal(LaunchStatus.Launched, used.LaunchNow().Status);
            int armedByTheLaunch = used.Clock.ArmedTimers;

            var lapsed = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(1));
            clock.Advance(TimeSpan.FromSeconds(2));
            Assert.Equal(AcquisitionRetirementStatus.Retired, unused.RetireAcquisitions(lapsed, CancellationToken.None));
            var live = new MonotonicCut(clock.GetTimestamp(), TimeSpan.FromSeconds(10));
            LaunchResult closed = unused.Processes.Launch(new LaunchRequest(scope, ControlledOwnedProcesses.Image, ImmutableArray<string>.Empty, ImmutableArray<EnvironmentEntry>.Empty, StdioInheritance.Disabled, ProcessContainment.None, live), CancellationToken.None);
            Assert.Equal(LaunchStatus.Refused, closed.Status);
            Assert.Equal(OwnedRefusal.AcquisitionClosed, closed.Refusal);
            Assert.Null(closed.Process);
            Assert.Equal(AcquisitionRetirementStatus.Retired, unused.RetireAcquisitions(lapsed, CancellationToken.None));
            Assert.Empty(host.Calls);
            Assert.Equal(0, clock.ArmedTimers);
            Assert.Equal(RetireOwnedStatus.Retired, unused.Processes.Retire(new RetireOwnedRequest(scope, live), CancellationToken.None).Status);
            Assert.Equal(AcquisitionRetirementStatus.Retired, used.Quiesce());
            Assert.Equal(armedByTheLaunch + 1, used.Clock.ArmedTimers);
        }

        [Fact]
        public void Launch_AnswersLaunched_WhenAdmittedWithinTheCut()
        {
            var o = new ControlledOwnedProcesses();
            PinnedProcess created = o.Host.NewProcess();
            o.Host.OnCreate = (spec, cut, token) => ScriptedProcessHost.Created(created);
            MonotonicCut requested = o.Cut();

            LaunchResult launched = o.Processes.Launch(o.Launch(requested), CancellationToken.None);

            Assert.Equal(LaunchStatus.Launched, launched.Status);
            Assert.Equal(OwnedRefusal.None, launched.Refusal);
            Assert.True(ControlledOwnedProcesses.Same(ControlledOwnedProcesses.Reference(created, o.Scope), launched.Process));
            ScriptedProcessHost.Call create = o.Host.Calls.Single(call => call.Name == "Create");
            Assert.Equal(requested, create.Cut);
            Assert.NotEqual(o.Processes.LastCaller, create.Thread);
            Assert.Equal(0, o.Host.Count("Terminate"));
            Assert.Equal(0, o.Host.Count("Release"));
            Assert.True(ControlledOwnedProcesses.Same(launched.Process, o.Processes.ReadMembers(o.Scope).Members.Single()));
        }

        [Fact]
        public void ReadMembers_ObservesSelfAtEachRead_AndListsMembersWithoutRetiringThem()
        {
            var o = new ControlledOwnedProcesses();
            o.LaunchNow();

            OwnedMembers first = o.Processes.ReadMembers(o.Scope);
            o.LaunchNow();
            OwnedMembers second = o.Processes.ReadMembers(o.Scope);

            Assert.Equal(2, o.Host.Count("ObserveSelf"));
            Assert.Equal(ScriptedProcessHost.SelfPid, first.Self.Pid);
            Assert.Equal(ScriptedProcessHost.SelfStart, first.Self.StartTime);
            Assert.Same(o.Scope, first.Self.Scope);
            Assert.Equal(1, first.Members.Length);
            Assert.Equal(2, second.Members.Length);
            Assert.Equal(0, o.Host.Count("Terminate"));
            Assert.Equal(0, o.Host.Count("Release"));
        }

        [Fact]
        public void ReadMembers_SelfAbsent_WhenOwnStartTimeUnreadable_MembersStillListed()
        {
            var o = new ControlledOwnedProcesses();
            o.LaunchNow();
            o.Host.OnObserveSelf = () => new NativeSelf(NativeSelfStatus.Unavailable, ScriptedProcessHost.SelfPid, default(DateTimeOffset), 5);

            OwnedMembers read = o.Processes.ReadMembers(o.Scope);

            Assert.Null(read.Self);
            Assert.Equal(1, read.Members.Length);
        }

        // [Constraint] The cut lapses while Create acts and no timer is delivered: the result's arrival wakes the
        //   caller, whose elapsed-first check answers an Expired snapshot with no process fact. The slot alone then
        //   takes the unpublished cleanup under its own cut and no token; once joined, nothing stays owed.
        [Fact]
        public void Launch_AnswersExpired_WhenCreateReturnsAfterTheCut_WithTimerCallbacksHeld()
        {
            var o = new ControlledOwnedProcesses();
            PinnedProcess created = o.Host.NewProcess();
            o.Host.OnCreate = (spec, cut, token) =>
            {
                o.Lapse();
                return ScriptedProcessHost.Created(created);
            };
            MonotonicCut requested = o.Cut();

            LaunchResult late = o.Processes.Launch(o.Launch(requested), CancellationToken.None);

            Assert.Equal(LaunchStatus.Expired, late.Status);
            Assert.Null(late.Process);
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            ScriptedProcessHost.Call cleanup = o.Host.Calls.Single(call => call.Name == "Terminate");
            Assert.Equal(created.Pid, cleanup.Pid);
            Assert.NotEqual(requested, cleanup.Cut);
            Assert.False(cleanup.Token.CanBeCanceled);
            Assert.NotEqual(o.Processes.LastCaller, cleanup.Thread);
            Assert.Same(created, o.Host.Released.Single());
            Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
        }

        [Fact]
        public void Launch_AnswersCancelled_WhenTheCallerCancelsDuringCreate()
        {
            var o = new ControlledOwnedProcesses();
            using (var withdrawal = new CancellationTokenSource())
            {
                PinnedProcess created = o.Host.NewProcess();
                o.Host.OnCreate = (spec, cut, token) =>
                {
                    withdrawal.Cancel();
                    return ScriptedProcessHost.Created(created);
                };

                LaunchResult withdrawn = o.Processes.Launch(o.Launch(o.Cut()), withdrawal.Token);

                Assert.Equal(LaunchStatus.Cancelled, withdrawn.Status);
                Assert.Null(withdrawn.Process);
                Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
                Assert.Same(created, o.Host.Released.Single());
                Assert.Equal(1, o.Host.Count("Terminate", created.Pid));
                Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
                Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
            }
        }

        // [Constraint] The slot's cleanup of a late creation observes no exit: the process stays retained in its
        //   reserved entry, listed by the scope's Retire as owed with its exact reference, and the cleanup that Retire
        //   requested settles it once its exit is observed. Only the slot's unpublished cleanup kills through
        //   Terminate; the scope cleanup requests stops (RequestKill) and awaits exits (AwaitExit).
        [Fact]
        public void Launch_RetainsTheUnpublishedProcess_WhenCleanupObservesNoExit_ThenRetireSettlesItOnce()
        {
            var o = new ControlledOwnedProcesses();
            PinnedProcess created = o.Host.NewProcess();
            o.Host.OnCreate = (spec, cut, token) =>
            {
                o.Lapse();
                return ScriptedProcessHost.Created(created);
            };
            o.Host.OnTerminate = (process, cut, token) => ScriptedProcessHost.StillRunning();

            LaunchResult late = o.Processes.Launch(o.Launch(o.Cut()), CancellationToken.None);

            Assert.Equal(LaunchStatus.Expired, late.Status);
            Assert.Null(late.Process);
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Empty(o.Host.Released);
            Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
            RetireOwnedResult owed = o.Retire();
            Assert.Equal(RetireOwnedStatus.Owed, owed.Status);
            Assert.True(ControlledOwnedProcesses.Same(ControlledOwnedProcesses.Reference(created, o.Scope), owed.StillOwned.Single()));
            o.Host.OnTerminate = null;
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
            Assert.Same(created, o.Host.Released.Single());
            Assert.Equal(1, o.Host.Count("Terminate", created.Pid));
            Assert.True(o.Host.Count("AwaitExit", created.Pid) >= 2, "the scope cleanup did not await the retained process in each retirement attempt");
        }

        [Fact]
        public void Retire_ClosesHeldHandleOnce_WhenExitObserved()
        {
            var o = new ControlledOwnedProcesses();
            LaunchResult launched = o.LaunchNow();

            RetireOwnedResult retired = o.Retire();
            RetireOwnedResult again = o.Retire();

            Assert.Equal(RetireOwnedStatus.Retired, retired.Status);
            Assert.Empty(retired.StillOwned);
            Assert.Equal(RetireOwnedStatus.Retired, again.Status);
            Assert.Equal(launched.Process.Pid, o.Host.Released.Single().Pid);
            Assert.Equal(1, o.Host.Count("RequestKill"));
            Assert.Equal(0, o.Host.Count("Terminate"));
            Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
        }

        [Fact]
        public void Retire_KeepsAnUnexitedMemberOwed_AndNeverReleasesIt()
        {
            var o = new ControlledOwnedProcesses();
            LaunchResult launched = o.LaunchNow();
            o.Host.OnTerminate = (process, cut, token) => ScriptedProcessHost.StillRunning();

            RetireOwnedResult retired = o.Retire();

            Assert.Equal(RetireOwnedStatus.Owed, retired.Status);
            Assert.True(ControlledOwnedProcesses.Same(launched.Process, retired.StillOwned.Single()));
            Assert.Empty(o.Host.Released);
            Assert.True(ControlledOwnedProcesses.Same(launched.Process, o.Processes.ReadMembers(o.Scope).Members.Single()));
        }

        [Fact]
        public void Launch_RefusesAClosedScope_BeforeCreate()
        {
            var o = new ControlledOwnedProcesses();
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);

            LaunchResult refused = o.LaunchNow();

            Assert.Equal(LaunchStatus.Refused, refused.Status);
            Assert.Equal(OwnedRefusal.RetiredScope, refused.Refusal);
            Assert.Null(refused.Process);
            Assert.Equal(0, o.Host.Count("Create"));
        }

        [Fact]
        public void Register_ReleasesALatePin_WithoutTerminatingIt()
        {
            var o = new ControlledOwnedProcesses();
            o.Host.OnPin = (pid, cut, token) =>
            {
                o.Lapse();
                return ScriptedProcessHost.Pinned(ScriptedProcessHost.Process(pid));
            };

            RegisterResult late = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);

            Assert.Equal(RegisterStatus.Expired, late.Status);
            Assert.Null(late.Process);
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(1, o.Host.Count("Release", 77));
            Assert.Equal(0, o.Host.Count("Terminate"));
            Assert.Equal(0, o.Host.Count("ObserveExit"));
            Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
        }

        // [Constraint] The recorded identity's pid is held by a process with another start time: AlreadyExited, and
        //   that process is only released, never observed, killed or admitted.
        [Fact]
        public void Register_AnotherStartTimeAtThePid_AnswersAlreadyExited_ReleasingThatProcessUntouched()
        {
            var o = new ControlledOwnedProcesses();

            RegisterResult replaced = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf.AddTicks(1), o.Cut()), CancellationToken.None);

            Assert.Equal(RegisterStatus.AlreadyExited, replaced.Status);
            Assert.Equal(OwnedRefusal.None, replaced.Refusal);
            Assert.Null(replaced.Process);
            Assert.Equal(1, o.Host.Count("Release", 77));
            Assert.Equal(0, o.Host.Count("Terminate"));
            Assert.Equal(0, o.Host.Count("RequestKill"));
            Assert.Equal(0, o.Host.Count("ObserveExit"));
            Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
        }

        // [Constraint] Only Absent becomes AlreadyExited among the answers without a capability; a denied open (5), a
        //   refusal of unknown cause (0) and a pin without a start time stay Unavailable. Nothing is admitted, killed
        //   or observed, and only the one capability issued is released.
        [Fact]
        public void Register_AnAbsentPid_AnswersAlreadyExited_WhileADeniedOrUnreadPinStaysUnavailable()
        {
            var o = new ControlledOwnedProcesses();
            var answers = new Queue<NativePin>(new[]
            {
                ScriptedProcessHost.Unpinned(NativePinStatus.Absent, 87),
                ScriptedProcessHost.Unpinned(NativePinStatus.Unavailable, 5),
                ScriptedProcessHost.Unpinned(NativePinStatus.Unavailable, 0),
                ScriptedProcessHost.Pinned(new PinnedProcess(77, null, ScriptedProcessHost.Process(77).Handle)),
            });
            o.Host.OnPin = (pid, cut, token) => answers.Dequeue();

            RegisterResult absent = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);
            RegisterResult denied = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);
            RegisterResult unknown = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);
            RegisterResult unread = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);

            Assert.Equal(RegisterStatus.AlreadyExited, absent.Status);
            Assert.Equal(RegisterStatus.Unavailable, denied.Status);
            Assert.Equal(RegisterStatus.Unavailable, unknown.Status);
            Assert.Equal(RegisterStatus.Unavailable, unread.Status);
            Assert.True(new[] { absent, denied, unknown, unread }.All(answer => answer.Process == null && answer.Refusal == OwnedRefusal.None));
            Assert.Equal(1, o.Host.Count("Release", 77));
            Assert.Equal(0, o.Host.Count("Terminate"));
            Assert.Equal(0, o.Host.Count("ObserveExit"));
            Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
        }

        // [Constraint] Elapsed first: an absence delivered after the cut lapsed during Pin, or another start time found
        //   while the cut lapses during that process's release, answers Expired, never AlreadyExited.
        [Fact]
        public void Register_AbsenceOrAnotherStartTimeFoundAsTheCutLapses_AnswersExpired()
        {
            var absent = new ControlledOwnedProcesses();
            absent.Host.OnPin = (pid, cut, token) =>
            {
                absent.Lapse();
                return ScriptedProcessHost.Unpinned(NativePinStatus.Absent, 87);
            };
            var replaced = new ControlledOwnedProcesses();
            replaced.Host.OnRelease = process => replaced.Lapse();

            RegisterResult lateAbsence = absent.Processes.Register(absent.Register(77, ScriptedProcessHost.StartOf, absent.Cut()), CancellationToken.None);
            RegisterResult lateReplacement = replaced.Processes.Register(replaced.Register(77, ScriptedProcessHost.StartOf.AddTicks(1), replaced.Cut()), CancellationToken.None);

            Assert.Equal(RegisterStatus.Expired, lateAbsence.Status);
            Assert.Equal(RegisterStatus.Expired, lateReplacement.Status);
            Assert.Equal(1, replaced.Host.Count("Release", 77));
            Assert.Equal(0, replaced.Host.Count("Terminate"));
            Assert.Equal(AcquisitionRetirementStatus.Retired, absent.Quiesce());
        }

        // [Constraint] An expected start time before the FILETIME epoch (the default value included) is no established
        //   identity: Refused Invalid before any Pin, so its absence can never become AlreadyExited.
        [Fact]
        public void Register_AnUnestablishedExpectedStartTime_IsRefusedInvalid_BeforeAnyPin()
        {
            var o = new ControlledOwnedProcesses();

            RegisterResult unestablished = o.Processes.Register(o.Register(77, default(DateTimeOffset), o.Cut()), CancellationToken.None);
            RegisterResult early = o.Processes.Register(o.Register(77, new DateTimeOffset(1600, 12, 31, 0, 0, 0, TimeSpan.Zero), o.Cut()), CancellationToken.None);

            Assert.Equal(RegisterStatus.Refused, unestablished.Status);
            Assert.Equal(OwnedRefusal.Invalid, unestablished.Refusal);
            Assert.Equal(RegisterStatus.Refused, early.Status);
            Assert.Equal(OwnedRefusal.Invalid, early.Refusal);
            Assert.Equal(0, o.Host.Count("Pin"));
        }

        // [Constraint] A pid not above zero is Refused Invalid before any Pin, also with an established start time.
        //   The port is scripted to answer Absent, as the real open of pid 0 does (ERROR_INVALID_PARAMETER), so a
        //   missing refusal would surface as AlreadyExited.
        [Fact]
        public void Register_APidNotAboveZero_IsRefusedInvalid_BeforeAnyPin()
        {
            var o = new ControlledOwnedProcesses();
            o.Host.OnPin = (pid, cut, token) => ScriptedProcessHost.Unpinned(NativePinStatus.Absent, 87);

            RegisterResult zero = o.Processes.Register(o.Register(0, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);
            RegisterResult negative = o.Processes.Register(o.Register(-1, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);

            Assert.Equal(RegisterStatus.Refused, zero.Status);
            Assert.Equal(OwnedRefusal.Invalid, zero.Refusal);
            Assert.Equal(RegisterStatus.Refused, negative.Status);
            Assert.Equal(OwnedRefusal.Invalid, negative.Refusal);
            Assert.Equal(0, o.Host.Count("Pin"));
        }

        [Fact]
        public void Register_AdmitsTheExactProcess_IntoItsScopeOnly()
        {
            var o = new ControlledOwnedProcesses();
            MonotonicCut requested = o.Cut();
            using (var token = new CancellationTokenSource())
            {
                RegisterResult registered = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, requested), token.Token);

                Assert.Equal(RegisterStatus.Registered, registered.Status);
                Assert.Equal(77, registered.Process.Pid);
                Assert.Equal(ScriptedProcessHost.StartOf, registered.Process.StartTime);
                Assert.Same(o.Scope, registered.Process.Scope);
                ScriptedProcessHost.Call observed = o.Host.Calls.Single(call => call.Name == "ObserveExit");
                Assert.Equal(requested, observed.Cut);
                Assert.Equal(token.Token, observed.Token);
            }
            Assert.Equal(1, o.Processes.ReadMembers(o.Scope).Members.Length);
            Assert.Empty(o.Processes.ReadMembers(new OwnedScope("exec-1", OwnedScopeKind.SharedWorker)).Members);
            Assert.Empty(o.Processes.ReadMembers(new OwnedScope("exec-2", OwnedScopeKind.Execution)).Members);
            Assert.Empty(o.Host.Released);
        }

        // [Constraint] Kill through the member's own retained capability; Intervene returns the claim unreleased, so
        //   the member stays listed until a retirement or passive release settles it.
        [Fact]
        public void Intervene_KillsTheExactMemberThroughItsRetainedHandle_AndKeepsItsPin()
        {
            var o = new ControlledOwnedProcesses();
            PinnedProcess created = o.Host.NewProcess();
            o.Host.OnCreate = (spec, cut, token) => ScriptedProcessHost.Created(created);
            PinnedProcess killed = null;
            o.Host.OnTerminate = (process, cut, token) =>
            {
                killed = process;
                return ScriptedProcessHost.Exited();
            };
            LaunchResult launched = o.LaunchNow();

            InterveneResult observed = o.Processes.Intervene(new InterveneRequest(launched.Process, InterventionKind.Kill, o.Cut()), CancellationToken.None);

            Assert.Equal(InterventionStatus.Observed, observed.Status);
            Assert.Equal(Disposition.Observed, observed.ExitObserved.UtcDisposition);
            Assert.Equal(ScriptedProcessHost.StartOf, observed.ExitObserved.UtcBefore);
            Assert.Same(created, killed);
            Assert.Empty(o.Host.Released);
            Assert.Equal(1, o.Processes.ReadMembers(o.Scope).Members.Length);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
            Assert.Same(created, o.Host.Released.Single());
        }

        // [Constraint] Each refusal has its exactly sufficient twin in the same case: Kill of the same member, and the
        //   exact reference, are observed after the refusals touched nothing.
        [Fact]
        public void Intervene_RefusesStopAsUnsupported_AndAForeignOrMalformedRequest_BeforeAnyNativeCall()
        {
            var o = new ControlledOwnedProcesses();
            LaunchResult launched = o.LaunchNow();
            var foreign = new ProcessRef(launched.Process.Pid, launched.Process.StartTime.AddTicks(1), o.Scope);

            InterveneResult stop = o.Processes.Intervene(new InterveneRequest(launched.Process, InterventionKind.Stop, o.Cut()), CancellationToken.None);
            InterveneResult other = o.Processes.Intervene(new InterveneRequest(foreign, InterventionKind.Kill, o.Cut()), CancellationToken.None);
            InterveneResult malformed = o.Processes.Intervene(null, CancellationToken.None);

            Assert.Equal(InterventionStatus.Refused, stop.Status);
            Assert.Equal(OwnedRefusal.Unsupported, stop.Refusal);
            Assert.Equal(InterventionStatus.Refused, other.Status);
            Assert.Equal(OwnedRefusal.Foreign, other.Refusal);
            Assert.Equal(InterventionStatus.Refused, malformed.Status);
            Assert.Equal(OwnedRefusal.Invalid, malformed.Refusal);
            Assert.Equal(0, o.Host.Count("Terminate"));
            Assert.Equal(InterventionStatus.Observed, o.Processes.Intervene(new InterveneRequest(launched.Process, InterventionKind.Kill, o.Cut()), CancellationToken.None).Status);
        }

        // [Constraint] The answer follows the last Terminate, elapsed first: a lapse or withdrawal inside that call
        //   wins over its Exited. None of these answers releases the pin.
        [Fact]
        public void Intervene_ReportsFailedOrUnknown_DecidesElapsedFirstAfterTheKill_AndNeverReleases()
        {
            var o = new ControlledOwnedProcesses();
            LaunchResult launched = o.LaunchNow();
            Func<InterveneResult> intervene = () => o.Processes.Intervene(new InterveneRequest(launched.Process, InterventionKind.Kill, o.Cut()), CancellationToken.None);

            o.Host.OnTerminate = (process, cut, token) => ScriptedProcessHost.Outcome(NativeExitStatus.Failed);
            Assert.Equal(InterventionStatus.Failed, intervene().Status);
            o.Host.OnTerminate = (process, cut, token) => ScriptedProcessHost.StillRunning();
            Assert.Equal(InterventionStatus.Unknown, intervene().Status);
            o.Host.OnTerminate = (process, cut, token) =>
            {
                o.Lapse();
                return ScriptedProcessHost.Exited();
            };
            InterveneResult lapsed = intervene();
            Assert.Equal(InterventionStatus.Expired, lapsed.Status);
            Assert.Equal(Disposition.Unavailable, lapsed.ExitObserved.UtcDisposition);
            using (var withdrawal = new CancellationTokenSource())
            {
                o.Host.OnTerminate = (process, cut, token) =>
                {
                    withdrawal.Cancel();
                    return ScriptedProcessHost.Exited();
                };
                Assert.Equal(InterventionStatus.Cancelled, o.Processes.Intervene(new InterveneRequest(launched.Process, InterventionKind.Kill, o.Cut()), withdrawal.Token).Status);
            }
            Assert.Empty(o.Host.Released);
            Assert.Equal(1, o.Processes.ReadMembers(o.Scope).Members.Length);
        }

        // [Constraint] Each malformed or unsupported request is refused before Create, and its minimally corrected
        //   twin launches: distinct names, no '=', a value present, a full image path, Disabled stdio.
        [Fact]
        public void Launch_RefusesMalformedOrUnsupportedRequests_BeforeCreate_WhileEachCorrectedTwinLaunches()
        {
            var o = new ControlledOwnedProcesses();
            ImmutableArray<string> none = ImmutableArray<string>.Empty;
            ImmutableArray<EnvironmentEntry> empty = ImmutableArray<EnvironmentEntry>.Empty;
            Func<string, ImmutableArray<string>, ImmutableArray<EnvironmentEntry>, StdioInheritance, LaunchResult> launch = (path, arguments, environment, stdio) => o.Processes.Launch(new LaunchRequest(o.Scope, path, arguments, environment, stdio, ProcessContainment.None, o.Cut()), CancellationToken.None);
            string image = ControlledOwnedProcesses.Image;

            AssertRefused(OwnedRefusal.Invalid, launch(image, default(ImmutableArray<string>), empty, StdioInheritance.Disabled));
            AssertRefused(OwnedRefusal.Invalid, launch(image, ImmutableArray.Create((string)null), empty, StdioInheritance.Disabled));
            AssertRefused(OwnedRefusal.Invalid, launch(image, none, default(ImmutableArray<EnvironmentEntry>), StdioInheritance.Disabled));
            AssertRefused(OwnedRefusal.Invalid, launch(image, none, ImmutableArray.Create(new EnvironmentEntry("A", "1"), new EnvironmentEntry("a", "2")), StdioInheritance.Disabled));
            AssertRefused(OwnedRefusal.Invalid, launch(image, none, ImmutableArray.Create(new EnvironmentEntry("A=B", "1")), StdioInheritance.Disabled));
            AssertRefused(OwnedRefusal.Invalid, launch(image, none, ImmutableArray.Create(new EnvironmentEntry("A", null)), StdioInheritance.Disabled));
            AssertRefused(OwnedRefusal.InvalidImage, launch("worker.exe", none, empty, StdioInheritance.Disabled));
            AssertRefused(OwnedRefusal.InvalidImage, launch("C:worker.exe", none, empty, StdioInheritance.Disabled));
            AssertRefused(OwnedRefusal.Unsupported, launch(image, none, empty, StdioInheritance.OwnedPipes));
            Assert.Equal(0, o.Host.Count("Create"));

            Assert.Equal(LaunchStatus.Launched, launch(image, ImmutableArray.Create("one", ""), empty, StdioInheritance.Disabled).Status);
            Assert.Equal(LaunchStatus.Launched, launch(image, none, ImmutableArray.Create(new EnvironmentEntry("A", "1"), new EnvironmentEntry("B", "")), StdioInheritance.Disabled).Status);
            Assert.Equal(LaunchStatus.Launched, launch("\\\\server\\share\\worker.exe", none, empty, StdioInheritance.Disabled).Status);
            Assert.Equal(3, o.Host.Count("Create"));
        }

        // [Constraint] A creation that failed with error 5 is answered Failed with 5 inside the cut; when the cut
        //   lapses inside that Create the answer is Expired and carries 0, for an owned and an independent launch
        //   alike.
        [Fact]
        public void Launch_AndLaunchIndependent_CarryTheCreationErrorOnlyWhenTheAnswerIsFailed()
        {
            var o = new ControlledOwnedProcesses();
            BoundedOwnedProcesses independent = new ComposedOwnedProcesses(o.Host, o.Clock, ControlledOwnedProcesses.Image).Processes;
            bool lapse = false;
            o.Host.OnCreate = (spec, cut, token) =>
            {
                if (lapse) o.Lapse();
                return new NativeLaunchOutcome(NativeLaunchStatus.Failed, null, 5);
            };
            Func<IndependentLaunchResult> launchIndependent = () => independent.LaunchIndependent(new IndependentLaunchRequest(ImmutableArray<string>.Empty, o.Cut()), CancellationToken.None);

            LaunchResult failed = o.LaunchNow();
            IndependentLaunchResult independentFailed = launchIndependent();
            lapse = true;
            LaunchResult expired = o.LaunchNow();
            IndependentLaunchResult independentExpired = launchIndependent();

            Assert.Equal(LaunchStatus.Failed, failed.Status);
            Assert.Equal(5, failed.Win32Error);
            Assert.Equal(IndependentLaunchDisposition.Failed, independentFailed.Disposition);
            Assert.Equal(5, independentFailed.Win32Error);
            Assert.Equal(LaunchStatus.Expired, expired.Status);
            Assert.Equal(0, expired.Win32Error);
            Assert.Equal(IndependentLaunchDisposition.Expired, independentExpired.Disposition);
            Assert.Equal(0, independentExpired.Win32Error);
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
        }

        private static void AssertRefused(OwnedRefusal refusal, LaunchResult result)
        {
            Assert.Equal(LaunchStatus.Refused, result.Status);
            Assert.Equal(refusal, result.Refusal);
            Assert.Null(result.Process);
        }
    }
}
