//◆ Scope: Owns an independent compiled raw-pipe peer with hand-written frames in the test Job.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Threading;
using Mega.Tests.TestFacilities.Controls_TestProcesses;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests;

namespace Mega.Tests.TestRunnerIntegration.Connects_FitSharpToRuntime.Carries_AuthenticatedRequests
{
    //◆ Invariant:    Publish ready PID/start ticks, authentication and frame outcomes through atomic control files. Use
    //◆               raw UTF-16LE credentials, explicit peer modes and a 60-second watchdog per wait.
    //◆ Scope:
    //◆   Covers:     Independent raw peer frames.
    //◆   Excludes:   A production codec as the wire oracle.
    public static class PipePeerChild
    {
        public const int Completed = 0;
        public const int Usage = 2;
        public const int Abandoned = 5;
        public const int Faulted = 6;
        public const uint AbruptExit = 77;
        private static readonly TimeSpan OrderWait = TimeSpan.FromSeconds(60);

        private static int Main(string[] args)
        {
            try
            {
                if (args.Length == 5 && args[0] == "fixture") return Fixture(args[1], args[2], args[3], args[4]);
                if (args.Length == 5 && args[0] == "host") return Host(args[1], args[2], args[3], args[4]);
                return Usage;
            }
            catch (Exception failure)
            {
                Console.Error.WriteLine(failure);
                return Faulted;
            }
        }

        private static int Fixture(string endpoint, string credential, string script, string control)
        {
            PublishReady(control);
            using (var pipe = new NamedPipeClientStream(".", endpoint, PipeDirection.InOut, script == "hugecred" ? PipeOptions.Asynchronous : PipeOptions.None))
            {
                Stopwatch waited = Stopwatch.StartNew();
                while (true)
                {
                    try
                    {
                        pipe.Connect(100);
                        break;
                    }
                    catch (TimeoutException)
                    {
                        if (waited.Elapsed > OrderWait) return Abandoned;
                    }
                }
                if (script == "vanish")
                {
                    pipe.Dispose();
                    Publish(control, "ack", "ack none");
                    return AwaitOrder(control, "exit") ? Completed : Abandoned;
                }
                if (script == "oddcred") WriteFrame(pipe, new byte[] { 0x61, 0x00, 0x62 });
                else if (script == "hugecred") StartFrame(pipe, new byte[70000]);
                else WriteFrame(pipe, Utf16(credential));
                byte[] ack = ReadFrame(pipe, 16);
                Publish(control, "ack", ack == null || ack.Length != 1 ? "ack none" : "ack " + ack[0]);
                return Play(pipe, script, control);
            }
        }

        //◆ Invariant:    The delayed host publishes identity before the listen order, then creates its pipe and echoes.
        private static int Host(string endpoint, string expectedCredential, string script, string control)
        {
            if (script == "malformedready")
            {
                Publish(control, "ready", "ready not-a-pid not-a-time");
                return AwaitOrder(control, "exit") ? Completed : Abandoned;
            }
            bool delayed = script == "delayhost";
            if (delayed)
            {
                PublishReady(control);
                if (!AwaitOrder(control, "listen")) return Abandoned;
                script = "echo";
            }
            using (var pipe = new NamedPipeServerStream(endpoint, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous))
            {
                IAsyncResult waiting = pipe.BeginWaitForConnection(null, null);
                if (!delayed) PublishReady(control);
                if (!waiting.AsyncWaitHandle.WaitOne(OrderWait)) return Abandoned;
                pipe.EndWaitForConnection(waiting);
                byte[] presented = ReadFrame(pipe, 65536);
                string credential = presented == null ? null : FromUtf16(presented);
                Publish(control, "credential", credential == null ? "credential none" : "credential " + credential);
                if (credential == null) return AwaitOrder(control, "exit") ? Completed : Abandoned;
                if (script == "answer2") WriteFrame(pipe, new byte[] { 1, 1 });
                else if (script == "answer0") WriteFrame(pipe, new byte[0]);
                else WriteFrame(pipe, new[] { credential == expectedCredential ? (byte)1 : (byte)0 });
                return Play(pipe, script, control);
            }
        }

        private static int Play(Stream pipe, string script, string control)
        {
            if (script == "lazydrain")
            {
                if (!AwaitOrder(control, "read")) return Abandoned;
                for (int received = 1; ; received++)
                {
                    byte[] frame = ReadFrame(pipe, 4 * 1024 * 1024);
                    if (frame == null) break;
                    Publish(control, "got" + received, "got " + frame.Length);
                }
                Publish(control, "ended", "ended");
                return AwaitOrder(control, "exit") ? Completed : Abandoned;
            }
            if (script == "lazyecho")
            {
                if (!AwaitOrder(control, "read")) return Abandoned;
                script = "echo";
            }
            if (script == "split")
            {
                byte[] frame = { 10, 0, 0, 0, 1, 2, 3, 4 };
                pipe.Write(frame, 0, frame.Length);
                pipe.Flush();
                Publish(control, "half", "half");
                if (!AwaitOrder(control, "rest")) return Abandoned;
                byte[] rest = { 5, 6, 7, 8, 9, 10 };
                pipe.Write(rest, 0, rest.Length);
                pipe.Flush();
                script = "echo";
            }
            if (script == "oversize")
            {
                byte[] head = new byte[4 + 16];
                head[0] = 0xA0;
                head[1] = 0x86;
                head[2] = 0x01;
                pipe.Write(head, 0, head.Length);
                pipe.Flush();
                script = "silent";
            }
            if (script == "echo")
            {
                while (true)
                {
                    byte[] frame = ReadFrame(pipe, 4 * 1024 * 1024);
                    if (frame == null) break;
                    WriteFrame(pipe, frame);
                }
                Publish(control, "ended", "ended");
            }
            return AwaitOrder(control, "exit") ? Completed : Abandoned;
        }

        //◆ Invariant:    Read an int32 little-endian count followed by bytes. Null marks pipe end or an invalid length.
        private static byte[] ReadFrame(Stream pipe, int maxBytes)
        {
            byte[] head = ReadExactly(pipe, 4);
            if (head == null) return null;
            int length = head[0] | (head[1] << 8) | (head[2] << 16) | (head[3] << 24);
            if (length < 0 || length > maxBytes) return null;
            return ReadExactly(pipe, length);
        }

        private static byte[] ReadExactly(Stream pipe, int count)
        {
            byte[] bytes = new byte[count];
            int have = 0;
            while (have < count)
            {
                int read;
                try { read = pipe.Read(bytes, have, count - have); }
                catch (IOException) { return null; }
                if (read == 0) return null;
                have += read;
            }
            return bytes;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Start one frame write without waiting for it.
        //◇   Because:    The host may leave it unread while replying. Pipe close ends the pending write.
        private static void StartFrame(Stream pipe, byte[] frame)
        {
            byte[] bytes = new byte[4 + frame.Length];
            bytes[0] = (byte)frame.Length;
            bytes[1] = (byte)(frame.Length >> 8);
            bytes[2] = (byte)(frame.Length >> 16);
            bytes[3] = (byte)(frame.Length >> 24);
            try { pipe.BeginWrite(bytes, 0, bytes.Length, null, null); }
            catch (IOException) { }
        }

        private static void WriteFrame(Stream pipe, byte[] frame)
        {
            byte[] bytes = new byte[4 + frame.Length];
            bytes[0] = (byte)frame.Length;
            bytes[1] = (byte)(frame.Length >> 8);
            bytes[2] = (byte)(frame.Length >> 16);
            bytes[3] = (byte)(frame.Length >> 24);
            Array.Copy(frame, 0, bytes, 4, frame.Length);
            try
            {
                pipe.Write(bytes, 0, bytes.Length);
                pipe.Flush();
            }
            catch (IOException) { }
        }

        internal static byte[] Utf16(string text)
        {
            byte[] bytes = new byte[2 * text.Length];
            for (int i = 0; i < text.Length; i++)
            {
                bytes[2 * i] = (byte)text[i];
                bytes[2 * i + 1] = (byte)(text[i] >> 8);
            }
            return bytes;
        }

        private static string FromUtf16(byte[] bytes)
        {
            if (bytes.Length % 2 != 0) return null;
            char[] text = new char[bytes.Length / 2];
            for (int i = 0; i < text.Length; i++) text[i] = (char)(bytes[2 * i] | (bytes[2 * i + 1] << 8));
            return new string(text);
        }

        private static void PublishReady(string control)
        {
            long ticks;
            if (!SelfStart(out ticks)) throw new InvalidOperationException("own creation time is unreadable");
            Publish(control, "ready", "ready " + Process.GetCurrentProcess().Id + " " + ticks);
        }

        internal static bool SelfStart(out long ticks)
        {
            long created, exited, kernel, user;
            ticks = 0;
            if (!GetProcessTimes(GetCurrentProcess(), out created, out exited, out kernel, out user)) return false;
            ticks = DateTime.FromFileTimeUtc(created).Ticks;
            return true;
        }

        internal static string EventFile(string control, string name) { return Path.Combine(control, name + ".txt"); }

        internal static string OrderFile(string control, string name) { return Path.Combine(control, name + ".order"); }

        internal static void Publish(string control, string name, string content)
        {
            string path = EventFile(control, name);
            File.WriteAllText(path + ".tmp", content);
            File.Move(path + ".tmp", path);
        }

        internal static void Order(string control, string name)
        {
            string path = OrderFile(control, name);
            if (File.Exists(path)) return;
            File.WriteAllText(path + ".tmp", name);
            File.Move(path + ".tmp", path);
        }

        private static bool AwaitOrder(string control, string name)
        {
            Stopwatch waited = Stopwatch.StartNew();
            while (waited.Elapsed < OrderWait)
            {
                if (File.Exists(OrderFile(control, name))) return true;
                Thread.Sleep(5);
            }
            return false;
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     xUnit's bound output AppDomain.
        //◇   Fact:       The generated assembly config is supplied by the bound output, without shadow copy.
        internal static string BoundEntry()
        {
            string configuration = AppDomain.CurrentDomain.SetupInformation.ConfigurationFile;
            const string Suffix = ".exe.config";
            if (configuration == null || !configuration.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("no bound .exe configuration for this test assembly: " + configuration);
            string entry = configuration.Substring(0, configuration.Length - ".config".Length);
            if (!File.Exists(entry)) throw new InvalidOperationException("the bound test entry is missing: " + entry);
            return entry;
        }

        internal static string Quote(string argument)
        {
            if (argument.Length == 0 || argument.IndexOf('"') >= 0 || argument.IndexOf(' ') >= 0 || argument.EndsWith("\\", StringComparison.Ordinal)) throw new ArgumentException("argument cannot be passed safely: " + argument);
            return "\"" + argument + "\"";
        }

        //◆ BoundInference:
        //◆   From:       The readiness probe returning true.
        //◆   Warrants:   A listening pipe instance exists for the endpoint. The probe opens no connection.
        internal static bool Listening(string endpoint)
        {
            return WaitNamedPipe(@"\\.\pipe\" + endpoint, 1);
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool WaitNamedPipe(string name, uint timeoutMilliseconds);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetProcessTimes(IntPtr process, out long created, out long exited, out long kernel, out long user);
    }

    //◆ Duty:
    //◆   Actor:      Peer case.
    //◆   Do:         Launch one child under the bounded kill-on-close Job on a dedicated thread. Own a fresh control
    //◆               directory and remove it only after launcher cleanup is confirmed.
    internal sealed class PipePeerRun : IDisposable
    {
        private const int ChildBoundMilliseconds = 90000;
        private const uint ProcessTerminate = 0x0001;
        private const uint Synchronize = 0x00100000;
        private const uint ProcessQueryLimitedInformation = 0x1000;
        private static readonly TimeSpan EventWait = TimeSpan.FromSeconds(30);
        private readonly Thread _launcher;
        private JobLaunchResult _result;
        private Exception _failure;
        private bool _joined;
        private bool _killed;

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Close the case transport before Complete and Dispose finish.
        //◇   Because:    The child can see the pipe end even after assertion failure, without waiting for its watchdog.
        internal Func<TransportCloseStatus> Release;
        internal readonly string Control;
        internal int Pid;
        internal long StartTicks;

        internal PipePeerRun(string role, string endpoint, string credential, string script)
        {
            Control = Path.Combine(Path.GetTempPath(), "c5-pipe-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Control);
            string command = PipePeerChild.Quote(PipePeerChild.BoundEntry()) + " " + role + " " + PipePeerChild.Quote(endpoint) + " " + PipePeerChild.Quote(credential) + " " + script + " " + PipePeerChild.Quote(Control);
            string stdout = Path.Combine(Control, "child.stdout.txt");
            string stderr = Path.Combine(Control, "child.stderr.txt");
            string directory = Control;
            _launcher = new Thread(() =>
            {
                try { _result = JobLaunch.Run(command, directory, stdout, stderr, ChildBoundMilliseconds, IntPtr.Zero); }
                catch (Exception failure) { _failure = failure; }
            }) { IsBackground = true };
            _launcher.Start();
        }

        internal void AwaitReady()
        {
            string[] ready = Await("ready").Split(' ');
            if (ready.Length != 3 || ready[0] != "ready") throw new InvalidOperationException("the child did not publish its identity: " + Diagnostics());
            Pid = int.Parse(ready[1], System.Globalization.CultureInfo.InvariantCulture);
            StartTicks = long.Parse(ready[2], System.Globalization.CultureInfo.InvariantCulture);
        }

        internal string Await(string name)
        {
            string path = PipePeerChild.EventFile(Control, name);
            Stopwatch waited = Stopwatch.StartNew();
            while (waited.Elapsed < EventWait)
            {
                if (File.Exists(path)) return Shared(path);
                if (!_launcher.IsAlive) break;
                Thread.Sleep(5);
            }
            if (File.Exists(path)) return Shared(path);
            throw new InvalidOperationException("the child never published " + name + ": " + Diagnostics());
        }

        internal bool Published(string name) { return File.Exists(PipePeerChild.EventFile(Control, name)); }

        internal void Order(string name) { PipePeerChild.Order(Control, name); }

        //◆ Precondition: The launcher still holds the child's exact PID and creation time when the case kills it.
        internal void Kill()
        {
            if (!_launcher.IsAlive) throw new InvalidOperationException("the launcher has returned; the pid may be reused");
            IntPtr process = OpenProcess(ProcessTerminate | Synchronize | ProcessQueryLimitedInformation, false, Pid);
            if (process == IntPtr.Zero) throw new InvalidOperationException("the child could not be opened (error " + Marshal.GetLastWin32Error() + ")");
            try
            {
                long created, exited, kernel, user;
                if (!GetProcessTimes(process, out created, out exited, out kernel, out user) || DateTime.FromFileTimeUtc(created).Ticks != StartTicks) throw new InvalidOperationException("pid " + Pid + " is not the child that published its identity");
                if (!TerminateProcess(process, PipePeerChild.AbruptExit)) throw new InvalidOperationException("the child could not be terminated (error " + Marshal.GetLastWin32Error() + ")");
                if (WaitForSingleObject(process, 30000) != 0) throw new InvalidOperationException("the killed child did not exit");
                _killed = true;
            }
            finally
            {
                CloseHandle(process);
            }
        }

        //◆ Duty:
        //◆   Actor:      Peer case.
        //◆   Do:         Order exit and join the launcher. Require confirmed cleanup of one process and normal
        //◆               completion unless the case killed it.
        internal JobLaunchResult Complete()
        {
            Drain();
            if (!_killed && (!_result.NormalCompletion || _result.ExitCode != PipePeerChild.Completed)) throw new InvalidOperationException("the owned child did not complete normally: " + Diagnostics());
            if (_killed && _result.ExitCode != (int)PipePeerChild.AbruptExit) throw new InvalidOperationException("the killed child reported another exit: " + Diagnostics());
            return _result;
        }

        public void Dispose()
        {
            Drain();
        }

        internal void RemoveControl()
        {
            Drain();
            Directory.Delete(Control, true);
        }

        internal string Diagnostics()
        {
            return "events=" + string.Join(",", Directory.Exists(Control) ? Directory.GetFiles(Control) : new string[0]) + " stderr=" + Shared(Path.Combine(Control, "child.stderr.txt")) + " result=" + (_result == null ? "pending" : _result.Describe());
        }

        private void RunRelease()
        {
            Func<TransportCloseStatus> release = Release;
            Release = null;
            if (release == null) return;
            if (release() != TransportCloseStatus.Closed)
                throw new InvalidOperationException("the case transport did not confirm closure");
        }

        private void Drain()
        {
            var failures = new List<Exception>();
            if (!_joined)
            {
                try { RunRelease(); }
                catch (Exception failure) { failures.Add(failure); }
                try { Order("exit"); }
                catch (Exception failure) { failures.Add(failure); }
                try { Join(); }
                catch (Exception failure) { failures.Add(failure); }
            }
            if (_result == null || !_result.CleanupConfirmed || !_result.SingleProcess)
                failures.Add(new InvalidOperationException("the owned child's cleanup was not confirmed as one process: " + Diagnostics()));
            if (failures.Count != 0)
                throw new AggregateException("peer cleanup failed at " + Control, failures);
        }

        private void Join()
        {
            if (!_launcher.Join(ChildBoundMilliseconds + 30000)) throw new InvalidOperationException("the owned child's launcher did not return within its bound");
            _joined = true;
            if (_failure != null) throw new InvalidOperationException("the owned child could not be launched", _failure);
        }

        private static string Shared(string path)
        {
            if (!File.Exists(path)) return "absent";
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var reader = new StreamReader(stream))
                        return reader.ReadToEnd();
                }
                catch (IOException) when (attempt < 200)
                {
                    Thread.Sleep(5);
                }
            }
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetProcessTimes(IntPtr process, out long created, out long exited, out long kernel, out long user);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool TerminateProcess(IntPtr process, uint exitCode);

        [DllImport("kernel32.dll")]
        private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);
    }
}
