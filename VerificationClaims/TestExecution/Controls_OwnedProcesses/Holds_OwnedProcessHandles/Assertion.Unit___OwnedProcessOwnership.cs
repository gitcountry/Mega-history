// ◆ Ownership races and final answers of OwnedProcesses and its registry over the own-unit IProcessHost substitute:
//   reservations, retained unpublished processes, exclusive native-use claims and elapsed-first answers.
using System;
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    // [Constraint] A script runs inside the port call, so a Retire, ReleaseExited or Intervene it makes is exactly
    //   concurrent with that native call. Retirements and releases made by the cases use fresh live cuts.
    public sealed class OwnedProcessOwnershipUnitTest
    {
        // [Constraint] The slot's cleanup of a late creation throws: the caller already has its Expired snapshot, the
        //   process stays retained and governed by its scope, and the slot keeps serving the box.
        [Fact]
        public void Launch_CleanupExceptionKeepsTheCreatedProcessGoverned_AndRetirementCanRetry()
        {
            var o = new ControlledOwnedProcesses();
            PinnedProcess created = o.Host.NewProcess();
            o.Host.OnCreate = (spec, cut, token) =>
            {
                o.Lapse();
                return ScriptedProcessHost.Created(created);
            };
            o.Host.OnTerminate = (process, cut, token) => { throw new InvalidOperationException("cleanup failed"); };

            LaunchResult late = o.LaunchNow();
            o.Host.OnCreate = null;
            LaunchResult next = o.LaunchWhenIdle();

            Assert.Equal(LaunchStatus.Expired, late.Status);
            Assert.Null(late.Process);
            Assert.Equal(LaunchStatus.Launched, next.Status);
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            o.Host.OnTerminate = (process, cut, token) => ScriptedProcessHost.StillRunning();
            RetireOwnedResult owed = o.Retire();
            Assert.Equal(RetireOwnedStatus.Owed, owed.Status);
            Assert.Equal(2, owed.StillOwned.Length);
            Assert.Contains(owed.StillOwned, held => ControlledOwnedProcesses.Same(ControlledOwnedProcesses.Reference(created, o.Scope), held));
            o.Host.OnTerminate = null;
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
            Assert.Equal(1, o.Host.Count("Release", created.Pid));
            Assert.Equal(1, o.Host.Count("Release", next.Process.Pid));
        }

        [Fact]
        public void Register_UnknownSelfOrExitObservationNeverBecomesAdoption_AndRetryCanSucceed()
        {
            var o = new ControlledOwnedProcesses();
            o.Host.OnObserveSelf = () => new NativeSelf(NativeSelfStatus.Unavailable, ScriptedProcessHost.SelfPid, default(DateTimeOffset), 5);
            RegisterResult unknownSelf = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);
            o.Host.OnObserveSelf = null;
            o.Host.OnObserveExit = (process, cut, token) => ScriptedProcessHost.Outcome(NativeExitStatus.Failed);
            RegisterResult unknownExit = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);
            Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
            o.Host.OnObserveExit = null;
            RegisterResult retried = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);

            Assert.Equal(RegisterStatus.Unavailable, unknownSelf.Status);
            Assert.Equal(RegisterStatus.Unavailable, unknownExit.Status);
            Assert.Equal(2, o.Host.Count("Release", 77));
            Assert.Equal(0, o.Host.Count("Terminate"));
            Assert.Equal(RegisterStatus.Registered, retried.Status);
            Assert.Equal(1, o.Processes.ReadMembers(o.Scope).Members.Length);
        }

        [Fact]
        public void Retire_PendingPinIsOwed_UntilTheNeverAdoptedPinIsReleased()
        {
            var o = new ControlledOwnedProcesses();
            RetireOwnedResult duringPin = null, duringRelease = null;
            o.Host.OnPin = (pid, cut, token) =>
            {
                duringPin = o.Retire();
                return ScriptedProcessHost.Pinned(new PinnedProcess(pid, ScriptedProcessHost.StartOf.AddTicks(1), ScriptedProcessHost.Process(pid).Handle));
            };
            o.Host.OnRelease = process => duringRelease = o.Retire();

            RegisterResult replaced = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);

            Assert.Equal(RegisterStatus.AlreadyExited, replaced.Status);
            Assert.Equal(RetireOwnedStatus.Owed, duringPin.Status);
            Assert.Empty(duringPin.StillOwned);
            Assert.Equal(RetireOwnedStatus.Owed, duringRelease.Status);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
            Assert.Equal(0, o.Host.Count("Terminate"));
        }

        // [Constraint] The scope cleanup contains a throwing port: the claims stay held and owed (the caller is
        //   answered Owed with both references, no exception), and a later attempt settles both.
        [Fact]
        public void Retire_PortFailureDoesNotStrandOtherClaims_AndRetrySettlesBoth()
        {
            var o = new ControlledOwnedProcesses();
            LaunchResult first = o.LaunchNow(), second = o.LaunchNow();
            o.Host.OnTerminate = (process, cut, token) => { throw new InvalidOperationException("port failed"); };

            RetireOwnedResult failing = o.Retire();
            Assert.Equal(RetireOwnedStatus.Owed, failing.Status);
            Assert.Equal(2, failing.StillOwned.Length);
            Assert.Empty(o.Host.Released);

            o.Host.OnTerminate = null;
            RetireOwnedResult retried = o.Retire();
            Assert.Equal(RetireOwnedStatus.Retired, retried.Status);
            Assert.Equal(1, o.Host.Count("Release", first.Process.Pid));
            Assert.Equal(1, o.Host.Count("Release", second.Process.Pid));
        }

        [Fact]
        public void Launch_ExpiredBeforeEntryDoesNoNativeWork_AndClosedScopeIsNotRepinned()
        {
            var o = new ControlledOwnedProcesses();
            MonotonicCut cut = o.Cut();
            o.Lapse();

            LaunchResult expired = o.Processes.Launch(o.Launch(cut), CancellationToken.None);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
            RegisterResult closed = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);

            Assert.Equal(LaunchStatus.Expired, expired.Status);
            Assert.Equal(RegisterStatus.Refused, closed.Status);
            Assert.Equal(OwnedRefusal.RetiredScope, closed.Refusal);
            Assert.Equal(0, o.Host.Count("Create"));
            Assert.Equal(0, o.Host.Count("Pin"));
        }

        [Fact]
        public void Register_RefusesSelf_WithoutMembershipOrTermination_AndOrdinaryAdoptionStillWorks()
        {
            var o = new ControlledOwnedProcesses();
            o.Host.OnPin = (pid, cut, token) => ScriptedProcessHost.Pinned(new PinnedProcess(pid, pid == ScriptedProcessHost.SelfPid ? ScriptedProcessHost.SelfStart : ScriptedProcessHost.StartOf, ScriptedProcessHost.Process(pid).Handle));

            RegisterResult self = o.Processes.Register(o.Register(ScriptedProcessHost.SelfPid, ScriptedProcessHost.SelfStart, o.Cut()), CancellationToken.None);
            RegisterResult ordinary = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);

            Assert.Equal(RegisterStatus.Refused, self.Status);
            Assert.Equal(OwnedRefusal.Invalid, self.Refusal);
            Assert.Equal(1, o.Host.Count("Release", ScriptedProcessHost.SelfPid));
            Assert.Equal(0, o.Host.Count("Terminate"));
            Assert.Equal(0, o.Host.Count("ObserveExit", ScriptedProcessHost.SelfPid));
            Assert.Equal(RegisterStatus.Registered, ordinary.Status);
            Assert.Equal(77, o.Processes.ReadMembers(o.Scope).Members.Single().Pid);
        }

        [Fact]
        public void Retire_IsOwedWhileCreateOwnsAnUnpublishedProcess_ThenSettlesTheRetainedProcess()
        {
            var o = new ControlledOwnedProcesses();
            PinnedProcess created = o.Host.NewProcess();
            RetireOwnedResult duringCreate = null;
            o.Host.OnCreate = (spec, cut, token) =>
            {
                duringCreate = o.Retire();
                return ScriptedProcessHost.Created(created);
            };
            o.Host.OnTerminate = (process, cut, token) => ScriptedProcessHost.StillRunning();

            LaunchResult refused = o.LaunchNow();

            Assert.Equal(RetireOwnedStatus.Owed, duringCreate.Status);
            Assert.Empty(duringCreate.StillOwned);
            Assert.Equal(LaunchStatus.Refused, refused.Status);
            Assert.Equal(OwnedRefusal.RetiredScope, refused.Refusal);
            Assert.True(ControlledOwnedProcesses.Same(ControlledOwnedProcesses.Reference(created, o.Scope), refused.Process));
            Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
            o.Host.OnTerminate = null;
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
            Assert.Same(created, o.Host.Released.Single());
        }

        [Fact]
        public void Retire_GrantsOneNativeUse_AndDoesNotReleaseDuringThatUse()
        {
            var o = new ControlledOwnedProcesses();
            LaunchResult launched = o.LaunchNow();
            ExitPinRelease passive = ExitPinRelease.Released;
            InterventionStatus intervened = InterventionStatus.Observed;
            int releasedDuringUse = -1;
            bool nested = false;
            o.Host.OnTerminate = (process, cut, token) =>
            {
                if (nested) return ScriptedProcessHost.Exited();
                nested = true;
                passive = o.Processes.ReleaseExited(launched.Process, o.Cut(), CancellationToken.None);
                intervened = o.Processes.Intervene(new InterveneRequest(launched.Process, InterventionKind.Kill, o.Cut()), CancellationToken.None).Status;
                releasedDuringUse = o.Host.Released.Count;
                return ScriptedProcessHost.Exited();
            };

            RetireOwnedResult retired = o.Retire();

            Assert.Equal(ExitPinRelease.Owed, passive);
            Assert.Equal(InterventionStatus.Unknown, intervened);
            Assert.Equal(0, releasedDuringUse);
            Assert.Equal(1, o.Host.Count("AwaitExit"));
            Assert.Equal(0, o.Host.Count("Terminate"));
            Assert.Equal(0, o.Host.Count("ObserveExit"));
            Assert.Equal(RetireOwnedStatus.Retired, retired.Status);
            Assert.Equal(launched.Process.Pid, o.Host.Released.Single().Pid);
        }

        // [Constraint] Created but unidentified: the native answer carries the exact capability without a start time.
        //   These cases check logical ownership over controlled native answers; no Windows identity-read failure is
        //   claimed here.
        [Fact]
        public void Launch_CreatedWithoutIdentity_PublishesNoReference_AndObservedCleanupLeavesNothingOwed()
        {
            var o = new ControlledOwnedProcesses();
            PinnedProcess unidentified = o.Host.NewUnidentified();
            o.Host.OnCreate = (spec, cut, token) => ScriptedProcessHost.Created(unidentified);

            LaunchResult unknown = o.LaunchNow();

            Assert.Equal(LaunchStatus.Unknown, unknown.Status);
            Assert.Null(unknown.Process);
            Assert.Same(unidentified, o.Host.Released.Single());
            Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
        }

        [Fact]
        public void Launch_CreatedWithoutIdentity_StaysRetainedWhenCleanupThrows_AndRetireIsOwedWithNoFalseReference()
        {
            var o = new ControlledOwnedProcesses();
            PinnedProcess unidentified = o.Host.NewUnidentified();
            o.Host.OnCreate = (spec, cut, token) => ScriptedProcessHost.Created(unidentified);
            o.Host.OnTerminate = (process, cut, token) => { throw new InvalidOperationException("cleanup failed"); };

            Assert.Throws<InvalidOperationException>(() => o.LaunchNow());

            o.Host.OnTerminate = (process, cut, token) => ScriptedProcessHost.StillRunning();
            RetireOwnedResult owed = o.Retire();
            Assert.Equal(RetireOwnedStatus.Owed, owed.Status);
            Assert.Empty(owed.StillOwned);
            o.Host.OnTerminate = null;
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
            Assert.Same(unidentified, o.Host.Released.Single());
        }

        // [Constraint] Both end while Create acts: the snapshot is Expired, elapsed first, and the slot keeps the
        //   cleanup duty of the unidentified process.
        [Fact]
        public void Launch_CreatedWithoutIdentity_AfterTheCutAndCancellation_IsExpired_AndKeepsItsCleanupDuty()
        {
            var o = new ControlledOwnedProcesses();
            using (var withdrawal = new CancellationTokenSource())
            {
                PinnedProcess unidentified = o.Host.NewUnidentified();
                o.Host.OnCreate = (spec, cut, token) =>
                {
                    o.Lapse();
                    withdrawal.Cancel();
                    return ScriptedProcessHost.Created(unidentified);
                };
                o.Host.OnTerminate = (process, cut, token) => ScriptedProcessHost.StillRunning();
                MonotonicCut requested = o.Cut();

                LaunchResult expired = o.Processes.Launch(o.Launch(requested), withdrawal.Token);

                Assert.Equal(LaunchStatus.Expired, expired.Status);
                Assert.Null(expired.Process);
                Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
                ScriptedProcessHost.Call cleanup = o.Host.Calls.Single(call => call.Name == "Terminate");
                Assert.NotEqual(requested, cleanup.Cut);
                Assert.False(cleanup.Token.CanBeCanceled);
                Assert.Empty(o.Host.Released);
                Assert.Equal(RetireOwnedStatus.Owed, o.Retire().Status);
                o.Host.OnTerminate = null;
                Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
            }
        }

        [Fact]
        public void Retire_RacingAnUnidentifiedCreation_StaysOwed_AndTheLateResultIsNeitherAdmittedNorReferenced()
        {
            var o = new ControlledOwnedProcesses();
            PinnedProcess unidentified = o.Host.NewUnidentified();
            RetireOwnedResult racing = null;
            o.Host.OnCreate = (spec, cut, token) =>
            {
                racing = o.Retire();
                return ScriptedProcessHost.Created(unidentified);
            };

            LaunchResult late = o.LaunchNow();

            Assert.Equal(RetireOwnedStatus.Owed, racing.Status);
            Assert.Empty(racing.StillOwned);
            Assert.Equal(LaunchStatus.Unknown, late.Status);
            Assert.Null(late.Process);
            Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
            Assert.Same(unidentified, o.Host.Released.Single());
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
        }

        // [Constraint] Final answers: the cut lapses or the caller withdraws while this call's own cleanup completes.
        //   The answer is decided after that cleanup, elapsed first; creation, the retained resource and its release
        //   are unchanged.
        [Fact]
        public void Launch_UnidentifiedCreation_CutLapsesDuringCleanup_AnswersExpired_AndReleasesOnce()
        {
            var o = new ControlledOwnedProcesses();
            PinnedProcess unidentified = o.Host.NewUnidentified();
            o.Host.OnCreate = (spec, cut, token) => ScriptedProcessHost.Created(unidentified);
            o.Host.OnTerminate = (process, cut, token) =>
            {
                o.Lapse();
                return ScriptedProcessHost.Exited();
            };

            LaunchResult expired = o.LaunchNow();

            Assert.Equal(LaunchStatus.Expired, expired.Status);
            Assert.Null(expired.Process);
            Assert.Same(unidentified, o.Host.Released.Single());
        }

        [Fact]
        public void Launch_UnidentifiedCreation_CancelledDuringCleanup_AnswersCancelled_AndKeepsTheRetainedResource()
        {
            var o = new ControlledOwnedProcesses();
            using (var withdrawal = new CancellationTokenSource())
            {
                PinnedProcess unidentified = o.Host.NewUnidentified();
                o.Host.OnCreate = (spec, cut, token) => ScriptedProcessHost.Created(unidentified);
                o.Host.OnTerminate = (process, cut, token) =>
                {
                    withdrawal.Cancel();
                    return ScriptedProcessHost.StillRunning();
                };

                LaunchResult cancelled = o.Processes.Launch(o.Launch(o.Cut()), withdrawal.Token);

                Assert.Equal(LaunchStatus.Cancelled, cancelled.Status);
                Assert.Null(cancelled.Process);
                Assert.Empty(o.Host.Released);
                RetireOwnedResult owed = o.Retire();
                Assert.Equal(RetireOwnedStatus.Owed, owed.Status);
                Assert.Empty(owed.StillOwned);
            }
        }

        [Fact]
        public void Launch_UnidentifiedCreation_CutAndCancellationBothEndDuringRelease_AnswersExpiredFirst()
        {
            var o = new ControlledOwnedProcesses();
            using (var withdrawal = new CancellationTokenSource())
            {
                PinnedProcess unidentified = o.Host.NewUnidentified();
                o.Host.OnCreate = (spec, cut, token) => ScriptedProcessHost.Created(unidentified);
                o.Host.OnRelease = process =>
                {
                    o.Lapse();
                    withdrawal.Cancel();
                };

                LaunchResult expired = o.Processes.Launch(o.Launch(o.Cut()), withdrawal.Token);

                Assert.Equal(LaunchStatus.Expired, expired.Status);
                Assert.Same(unidentified, o.Host.Released.Single());
            }
        }

        // [Constraint] A delivered known process refused by its scope's closure takes this call's cleanup, and the cut
        //   lapses inside it: Expired, decided after that cleanup, with the retained reference. The follow-up
        //   retirement runs under its own fresh, unexpired cut: no further time advance, so it observes Owed.
        [Fact]
        public void Launch_KnownUnpublishedProcess_CutLapsesDuringCleanup_AnswersExpired_AndStaysRetainedAndListed()
        {
            var o = new ControlledOwnedProcesses();
            PinnedProcess created = o.Host.NewProcess();
            o.Host.OnCreate = (spec, cut, token) =>
            {
                o.Retire();
                return ScriptedProcessHost.Created(created);
            };
            o.Host.OnTerminate = (process, cut, token) =>
            {
                o.Lapse();
                return ScriptedProcessHost.StillRunning();
            };

            LaunchResult expired = o.Processes.Launch(o.Launch(o.Cut()), CancellationToken.None);

            Assert.Equal(LaunchStatus.Expired, expired.Status);
            Assert.Equal(OwnedRefusal.None, expired.Refusal);
            ProcessRef retained = ControlledOwnedProcesses.Reference(created, o.Scope);
            Assert.True(ControlledOwnedProcesses.Same(retained, expired.Process));
            o.Host.OnTerminate = (process, cut, token) => ScriptedProcessHost.StillRunning();
            RetireOwnedResult owed = o.Retire();
            Assert.Equal(RetireOwnedStatus.Owed, owed.Status);
            Assert.True(ControlledOwnedProcesses.Same(retained, owed.StillOwned.Single()));
            Assert.Empty(o.Host.Released);
        }

        // [Constraint] Final answers for a never-owned pin: the cut lapses or the caller withdraws while that pin is
        //   released after the registration decision. The answer follows the release, elapsed first; the pin is
        //   released once and never terminated or adopted.
        [Fact]
        public void Register_ForeignPin_CutLapsesDuringItsRelease_AnswersExpired_WithoutTerminationOrAdoption()
        {
            var o = new ControlledOwnedProcesses();
            o.Host.OnRelease = process => o.Lapse();

            RegisterResult expired = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf.AddTicks(1), o.Cut()), CancellationToken.None);

            Assert.Equal(RegisterStatus.Expired, expired.Status);
            Assert.Equal(OwnedRefusal.None, expired.Refusal);
            Assert.Equal(1, o.Host.Count("Release", 77));
            Assert.Equal(0, o.Host.Count("Terminate"));
            Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
        }

        [Fact]
        public void Register_AlreadyExitedPin_CancelledDuringItsRelease_AnswersCancelled()
        {
            var o = new ControlledOwnedProcesses();
            using (var withdrawal = new CancellationTokenSource())
            {
                o.Host.OnObserveExit = (process, cut, token) => ScriptedProcessHost.Exited();
                o.Host.OnRelease = process => withdrawal.Cancel();

                RegisterResult cancelled = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), withdrawal.Token);

                Assert.Equal(RegisterStatus.Cancelled, cancelled.Status);
                Assert.Equal(1, o.Host.Count("Release", 77));
                Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
            }
        }

        [Fact]
        public void Register_SelfPin_CutAndCancellationBothEndDuringItsRelease_AnswersExpiredFirst()
        {
            var o = new ControlledOwnedProcesses();
            using (var withdrawal = new CancellationTokenSource())
            {
                o.Host.OnPin = (pid, cut, token) => ScriptedProcessHost.Pinned(new PinnedProcess(pid, ScriptedProcessHost.SelfStart, ScriptedProcessHost.Process(pid).Handle));
                o.Host.OnRelease = process =>
                {
                    o.Lapse();
                    withdrawal.Cancel();
                };

                RegisterResult expired = o.Processes.Register(o.Register(ScriptedProcessHost.SelfPid, ScriptedProcessHost.SelfStart, o.Cut()), withdrawal.Token);

                Assert.Equal(RegisterStatus.Expired, expired.Status);
                Assert.Equal(1, o.Host.Count("Release", ScriptedProcessHost.SelfPid));
                Assert.Equal(0, o.Host.Count("Terminate"));
            }
        }

        // [Constraint] Replaces the old Retire-only oracle that no kill follows the caller's cut (Root's retirement
        //   decision): the caller's cut bounds only its wait. Both stops are requested before any exit is awaited, a
        //   lapse of the caller's cut during the first wait ends only the caller's wait (Expired, both references
        //   still owned and unreleased), and the cleanup goes on: a later Retire finds both released once.
        [Fact]
        public void Retire_LapseDuringTheWait_StillRequestsEveryStop_AndAnswersExpiredWithBothListed()
        {
            var o = new ControlledOwnedProcesses();
            LaunchResult first = o.LaunchNow(), second = o.LaunchNow();
            o.Host.OnAwaitExit = (process, cut, token) =>
            {
                o.Lapse();
                return ScriptedProcessHost.StillRunning();
            };

            RetireOwnedResult expired = o.Processes.Retire(new RetireOwnedRequest(o.Scope, o.Cut()), CancellationToken.None);

            Assert.Equal(RetireOwnedStatus.Expired, expired.Status);
            Assert.Equal(2, expired.StillOwned.Length);
            Assert.Empty(o.Host.Released);
            Assert.Equal(0, o.Host.Count("Terminate"));
            Assert.True(o.Host.Count("RequestKill", first.Process.Pid) >= 1, "no stop was requested for the first member");
            Assert.True(o.Host.Count("RequestKill", second.Process.Pid) >= 1, "no stop was requested for the second member");
            string[] native = o.Host.Calls.Select(call => call.Name).Where(name => name == "RequestKill" || name == "AwaitExit").ToArray();
            Assert.Equal(new[] { "RequestKill", "RequestKill" }, native.Take(2).ToArray());
            o.Host.OnAwaitExit = null;
            Assert.Equal(RetireOwnedStatus.Retired, o.Retire().Status);
            Assert.Equal(1, o.Host.Count("Release", first.Process.Pid));
            Assert.Equal(1, o.Host.Count("Release", second.Process.Pid));
        }
    }
}
