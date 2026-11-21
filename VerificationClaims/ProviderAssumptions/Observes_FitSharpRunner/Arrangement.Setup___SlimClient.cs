//◆ Scope: Own a stock Slim child and deployment, removing healthy inputs and retaining failures for diagnosis.
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace Mega.Tests.ProviderAssumptions.Observes_FitSharpRunner
{
    internal sealed class EnvironmentSnapshot
    {
        internal bool TempPresent, TmpPresent;
        internal string Temp, Tmp;

        internal static EnvironmentSnapshot Capture()
        {
            var result = new EnvironmentSnapshot();
            foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables())
            {
                string name = (string)entry.Key;
                if (string.Equals(name, "TEMP", StringComparison.OrdinalIgnoreCase))
                {
                    if (result.TempPresent) throw new InvalidDataException("duplicate logical TEMP entry");
                    result.TempPresent = true;
                    result.Temp = entry.Value as string;
                    if (result.Temp == null) throw new InvalidDataException("TEMP value is not a string");
                }
                if (string.Equals(name, "TMP", StringComparison.OrdinalIgnoreCase))
                {
                    if (result.TmpPresent) throw new InvalidDataException("duplicate logical TMP entry");
                    result.TmpPresent = true;
                    result.Tmp = entry.Value as string;
                    if (result.Tmp == null) throw new InvalidDataException("TMP value is not a string");
                }
            }
            return result;
        }
    }

    //◆ Invariant:    Stock Runner.exe constructs the no-argument probe with no expected environment input.
    public sealed class RunnerEnvironmentProbe
    {
        private readonly EnvironmentSnapshot _environment = EnvironmentSnapshot.Capture();

        public string ProcessId() { using (Process current = Process.GetCurrentProcess()) return Number(current.Id); }
        public string CreatedUtcTicks()
        {
            using (Process current = Process.GetCurrentProcess())
                return Number(current.StartTime.ToUniversalTime().Ticks);
        }
        //◆ BoundInference:
        //◆   From:       FixtureFileHash
        //◆   Warrants:   Hash of the physical staged fixture.
        //◆   LeavesOpen: Which assembly image the CLR loaded.
        public string FixtureFileHash()
        {
            return SlimClient.Hash(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, SlimClient.FixtureFileName));
        }
        public string TempPresent() { return _environment.TempPresent ? "present" : "absent"; }
        public string TmpPresent() { return _environment.TmpPresent ? "present" : "absent"; }
        public string TempValue()
        {
            if (!_environment.TempPresent) throw new InvalidOperationException("TEMP is absent");
            return _environment.Temp;
        }
        public string TmpValue()
        {
            if (!_environment.TmpPresent) throw new InvalidOperationException("TMP is absent");
            return _environment.Tmp;
        }
        private static string Number(long value) { return value.ToString(CultureInfo.InvariantCulture); }
    }

    //◆ Scope:
    //◆   Covers:     One owned native child, its three standard pipes and tasks. Partial start without usable
    //◆               identity stays unknown.
    //◆   Excludes:   A separate Job; outer acceptance supplies containment.
    internal sealed class SlimClient
    {
        internal const string FixtureFileName = "Mega.Tests.ProviderAssumptions.Observes_FitSharpRunner.dll";
        private const string FixtureAssemblyName = "Mega.Tests.ProviderAssumptions.Observes_FitSharpRunner";
        private const string FixtureTypeName =
            "Mega.Tests.ProviderAssumptions.Observes_FitSharpRunner.RunnerEnvironmentProbe";
        private const int DialogMs = 30000, ExitMs = 10000, JoinMs = 5000, MaximumFrame = 999999;
        private const uint WaitFailed = 0xFFFFFFFF, KilledExitCode = 0xFFFFFFFF, UseStandardHandles = 0x100;
        private const uint ExtendedStartupInfo = 0x80000, NoWindow = 0x08000000, UnicodeEnvironment = 0x400;
        private const int HandleListAttribute = 0x20002;
        private readonly Action<string> _output;
        private readonly object _reportGate = new object();
        private readonly string _root;
        private string _runner, _fixture, _fixtureHash, _deployment, _command, _environment;
        private SafeWaitHandle _process;
        private AnonymousPipeServerStream _input, _stdout, _stderr;
        private int _pid;
        private long _birth;
        private Task<EnvironmentSnapshot> _dialog;
        private Task<string> _errors;
        private volatile bool _startEntered, _startReturned, _started;
        private bool _exitObserved, _forced, _dialogFailureObserved, _errorFailureObserved;
        private int _id;
        private Stopwatch _joins;

        private SlimClient(Action<string> output)
        {
            _output = output;
            _root = Path.Combine(Path.GetTempPath(), "mega-u05-" + Guid.NewGuid().ToString("N"));
        }

        internal EnvironmentSnapshot ParentBefore { get; private set; }
        internal EnvironmentSnapshot ParentAfter { get; private set; }
        internal EnvironmentSnapshot Child { get; private set; }
        internal string RequestedRoot { get; private set; }

        internal static void WithCase(bool requestPrivateRoot, Action<string> output, Action<SlimClient> assertion)
        {
            var client = new SlimClient(output);
            Exception primary = null;
            var cleanup = new List<Exception>();
            try
            {
                output("U05 owned root: " + client._root);
                client.Prepare(requestPrivateRoot);
                client.Observe();
                assertion(client);
            }
            catch (Exception failure) { primary = failure; }
            finally { Attempt(cleanup, () => client.Cleanup(cleanup)); }
            if (cleanup.Count != 0)
            {
                if (primary != null) cleanup.Insert(0, primary);
                throw new AggregateException("U05 primary/cleanup facts; evidence: " + client._root, cleanup);
            }
            if (primary != null) ExceptionDispatchInfo.Capture(primary).Throw();
            Directory.Delete(client._root, true);
        }

        private void Prepare(bool requested)
        {
            Directory.CreateDirectory(_root);
            Trace("owner " + _root);
            string deployment = Path.Combine(_root, "runner");
            Directory.CreateDirectory(deployment);
            string stock = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                ".nuget", "packages", "fitsharp", "2022.11.13", "lib", "net462");
            if (Directory.GetFiles(stock).Length != StockPins.Length)
                throw new InvalidDataException("stock Runner folder is not the pinned nine-file set");
            foreach (string pin in StockPins)
            {
                string[] pair = pin.Split(' ');
                string source = Path.Combine(stock, pair[0]);
                if (!string.Equals(Hash(source), pair[1], StringComparison.Ordinal))
                    throw new InvalidDataException("stock pin mismatch: " + pair[0]);
                CopyVerified(source, deployment);
            }
            string sourceFolder = AppDomain.CurrentDomain.BaseDirectory;
            CopyFixtureOutput(sourceFolder, deployment);
            _runner = Path.Combine(deployment, "Runner.exe");
            _fixture = Path.Combine(deployment, FixtureFileName);
            _fixtureHash = Hash(_fixture);
            ParentBefore = EnvironmentSnapshot.Capture();
            if (requested)
            {
                RequestedRoot = Path.Combine(_root, "child-temp");
                Directory.CreateDirectory(RequestedRoot);
                if (string.Equals(RequestedRoot, ParentBefore.Temp, StringComparison.Ordinal) ||
                    string.Equals(RequestedRoot, ParentBefore.Tmp, StringComparison.Ordinal))
                    throw new InvalidDataException("requested path must differ from both parent values");
            }
            TraceSnapshot("parent-before", ParentBefore);
            _deployment = deployment;
            _command = Quote(_runner) + " -r fitSharp.Slim.Service.Runner " + Quote(_fixture) + " 1";
            //◆ Invariant:    The inherited route passes no environment block, so the child inherits this host's.
            if (requested)
            {
                _environment = RequestedEnvironment(RequestedRoot);
                Trace("requested " + Text(RequestedRoot));
            }
        }

        //◆ Precondition: The host's environment names are distinct ignoring case and hold no '=' or NUL.
        private static string RequestedEnvironment(string root)
        {
            var values = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables())
                values.Add((string)entry.Key, (string)entry.Value);
            values.Remove("TEMP");
            values.Remove("TMP");
            values.Add("TEMP", root);
            values.Add("TMP", root);
            var block = new StringBuilder();
            foreach (KeyValuePair<string, string> value in values)
            {
                if (value.Key.Length == 0 || value.Key.IndexOf('=') >= 0 || value.Key.IndexOf('\0') >= 0 ||
                    value.Value.IndexOf('\0') >= 0)
                    throw new InvalidDataException("an inherited environment entry cannot be written to a block");
                block.Append(value.Key).Append('=').Append(value.Value).Append('\0');
            }
            return block.ToString();
        }

        private void Observe()
        {
            _dialog = Task.Run(() => Dialog());
            try
            {
                if (!_dialog.Wait(DialogMs)) throw new TimeoutException("the original 30-second dialog bound elapsed");
                Child = _dialog.GetAwaiter().GetResult();
            }
            catch (AggregateException failure)
            {
                _dialogFailureObserved = true;
                ExceptionDispatchInfo.Capture(failure.InnerException ?? failure).Throw();
                throw;
            }
            if (!Exited(ExitMs))
                throw new TimeoutException("stock Runner did not exit within 10 seconds");
            _exitObserved = true;
            uint code;
            if (!GetExitCodeProcess(_process, out code)) throw new Win32Exception();
            Trace("runner-exit " + Number(unchecked((int)code)));
            if (code != 0) throw new InvalidDataException("stock Runner exit was not zero");
            _joins = Stopwatch.StartNew();
            if (!Join(_errors, RemainingJoin())) throw new TimeoutException("stderr did not join within five seconds");
            _errorFailureObserved = true;
            Trace("stderr " + Text(_errors.GetAwaiter().GetResult()));
            ParentAfter = EnvironmentSnapshot.Capture();
            TraceSnapshot("parent-after", ParentAfter);
        }

        private EnvironmentSnapshot Dialog()
        {
            _startEntered = true;
            try { Start(); }
            finally { _startReturned = true; }
            int pid = _pid;
            long birth = _birth;
            Trace("runner " + Number(pid) + " " + Number(birth));
            _errors = new StreamReader(_stderr, Console.OutputEncoding).ReadToEndAsync();
            Stream input = _input, output = _stdout;
            var banner = new StringBuilder();
            int next;
            while ((next = output.ReadByte()) != '\n')
            {
                if (next < 0 || banner.Length >= 128)
                    throw new InvalidDataException("invalid or missing Slim handshake");
                banner.Append((char)next);
            }
            Trace("handshake " + banner);
            if (!string.Equals(banner.ToString().TrimEnd('\r'), "Slim -- V0.5", StringComparison.Ordinal))
                throw new InvalidDataException("unexpected stock Slim handshake");
            string made = Exchange(input, output, "make", "environment", FixtureTypeName);
            if (!string.Equals(made, "OK", StringComparison.Ordinal))
                throw new InvalidDataException("fixture make failed");
            string childPid = Call(input, output, "ProcessId"), childBirth = Call(input, output, "CreatedUtcTicks");
            string fixtureHash = Call(input, output, "FixtureFileHash");
            using (Process current = Process.GetCurrentProcess())
                if (pid == current.Id) throw new InvalidDataException("the child identity equals the test host");
            if (childPid != Number(pid) || childBirth != Number(birth) || fixtureHash != _fixtureHash)
                throw new InvalidDataException("child identity/staged fixture file did not match");
            Trace("child-identity-confirmed " + childPid + " " + childBirth);
            Trace("child-fixture-file-hash " + fixtureHash);
            var observed = new EnvironmentSnapshot
            {
                TempPresent = Present(Call(input, output, "TempPresent")),
                TmpPresent = Present(Call(input, output, "TmpPresent")),
            };
            if (observed.TempPresent) observed.Temp = Call(input, output, "TempValue");
            if (observed.TmpPresent) observed.Tmp = Call(input, output, "TmpValue");
            TraceSnapshot("child", observed);
            Send(input, "bye");
            Trace("bye-sent");
            _input.Dispose();
            return observed;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Create the child natively over three anonymous pipes whose stdin end this client writes as
        //◇               raw bytes.
        //◇   Because:    Under console code page 65001 a .NET Framework Process.Start writes a UTF-8 byte-order mark
        //◇               to redirected stdin before the first request, and stock Runner.exe then exits 1.
        //◆ Invariant:    The child inherits only its three standard handles. Their inheritable client ends live until
        //◆               creation returns; no other launch in this host overlaps that window.
        private void Start()
        {
            IntPtr list = Marshal.AllocHGlobal(IntPtr.Size * 3), attributes = IntPtr.Zero, environment = IntPtr.Zero;
            bool initialized = false;
            try
            {
                _input = new AnonymousPipeServerStream(PipeDirection.Out, HandleInheritability.Inheritable);
                _stdout = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.Inheritable);
                _stderr = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.Inheritable);
                IntPtr[] inherited =
                {
                    _input.ClientSafePipeHandle.DangerousGetHandle(),
                    _stdout.ClientSafePipeHandle.DangerousGetHandle(),
                    _stderr.ClientSafePipeHandle.DangerousGetHandle(),
                };
                Marshal.Copy(inherited, 0, list, inherited.Length);
                IntPtr size = IntPtr.Zero;
                InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref size);
                attributes = Marshal.AllocHGlobal(size);
                if (!InitializeProcThreadAttributeList(attributes, 1, 0, ref size)) throw new Win32Exception();
                initialized = true;
                if (!UpdateProcThreadAttribute(attributes, 0, (IntPtr)HandleListAttribute, list,
                    (IntPtr)(IntPtr.Size * inherited.Length), IntPtr.Zero, IntPtr.Zero))
                    throw new Win32Exception();
                var info = new StartupInfoEx();
                info.StartupInfo.cb = Marshal.SizeOf(typeof(StartupInfoEx));
                info.StartupInfo.dwFlags = UseStandardHandles;
                info.StartupInfo.hStdInput = inherited[0];
                info.StartupInfo.hStdOutput = inherited[1];
                info.StartupInfo.hStdError = inherited[2];
                info.lpAttributeList = attributes;
                uint flags = ExtendedStartupInfo | NoWindow;
                //◆ Invariant:    The marshaller adds the block's final NUL.
                if (_environment != null)
                {
                    environment = Marshal.StringToHGlobalUni(_environment);
                    flags |= UnicodeEnvironment;
                }
                ProcessInformation created;
                if (!CreateProcess(_runner, new StringBuilder(_command), IntPtr.Zero, IntPtr.Zero, true, flags,
                    environment, _deployment, ref info, out created))
                    throw new Win32Exception();
                CloseHandle(created.hThread);
                _process = new SafeWaitHandle(created.hProcess, true);
                _pid = created.dwProcessId;
                _started = true;
            }
            finally
            {
                if (initialized) DeleteProcThreadAttributeList(attributes);
                if (attributes != IntPtr.Zero) Marshal.FreeHGlobal(attributes);
                if (environment != IntPtr.Zero) Marshal.FreeHGlobal(environment);
                Marshal.FreeHGlobal(list);
                if (_input != null) _input.DisposeLocalCopyOfClientHandle();
                if (_stdout != null) _stdout.DisposeLocalCopyOfClientHandle();
                if (_stderr != null) _stderr.DisposeLocalCopyOfClientHandle();
            }
            long born, unusedExit, unusedKernel, unusedUser;
            if (!GetProcessTimes(_process, out born, out unusedExit, out unusedKernel, out unusedUser))
                throw new Win32Exception();
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Convert the creation time through local time, as Process.StartTime does.
            //◇   Because:    The probe reports its own birth that way, so both sides compare one conversion.
            _birth = DateTime.FromFileTime(born).ToUniversalTime().Ticks;
        }

        private bool Exited(int milliseconds)
        {
            uint state = WaitForSingleObject(_process, (uint)milliseconds);
            if (state == WaitFailed) throw new Win32Exception();
            return state == 0;
        }

        private void Cleanup(List<Exception> failures)
        {
            if (_joins == null) _joins = Stopwatch.StartNew();
            if (_started) EndProcess(failures);
            if (_dialog != null) Attempt(failures, () =>
            {
                if (!Join(_dialog, RemainingJoin()))
                    throw new TimeoutException("the owned start/dialog task remains active");
                if (_dialog.IsFaulted && !_dialogFailureObserved) throw _dialog.Exception;
            });
            if (_started && !_exitObserved) EndProcess(failures);
            if (_startEntered && (!_startReturned || !_started))
                failures.Add(new InvalidOperationException(
                    "Start published no usable ownership: exit UNESTABLISHED; outer Job drainage is required"));
            if (_errors != null) Attempt(failures, () =>
            {
                if (!Join(_errors, RemainingJoin())) throw new TimeoutException("owned stderr read remains active");
                if (_errors.IsFaulted && !_errorFailureObserved) throw _errors.Exception;
            });
            bool dialogJoined = _dialog == null || _dialog.IsCompleted;
            bool errorsJoined = _errors == null || _errors.IsCompleted;
            if ((!_started || _exitObserved) && dialogJoined && errorsJoined)
            {
                if (_input != null) Attempt(failures, () => _input.Dispose());
                if (_stdout != null) Attempt(failures, () => _stdout.Dispose());
                if (_stderr != null) Attempt(failures, () => _stderr.Dispose());
                if (_process != null) Attempt(failures, () => _process.Dispose());
            }
            if (_forced) failures.Add(new InvalidOperationException(
                "inner child termination was adverse cleanup, never normal completion"));
            Attempt(failures, () => Trace("cleanup exitObserved=" + _exitObserved + " dialogJoined=" + dialogJoined +
                " stderrJoined=" + errorsJoined + " innerForced=" + _forced + " failures=" + Number(failures.Count)));
        }

        private void EndProcess(List<Exception> failures)
        {
            bool live = true;
            Attempt(failures, () => { live = !Exited(0); _exitObserved = !live; });
            if (live && !_forced)
            {
                _forced = true;
                Attempt(failures, () => Trace("inner-termination-attempt exact retained process handle"));
                Attempt(failures, () => { if (!TerminateProcess(_process, KilledExitCode)) throw new Win32Exception(); });
            }
            if (!_exitObserved) Attempt(failures, () =>
            {
                _exitObserved = Exited(RemainingJoin());
                if (!_exitObserved) throw new TimeoutException("exact owned child exit remains unestablished");
            });
        }

        private int RemainingJoin()
        {
            return Math.Max(0, JoinMs - (int)Math.Min(JoinMs, _joins.ElapsedMilliseconds));
        }
        private static bool Join(Task task, int milliseconds)
        {
            try { return task.Wait(milliseconds); }
            catch (AggregateException) { return task.IsCompleted; }
        }
        private static void Attempt(List<Exception> failures, Action release)
        {
            try { release(); }
            catch (Exception failure) { failures.Add(failure); }
        }
        private void TraceSnapshot(string prefix, EnvironmentSnapshot value)
        {
            Trace(prefix + " TEMP " + (value.TempPresent ? "present " + Text(value.Temp) : "absent") +
                " TMP " + (value.TmpPresent ? "present " + Text(value.Tmp) : "absent"));
        }
        private void Trace(string value)
        {
            lock (_reportGate)
            {
                File.AppendAllText(Path.Combine(_root, "transcript.txt"), value + Environment.NewLine,
                    new UTF8Encoding(false));
                _output(value);
            }
        }
        private static string Text(string value)
        {
            return value == null ? "null" : "utf8-base64:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(value));
        }
        private static string Number(long value) { return value.ToString(CultureInfo.InvariantCulture); }
        private static bool Present(string value)
        {
            if (value == "present") return true;
            if (value == "absent") return false;
            throw new InvalidDataException("presence query returned neither present nor absent");
        }
        private string Call(Stream input, Stream output, string method)
        {
            return Exchange(input, output, "call", "environment", method);
        }
        private string Exchange(Stream input, Stream output, params string[] command)
        {
            string id = "u05-" + Number(++_id);
            var instruction = new List<string> { id };
            instruction.AddRange(command);
            Send(input, List(new[] { List(instruction) }));
            string header = Encoding.ASCII.GetString(Read(output, 7));
            int size;
            if (header[6] != ':' || !int.TryParse(header.Substring(0, 6), NumberStyles.None,
                CultureInfo.InvariantCulture, out size) || size < 0 || size > MaximumFrame)
                throw new InvalidDataException("invalid Slim frame header");
            string raw = new UTF8Encoding(false, true).GetString(Read(output, size));
            Trace("reply " + id + " " + Text(raw));
            List<string> outer = Parse(raw);
            if (outer.Count != 1) throw new InvalidDataException("expected one Slim result");
            List<string> pair = Parse(outer[0]);
            if (pair.Count != 2 || pair[0] != id || pair[1].StartsWith("__EXCEPTION__", StringComparison.Ordinal))
                throw new InvalidDataException("Slim result identity/shape/fixture call failed");
            return pair[1];
        }
        private static void Send(Stream input, string message)
        {
            byte[] body = Encoding.UTF8.GetBytes(message);
            if (body.Length > MaximumFrame)
                throw new InvalidDataException("Slim request exceeds six-digit framing");
            byte[] header = Encoding.ASCII.GetBytes(body.Length.ToString("D6", CultureInfo.InvariantCulture) + ":");
            var frame = new byte[header.Length + body.Length];
            Buffer.BlockCopy(header, 0, frame, 0, header.Length);
            Buffer.BlockCopy(body, 0, frame, header.Length, body.Length);
            input.Write(frame, 0, frame.Length);
            input.Flush();
        }
        private static byte[] Read(Stream output, int count)
        {
            var bytes = new byte[count];
            int at = 0;
            while (at < count)
            {
                int read = output.Read(bytes, at, count - at);
                if (read == 0) throw new EndOfStreamException("Slim output ended before its frame completed");
                at += read;
            }
            return bytes;
        }
        private static string List(IEnumerable<string> values)
        {
            var items = new List<string>(values);
            var text = new StringBuilder("[")
                .Append(items.Count.ToString("D6", CultureInfo.InvariantCulture)).Append(':');
            foreach (string item in items)
                text.Append(item.Length.ToString("D6", CultureInfo.InvariantCulture))
                    .Append(':').Append(item).Append(':');
            return text.Append(']').ToString();
        }
        private static List<string> Parse(string list)
        {
            int count;
            if (list.Length < 9 || list[0] != '[' || list[7] != ':' || list[list.Length - 1] != ']' ||
                !int.TryParse(list.Substring(1, 6), NumberStyles.None, CultureInfo.InvariantCulture, out count) ||
                count < 0 || count > list.Length / 8)
                throw new InvalidDataException("invalid Slim list");
            int at = 8;
            var result = new List<string>();
            for (int i = 0; i < count; i++)
            {
                int length;
                if (at > list.Length - 7 || list[at + 6] != ':' || !int.TryParse(list.Substring(at, 6),
                    NumberStyles.None, CultureInfo.InvariantCulture, out length) || length < 0 ||
                    length > list.Length - at - 8 || list[at + 7 + length] != ':')
                    throw new InvalidDataException("invalid Slim item length");
                result.Add(list.Substring(at + 7, length));
                at += length + 8;
            }
            if (at != list.Length - 1) throw new InvalidDataException("trailing Slim list bytes");
            return result;
        }

        //◆ Invariant:    Stage the complete resolved SDK output set. Compiler/provenance and CLR reference checks
        //◆               remain separate proof.
        private void CopyFixtureOutput(string sourceFolder, string deployment)
        {
            var ownOutput = new DirectoryInfo(sourceFolder);
            if (ownOutput.Name != "Observes_FitSharpRunner.Tests" || ownOutput.Parent == null ||
                ownOutput.Parent.Name != "bin" || ownOutput.Parent.Parent == null)
                throw new InvalidDataException("fixture is not in its configured SDK output directory");
            string sourceFixture = Path.Combine(ownOutput.FullName, FixtureFileName);
            string manifest = Path.Combine(ownOutput.Parent.Parent.FullName, "manifest", FixtureAssemblyName + ".txt");
            var expected = new HashSet<string>(StringComparer.Ordinal) { FixtureFileName, FixtureFileName + ".config" };
            int assemblyLines = 0, outputLines = 0, packageLines = 0;
            foreach (string line in File.ReadAllLines(manifest))
            {
                if (line.StartsWith("assembly=", StringComparison.Ordinal))
                {
                    assemblyLines++;
                    if (line.Substring(9) != FixtureAssemblyName)
                        throw new InvalidDataException("manifest assembly is not this provider fixture");
                }
                else if (line.StartsWith("output=", StringComparison.Ordinal))
                {
                    outputLines++;
                    if (!string.Equals(Path.GetFullPath(line.Substring(7)), sourceFixture,
                        StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("manifest output is not this configured fixture");
                }
                else if (line.StartsWith("projectreference=", StringComparison.Ordinal))
                    throw new InvalidDataException("provider fixture cannot carry a project dependency");
                else if (line.StartsWith("packagecopy=", StringComparison.Ordinal))
                {
                    string[] fields = line.Substring(12).Split('|');
                    if (fields.Length != 7 || fields[4] != "runtime" || fields[6] != "" ||
                        string.IsNullOrEmpty(fields[5]) || fields[5] != Path.GetFileName(fields[5]) ||
                        fields[5].IndexOf('/') >= 0 || fields[5].IndexOf('\\') >= 0 ||
                        fields[5].StartsWith("Mega.", StringComparison.OrdinalIgnoreCase) || !expected.Add(fields[5]))
                        throw new InvalidDataException("manifest runtime destination is nested, duplicate or foreign");
                    packageLines++;
                }
            }
            if (assemblyLines != 1 || outputLines != 1 || packageLines == 0)
                throw new InvalidDataException("fixture manifest lacks its unique output and resolved runtime closure");
            if (Directory.GetDirectories(ownOutput.FullName).Length != 0)
                throw new InvalidDataException("a nested fixture output cannot be silently dropped");
            string[] files = Directory.GetFiles(ownOutput.FullName);
            if (files.Length != expected.Count)
                throw new InvalidDataException("fixture output membership differs from its generated resolved set");
            var distinct = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string file in files)
            {
                string name = Path.GetFileName(file);
                if (!expected.Contains(name) || !distinct.Add(name))
                    throw new InvalidDataException("fixture output has an unexpected or case-duplicate file");
                if (File.Exists(Path.Combine(deployment, name)))
                    throw new InvalidDataException("fixture output collides with a stock Runner file");
                CopyVerified(file, deployment);
            }
            Trace("fixture-manifest " + manifest + " " + Hash(manifest) + " files=" + Number(files.Length));
        }
        private void CopyVerified(string source, string deployment)
        {
            string target = Path.Combine(deployment, Path.GetFileName(source));
            string digest = Hash(source);
            if (File.Exists(target))
            {
                if (Hash(target) != digest)
                    throw new InvalidDataException("conflicting deployment filename: " + target);
            }
            else File.Copy(source, target);
            if (Hash(target) != digest) throw new InvalidDataException("deployment bytes changed: " + target);
            Trace("deployed " + target + " " + digest);
        }
        internal static string Hash(string path)
        {
            using (var file = File.OpenRead(path))
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLowerInvariant();
        }
        private static string Quote(string path)
        {
            if (path.IndexOf('"') >= 0 || path.EndsWith("\\", StringComparison.Ordinal))
                throw new InvalidDataException("fixture argument is not a file path");
            return "\"" + path + "\"";
        }

        //◆ Precondition: Use the complete pinned stock 2022.11.13 lib/net462 set with hashes before and after copying.
        private static readonly string[] StockPins =
        {
            "Runner.exe 4cda930f2caf06438bc6023464b89478a58fe890c5225b418e955f16f265892b",
            "RunnerW.exe 24550bfbe58815b7389d8e055ade5dc78dcf0b507aff7148430e2f78c52c703c",
            "dbfit.dll 5a77c56d162dc85b1a43c8a54bb67bb266293afca6e8ff7de36d683a6f12fee8",
            "dbfit.mysql.dll 0564a808b5dccf9b79cc1044bfc8f35548b7ae332a3337ea1736fdf4c3bd8b43",
            "dbfit.oracle.dll d6fb8b32ef72a307ab52df2a8ee8e9aa5621a7637de6ae4d983b5498ccd46544",
            "dbfit.sqlserver.dll " +
                "4e281c24ff290504d12698c7be62cf3a63dfcaf550d3c74337b3d508998b7b6b",
            "dbfit.sybase.dll 4a13e49886b0b37a0fcd1226a76ccc01108168c93b210ad2070dbb065d9e2be1",
            "fit.dll 830367c5156ad9fb4447cf8fe19aec6c9fbd8b2ee67cbfe41a8e0759f755b4da",
            "fitSharp.dll a5576b9c036bf041a21f74293081f3d87c5adc661f4581149051440fdae7e6e9",
        };

        [StructLayout(LayoutKind.Sequential)]
        private struct StartupInfo
        {
            public int cb;
            public IntPtr lpReserved, lpDesktop, lpTitle;
            public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute;
            public uint dwFlags;
            public short wShowWindow, cbReserved2;
            public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct StartupInfoEx
        {
            public StartupInfo StartupInfo;
            public IntPtr lpAttributeList;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ProcessInformation
        {
            public IntPtr hProcess, hThread;
            public int dwProcessId, dwThreadId;
        }

        [DllImport("kernel32.dll", EntryPoint = "CreateProcessW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CreateProcess(string applicationName, StringBuilder commandLine,
            IntPtr processAttributes, IntPtr threadAttributes, bool inheritHandles, uint creationFlags,
            IntPtr environment, string currentDirectory, ref StartupInfoEx startupInfo,
            out ProcessInformation processInformation);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool InitializeProcThreadAttributeList(IntPtr list, int count, int flags, ref IntPtr size);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool UpdateProcThreadAttribute(IntPtr list, uint flags, IntPtr attribute, IntPtr value,
            IntPtr size, IntPtr previous, IntPtr returnSize);

        [DllImport("kernel32.dll")]
        private static extern void DeleteProcThreadAttributeList(IntPtr list);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(SafeWaitHandle handle, uint milliseconds);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetExitCodeProcess(SafeWaitHandle process, out uint exitCode);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool TerminateProcess(SafeWaitHandle process, uint exitCode);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetProcessTimes(SafeWaitHandle process, out long creation, out long exit,
            out long kernel, out long user);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);
    }
}
