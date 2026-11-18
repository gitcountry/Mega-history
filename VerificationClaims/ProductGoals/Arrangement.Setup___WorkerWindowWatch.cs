//◆ Scope: Samples the desktop for a visible window of the kicked worker while it lives, without acting on it.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace Mega.Tests.ProductGoals
{
    //◆ Duty:
    //◆   Actor:      Armed worker-window observer.
    //◆   Do:         Pin each live member of this child's Job whose image and worker mode match, and on every round
    //◆               while a pinned worker lives read the desktop's visible top-level windows. Report once per
    //◆               pinned worker the visible windows it owns and the visible windows that appeared after arming
    //◆               whose title names its image. Never act on the worker or on any window.
    //◆ BoundInference:
    //◆   From:       A worker line with sampled rounds, the worker's observed exit and no visible window.
    //◆   Warrants:   No sampled round saw a visible window owned by that worker or titled with its image while it
    //◆               lived. It is a sample at each round, not a continuous observation.
    //◆   LeavesOpen: A window that lived less than one round, or a tab added to an existing terminal window.
    internal sealed class WorkerWindowWatch : IDisposable
    {
        private const int RoundMs = 50;
        private const uint QueryLimited = 0x1000;
        private const uint Synchronize = 0x100000;
        private const uint WaitTimeout = 258;
        private readonly Action<string> _report;
        private readonly TaskCompletionSource<bool> _polling = new TaskCompletionSource<bool>();
        private readonly HashSet<IntPtr> _baseline = new HashSet<IntPtr>();
        private readonly List<Watched> _workers = new List<Watched>();
        private Task _task;
        private volatile bool _stopped;
        private int _boundMs;
        private string _image;
        private string _mode;
        private string _fault;

        internal WorkerWindowWatch(Action<string> report)
        {
            _report = report;
        }

        //◆ Duty:
        //◆   Actor:      Arm.
        //◆   Do:         Record the windows already visible, start the observer under its bound and the remaining
        //◆               steps budget, and return only once it polls, or refuse before anything is dispatched.
        internal void Arm(string image, string mode, int boundMs, Func<int> remaining)
        {
            if (_task != null) throw new InvalidDataException("watch-worker-window arms one owned observer per script");
            if (string.IsNullOrEmpty(image) || string.IsNullOrEmpty(mode) || boundMs <= 0)
                throw new InvalidDataException("watch-worker-window needs the worker image, its mode and a positive bound");
            _image = image;
            _mode = mode;
            _boundMs = boundMs;
            foreach (KeyValuePair<IntPtr, int> window in TopWindows()) if (IsWindowVisible(window.Key)) _baseline.Add(window.Key);
            _task = Task.Run(() => Watch(remaining));
            if (!_polling.Task.Wait(Math.Min(_boundMs, Math.Max(0, remaining()))))
                throw new InvalidDataException("watch-worker-window did not begin observing within its bound and the remaining budget; nothing was dispatched for it to watch");
        }

        private void Watch(Func<int> remaining)
        {
            var waited = Stopwatch.StartNew();
            _polling.TrySetResult(true);
            try
            {
                while (true)
                {
                    Discover();
                    bool live = false;
                    foreach (Watched worker in _workers) live |= SlimSteps.WaitForSingleObject(worker.Handle, 0) == WaitTimeout;
                    if (live) Sample();
                    if (_stopped && !live) return;
                    if (waited.ElapsedMilliseconds >= _boundMs || remaining() <= 0)
                    {
                        _fault = live ? "a pinned worker still lived when the bound ended" : "the bound ended before the observer was stopped";
                        return;
                    }
                    System.Threading.Thread.Sleep(RoundMs);
                }
            }
            catch (Exception failure)
            {
                _fault = "the worker-window observer failed: " + failure.Message;
            }
        }

        //◆ Invariant:    A worker is pinned once, through a handle whose birth matches its listing, and keeps that
        //◆               pin until Dispose.
        private void Discover()
        {
            foreach (int pid in SlimSteps.Members())
            {
                if (_workers.Exists(worker => worker.Pid == pid)) continue;
                IntPtr listed = SlimSteps.OpenProcess(QueryLimited | Synchronize, false, pid);
                if (listed == IntPtr.Zero) continue;
                bool kept = false;
                try
                {
                    if (!string.Equals(SlimSteps.Image(listed), _image, StringComparison.OrdinalIgnoreCase)) continue;
                    if (!SlimSteps.IsKickedWorker(SlimSteps.Argv(SlimSteps.CommandLine(listed)), _mode, null)) continue;
                    long created = SlimSteps.CreatedTicks(listed);
                    if (created <= 0) continue;
                    _workers.Add(new Watched(pid, created, listed));
                    kept = true;
                }
                finally
                {
                    if (!kept) SlimSteps.CloseHandle(listed);
                }
            }
        }

        private void Sample()
        {
            List<KeyValuePair<IntPtr, int>> windows = TopWindows();
            foreach (Watched worker in _workers)
            {
                if (SlimSteps.WaitForSingleObject(worker.Handle, 0) != WaitTimeout) continue;
                worker.Samples++;
                foreach (KeyValuePair<IntPtr, int> window in windows)
                {
                    if (!IsWindowVisible(window.Key)) continue;
                    if (window.Value == worker.Pid
                        || (!_baseline.Contains(window.Key) && Title(window.Key).IndexOf(_image, StringComparison.OrdinalIgnoreCase) >= 0))
                        Add(worker.Visible, Describe(window));
                }
            }
        }

        private static void Add(List<string> seen, string window)
        {
            if (!seen.Contains(window)) seen.Add(window);
        }

        private static string Describe(KeyValuePair<IntPtr, int> window)
        {
            var name = new StringBuilder(256);
            GetClassName(window.Key, name, name.Capacity);
            return "0x" + window.Key.ToInt64().ToString("X", CultureInfo.InvariantCulture) + " "
                + window.Value.ToString(CultureInfo.InvariantCulture) + " " + name + " " + Title(window.Key);
        }

        private static string Title(IntPtr window)
        {
            var title = new StringBuilder(1024);
            GetWindowText(window, title, title.Capacity);
            return title.ToString();
        }

        private static List<KeyValuePair<IntPtr, int>> TopWindows()
        {
            var found = new List<KeyValuePair<IntPtr, int>>();
            EnumWindows((window, unused) =>
            {
                uint owner;
                GetWindowThreadProcessId(window, out owner);
                found.Add(new KeyValuePair<IntPtr, int>(window, (int)owner));
                return true;
            }, IntPtr.Zero);
            return found;
        }

        //◆ Duty:
        //◆   Actor:      Observer disposal.
        //◆   Do:         Stop the observer, which goes on until no pinned worker lives or its bound ends, and join it
        //◆               within that bound. Then report one line per pinned worker, or one unavailable line, and
        //◆               release every pin. An observer still acting is reported owed, its pins left open.
        public void Dispose()
        {
            _stopped = true;
            if (_task == null) return;
            bool ended;
            try { ended = _task.Wait(_boundMs); }
            catch (AggregateException) { ended = _task.IsCompleted; }
            if (!ended)
            {
                _report(Unavailable("the worker-window observer did not end within its own bound and may still be acting"));
                return;
            }
            if (_workers.Count == 0) _report(Unavailable(_fault ?? "no matching worker appeared while the observer ran"));
            var failures = new List<Exception>();
            foreach (Watched worker in _workers)
            {
                try
                {
                    string standing = SlimSteps.WaitForSingleObject(worker.Handle, 0) == 0 ? "exited" : "running";
                    _report("worker-window " + ChildText.Encode(Number(worker.Pid)) + " " + ChildText.Encode(Number(worker.Created)) + " "
                        + ChildText.Encode(standing) + " " + ChildText.Encode(Number(worker.Samples)) + " "
                        + ChildText.Encode(string.Join("\n", worker.Visible)) + " " + (_fault == null ? "~" : ChildText.Encode(_fault)));
                }
                catch (Exception failure) { failures.Add(failure); }
                finally
                {
                    if (!SlimSteps.CloseHandle(worker.Handle))
                        failures.Add(new InvalidOperationException("worker-window pin close failed: "
                            + Marshal.GetLastWin32Error()));
                }
            }
            if (failures.Count != 0) throw new AggregateException("worker-window report or pin cleanup failed", failures);
        }

        private static string Unavailable(string reason)
        {
            return "worker-window ~ ~ " + ChildText.Encode("unavailable") + " " + ChildText.Encode("0") + " ~ " + ChildText.Encode(reason);
        }

        private static string Number(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private sealed class Watched
        {
            internal Watched(int pid, long created, IntPtr handle) { Pid = pid; Created = created; Handle = handle; }
            internal int Pid { get; }
            internal long Created { get; }
            internal IntPtr Handle { get; }
            internal int Samples;
            internal readonly List<string> Visible = new List<string>();
        }

        private delegate bool EnumWindowsProc(IntPtr window, IntPtr parameter);
        [DllImport("user32")] private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr parameter);
        [DllImport("user32")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
        [DllImport("user32")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr window, StringBuilder name, int max);
        [DllImport("user32", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr window, StringBuilder text, int max);
    }
}
