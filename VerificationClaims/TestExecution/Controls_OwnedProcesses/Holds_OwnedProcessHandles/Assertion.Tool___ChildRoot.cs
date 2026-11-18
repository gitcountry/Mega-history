//◆ Scope: Calibrates a tree root's disposal against its own real, still-running published grandchild.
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
    //◆               reclaims: the root removes the release file that descendant waits for.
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

        //◆ Duty:
        //◆   Actor:      This test arrangement
        //◆   Do:         Ask for the kept child's own shutdown first, terminate through this case's handle only when
        //◆               its release path is gone, and report that termination and any unjoined pin as a refusal, so
        //◆               no case leaves a child running past its own end.
        public void Dispose()
        {
            var problems = new List<string>();
            string emergency = EndKeptChild();
            if (emergency != null) problems.Add(emergency);
            if (_kept != null) _kept.Dispose();
            foreach (PinnedProcess pin in _pins)
            {
                if (pin.Handle.IsClosed) continue;
                if (AwaitExit(pin).Status != NativeExitStatus.Exited) problems.Add("pid " + pin.Pid.ToString(CultureInfo.InvariantCulture) + " did not end after its release");
                _host.Release(pin);
            }
            foreach (ChildRoot root in _roots)
            {
                try { root.Dispose(); }
                catch (InvalidOperationException failure) { problems.Add(failure.Message); }
            }
            if (problems.Count > 0) throw new InvalidOperationException("cleanup refused: " + string.Join("; ", problems));
        }

        //◆ Invariant:    Null when the kept child is gone or ended by its own release. Otherwise the exact identity
        //◆               this case terminated, and whether that exit was observed.
        private string EndKeptChild()
        {
            if (_kept == null || _kept.HasExited) return null;
            if (Directory.Exists(_keptFolder))
            {
                ChildRoot.EndHold(_keptFolder);
                if (_kept.WaitForExit((int)Watchdog.TotalMilliseconds)) return null;
            }
            try { _kept.Kill(); }
            catch (InvalidOperationException) { return null; }
            catch (System.ComponentModel.Win32Exception failure) { return _keptIdentity + " could not be terminated through this case's handle: " + failure.Message; }
            bool ended = _kept.WaitForExit((int)Watchdog.TotalMilliseconds);
            return _keptIdentity + " was terminated through this case's own handle because its release path was gone"
                + (ended ? "" : ", and its exit was not observed");
        }

        //◆ Precondition: The published identity names a live process whose birth matches, so the handle can only be
        //◆               that exact child; a pid that reads another birth is another process and is never touched.
        private Process Keep(string folder, int pid, DateTimeOffset birth)
        {
            Process kept = Process.GetProcessById(pid);
            Assert.Equal(birth.UtcDateTime, kept.StartTime.ToUniversalTime());
            _kept = kept;
            _keptFolder = folder;
            _keptIdentity = "grandchild pid " + pid.ToString(CultureInfo.InvariantCulture) + " born " + birth.UtcDateTime.ToString("o", CultureInfo.InvariantCulture) + " in " + folder;
            return kept;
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
