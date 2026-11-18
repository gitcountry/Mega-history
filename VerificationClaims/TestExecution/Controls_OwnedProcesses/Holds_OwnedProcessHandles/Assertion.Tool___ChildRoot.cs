//◆ Scope: Calibrates a tree root's disposal against a real running published grandchild and an unreadable one.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles;
using Xunit;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    //◆ Scope:
    //◆   Covers:     Root disposal against the one tree this assembly creates uncontained, whose grandchild no Job
    //◆               reclaims: the root removes the release file that descendant waits for. Also the refusal when a
    //◆               root that expects a grandchild cannot read one, which needs no child process.
    //◆   Excludes:   Any claim about a shipping Mega execution, and any attribution of a historical survivor.
    //◆ Duty:
    //◆   Actor:      This test arrangement
    //◆   Do:         A child this case deliberately keeps alive is ended through the exact handle the case already
    //◆               holds, on every path, and an emergency termination is reported as a cleanup refusal.
    public sealed class ChildRootToolTest : IDisposable
    {
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(15);
        private readonly NativeProcessHost _host = new NativeProcessHost(TimeProvider.System);
        private readonly List<ChildRoot> _roots = new List<ChildRoot>();
        private readonly List<PinnedProcess> _pins = new List<PinnedProcess>();
        private Process _kept;
        private string _keptFolder;
        private string _keptIdentity;

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Put the grandchild's hold in place before the parent is released.
        //◇   Because:    The parent writes the grandchild's release only as it exits, which is after its own release.
        //◇               Holding first therefore makes the child alive at disposal by order, not by winning a race,
        //◇               and the handle opened on its published birth keeps its exit readable afterwards.
        //◆ BoundInference:
        //◆   From:       A refusal naming that exact pid, birth and folder, with the root, the release file and the
        //◆               published identity all still present and the child observed alive.
        //◆   Warrants:   Disposal joined its own descendant's identity before removing anything, and a later disposal
        //◆               can still converge because neither the release nor the identity was taken away.
        //◆   LeavesOpen: Whether a loaded host can strand this child without a hold, which is the reported laptop
        //◆               shape and is not reproduced here.
        [Fact]
        public void Dispose_RefusesNamingItsHeldGrandchild_AndRemovesNothing_WhenThatPublishedChildStillRuns()
        {
            ChildRoot tree = Root("tree-");
            tree.ExpectGrandchild();
            NativeLaunchOutcome uncontained = _host.Create(LaunchedChild.TreeWorkerSpec(tree.Path), Cut(), CancellationToken.None);
            Assert.Equal(NativeLaunchStatus.Created, uncontained.Status);
            PinnedProcess root = Track(uncontained.Process);
            string folder = LaunchedChild.GrandchildOf(tree.Path);
            int grandPid;
            DateTimeOffset grandBirth;
            Assert.True(ChildRoot.ReadPublished(folder, Watchdog, out grandPid, out grandBirth), "the grandchild published nothing");
            Process grandchild = Keep(folder, grandPid, grandBirth);
            ChildRoot.Hold(folder);
            tree.Release();
            Assert.Equal(LaunchedChild.WorkerExitCode, AwaitExit(root).ExitCode);

            InvalidOperationException refused = Assert.Throws<InvalidOperationException>(() => tree.Dispose());

            Assert.Contains(grandPid.ToString(CultureInfo.InvariantCulture), refused.Message);
            Assert.Contains(grandBirth.UtcDateTime.ToString("o", CultureInfo.InvariantCulture), refused.Message);
            Assert.Contains(folder, refused.Message);
            Assert.True(Directory.Exists(tree.Path), "the refusal removed the root");
            Assert.True(File.Exists(Path.Combine(folder, "release")), "the refusal removed the grandchild's release");
            Assert.True(File.Exists(Path.Combine(folder, "pid.txt")), "the refusal removed the grandchild's published identity");
            Assert.False(grandchild.HasExited, "the held grandchild ended before its hold was removed");

            ChildRoot.EndHold(folder);

            Assert.True(grandchild.WaitForExit((int)Watchdog.TotalMilliseconds), _keptIdentity + " did not end after its hold was removed");
            Assert.Equal(LaunchedChild.WorkerExitCode, grandchild.ExitCode);
            tree.Dispose();
            Assert.False(Directory.Exists(tree.Path), "the second disposal left the root");
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Call the disposal without waiting for the grandchild first.
        //◇   Because:    Waiting for that descendant here would do the accounting the operation under test owes, so
        //◇               the healthy twin only joins the parent and then reads the child's end through its handle.
        [Fact]
        public void Dispose_AccountsForItsGrandchildBeforeRemoval_WhenAnOrdinaryTreeEnded()
        {
            ChildRoot tree = Root("tree-");
            tree.ExpectGrandchild();
            NativeLaunchOutcome uncontained = _host.Create(LaunchedChild.TreeWorkerSpec(tree.Path), Cut(), CancellationToken.None);
            Assert.Equal(NativeLaunchStatus.Created, uncontained.Status);
            PinnedProcess root = Track(uncontained.Process);
            string folder = LaunchedChild.GrandchildOf(tree.Path);
            int grandPid;
            DateTimeOffset grandBirth;
            Assert.True(ChildRoot.ReadPublished(folder, Watchdog, out grandPid, out grandBirth), "the grandchild published nothing");
            Process grandchild = Keep(folder, grandPid, grandBirth);
            Assert.False(ChildRoot.Held(folder), "this twin runs the ordinary course, with no hold");
            tree.Release();
            Assert.Equal(LaunchedChild.WorkerExitCode, AwaitExit(root).ExitCode);

            tree.Dispose();

            Assert.True(grandchild.HasExited, _keptIdentity + " still ran when its root was removed");
            Assert.Equal(LaunchedChild.WorkerExitCode, grandchild.ExitCode);
            Assert.False(Directory.Exists(tree.Path), "the disposal left the root");
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Make this refusal without any child process.
        //◇   Because:    The claim is about a folder whose identity cannot be read, which is the state a failed
        //◇               uncontained setup leaves behind. A real tree would add a process and prove nothing more, and
        //◇               the unexpecting root beside it shows the refusal follows the creator's expectation rather
        //◇               than the folder's mere presence, so a contained tree killed before publication still cleans.
        [Fact]
        public void Dispose_RefusesAnExpectedGrandchildItCannotRead_AndRemovesAnUnexpectingRootWithTheSameFolder()
        {
            ChildRoot expecting = Root("tree-");
            expecting.ExpectGrandchild();
            string expected = LaunchedChild.GrandchildOf(expecting.Path);
            Directory.CreateDirectory(expected);
            ChildRoot unexpecting = Root("tree-");
            Directory.CreateDirectory(LaunchedChild.GrandchildOf(unexpecting.Path));

            InvalidOperationException unknown = Assert.Throws<InvalidOperationException>(() => expecting.Dispose());

            Assert.Contains(expected, unknown.Message);
            Assert.True(Directory.Exists(expecting.Path), "the unestablished grandchild did not keep its root");
            Assert.True(Directory.Exists(expected), "the refusal removed the expected grandchild folder");

            unexpecting.Dispose();

            Assert.False(Directory.Exists(unexpecting.Path), "a root expecting no grandchild was kept");
            Directory.Delete(expected, true);
            expecting.Dispose();
            Assert.False(Directory.Exists(expecting.Path), "the kept root did not converge once nothing was expected");
        }

        //◆ Duty:
        //◆   Actor:      This test arrangement
        //◆   Do:         Ask every surviving root for its own and its grandchild's release before any join, because a
        //◆               case that failed before its release left the parent waiting inside that root. Then end a kept
        //◆               child's hold, join it through the retained handle, join the creator pins, and remove
        //◆               directories only once both joins are established; otherwise keep those roots and name them.
        //◆               A termination, an unestablished exit or an unjoined pin is reported as a refusal, and the
        //◆               retained handle is closed on every path.
        public void Dispose()
        {
            var problems = new List<string>();
            foreach (ChildRoot root in _roots) RequestRelease(root, problems);
            bool joined = false;
            try
            {
                string unaccounted = EndKeptChild();
                if (unaccounted != null) problems.Add(unaccounted);
                joined = unaccounted == null;
            }
            finally
            {
                if (_kept != null)
                {
                    _kept.Dispose();
                    _kept = null;
                }
            }
            foreach (PinnedProcess pin in _pins)
            {
                if (pin.Handle.IsClosed) continue;
                if (AwaitExit(pin).Status != NativeExitStatus.Exited)
                {
                    problems.Add("pid " + pin.Pid.ToString(CultureInfo.InvariantCulture) + " did not end after its release");
                    joined = false;
                }
                _host.Release(pin);
            }
            foreach (ChildRoot root in _roots)
            {
                if (!joined)
                {
                    if (Directory.Exists(root.Path)) problems.Add("this root is kept because its own children were not joined: " + root.Path);
                    continue;
                }
                try { root.Dispose(); }
                catch (InvalidOperationException failure) { problems.Add(failure.Message); }
            }
            if (problems.Count > 0) throw new InvalidOperationException("cleanup refused: " + string.Join("; ", problems));
        }

        //◆ Duty:
        //◆   Actor:      This test arrangement
        //◆   Do:         Ask one surviving root for the parent's release and its grandchild's, each independently, so
        //◆               one refusal does not skip the other or the remaining roots. A root a case body already
        //◆               removed is left alone: nothing here recreates a removed root or its release path.
        private static void RequestRelease(ChildRoot root, List<string> problems)
        {
            if (!Directory.Exists(root.Path)) return;
            Attempt(root.Release, "the parent release in " + root.Path, problems);
            Attempt(() => LaunchedChild.ReleaseGrandchild(root.Path), "the grandchild release under " + root.Path, problems);
        }

        private static void Attempt(Action release, string what, List<string> problems)
        {
            try { release(); }
            catch (IOException failure) { problems.Add(what + " was refused: " + failure.Message); }
            catch (UnauthorizedAccessException failure) { problems.Add(what + " was refused: " + failure.Message); }
        }

        //◆ Invariant:    Null only on a positively established exit of the kept child: by itself, or once its hold was
        //◆               removed. Otherwise the exact identity and what actually happened to it, with the observed
        //◆               cause of a termination. A refused or ambiguous answer is reported, never cleanup success.
        private string EndKeptChild()
        {
            if (_kept == null || Ended(TimeSpan.Zero)) return null;
            bool pathGone = !Directory.Exists(_keptFolder);
            if (!pathGone)
            {
                ChildRoot.EndHold(_keptFolder);
                if (Ended(Watchdog)) return null;
            }
            string refused = null;
            try { _kept.Kill(); }
            catch (InvalidOperationException failure) { refused = failure.Message; }
            catch (System.ComponentModel.Win32Exception failure) { refused = failure.Message; }
            bool ended = Ended(Watchdog);
            if (refused != null) return _keptIdentity + (ended ? " ended while this case requested its termination, which was refused: " : " is unaccounted: its exit was not established and the termination through this case's retained handle was refused: ") + refused;
            if (ended) return _keptIdentity + " was terminated through this case's own retained handle " + (pathGone ? "because its release path was gone" : "because it did not end after its release path was asked");
            return _keptIdentity + " is unaccounted: it did not end after this case terminated it through its retained handle";
        }

        //◆ Invariant:    True only on an exit this case actually established through the handle it retained; a refused
        //◆               or ambiguous read answers false, so the caller reports it instead of passing.
        private bool Ended(TimeSpan bound)
        {
            try { return _kept.WaitForExit((int)bound.TotalMilliseconds); }
            catch (InvalidOperationException) { return false; }
            catch (System.ComponentModel.Win32Exception) { return false; }
        }

        //◆ Precondition: A pid lookup is not a handle. This takes the candidate's actual process handle while that pid
        //◆               is still live, so the kept object owns its own handle and its exit code stays readable after
        //◆               the process disappears, then establishes the published birth. Only a candidate that passed
        //◆               both becomes this case's kept child; any other is disposed untouched, so a reused pid
        //◆               naming a foreign process is never held, joined or terminated here.
        private Process Keep(string folder, int pid, DateTimeOffset birth)
        {
            Process candidate = Process.GetProcessById(pid);
            bool mine = false;
            try
            {
                Assert.NotEqual(IntPtr.Zero, candidate.Handle);
                Assert.False(candidate.HasExited, "pid " + pid.ToString(CultureInfo.InvariantCulture) + " had already ended when this case opened it");
                Assert.Equal(birth.UtcDateTime, candidate.StartTime.ToUniversalTime());
                mine = true;
            }
            finally
            {
                if (!mine) candidate.Dispose();
            }
            _kept = candidate;
            _keptFolder = folder;
            _keptIdentity = "grandchild pid " + pid.ToString(CultureInfo.InvariantCulture) + " born " + birth.UtcDateTime.ToString("o", CultureInfo.InvariantCulture) + " in " + folder;
            return candidate;
        }

        private ChildRoot Root(string prefix)
        {
            var root = new ChildRoot(prefix);
            _roots.Add(root);
            return root;
        }

        private PinnedProcess Track(PinnedProcess pin)
        {
            Assert.NotNull(pin);
            _pins.Add(pin);
            return pin;
        }

        //◆ Duty:
        //◆   Actor:      This test arrangement
        //◆   Do:         Polls the pin's own exit under this test's watchdog; never kills.
        private NativeExitOutcome AwaitExit(PinnedProcess pin)
        {
            var waited = Stopwatch.StartNew();
            NativeExitOutcome observed = _host.ObserveExit(pin, Cut(), CancellationToken.None);
            while (observed.Status != NativeExitStatus.Exited && waited.Elapsed < Watchdog)
            {
                Thread.Sleep(20);
                observed = _host.ObserveExit(pin, Cut(), CancellationToken.None);
            }
            return observed;
        }

        private static MonotonicCut Cut()
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30));
        }
    }
}
