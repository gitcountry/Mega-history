//◆ Scope: Starts and identifies the Playwright driver and retains its custody through observed exit.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;
using Microsoft.Playwright;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal sealed partial class ChromeProvider
    {

        //◇ CiteReliedOnFact:
        //◇   Source:     Windows process creation time
        //◇   Fact:       Read FILETIME from the retained process handle; this matches B1’s exact birth coordinate.
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(int desiredAccess, bool inheritHandle, int processId);

        [DllImport("kernel32.dll", EntryPoint = "GetProcessTimes", SetLastError = true)]
        private static extern bool GetProcessTimes(IntPtr process, out long creation, out long exit, out long kernel, out long user);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);

        [DllImport("kernel32.dll")]
        private static extern int GetCurrentProcessId();

        //◆ Invariant:    Identify the driver while CreateAsync is pending. A wedged start may never yield an SDK
        //◆               object. A late result stays for cleanup.
        //◆ Duty:
        //◆   Actor:      Provider
        //◆   Do:         Restore admission environment immediately after synchronous submission, even on failure.
        //◆               Remove the staging directory unless retained custody owns it; only retirement may resume an
        //◆               unfinished handshake.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use the existing serialized create phase.
        //◇   Because:    Only one provider start can reach driver creation.
        private ProviderStatus StartDriver(string asset, MonotonicCut cut, CancellationToken cancellation, out IPlaywright driver, out string providerCode)
        {
            driver = null;
            providerCode = null;
            OwnedScope scope;
            lock (_gate)
            {
                if (_retired) { providerCode = "provider-retired"; return ProviderStatus.Failed; }
                driver = _driver;
                if (driver != null) return ProviderStatus.Done;
                scope = _scope;
            }
            Task<IPlaywright> starting;
            string staged = null;
            try
            {
                staged = StageWitnessDirectory();
                if (staged == null)
                {
                    providerCode = "witness-stage-refused";
                    return ProviderStatus.Failed;
                }
                string priorOptions = Environment.GetEnvironmentVariable(NodeOptionsVariable);
                string priorAdmission = Environment.GetEnvironmentVariable(WitnessVariable);
                bool admissionSet = false;
                bool optionsSet = false;
                //◆ Invariant:    This scope is the whole lifetime of the staged process environment: it ends at the
                //◆               submission that inherits it, before identification waits on the same cut.
                try
                {
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Transfer channel custody before synchronous CreateAsync submission.
                    //◇   Because:    Submission may spend the whole cut before any identification step runs.
                    Environment.SetEnvironmentVariable(WitnessVariable, Admission(staged, asset, priorOptions, cut));
                    admissionSet = true;
                    Environment.SetEnvironmentVariable(NodeOptionsVariable, Required(priorOptions, asset));
                    optionsSet = true;
                    //◆ Invariant:    Submission is this start’s first irreversible act and consumes the sole attempt.
                    //◆               Admit it on the original cut and token after staging, so an elapsed or withdrawn
                    //◆               start submits no driver, retains no custody and leaves its stage to drain.
                    Ended admission = Admitted(cut, cancellation);
                    if (admission != Ended.Completed) return Unsettled(admission, "driver-not-admitted", ref providerCode);
                    Retain(new DriverCustody(staged));
                    lock (_gate) _driverCreated = true;
                    starting = Run(() => Playwright.CreateAsync());
                    lock (_gate) _startingDriver = starting;
                }
                finally
                {
                    try
                    {
                        if (optionsSet) Environment.SetEnvironmentVariable(NodeOptionsVariable, priorOptions);
                    }
                    finally
                    {
                        if (admissionSet) Environment.SetEnvironmentVariable(WitnessVariable, priorAdmission);
                    }
                }
                Identify(scope, cut, cancellation);
            }
            finally { ReleaseStagedWitness(staged); }
            Ended ended = Await(starting, cut, cancellation);
            if (ended != Ended.Completed) return Unsettled(ended, "driver", ref providerCode);
            if (starting.Status != TaskStatus.RanToCompletion || starting.Result == null)
            {
                providerCode = "driver:" + Describe(starting.Exception);
                return ProviderStatus.Failed;
            }
            lock (_gate)
            {
                if (_retired) { providerCode = "provider-retired"; return ProviderStatus.Failed; }
                _driver = starting.Result;
                _startingDriver = null;
            }
            driver = starting.Result;
            return ProviderStatus.Done;
        }

        //◆ Precondition: Adopt only the uniquely authenticated announcement for this start. PID, image, parentage and
        //◆               timing cannot authenticate it.
        //◆ BoundInference:
        //◆   From:       B1 adoption
        //◆   Warrants:   B1 now holds this exact pin. Every other path retains the reached custody phase and owes a
        //◆               truthful exit; unidentified candidates grant no stop authority.
        private void Identify(OwnedScope scope, MonotonicCut cut, CancellationToken cancellation)
        {
            if (scope == null) { RecordDriverIdentity("scope-unknown"); return; }
            DriverCustody custody;
            lock (_gate)
            {
                custody = _custody;
                if (custody == null || custody.Witness == null) { RecordDriverIdentity("channel-unavailable"); return; }
                if (_custodyBusy) { RecordDriverIdentity("custody-busy"); return; }
                _custodyBusy = true;
            }
            try
            {
                if (IdentifyOnce(custody, cut, cancellation) != Reached.Established) return;
                if (Admitted(cut, cancellation) != Ended.Completed) { RecordDriverIdentity("register-not-admitted"); return; }
                RegisterResult adopted;
                try { adopted = _processes.Register(new RegisterRequest(scope, custody.Pid, custody.Birth, cut), cancellation); }
                catch (Exception failure) { RecordDriverIdentity("register:" + Describe(failure)); return; }
                if (adopted == null || adopted.Status != RegisterStatus.Registered || adopted.Process == null)
                {
                    RecordDriverIdentity("register:" + (adopted == null ? "none" : adopted.Status.ToString()));
                    return;
                }
                lock (_gate) _driverProcess = adopted.Process;
                RecordDriverIdentity("registered");
                ReleaseCustody(custody);
            }
            finally
            {
                lock (_gate) _custodyBusy = false;
            }
        }

        //◆ Invariant:    Initial identification may await announcement and answer within its original cut. Retirement
        //◆               instead resumes one phase without waiting.
        private Reached IdentifyOnce(DriverCustody custody, MonotonicCut cut, CancellationToken cancellation)
        {
            if (custody.Pin == IntPtr.Zero)
            {
                int pid;
                string secret;
                Reached announced = AwaitAnnounce(custody.Witness, cut, cancellation, out pid, out secret);
                if (announced != Reached.Established) return announced;
                Reached pinned = Pinned(custody, pid, secret);
                if (pinned != Reached.Established) return pinned;
            }
            Reached issued = Issued(custody);
            if (issued != Reached.Established) return issued;
            Reached answered = AwaitResponse(custody.Witness, custody.Pid, custody.Secret, custody.Nonce, custody.Challenge, cut, cancellation);
            if (answered != Reached.Established) return answered;
            return Confirmed(custody);
        }

        //◆ Invariant:    Skip established phases. Issue the challenge in the pin’s pass; read its answer on a later
        //◆               look.
        private Reached IdentifyStep(DriverCustody custody)
        {
            if (custody.Pin == IntPtr.Zero)
            {
                int announcers = Announcers(custody.Witness);
                if (announcers == Unreadable) { RecordDriverIdentity("announcers-unreadable"); return Reached.Refused; }
                if (announcers > 1) { RecordDriverIdentity("announcer-collision"); return Reached.Refused; }
                int pid;
                string secret;
                if (!ReadAnnounce(Path.Combine(custody.Witness, "announce.json"), out pid, out secret)) return Reached.Pending;
                Reached pinned = Pinned(custody, pid, secret);
                if (pinned != Reached.Established) return pinned;
            }
            Reached issued = Issued(custody);
            if (issued != Reached.Established) return issued;
            string text = ResponseText(custody.Witness);
            if (string.IsNullOrEmpty(text)) return Reached.Pending;
            if (!Verified(text, custody.Pid, custody.Secret, custody.Nonce, custody.Challenge))
            {
                RecordDriverIdentity("response-unverified");
                return Reached.Refused;
            }
            return Confirmed(custody);
        }

        //◆ Invariant:    Pin the announced process and read its birth before issuing a challenge. The pin by itself
        //◆               gives no identity or authority.
        private Reached Pinned(DriverCustody custody, int pid, string secret)
        {
            IntPtr candidate = OpenProcess(Synchronize | ProcessQueryLimitedInformation, false, pid);
            if (candidate == IntPtr.Zero)
            {
                RecordDriverIdentity("pin-refused:" + Marshal.GetLastWin32Error().ToString(CultureInfo.InvariantCulture));
                return Reached.Pending;
            }
            long creation;
            long exited;
            long kernel;
            long user;
            if (!GetProcessTimes(candidate, out creation, out exited, out kernel, out user))
            {
                RecordDriverIdentity("birth-unread:" + Marshal.GetLastWin32Error().ToString(CultureInfo.InvariantCulture));
                CloseHandle(candidate);
                return Reached.Pending;
            }
            lock (_gate)
            {
                custody.Pin = candidate;
                custody.Pid = pid;
                custody.Secret = secret;
                custody.Birth = new DateTimeOffset(DateTime.FromFileTimeUtc(creation), TimeSpan.Zero);
            }
            return Reached.Established;
        }

        //◆ Invariant:    Issue one challenge and retain it exactly. Re-entry must reuse the same challenge.
        private Reached Issued(DriverCustody custody)
        {
            if (custody.Challenge != null) return Reached.Established;
            string nonce = Unguessable();
            string challenge = Unguessable();
            if (nonce == null || challenge == null) { RecordDriverIdentity("challenge-unavailable"); return Reached.Pending; }
            try { File.WriteAllText(Path.Combine(custody.Witness, "challenge.json"), ChallengeDocument(nonce, challenge)); }
            catch (Exception failure) { RecordDriverIdentity("challenge:" + Describe(failure)); return Reached.Pending; }
            lock (_gate)
            {
                custody.Nonce = nonce;
                custody.Challenge = challenge;
            }
            return Reached.Established;
        }

        //◆ Invariant:    Authentication requires the unique holder’s verified post-pin answer before adoption. Release
        //◆               the channel when its purpose ends; the pin outlives it.
        private Reached Confirmed(DriverCustody custody)
        {
            int announcers = Announcers(custody.Witness);
            if (announcers == Unreadable) { RecordDriverIdentity("announcers-unreadable"); return Reached.Refused; }
            if (announcers != 1) { RecordDriverIdentity("announcer-collision"); return Reached.Refused; }
            lock (_gate) custody.Authenticated = true;
            ReleaseWitness(custody);
            return Reached.Established;
        }

        private enum Reached { Established, Pending, Refused }

        private Reached AwaitAnnounce(string staged, MonotonicCut cut, CancellationToken cancellation, out int pid, out string secret)
        {
            pid = 0;
            secret = null;
            string announce = Path.Combine(staged, "announce.json");
            while (true)
            {
                if (Admitted(cut, cancellation) != Ended.Completed) { RecordDriverIdentity("announce-not-admitted"); return Reached.Pending; }
                int announcers = Announcers(staged);
                if (announcers == Unreadable) { RecordDriverIdentity("announcers-unreadable"); return Reached.Refused; }
                if (announcers > 1) { RecordDriverIdentity("announcer-collision"); return Reached.Refused; }
                if (ReadAnnounce(announce, out pid, out secret)) return Reached.Established;
                CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                if (end != CutEnd.None)
                {
                    RecordDriverIdentity(end == CutEnd.Expired ? "announce-expired" : "announce-withdrawn");
                    return Reached.Pending;
                }
                Pause(WitnessPoll, cut, cancellation);
            }
        }

        //◆ Invariant:    Announcement must name this parent and the staged interpreter. Those checks alone do not
        //◆               authenticate the candidate.
        private bool ReadAnnounce(string announce, out int pid, out string secret)
        {
            pid = 0;
            secret = null;
            string text;
            try { text = File.Exists(announce) ? File.ReadAllText(announce) : null; }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            if (string.IsNullOrEmpty(text)) return false;
            try
            {
                using (JsonDocument document = JsonDocument.Parse(text))
                {
                    JsonElement root = document.RootElement;
                    JsonElement announced;
                    JsonElement parent;
                    JsonElement image;
                    JsonElement key;
                    if (root.ValueKind != JsonValueKind.Object
                        || !root.TryGetProperty("pid", out announced) || !announced.TryGetInt32(out pid) || pid <= 0
                        || !root.TryGetProperty("ppid", out parent) || parent.ValueKind != JsonValueKind.Number
                        || !root.TryGetProperty("execPath", out image) || image.ValueKind != JsonValueKind.String
                        || !root.TryGetProperty("secret", out key) || key.ValueKind != JsonValueKind.String) return false;
                    int announcedParent;
                    if (!parent.TryGetInt32(out announcedParent) || announcedParent != OwnProcessId()) return false;
                    string interpreter = DriverInterpreter();
                    if (interpreter == null || !string.Equals(Path.GetFullPath(image.GetString()), interpreter, StringComparison.OrdinalIgnoreCase)) return false;
                    secret = key.GetString();
                    return !string.IsNullOrEmpty(secret);
                }
            }
            catch (JsonException) { return false; }
            catch (ArgumentException) { return false; }
        }

        private Reached AwaitResponse(string staged, int pid, string secret, string nonce, string challenge, MonotonicCut cut, CancellationToken cancellation)
        {
            while (true)
            {
                if (Admitted(cut, cancellation) != Ended.Completed) { RecordDriverIdentity("response-not-admitted"); return Reached.Pending; }
                string text = ResponseText(staged);
                if (!string.IsNullOrEmpty(text))
                {
                    if (Verified(text, pid, secret, nonce, challenge)) return Reached.Established;
                    RecordDriverIdentity("response-unverified");
                    return Reached.Refused;
                }
                CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                if (end != CutEnd.None)
                {
                    RecordDriverIdentity(end == CutEnd.Expired ? "response-expired" : "response-withdrawn");
                    return Reached.Pending;
                }
                Pause(WitnessPoll, cut, cancellation);
            }
        }

        private static string ResponseText(string staged)
        {
            try
            {
                string response = Path.Combine(staged, "response.json");
                return File.Exists(response) ? File.ReadAllText(response) : null;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (ArgumentException) { return null; }
        }

        private bool Verified(string text, int pid, string secret, string nonce, string challenge)
        {
            try
            {
                using (JsonDocument document = JsonDocument.Parse(text))
                {
                    JsonElement root = document.RootElement;
                    JsonElement answered;
                    JsonElement proof;
                    int responder;
                    if (root.ValueKind != JsonValueKind.Object
                        || !root.TryGetProperty("pid", out answered) || !answered.TryGetInt32(out responder) || responder != pid
                        || !root.TryGetProperty("mac", out proof) || proof.ValueKind != JsonValueKind.String) return false;
                    return Equal(proof.GetString(), Authentication(secret, pid, nonce, challenge));
                }
            }
            catch (JsonException) { return false; }
            catch (ArgumentException) { return false; }
        }

        private static string Authentication(string secret, int pid, string nonce, string challenge)
        {
            byte[] key = Encoding.UTF8.GetBytes(secret);
            byte[] message = Encoding.UTF8.GetBytes(pid.ToString(CultureInfo.InvariantCulture) + "|" + nonce + "|" + challenge);
            using (var authentication = new System.Security.Cryptography.HMACSHA256(key))
            {
                return Hexadecimal(authentication.ComputeHash(message));
            }
        }

        private static bool Equal(string answered, string expected)
        {
            if (answered == null || expected == null || answered.Length != expected.Length) return false;
            int difference = 0;
            for (int at = 0; at < expected.Length; at++) difference |= answered[at] ^ expected[at];
            return difference == 0;
        }

        private static string Hexadecimal(byte[] bytes)
        {
            var text = new StringBuilder(bytes.Length * 2);
            foreach (byte each in bytes) text.Append(each.ToString("x2", CultureInfo.InvariantCulture));
            return text.ToString();
        }

        private static string Unguessable()
        {
            try
            {
                var bytes = new byte[32];
                using (var source = new System.Security.Cryptography.RNGCryptoServiceProvider())
                {
                    source.GetBytes(bytes);
                }
                return Hexadecimal(bytes);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static int Announcers(string staged)
        {
            try
            {
                int announced = File.Exists(Path.Combine(staged, "announce.json")) ? 1 : 0;
                foreach (string collision in Directory.EnumerateFiles(staged, "collision-*.json")) announced++;
                return announced;
            }
            catch (Exception)
            {
                return Unreadable;
            }
        }

        private string Admission(string staged, string asset, string priorOptions, MonotonicCut cut)
        {
            string interpreterEntry = DriverEntry();
            using (var bytes = new MemoryStream())
            {
                using (var writer = new Utf8JsonWriter(bytes))
                {
                    writer.WriteStartObject();
                    writer.WriteString("dir", staged);
                    writer.WriteString("cli", interpreterEntry);
                    writer.WriteNumber("ppid", OwnProcessId());
                    writer.WriteNumber("boundMs", WatchBound(cut));
                    if (priorOptions == null) writer.WriteNull("priorNodeOptions");
                    else writer.WriteString("priorNodeOptions", priorOptions);
                    writer.WriteEndObject();
                    writer.Flush();
                }
                return Encoding.UTF8.GetString(bytes.ToArray());
            }
        }

        private int WatchBound(MonotonicCut cut)
        {
            int identification = Milliseconds(cut);
            return identification > int.MaxValue - WitnessBoundMarginMilliseconds ? int.MaxValue : identification + WitnessBoundMarginMilliseconds;
        }

        private static string ChallengeDocument(string nonce, string challenge)
        {
            using (var bytes = new MemoryStream())
            {
                using (var writer = new Utf8JsonWriter(bytes))
                {
                    writer.WriteStartObject();
                    writer.WriteString("nonce", nonce);
                    writer.WriteString("value", challenge);
                    writer.WriteEndObject();
                    writer.Flush();
                }
                return Encoding.UTF8.GetString(bytes.ToArray());
            }
        }

        private static string Required(string priorOptions, string asset)
        {
            string requirement = "--require \"" + asset.Replace('\\', '/') + "\"";
            return string.IsNullOrEmpty(priorOptions) ? requirement : priorOptions + " " + requirement;
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     Staged Playwright distribution
        //◇   Fact:       Resolve the witness and SDK driver beside this assembly. Absence is reported rather than
        //◇               guessed around.
        private static string WitnessAsset()
        {
            return Beside("MegaAssets", "DriverStartupWitness.js");
        }

        private static string DriverEntry()
        {
            return Beside(".playwright", "package", "cli.js");
        }

        private static string DriverInterpreter()
        {
            return Beside(".playwright", "node", "win32_x64", "node.exe");
        }

        private static string Beside(params string[] parts)
        {
            try
            {
                string root = AppContext.BaseDirectory;
                if (string.IsNullOrEmpty(root)) return null;
                string path = root;
                foreach (string part in parts) path = Path.Combine(path, part);
                string full = Path.GetFullPath(path);
                return File.Exists(full) ? full : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static int OwnProcessId()
        {
            return GetCurrentProcessId();
        }

        //◆ Invariant:    Use and later remove only an exclusively created directory under the owned temporary root.
        private static string StageWitnessDirectory()
        {
            try
            {
                string staged = Path.Combine(Path.GetTempPath(), "mega-driver-witness-" + Guid.NewGuid().ToString("N"));
                return CreateDirectory(staged, IntPtr.Zero) ? staged : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static void RemoveStagedWitness(string staged)
        {
            if (staged == null) return;
            try { if (Directory.Exists(staged)) Directory.Delete(staged, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private void RecordDriverIdentity(string outcome)
        {
            lock (_gate) { if (_driverIdentity == null) _driverIdentity = outcome; }
        }

        //◆ Invariant:    One custodian sets each phase once: staged channel, pinned announcer, challenge, then
        //◆               authentication. The subject answers once; a new challenge would invalidate the only response.
        //◆ BoundInference:
        //◆   From:       Authenticated custody
        //◆   Warrants:   The verified unique announcer is this driver. Before authentication the pin warrants only an
        //◆               announcer’s identity.
        private sealed class DriverCustody
        {
            internal DriverCustody(string witness)
            {
                Witness = witness;
            }

            internal string Witness;
            internal IntPtr Pin;
            internal int Pid;
            internal DateTimeOffset Birth;
            internal string Secret;
            internal string Nonce;
            internal string Challenge;
            internal bool Authenticated;
            internal MonotonicCut Lease;
            internal bool Leased;
        }

        //◆ Invariant:    Retain custody once. Release any unexpected second handoff instead of replacing a live holder.
        private void Retain(DriverCustody custody)
        {
            bool taken;
            lock (_gate) { taken = _custody == null; if (taken) _custody = custody; }
            if (taken) return;
            RemoveStagedWitness(custody.Witness);
            if (custody.Pin != IntPtr.Zero) CloseHandle(custody.Pin);
        }

        private void ReleaseStagedWitness(string staged)
        {
            if (staged == null) return;
            lock (_gate)
            {
                if (_custody != null && string.Equals(_custody.Witness, staged, StringComparison.Ordinal)) return;
            }
            RemoveStagedWitness(staged);
        }

        private void ReleaseWitness(DriverCustody custody)
        {
            string witness;
            lock (_gate) { witness = custody.Witness; custody.Witness = null; }
            RemoveStagedWitness(witness);
        }

        //◆ Invariant:    Detach the channel and pin under the gate before releasing. Leave only the reached phase for
        //◆               diagnosis.
        private void ReleaseCustody(DriverCustody custody)
        {
            IntPtr pin;
            lock (_gate) { pin = custody.Pin; custody.Pin = IntPtr.Zero; }
            ReleaseWitness(custody);
            if (pin != IntPtr.Zero) CloseHandle(pin);
        }

        //◆ Duty:
        //◆   Actor:      Retirement pass
        //◆   Do:         Open one cleanup lease on the first admitted cut even if setup is still acting. Under both the
        //◆               current cut and that lease, resume the reached phase once when setup is quiet and custody is
        //◆               free, before driver disposal. Make no SDK call, new challenge or B1 request.
        //◆ BoundInference:
        //◆   From:       Resume decision
        //◆   Warrants:   Established keeps the pin; Pending keeps current custody. Refusal or an ended lease releases
        //◆               it and unblocks disposal. A later pass cannot extend the lease.
        private void ResumeDriverHandshake(MonotonicCut cut, CancellationToken cancellation)
        {
            DriverCustody custody;
            lock (_gate)
            {
                custody = _custody;
                if (custody == null || custody.Authenticated || custody.Witness == null) return;
            }
            if (Admitted(cut, cancellation) != Ended.Completed) { RecordDriverResume("not-admitted"); return; }
            bool leased;
            MonotonicCut lease;
            lock (_gate)
            {
                if (!ReferenceEquals(_custody, custody) || custody.Authenticated || custody.Witness == null) return;
                leased = custody.Leased;
                if (!leased) { custody.Lease = cut; custody.Leased = true; }
                lease = custody.Lease;
                if (_opens != 0) { _driverResume = "setup-acting"; return; }
                if (_custodyBusy) { _driverResume = "custody-busy"; return; }
                _custodyBusy = true;
            }
            try
            {
                if (leased && Admitted(lease, CancellationToken.None) != Ended.Completed)
                {
                    RecordDriverResume("lease-ended");
                    ReleaseCustody(custody);
                    return;
                }
                Reached reached = IdentifyStep(custody);
                RecordDriverResume(reached.ToString());
                if (reached == Reached.Refused) ReleaseCustody(custody);
            }
            finally
            {
                lock (_gate) _custodyBusy = false;
            }
        }

        private void RecordDriverResume(string outcome)
        {
            lock (_gate) _driverResume = outcome;
        }

        //◆ Invariant:    Latch exact relayed exit and its route label together under the gate. A missing, unrelated or
        //◆               already established driver observation changes nothing. No native work runs under this gate.
        private void LatchAndRecordRelayedDriverExit(OwnedScope retiredScope, RetireOwnedResult retired)
        {
            lock (_gate)
            {
                if (!_driverCreated || _driverExitObserved || _driverProcess == null) return;
                if (!ScopeRetiredTheDriver(_driverProcess, retiredScope, retired)) return;
                _driverExitObserved = true;
                _driverRelease = "scope-retired:" + Named(_driverProcess.Scope);
            }
            SignalDriverExit();
        }

        //◆ Precondition: The exact driver's exit was established and latched under the provider gate.
        private void SignalDriverExit()
        {
            _driverExited.TrySetResult(true);
            SignalSdkInert();
        }

        //◆ BoundInference:
        //◆   From:       DriverEnded Done
        //◆   Warrants:   No start, or the exact driver’s observed exit, latched across retries. For registered custody
        //◆               accept exact relayed retirement or the registered pin release. For authenticated unadopted
        //◆               custody require its own pin signal.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Check the relayed exit first.
        //◇   Because:    The scope owner may already have returned the exact pin. NoPin alone establishes no exit.
        private ProviderStatus DriverEnded(OwnedScope retiredScope, RetireOwnedResult retired, MonotonicCut cut, CancellationToken cancellation)
        {
            LatchAndRecordRelayedDriverExit(retiredScope, retired);
            ProcessRef driver;
            bool created;
            bool observed;
            lock (_gate) { driver = _driverProcess; created = _driverCreated; observed = _driverExitObserved; }
            if (!created || observed) return ProviderStatus.Done;
            if (driver == null) return DriverExitedByOwnPin(cut, cancellation);
            ExitPinRelease released;
            try { released = _processes.ReleaseExited(driver, cut, cancellation); }
            catch (Exception failure)
            {
                RecordDriverRelease("threw:" + Describe(failure));
                return ProviderStatus.Unknown;
            }
            RecordDriverRelease(released.ToString());
            if (released == ExitPinRelease.Released)
            {
                lock (_gate) _driverExitObserved = true;
                SignalDriverExit();
                return ProviderStatus.Done;
            }
            RecordDriverStanding(driver, cut, cancellation);
            return released == ExitPinRelease.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown;
        }

        //◆ Duty:
        //◆   Actor:      Provider
        //◆   Do:         Under the current retirement cut, poll the authenticated retained pin once without waiting.
        //◆               Only its signal proves exit. A live, unreadable, unauthenticated, absent or busy pin remains
        //◆               owed. End expired unauthenticated custody before checking the cut so disposal can proceed.
        //◆ BoundInference:
        //◆   From:       Driver exit from retained pin
        //◆   Warrants:   The exact pre-challenge handle was authenticated and signalled. SDK disposal return supplies
        //◆               no exit witness. This observation grants no authority to kill, reopen, adopt or register.
        private ProviderStatus DriverExitedByOwnPin(MonotonicCut cut, CancellationToken cancellation)
        {
            DriverCustody custody;
            bool expired;
            lock (_gate)
            {
                custody = _custody;
                if (custody == null) { _driverRelease = "no-custody"; return ProviderStatus.Unknown; }
                if (_custodyBusy) { _driverRelease = "custody-busy"; return ProviderStatus.Unknown; }
                expired = !custody.Authenticated && custody.Leased && custody.Witness != null
                    && custody.Lease.End(_time.GetElapsedTime(custody.Lease.EntryTimestamp), false) != CutEnd.None;
                if (!expired)
                {
                    if (custody.Pin == IntPtr.Zero)
                    {
                        _driverRelease = custody.Witness == null ? "custody-released" : "custody-unpinned";
                        return ProviderStatus.Unknown;
                    }
                    if (!custody.Authenticated) { _driverRelease = "pin-unauthenticated"; return ProviderStatus.Unknown; }
                }
                _custodyBusy = true;
            }
            try
            {
                if (expired)
                {
                    RecordDriverRelease("lease-ended");
                    ReleaseCustody(custody);
                    return ProviderStatus.Unknown;
                }
                Ended admitted = Admitted(cut, cancellation);
                if (admitted != Ended.Completed)
                {
                    RecordDriverRelease("pin-not-polled:" + admitted.ToString());
                    return admitted == Ended.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown;
                }
                uint signalled = WaitForSingleObject(custody.Pin, 0);
                if (signalled == ObjectSignalled)
                {
                    lock (_gate) _driverExitObserved = true;
                    SignalDriverExit();
                    RecordDriverRelease("pin-exit-observed");
                    ReleaseCustody(custody);
                    return ProviderStatus.Done;
                }
                if (signalled != ObjectUnsignalled)
                {
                    RecordDriverRelease("pin-query-refused:" + Marshal.GetLastWin32Error().ToString(CultureInfo.InvariantCulture));
                    return ProviderStatus.Unknown;
                }
                RecordDriverRelease("pin-alive");
                return ProviderStatus.Unknown;
            }
            finally
            {
                lock (_gate) _custodyBusy = false;
            }
        }

        //◆ Precondition: Require an exact registered driver and matching scope kind and identity, Retired or Owed, and
        //◆               an established StillOwned with no entry of the driver's PID and start time.
        //◆ BoundInference:
        //◆   From:       Exact relayed retirement
        //◆   Warrants:   B1 observed the adopted driver exit and returned its pin, since a closed scope's pin leaves
        //◆               StillOwned only after an observed exit and release. A foreign scope, Expired, Cancelled,
        //◆               Unavailable, default StillOwned, a null entry or the status alone cannot establish this fact.
        private static bool ScopeRetiredTheDriver(ProcessRef driver, OwnedScope retiredScope, RetireOwnedResult retired)
        {
            if (driver == null || driver.Scope == null || retiredScope == null || retired == null) return false;
            if (driver.Scope.Kind != retiredScope.Kind) return false;
            if (!string.Equals(driver.Scope.ScopeId, retiredScope.ScopeId, StringComparison.Ordinal)) return false;
            if (retired.Status != RetireOwnedStatus.Retired && retired.Status != RetireOwnedStatus.Owed) return false;
            if (retired.StillOwned.IsDefault) return false;
            foreach (ProcessRef owned in retired.StillOwned)
                if (owned == null || (owned.Pid == driver.Pid && owned.StartTime.UtcTicks == driver.StartTime.UtcTicks))
                    return false;
            return true;
        }

        private static string Named(OwnedScope scope)
        {
            return scope == null ? "none" : scope.Kind.ToString() + "/" + scope.ScopeId;
        }

        private void RecordDriverRelease(string outcome)
        {
            lock (_gate) _driverRelease = outcome;
        }

        //◆ BoundInference:
        //◆   From:       Read-only driver standing
        //◆   Warrants:   Diagnostic category from a bounded read of the exact registered identity. It provides no exit
        //◆               witness, authority or change of retirement standing.
        private void RecordDriverStanding(ProcessRef driver, MonotonicCut cut, CancellationToken cancellation)
        {
            string standing = "unread";
            try
            {
                ObserveProcessesResult observed = _observation.ObserveProcesses(new ObserveProcessesRequest(ImmutableArray.Create(driver), cut), cancellation);
                if (observed == null) standing = "none";
                else if (observed.Status != ReadingStatus.Found) standing = "reading:" + observed.Status.ToString();
                else if (observed.Standings.IsDefault) standing = "unestablished";
                else
                {
                    standing = "absent-from-reading";
                    foreach (ProcessStanding each in observed.Standings)
                    {
                        if (each != null) standing = each.State.ToString();
                    }
                }
            }
            catch (Exception failure)
            {
                standing = "threw:" + Describe(failure);
            }
            lock (_gate) _driverStanding = standing;
        }
    }
}
