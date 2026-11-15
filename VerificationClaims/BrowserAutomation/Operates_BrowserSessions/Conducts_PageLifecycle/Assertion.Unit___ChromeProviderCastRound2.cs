//◆ Scope: Diagnostic round-2 loops for branch w/cast-trace-1115 only; count a silent cast after a page open.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    public sealed partial class ChromeProviderUnitTest
    {
        [Fact]
        public void CastRound2_ProductRoute()
        {
            Round2Loop("product", true);
        }

        [Fact]
        public void CastRound2_ChangedCase()
        {
            Round2Loop("changed", false);
        }

        private static readonly FrameBounds ShippedBounds = new FrameBounds(196608, 960, 600, TimeSpan.FromMilliseconds(250), 55);

        private static int Setting(string name, int fallback)
        {
            int parsed;
            string asked = Environment.GetEnvironmentVariable(name);
            return asked != null && int.TryParse(asked, NumberStyles.None, CultureInfo.InvariantCulture, out parsed) ? parsed : fallback;
        }

        private void Round2Loop(string arm, bool product)
        {
            int rounds = Setting("MEGA_CT_ROUNDS", 200);
            int quiet = Setting("MEGA_CT_QUIET_FRAMES", 2);
            string cureText = Environment.GetEnvironmentVariable("MEGA_CT_CURES") ?? "0";
            var cures = new List<int>();
            foreach (string each in cureText.Split(',')) cures.Add(int.Parse(each.Trim(), NumberStyles.None, CultureInfo.InvariantCulture));
            string dir = CastTraceFiles.Root(arm + "-c" + string.Join("", cures));
            CastTraceFiles.Append(dir, "start " + DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) + " arm=" + arm
                + " rounds=" + rounds.ToString(CultureInfo.InvariantCulture) + " cures=" + cureText + " quietFrames=" + quiet.ToString(CultureInfo.InvariantCulture));
            int errors = 0;
            int iterations = 0;
            for (int round = 1; round <= rounds; round++)
            {
                foreach (int cure in cures)
                {
                    string name = arm + "-r" + round.ToString("D3", CultureInfo.InvariantCulture) + "-c" + cure.ToString(CultureInfo.InvariantCulture);
                    string verdict;
                    string error = product ? ProductIteration(dir, name, cure, quiet, out verdict) : ChangedIteration(dir, name, cure, quiet, out verdict);
                    iterations++;
                    if (error != null) errors++;
                    CastTraceFiles.Append(dir, "course " + name + " " + DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) + " " + verdict
                        + (error == null ? " ok" : " ERROR " + error));
                }
            }
            CastTraceFiles.Append(dir, "end " + DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) + " iterations="
                + iterations.ToString(CultureInfo.InvariantCulture) + " errors=" + errors.ToString(CultureInfo.InvariantCulture));
            _output.WriteLine("cast round 2 " + arm + ": " + iterations.ToString(CultureInfo.InvariantCulture) + " iterations, "
                + errors.ToString(CultureInfo.InvariantCulture) + " errors; raw " + dir);
            Assert.True(errors == 0, errors.ToString(CultureInfo.InvariantCulture) + " of " + iterations.ToString(CultureInfo.InvariantCulture) + " iterations had an error; raw " + dir);
        }

        //◆ Invariant:    The composition is Conducts_PageLifecycle.UnitFactory.Create's, line for line, with the
        //◆               provider's cast trace on; frames go to a recording ingress and the subscription reads the
        //◆               shipped bounds as active.
        private string ProductIteration(string dir, string name, int cure, int quiet, out string verdict)
        {
            var header = new List<string> { "name\t" + name, "arm\tproduct", "cure\t" + cure.ToString(CultureInfo.InvariantCulture),
                "quietFrames\t" + quiet.ToString(CultureInfo.InvariantCulture) };
            string pairing = CastTraceClock.Pairing();
            header.Add("pairing-start\t" + pairing);
            var marks = new CastTraceMarks();
            string error = null;
            string trace = null;
            ImmutableArray<string> images = default(ImmutableArray<string>);
            FrameEvent[] events = null;
            try
            {
                using (var launcher = new JobLaunchedChrome())
                {
                    TimeProvider time = TimeProvider.System;
                    var host = new ScriptedHostObservation(time);
                    var ingress = new RecordingIngress();
                    var frames = new ScriptedFrameStream();
                    frames.Reading = new FrameSubscriptionReading(FrameSubscriptionStatus.Active, ShippedBounds);
                    var record = new ScriptedEffectAuthorization();
                    var table = new PageTable();
                    var operations = new OutstandingOperations(time);
                    var losses = new BoundaryLosses();
                    var chrome = new ChromeProvider(launcher, host, ingress, time);
                    chrome.TraceCast(true);
                    chrome.CureCast(cure, quiet);
                    var patterns = new TextPatternMatch();
                    var cleanup = new BrowserRetirement(launcher, chrome, operations, table, losses, host, time);
                    var pages = new PageLifecycle(host, frames, chrome, patterns, record, operations, cleanup, table, losses,
                        new BrowserLaunchTerms(PinnedChrome.Image, PinnedChrome.ProfileRoot(), 960, 600), time);
                    var binding = new ExecutionBinding(new StorageRoot("root-ct"), "exec-ct", "activation-ct");
                    var scope = new OwnedScope("scope-ct", OwnedScopeKind.Execution);
                    try
                    {
                        marks.Mark("establish-begin");
                        SessionAnswer answer = pages.EstablishSession(new EstablishSessionRequest(binding, scope, StaticPage(),
                            new EffectAttempt(new CommandReference(binding.ExecutionId, "adm-establish", 1), "establish", EffectReason.First, null),
                            new MonotonicCut(time.GetTimestamp(), Budget)), CancellationToken.None);
                        marks.Mark("establish-done");
                        string status = answer == null ? "null" : answer.Status.ToString();
                        header.Add("establish\t" + status);
                        if (answer == null || answer.Status != SessionStatus.Established) error = "establish answered " + status;
                        Thread.Sleep(1700);
                        marks.Mark("static-done");
                    }
                    finally
                    {
                        marks.Mark("retire-begin");
                        //◆ Invariant:    An owed retirement is asked again, as the product owner does, under its own
                        //◆               pass cut.
                        BrowserRetireAnswer retired = null;
                        int passes = 0;
                        while (passes < 20)
                        {
                            passes++;
                            retired = pages.RetireBrowser(new RetireBrowserRequest(binding, scope,
                                new MonotonicCut(time.GetTimestamp(), TimeSpan.FromSeconds(10))), CancellationToken.None);
                            if (retired != null && retired.Status == BrowserRetireStatus.Retired) break;
                            Thread.Sleep(100);
                        }
                        marks.Mark("retire-done");
                        string status = retired == null ? "null" : retired.Status.ToString();
                        header.Add("retire\t" + status + " passes=" + passes.ToString(CultureInfo.InvariantCulture));
                        if (retired == null || retired.Status != BrowserRetireStatus.Retired) error = (error == null ? "" : error + "; ") + "retire answered " + status;
                        trace = chrome.ReadCastTrace();
                        images = chrome.ReadCastTraceImages();
                        events = ingress.Events();
                    }
                }
            }
            catch (Exception failure) { error = (error == null ? "" : error + "; ") + failure.Message.Replace('\n', ' ').Replace('\r', ' '); }
            return Round2Written(dir, name, header, marks, trace, images, events, pairing, error, out verdict);
        }

        //◆ Invariant:    The round-1 changed arrangement on a static page: open 800x600, viewport 800x500, cast,
        //◆               navigate, then hold the page still and retire.
        private string ChangedIteration(string dir, string name, int cure, int quiet, out string verdict)
        {
            var header = new List<string> { "name\t" + name, "arm\tchanged", "cure\t" + cure.ToString(CultureInfo.InvariantCulture),
                "quietFrames\t" + quiet.ToString(CultureInfo.InvariantCulture) };
            bool chromeTraced = Environment.GetEnvironmentVariable("MEGA_CT_CHROME_TRACE") == "1";
            header.Add("chromeTraced\t" + (chromeTraced ? "True" : "False"));
            string chromeEvents = null;
            string pairing = CastTraceClock.Pairing();
            header.Add("pairing-start\t" + pairing);
            var marks = new CastTraceMarks();
            string error = null;
            string trace = null;
            ImmutableArray<string> images = default(ImmutableArray<string>);
            FrameEvent[] events = null;
            try
            {
                using (var launcher = new JobLaunchedChrome())
                {
                    var ingress = new RecordingIngress();
                    var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), ingress, TimeProvider.System);
                    provider.TraceCast(true);
                    provider.CureCast(cure, quiet);
                    try
                    {
                        marks.Mark("open-begin");
                        IProviderPage page = Opened(provider, launcher);
                        marks.Mark("open-done");
                        if (chromeTraced)
                        {
                            marks.Note("chrome-trace-start", provider.ChromeTraceStart(ChromeTraceCategories));
                            marks.Mark("chrome-trace-started");
                        }
                        ProviderOperationStatus sized = page.Execute(CommandIntent.ConfigureViewport, null, "800x500", Cut(Budget), CancellationToken.None).Status;
                        marks.Mark("viewport-done");
                        if (sized != ProviderOperationStatus.Completed) throw new InvalidOperationException("viewport answered " + sized.ToString());
                        ProviderStatus subscribed = page.Subscribe(Bounds, Session, Cut(Budget), CancellationToken.None).Status;
                        marks.Mark("subscribe-done");
                        if (subscribed != ProviderStatus.Done) throw new InvalidOperationException("subscribe answered " + subscribed.ToString());
                        ProviderOperationStatus navigated = page.Execute(CommandIntent.Navigate, StaticPage(), null, Cut(Budget), CancellationToken.None).Status;
                        marks.Mark("navigate-done");
                        if (navigated != ProviderOperationStatus.Completed) throw new InvalidOperationException("navigate answered " + navigated.ToString());
                        Thread.Sleep(1700);
                        marks.Mark("static-done");
                        if (chromeTraced)
                        {
                            marks.Note("chrome-trace-stop", provider.ChromeTraceStop(out chromeEvents));
                            marks.Mark("chrome-trace-stopped");
                        }
                    }
                    catch (Exception failure) { error = failure.Message.Replace('\n', ' ').Replace('\r', ' '); }
                    finally
                    {
                        marks.Mark("retire-begin");
                        try { RetiredWithAccountedCleanup(provider, launcher); }
                        catch (Exception cleanup) { error = (error == null ? "" : error + "; ") + "retire: " + cleanup.Message.Replace('\n', ' ').Replace('\r', ' '); }
                        marks.Mark("retire-done");
                        trace = provider.ReadCastTrace();
                        images = provider.ReadCastTraceImages();
                        events = ingress.Events();
                    }
                }
            }
            catch (Exception outer) { error = (error == null ? "" : error + "; ") + outer.Message.Replace('\n', ' ').Replace('\r', ' '); }
            if (chromeEvents != null)
            {
                try { System.IO.File.WriteAllText(System.IO.Path.Combine(dir, name + "-chrome-trace.json"), chromeEvents); }
                catch (Exception written) { error = (error == null ? "" : error + "; ") + "chrome trace write failed: " + written.Message; }
            }
            return Round2Written(dir, name, header, marks, trace, images, events, pairing, error, out verdict);
        }

        private static string Round2Written(string dir, string name, List<string> header, CastTraceMarks marks, string trace,
            ImmutableArray<string> images, FrameEvent[] events, string pairing, string error, out string verdict)
        {
            verdict = SilentCast(trace, pairing);
            header.Add("pairing-end\t" + CastTraceClock.Pairing());
            header.Add("verdict\t" + verdict);
            header.Add("outcome\t" + (error == null ? "OK" : "ERROR " + error));
            try { CastTraceFiles.Write(dir, name, header, marks, trace, images, events, false); }
            catch (Exception written) { error = (error == null ? "" : error + "; ") + "trace write failed: " + written.Message; }
            return error;
        }

        //◆ Invariant:    Silent means no frame whose browser timestamp is after the main-frame commit arrived within
        //◆               1.5 s after the navigation's Load returned. Times map through the iteration's own pairing.
        private static string SilentCast(string trace, string pairing)
        {
            if (trace == null) return "event=undetermined(no-trace)";
            Func<string, double> pair = key => double.Parse(Regex.Match(pairing, key + "=(\\d+)").Groups[1].Value, CultureInfo.InvariantCulture);
            double frequency = pair("qpcFrequency");
            double qpc = (pair("qpcBefore") + pair("qpcAfter")) / 2;
            double epoch = (pair("utcFileTime") - 116444736000000000.0) / 10000.0;
            long nav = -1, commit = -1, load = -1;
            var frames = new List<KeyValuePair<long, double>>();
            foreach (string line in trace.Split('\n'))
            {
                string[] cells = line.Split('\t');
                if (cells.Length < 4) continue;
                long tick;
                if (!long.TryParse(cells[1], NumberStyles.None, CultureInfo.InvariantCulture, out tick)) continue;
                if (cells[0] == "nav-sent" && nav < 0) nav = tick;
                else if (cells[0] == "frameNavigated" && nav >= 0 && commit < 0 && tick >= nav && cells[3].StartsWith("main ", StringComparison.Ordinal)) commit = tick;
                else if (cells[0] == "nav-goto-settled" && load < 0) load = tick;
                else if (cells[0] == "frame")
                {
                    Match stamp = Regex.Match(cells[3], "\"timestamp\":([0-9.]+)");
                    if (stamp.Success) frames.Add(new KeyValuePair<long, double>(tick, double.Parse(stamp.Groups[1].Value, CultureInfo.InvariantCulture) * 1000.0));
                }
            }
            if (nav < 0 || commit < 0 || load < 0) return "event=undetermined(nav=" + (nav >= 0) + ",commit=" + (commit >= 0) + ",load=" + (load >= 0) + ")";
            double commitMs = epoch + (commit - qpc) * 1000.0 / frequency;
            long limit = load + (long)(1.5 * frequency);
            int after = 0;
            foreach (KeyValuePair<long, double> frame in frames)
                if (frame.Value > commitMs && frame.Key <= limit) after++;
            return (after == 0 ? "event=SILENT" : "event=no") + " postCommitFrames=" + after.ToString(CultureInfo.InvariantCulture)
                + " frames=" + frames.Count.ToString(CultureInfo.InvariantCulture);
        }

        //◆ Invariant:    The five-marker page with no script: nothing changes after its first paint.
        private static string StaticPage()
        {
            const string html = "<style>html,body{margin:0;height:100%;overflow:hidden}"
                + "#fill{position:fixed;left:0;top:0;width:100%;height:100%;background:#fff}"
                + ".m{position:fixed;width:40px;height:40px}</style><div id='fill'></div>"
                + "<div class='m' style='left:0;top:0;background:#f00'></div>"
                + "<div class='m' style='right:0;top:0;background:#0c0'></div>"
                + "<div class='m' style='left:0;bottom:0;background:#00f'></div>"
                + "<div class='m' style='right:0;bottom:0;background:#ff0'></div>"
                + "<div class='m' style='left:50%;top:50%;width:10px;height:10px;margin:-5px 0 0 -5px;background:#000'></div>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }
    }
}
