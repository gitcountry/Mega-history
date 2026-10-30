// ◆ Native HTTP cooperation's owned loopback server and public-box composition. Construction launches nothing.
//   Live control and dispatch roles share this test process; independent worker/entry startup is not claimed.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.Tests.CooperationGuarantees
{
    // [Constraint] Real browser/record/inventory/publication and the real authored-line/later-writer paths. The
    //   existing recording kick suppresses process launch only; dispatch itself runs through its public offer after
    //   live release, never by calling Recovery directly. No policy, authority, diagnostic or result is substituted.
    internal sealed class HttpDiagnosticParticipants
    {
        private readonly object _gate = new object();
        // [Constraint] The real browser's bounded console storm needs a larger explicit TEST history envelope.
        //   These SAME immutable limit objects govern producer and encoder construction; native reserve is unmeasured.
        private readonly ExecutionReadAdmissionLimits _historyReadLimits = new ExecutionReadAdmissionLimits(2,
            16L * 1024 * 1024, 32L * 1024 * 1024, 4L * 1024 * 1024, 64L * 1024 * 1024, TimeSpan.FromMinutes(2));
        private readonly SourceReadAdmissionLimits _inventoryReadLimits = new SourceReadAdmissionLimits(4,
            128L * 1024 * 1024, 512L * 1024 * 1024, 16L * 1024 * 1024, TimeSpan.FromMinutes(2));
        private readonly EncoderMemoryProfile _encoderMemory = new EncoderMemoryProfile(512L * 1024 * 1024, 32L * 1024 * 1024);
        private readonly PublicationReadAdmissionLimits _publicationReadLimits = new PublicationReadAdmissionLimits(2,
            128L * 1024 * 1024, 256L * 1024 * 1024, 16L * 1024 * 1024, TimeSpan.FromMinutes(2));
        internal PublicationReadWorkBudget PublicationWork { get; } = new PublicationReadWorkBudget(4L * 1024 * 1024);
        internal PublicationReadPageBudget PublicationPage { get; } = new PublicationReadPageBudget(1, 4L * 1024 * 1024);
        private TcpListener _listener;
        private TcpClient _client;
        private Thread _server;
        private bool _stop;
        private Exception _serverFailure;
        private bool _released;
        private bool _rootOwned;
        private readonly string _holder = "http-cooperation-" + Guid.NewGuid().ToString("N");
        internal string Root { get; } = Path.Combine(Path.GetTempPath(), "http-" + Guid.NewGuid().ToString("N").Substring(0, 24));
        internal string Origin { get; private set; }
        internal string PublicationRoot { get { return Path.Combine(Root, "p"); } }
        internal StorageRoot Storage { get; private set; }
        internal ExecutionBinding Binding { get; private set; }
        internal IHostObservation Host { get; private set; }
        internal OwnedProcessesOffer Owned { get; private set; }
        internal SingleExecutionWriterOffer Writer { get; private set; }
        internal ExecutionRecordOffer Record { get; private set; }
        internal BrowserSessionsOffer Browser { get; private set; }
        internal EvidenceInventoryOffer Inventory { get; private set; }
        internal SealedReviewBundlesOffer Publication { get; private set; }
        internal EvidenceBytesOffer Qualifier { get; private set; }
        internal EvidenceVideosOffer Video { get; private set; }
        internal ExecutionObligationsOffer Obligations { get; private set; }
        internal IRunControl Run { get; private set; }
        internal RecordingWorkKick Kick { get; private set; }

        internal MonotonicCut Cut() { return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30)); }

        // [Constraint] Actual EI S governs staging. This is the matrix's exact owner admission floor for the owned
        //   root, not an encoded-byte estimate or shipping allowance. The reopened publisher keeps the same limits.
        internal SealedReviewBundlesOptions PublicationOptions(string root)
        {
            long bytes = checked(5 * _inventoryReadLimits.MaxStateBytesPerRead + 2L * 4 * 1024 * 1024
                + 2048 * 16 + 5 * 81920 + 65536 + 16L * root.Length);
            return new SealedReviewBundlesOptions(root, TimeProvider.System, _publicationReadLimits,
                new SourceReadPageBudget(1, 4L * 1024 * 1024), new SourceReadWorkBudget(4L * 1024 * 1024),
                _inventoryReadLimits.MaxStateBytesPerRead, 1, bytes, bytes, 16);
        }

        // [Constraint] Test-owned phase evidence only: primary is recorded before cleanup, never a product fact or
        //   a replacement for the runner receipt. An evidence-write failure cannot hide either primary or cleanup.
        internal void Progress(string phase)
        {
            string line = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture) + " " + phase;
            try { Console.WriteLine("HTTP cooperation " + Root + " " + line); }
            catch (IOException) { }
            try { if (_rootOwned) File.AppendAllText(Path.Combine(Root, "native-http-progress.txt"), line + Environment.NewLine); }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException)
            { try { Console.Error.WriteLine("HTTP cooperation phase evidence unavailable: " + failure); } catch (IOException) { } }
        }

        internal void Prepare()
        {
            if (PinnedChromeImage.Actual() != PinnedChromeImage.Sha256) throw new InvalidOperationException("pinned HTTP-cooperation Chrome differs");
            if (Directory.Exists(Root) || File.Exists(Root)) throw new InvalidOperationException("HTTP cooperation root collision: " + Root);
            if (PublicationRoot.Length > PublicationRootBudget.MaxLength) throw new InvalidOperationException("HTTP publication root exceeds the declared producing path profile: " + PublicationRoot);
            Directory.CreateDirectory(Root);
            _rootOwned = true;
            Directory.CreateDirectory(PublicationRoot);
            if ((File.GetAttributes(PublicationRoot) & FileAttributes.ReparsePoint) != 0) throw new InvalidOperationException("HTTP publication root is not plain");
            Progress("prepare: publication root ready");
            Storage = new StorageRoot(Path.Combine(Root, "data"));
            Directory.CreateDirectory(Storage.Identity);
            StartServer();
            Progress("prepare: loopback server started");
            TimeProvider time = TimeProvider.System;
            Owned = OwnedProcessesBox.Create(new OwnedProcessesOptions(time, null));
            Host = HostMachineBox.Create(new HostMachineOptions(time, HostMachineBox.CreateClockContextSource().Acquire()));
            var policy = EvidenceSettingsBox.Create(new EvidenceSettingsOptions(Path.Combine(Root, "undeployed-settings"), time));
            Writer = SingleExecutionWriterBox.Create(new SingleExecutionWriterOptions(Storage, time));
            Record = ExecutionRecordBox.Create(new ExecutionRecordOptions(Storage, time, _historyReadLimits,
                16, 2, 32L * 1024 * 1024, 80L * 1024 * 1024, 128L * 1024 * 1024,
                new ExecutionReadPageBudget(1, 4L * 1024 * 1024), new ExecutionReadWorkBudget(4L * 1024 * 1024, 64), 16), Writer.WriteTail);
            Qualifier = EvidenceBytesBox.Create(new EvidenceBytesOptions(Path.Combine(Root, "qualified"), time));
            Inventory = EvidenceInventoryBox.Create(new EvidenceInventoryOptions(Storage, time, _inventoryReadLimits), Record.Read, Writer.WriteTail, Qualifier.Qualification);
            Publication = SealedReviewBundlesBox.Create(PublicationOptions(PublicationRoot), Inventory.Read, Writer.WriteTail);
            Browser = BrowserSessionsBox.Create(new BrowserSessionsOptions(new BrowserLaunchTerms(PinnedChromeImage.Image, Path.Combine(Root, "profiles"), 800, 600), time), Owned.Control, Host, Record.Effects);
            var captureOptions = new BrowserFramesAndResourceSamplesOptions(Path.Combine(Root, "frames"), time);
            var capture = BrowserFramesAndResourceSamplesBox.Create(captureOptions, Inventory.Intake, Inventory.Jobs, Browser.Frames, Host, Owned.Read, Record.Invocations, Writer.Read, Writer.WriteTail);
            Video = EvidenceVideosBox.Create(new EvidenceVideosOptions(Path.Combine(Root, "video"), Path.Combine(Root, "video-exclusion"), time,
                new ExecutionReadPageBudget(1, 4L * 1024 * 1024), new ExecutionReadWorkBudget(4L * 1024 * 1024, 64),
                new SourceReadPageBudget(1, 4L * 1024 * 1024), new SourceReadWorkBudget(4L * 1024 * 1024),
                _historyReadLimits, _inventoryReadLimits, _encoderMemory), Inventory.Jobs, Inventory.Read, Record.Read, Host, Owned.Read);
            ExecutionObligationsOffer shipping = ExecutionObligationsBox.Create(new ExecutionObligationsOptions(new WorkerLaunchTerms(TimeSpan.FromSeconds(5)), Path.Combine(Root, "dispatch"), time,
                new ExecutionReadPageBudget(1, 4L * 1024 * 1024), new ExecutionReadWorkBudget(4L * 1024 * 1024, 16),
                new SourceReadPageBudget(1, 4L * 1024 * 1024), new SourceReadWorkBudget(4L * 1024 * 1024), PublicationWork, 2, 4),
                Record, Writer, Inventory, Video.Processing, Publication, BrowserFramesAndResourceSamplesBox.CreateCleanup(captureOptions, Writer.WriteTail), Owned.Control, Owned.Independent, Host);
            Kick = new RecordingWorkKick();
            Obligations = new ExecutionObligationsOffer(shipping.Handoff, shipping.Recovery, Kick, shipping.KickRetirement, shipping.Dispatch);
            Run = LiveExecutionBox.Create(new LiveExecutionOptions(_holder, time,
                new ExecutionReadPageBudget(1, 4L * 1024 * 1024), new ExecutionReadWorkBudget(4L * 1024 * 1024, 16)),
                Record, Writer.Authority, policy, Browser.Sessions, Browser.Effects, capture, Obligations.Handoff, Obligations.Kick, Owned.Control, Owned.Read, Host);
        }

        internal RunActivationAnswer Activate()
        {
            OwnedMembers self = Owned.Read.ReadMembers(new OwnedScope("http-runner", OwnedScopeKind.Execution));
            if (self == null || self.Self == null) throw new InvalidOperationException("actual runner identity unavailable");
            RunActivationAnswer answer = Run.Activate(new RunActivationRequest("native-http", new ExternalReferences("native-http-build", "HTTP500 exact test", "attempt-1"), true, TimeSpan.FromMinutes(5), false, 4, self.Self, new RunnerPredecessor(PredecessorStanding.None, null, null, null, false, null), Cut()), new RecordingScriptStop(), CancellationToken.None);
            if (answer != null) Binding = answer.Binding;
            return answer;
        }

        internal LineAnswer Line(string id, int row, CommandIntent intent, string target, ImmutableArray<string> expected, BrowserReadSelection read, TimeSpan? timeout = null)
        {
            var line = new AuthoredLine(id, row, id, intent, intent == CommandIntent.WaitCondition ? WaitIntent.Verification : WaitIntent.NotAWait, timeout, target, "", expected, "HTTP scope", "loopback", ImmutableArray.Create(id, target), null, read);
            return Run.Execute(new ExecuteRequest(Binding, id, line), CancellationToken.None);
        }

        internal TerminalSnapshot EndAndRelease()
        {
            Progress("end: begin");
            EndAnswer answer = null;
            DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(40);
            do
            {
                answer = Run.End(new EndRequest(Binding, "http-end", Cut()), CancellationToken.None);
                if (answer != null && answer.Status == EndStatus.TerminalReported) break;
                Thread.Sleep(100);
            } while (DateTime.UtcNow < deadline);
            if (answer == null || answer.Status != EndStatus.TerminalReported) throw new InvalidOperationException("HTTP execution did not establish its terminal");
            Progress("end: TerminalReported; await-release begin");
            ReleaseAnswer released = Run.AwaitRelease(new AwaitReleaseRequest(Binding, answer.Terminal.Identity, Cut()), CancellationToken.None);
            if (released == null || released.Status != ReleaseStatus.Released) throw new InvalidOperationException("HTTP execution release unconfirmed");
            _released = true;
            Progress("await-release: Released; live-retire begin");
            RunRetireAnswer retired = Run.Retire(new RunRetireRequest(Cut()), CancellationToken.None);
            if (retired.Status != RunRetireStatus.Retired) throw new InvalidOperationException("HTTP live control did not retire");
            Progress("live-retire: Retired");
            return answer.Terminal;
        }

        private void StartServer()
        {
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start(16);
            Origin = "http://127.0.0.1:" + ((IPEndPoint)_listener.LocalEndpoint).Port.ToString(CultureInfo.InvariantCulture);
            _server = new Thread(Serve) { IsBackground = true };
            _server.Start();
        }

        private void Serve()
        {
            try
            {
                while (true)
                {
                    lock (_gate) if (_stop) return;
                    using (TcpClient client = _listener.AcceptTcpClient())
                    {
                        lock (_gate) { if (_stop) return; _client = client; }
                        try
                        {
                        client.ReceiveTimeout = client.SendTimeout = 5000;
                        using (NetworkStream stream = client.GetStream())
                        using (var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, true))
                        {
                            string line = reader.ReadLine();
                            if (line == null) continue;
                            if (line.Length > 4096) throw new InvalidOperationException("invalid controlled HTTP request");
                            string[] parts = line.Split(' ');
                            string target = parts.Length > 1 ? parts[1] : "";
                            for (int at = 0; at < 64; at++) { string header = reader.ReadLine(); if (header == null || header.Length == 0) break; if (at == 63) throw new InvalidOperationException("controlled request headers exceeded bound"); }
                            int status = target == "/login" || target == "/action500" ? 500 : target.StartsWith("/after-storm503/", StringComparison.Ordinal) ? 503 : 200;
                            string html = target == "/login" ? LoginHtml : "response";
                            byte[] body = Encoding.UTF8.GetBytes(html);
                            byte[] head = Encoding.ASCII.GetBytes("HTTP/1.1 " + status.ToString(CultureInfo.InvariantCulture) + " Controlled\r\nContent-Type: text/html; charset=utf-8\r\nCache-Control: no-store\r\nContent-Length: " + body.Length.ToString(CultureInfo.InvariantCulture) + "\r\nConnection: close\r\n\r\n");
                            stream.Write(head, 0, head.Length); stream.Write(body, 0, body.Length); stream.Flush();
                        }
                        }
                        // [Constraint] A browser may abandon an idle preconnection; no response fact is inferred.
                        catch (IOException) { }
                        catch (SocketException) { }
                        finally { lock (_gate) _client = null; }
                    }
                }
            }
            catch (Exception failure) { lock (_gate) if (!_stop) _serverFailure = failure; }
        }

        private static string LoginHtml
        {
            get
            {
                return "<html><body><button id='act' onclick=\"fetch('/action500').then(()=>document.getElementById('ready').textContent='ready')\">act</button><div id='ready'>loaded</div><script>console.log('literal console 500');console.log('x'.repeat(2048)+'a'+String.fromCodePoint(0x1F642).repeat(2000));console.log('{\\\"version\\\":1,\\\"status\\\":500}');for(let i=0;i<5000;i++)console.log('storm-'+i+'x'.repeat(150));let r=new XMLHttpRequest();r.open('GET','/after-storm503/" + new string('u', 200) + "?token=must-not-capture',false);r.send();r.open('GET','/healthy200',false);r.send();</script></body></html>";
            }
        }

        internal Exception Cleanup()
        {
            Progress("cleanup: begin");
            var failures = new List<Exception>();
            Action<string, Action> attempt = (name, step) =>
            {
                Progress("cleanup: " + name + " begin");
                try { step(); Progress("cleanup: " + name + " returned"); }
                catch (Exception failure) { failures.Add(failure); Progress("cleanup: " + name + " failed: " + failure); }
            };
            attempt("server", () => { lock (_gate) { _stop = true; if (_client != null) _client.Close(); } if (_listener != null) _listener.Stop(); if (_server != null && !_server.Join(10000)) throw new InvalidOperationException("HTTP server did not join"); if (_serverFailure != null) throw new InvalidOperationException("HTTP server failed", _serverFailure); });
            if (Run != null && Binding != null && !_released) attempt("end-and-release", () => EndAndRelease());
            if (Run != null) attempt("live", () => { if (Run.Retire(new RunRetireRequest(Cut()), CancellationToken.None).Status != RunRetireStatus.Retired) throw new InvalidOperationException("live tail remains"); });
            if (Browser != null && Binding != null) attempt("browser", () => { if (Browser.Retirement.Retire(Cut(), CancellationToken.None).Status != BrowserRetireStatus.Retired) throw new InvalidOperationException("browser tail remains"); });
            if (Obligations != null) attempt("kick", () => { if (Obligations.KickRetirement.Retire(Cut(), CancellationToken.None).Status != KickRetireStatus.Retired) throw new InvalidOperationException("kick tail remains"); });
            if (Video != null) attempt("video", () => { if (Video.Retirement.Retire(Cut(), CancellationToken.None).Status != VideoRetirementStatus.Retired) throw new InvalidOperationException("video tail remains"); });
            if (Qualifier != null) attempt("qualification", () => { if (Qualifier.Retirement.Retire(Cut(), CancellationToken.None) != QualificationRetirement.Retired) throw new InvalidOperationException("qualification tail remains"); });
            if (Owned != null) attempt("owned-processes", () => { if (Owned.Retirement.Retire(Cut(), CancellationToken.None) != AcquisitionRetirementStatus.Retired) throw new InvalidOperationException("owned-process activity remains"); });
            Progress("cleanup: steps finished; failures=" + failures.Count.ToString(CultureInfo.InvariantCulture));
            return failures.Count == 0 ? null : new AggregateException("HTTP cooperation cleanup failed; retained root=" + Root, failures);
        }

        internal string CopyPublication()
        {
            string copy = Path.Combine(Root, "copied-publication");
            Directory.CreateDirectory(copy);
            foreach (string directory in Directory.GetDirectories(PublicationRoot, "*", SearchOption.AllDirectories)) Directory.CreateDirectory(Path.Combine(copy, directory.Substring(PublicationRoot.Length + 1)));
            foreach (string file in Directory.GetFiles(PublicationRoot, "*", SearchOption.AllDirectories)) File.Copy(file, Path.Combine(copy, file.Substring(PublicationRoot.Length + 1)), false);
            return copy;
        }
    }
}
