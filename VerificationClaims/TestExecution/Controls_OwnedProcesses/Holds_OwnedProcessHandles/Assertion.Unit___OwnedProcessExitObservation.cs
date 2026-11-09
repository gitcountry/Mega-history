//◆ Scope: Checks registration under the original cut: only StillRunning admits; other answers release the pin.
//◆ Best-known arts: boundary-value tests; explicit ownership accounting.
//◇ Minimal sufficiency: one controlled exit observation; no native-process inference.
using System.Linq;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    public sealed class OwnedProcessExitObservationUnitTest
    {
        [Fact]
        public void Register_ObservesExit_UnderTheCallersOriginalCutAndToken()
        {
            var o = new ControlledOwnedProcesses();
            MonotonicCut requested = o.Cut();
            using (var caller = new CancellationTokenSource())
            {
                o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, requested), caller.Token);

                ScriptedProcessHost.Call pin = o.Host.Calls.Single(call => call.Name == "Pin");
                ScriptedProcessHost.Call observed = o.Host.Calls.Single(call => call.Name == "ObserveExit");
                Assert.Equal(requested, pin.Cut);
                Assert.Equal(requested, observed.Cut);
                Assert.Equal(caller.Token, observed.Token);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a port result derived from the original cut and a healthy live twin.
        //◇   Because:    A port that keeps its contract answers Expired once the cut it was given has lapsed; a live
        //◇               process under an open caller cut is then still admitted.
        [Fact]
        public void Register_AdmitsALiveProcess_WhenTheObservationHonoursItsCut()
        {
            var o = new ControlledOwnedProcesses();
            o.Host.OnObserveExit = (process, cut, token) => cut.Lapsed(o.Clock.GetElapsedTime(cut.EntryTimestamp)) ? ScriptedProcessHost.Outcome(NativeExitStatus.Expired) : ScriptedProcessHost.StillRunning();

            RegisterResult registered = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);

            Assert.Equal(RegisterStatus.Registered, registered.Status);
            Assert.Empty(o.Host.Released);
            Assert.Equal(77, o.Processes.ReadMembers(o.Scope).Members.Single().Pid);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Place lapse both in Pin and in the later ObserveSelf step.
        //◇   Because:    The lapse lands inside Pin, where the handoff answers an Expired snapshot and the slot
        //◇               releases the pin, and inside ObserveSelf, where Register checks the cut again before its
        //◇               observation and releases the delivered pin itself. Neither observes, and each pin is released
        //◇               untouched.
        [Fact]
        public void Register_LapseBeforeObservation_AnswersExpired_WithoutObserving_AndReleasesThePin()
        {
            var o = new ControlledOwnedProcesses();
            o.Host.OnPin = (pid, cut, token) =>
            {
                o.Lapse();
                return ScriptedProcessHost.Pinned(ScriptedProcessHost.Process(pid));
            };
            RegisterResult duringPin = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);
            var other = new ControlledOwnedProcesses();
            other.Host.OnObserveSelf = () =>
            {
                other.Lapse();
                return new NativeSelf(NativeSelfStatus.Observed, ScriptedProcessHost.SelfPid, ScriptedProcessHost.SelfStart, 0);
            };
            RegisterResult duringSelf = other.Processes.Register(other.Register(78, ScriptedProcessHost.StartOf, other.Cut()), CancellationToken.None);

            Assert.Equal(RegisterStatus.Expired, duringPin.Status);
            Assert.Equal(RegisterStatus.Expired, duringSelf.Status);
            Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
            Assert.Equal(0, o.Host.Count("ObserveExit") + other.Host.Count("ObserveExit"));
            Assert.Equal(1, o.Host.Count("Release", 77));
            Assert.Equal(1, other.Host.Count("Release", 78));
            Assert.Equal(0, o.Host.Count("Terminate") + other.Host.Count("Terminate"));
        }

        [Fact]
        public void Register_WithdrawalBeforeObservation_AnswersCancelled_WithoutObserving_AndReleasesThePin()
        {
            var o = new ControlledOwnedProcesses();
            using (var withdrawal = new CancellationTokenSource())
            {
                o.Host.OnPin = (pid, cut, token) =>
                {
                    withdrawal.Cancel();
                    return ScriptedProcessHost.Pinned(ScriptedProcessHost.Process(pid));
                };

                RegisterResult cancelled = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), withdrawal.Token);

                Assert.Equal(RegisterStatus.Cancelled, cancelled.Status);
                Assert.Equal(AcquisitionRetirementStatus.Retired, o.Quiesce());
                Assert.Equal(0, o.Host.Count("ObserveExit"));
                Assert.Equal(1, o.Host.Count("Release", 77));
                Assert.Equal(0, o.Host.Count("Terminate"));
            }
        }

        [Fact]
        public void Register_AnObservationAnsweringExpired_NeverAdmits_AndRetryCanSucceed()
        {
            var o = new ControlledOwnedProcesses();
            o.Host.OnObserveExit = (process, cut, token) => ScriptedProcessHost.Outcome(NativeExitStatus.Expired);

            RegisterResult expired = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);
            o.Host.OnObserveExit = null;
            RegisterResult retried = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);

            Assert.Equal(RegisterStatus.Expired, expired.Status);
            Assert.Equal(1, o.Host.Count("Release", 77));
            Assert.Equal(RegisterStatus.Registered, retried.Status);
            Assert.Equal(1, o.Processes.ReadMembers(o.Scope).Members.Length);
        }

        [Fact]
        public void Register_AnObservationAnsweringCancelledOrFailed_NeverAdmits_AndReleasesWithoutTermination()
        {
            var o = new ControlledOwnedProcesses();
            o.Host.OnObserveExit = (process, cut, token) => ScriptedProcessHost.Outcome(NativeExitStatus.Cancelled);
            RegisterResult cancelled = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);
            o.Host.OnObserveExit = (process, cut, token) => ScriptedProcessHost.Outcome(NativeExitStatus.Failed);
            RegisterResult failed = o.Processes.Register(o.Register(78, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);

            Assert.Equal(RegisterStatus.Cancelled, cancelled.Status);
            Assert.Equal(RegisterStatus.Unavailable, failed.Status);
            Assert.Equal(1, o.Host.Count("Release", 77));
            Assert.Equal(1, o.Host.Count("Release", 78));
            Assert.Equal(0, o.Host.Count("Terminate"));
            Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
        }

        [Fact]
        public void Register_AnObservedExit_AnswersAlreadyExited_AndReleasesTheNeverOwnedPin()
        {
            var o = new ControlledOwnedProcesses();
            o.Host.OnObserveExit = (process, cut, token) => ScriptedProcessHost.Exited();

            RegisterResult exited = o.Processes.Register(o.Register(77, ScriptedProcessHost.StartOf, o.Cut()), CancellationToken.None);

            Assert.Equal(RegisterStatus.AlreadyExited, exited.Status);
            Assert.Null(exited.Process);
            Assert.Equal(1, o.Host.Count("Release", 77));
            Assert.Equal(0, o.Host.Count("Terminate"));
            Assert.Empty(o.Processes.ReadMembers(o.Scope).Members);
        }
    }
}
