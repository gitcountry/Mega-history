//◆ Tests ChromeProvider with pinned Chrome149 under an owned Job in a native slot.
//◆ Best-known arts: real-provider testing; exact resource ownership.
//◇ Minimal sufficiency: Mechanism evidence does not claim B1 Pair, Box or shipping behavior.
using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ each case launches its own Chrome into its own Job, verifies the pinned image hash first, and ends
    //◆  with the provider's Retire, the Job's retirement and zero active Job processes; profiles go under this run's
    //◆  TEMP.
    public sealed class ChromeProviderUnitTest
    {
        private readonly ITestOutputHelper _output;

        public ChromeProviderUnitTest(ITestOutputHelper output)
        {
            _output = output;
        }

        //◆ Every read case has an independent real browser and Job. Preserve the primary assertion if
        //◆  provider retirement also fails; the Job's disposal still owns all native process cleanup.
        private void WithReadPage(string html, Action<IProviderPage> body)
        {
            Exception failure = null;
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                try
                {
                    IProviderPage page = Opened(provider, launcher);
                    Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, "data:text/html;charset=utf-8," + Uri.EscapeDataString(html), null, Cut(Budget), CancellationToken.None).Status);
                    body(page);
                }
                catch (Exception primary) { failure = primary; }
                finally
                {
                    try { RetiredWithNothingLeft(provider, launcher); }
                    catch (Exception cleanup) { failure = failure == null ? cleanup : new AggregateException("read assertion and retirement failed", failure, cleanup); }
                }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private static ProviderObservation Read(IProviderPage page, BrowserReadKind kind, string target)
        {
            return page.Observe(new BrowserReadSelection(kind, null, null, ImmutableArray<string>.Empty), target, Cut(Budget), CancellationToken.None);
        }

        private static ProviderObservation Row(IProviderPage page, string target, string keyColumn, string key, params string[] columns)
        {
            return page.Observe(new BrowserReadSelection(BrowserReadKind.TableRow, keyColumn, key, ImmutableArray.Create(columns)), target, Cut(Budget), CancellationToken.None);
        }

        private static string Actual(ProviderObservation observation)
        {
            Assert.Equal(ProviderOperationStatus.Completed, observation.Status);
            Assert.Equal(Disposition.Observed, Assert.Single(observation.Details).Observation);
            return Assert.Single(observation.Details[0].Cells).ProtectedObserved;
        }

        [Fact]
        public void ChromeProvider_ReadSelectionKeepsRawTextValueAndFalseVisibility_AndNeverManufacturesEmptyOnGetterFailure()
        {
            const string raw = "  Hello Ω 𝄞 \n ";
            WithReadPage("<input id=field value=' value Ω 𝄞 '><p id=raw>" + raw + "</p><p id=hidden style='display:none'>present</p><p id=transparent style='opacity:0'>visible</p><p id=unreadable></p><p id=actualnull></p><script>Object.defineProperty(document.getElementById('unreadable'),'textContent',{get(){throw new Error('selected getter');}});Object.defineProperty(document.getElementById('actualnull'),'textContent',{get(){return null;}});</script>", page =>
            {
                Assert.Equal("", Actual(Read(page, BrowserReadKind.TextContent, "#field")));
                Assert.Equal(" value Ω 𝄞 ", Actual(Read(page, BrowserReadKind.ControlValue, "#field")));
                Assert.Equal(raw, Actual(Read(page, BrowserReadKind.TextContent, "#raw")));
                ProviderObservation hidden = Read(page, BrowserReadKind.Visibility, "#hidden");
                Assert.Equal("false", Actual(hidden));
                Assert.Equal("visibility", hidden.Details[0].Cells[0].Column);
                Assert.Equal("true", Actual(Read(page, BrowserReadKind.Visibility, "#transparent")));
                ProviderObservation absent = Read(page, BrowserReadKind.Visibility, "#missing");
                Assert.Equal(ProviderOperationStatus.Completed, absent.Status);
                Assert.Equal(Disposition.Absent, Assert.Single(absent.Details).Observation);
                Assert.Empty(absent.Details[0].Cells);
                ProviderObservation wrongElement = Read(page, BrowserReadKind.ControlValue, "#raw");
                Assert.Equal(ProviderOperationStatus.Failed, wrongElement.Status);
                Assert.Equal("read:control-unsupported", wrongElement.ProviderCode);
                foreach (string target in new[] { "#unreadable", "#actualnull", "[" })
                {
                    ProviderObservation unreadable = Read(page, BrowserReadKind.TextContent, target);
                    Assert.Equal(ProviderOperationStatus.CompletionUnknown, unreadable.Status);
                    Assert.Equal("read:query-unreadable", unreadable.ProviderCode);
                    Assert.Equal(Disposition.Unavailable, Assert.Single(unreadable.Details).Observation);
                    Assert.Empty(unreadable.Details[0].Cells);
                }
                Assert.Equal(raw, Actual(Read(page, BrowserReadKind.TextContent, "#raw")));
            });
        }

        [Fact]
        public void ChromeProvider_TableSelectionReadsOnlyRequestedCells_AfterScanningKeysForALateDuplicate()
        {
            const string html = "<p id=counter>0</p><table id=t><tr><th>Name</th><th>Id</th><th>Total</th><th>Other</th></tr><tr><td>Beta</td><td>99</td><td>9</td><td id=notRequested><table><tr><th>Id</th></tr><tr><td>42</td></tr></table></td></tr><tr><td> Alpha Ω </td><td>42</td><td>7</td><td id=selectedFailure>secret</td></tr><tr><td>Empty key</td><td></td><td>0</td><td>other</td></tr></table><button id=duplicate onclick=\"document.getElementById('t').insertAdjacentHTML('beforeend','<tr><td>Later</td><td>42</td><td>8</td><td>other</td></tr>')\">duplicate</button><table id=badHeaders><tr><th>Id</th><th>Id</th></tr></table><table id=noHeaders><tr><td>42</td></tr></table><table id=span><tr><th colspan=2>Id</th></tr></table><p class=twice></p><p class=twice></p><script>for(const id of ['notRequested','selectedFailure'])Object.defineProperty(document.getElementById(id),'textContent',{get(){document.getElementById('counter').textContent=String(Number(document.getElementById('counter').textContent)+1);throw new Error('nonkey cell read');}});</script>";
            WithReadPage(html, page =>
            {
                ProviderObservation selected = Row(page, "#t", "Id", "42", "Total", "Name");
                Assert.Equal(ProviderOperationStatus.Completed, selected.Status);
                CommandDetail detail = Assert.Single(selected.Details);
                Assert.Equal("42", detail.Identity);
                Assert.Equal("#t", detail.ParentIdentity);
                Assert.Equal(new[] { "Total", "Name" }, detail.Cells.Select(cell => cell.Column).ToArray());
                Assert.Equal(new[] { "7", " Alpha Ω " }, detail.Cells.Select(cell => cell.ProtectedObserved).ToArray());
                Assert.All(detail.Cells, cell => Assert.Equal(1, cell.Row));
                Assert.Equal("0", Actual(Read(page, BrowserReadKind.TextContent, "#counter")));
                Assert.Equal("Empty key", Actual(Row(page, "#t", "Id", "", "Name")));
                ProviderObservation unreadable = Row(page, "#t", "Id", "42", "Other");
                Assert.Equal(ProviderOperationStatus.CompletionUnknown, unreadable.Status);
                Assert.Equal("read:query-unreadable", unreadable.ProviderCode);
                Assert.Equal(Disposition.Unavailable, Assert.Single(unreadable.Details).Observation);
                Assert.Empty(unreadable.Details[0].Cells);
                Assert.Equal("1", Actual(Read(page, BrowserReadKind.TextContent, "#counter")));
                Assert.Equal("7", Actual(Row(page, "#t", "Id", "42", "Total")));
                Assert.Equal("read:row-missing", Row(page, "#t", "Id", "absent", "Name").ProviderCode);
                Assert.Equal("read:key-column-missing", Row(page, "#t", "Missing", "42", "Name").ProviderCode);
                Assert.Equal("read:column-missing", Row(page, "#t", "Id", "42", "Missing").ProviderCode);
                Assert.Equal("read:header-duplicate", Row(page, "#badHeaders", "Id", "42", "Id").ProviderCode);
                Assert.Equal("read:header-missing", Row(page, "#noHeaders", "Id", "42", "Id").ProviderCode);
                Assert.Equal("read:table-span-unsupported", Row(page, "#span", "Id", "42", "Id").ProviderCode);
                Assert.Equal("read:target-duplicate", Row(page, ".twice", "Id", "42", "Id").ProviderCode);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget, "#duplicate", null, Cut(Budget), CancellationToken.None).Status);
                ProviderObservation duplicate = Row(page, "#t", "Id", "42", "Total");
                Assert.Equal(ProviderOperationStatus.Failed, duplicate.Status);
                Assert.Equal("read:row-duplicate", duplicate.ProviderCode);
                Assert.Empty(Assert.Single(duplicate.Details).Cells);
                Assert.Equal("1", Actual(Read(page, BrowserReadKind.TextContent, "#counter")));
            });
        }

        //◆ EnterText inserts at the control's current caret/selection and reaches the page as
        //◆  per-character keyboard and input events; it never replaces the control's existing content. The page
        //◆  itself establishes and witnesses the caret before typing, exactly as a real authored page placing a
        //◆  caret for an edit-in-place control would (focus plus setSelectionRange on load is ordinary DOM
        //◆  behaviour, not a harness device): an HTML value attribute alone fixes the text but not the caret, so
        //◆  asserting a specific insertion point without first establishing one is a precondition defect, not a
        //◆  provider fact. This case was first authored assuming an unestablished caret defaults to the end of a
        //◆  prefilled value; a real native run showed that wrong (the typed text landed at the unestablished
        //◆  default position 0, producing "XYseed"), so the caret is now an explicit, witnessed precondition.
        //◆ The case is written to fail if the mapping is ever changed to a value-setting fill: a fill
        //◆  replaces the whole control text regardless of any caret, and raises one input event with no keydown or
        //◆  keyup at all.
        //◇ Three things are needed together. The retained prefix alone would still pass if some other
        //◇  replacing call happened to keep it; the key events alone would still pass if a replacing call also
        //◇  typed; and the end-insertion alone cannot distinguish "insert at the caret" from "always append at the
        //◇  string's end" (a fill-free bug that ignores the caret would also pass an end-only case). The second,
        //◇  middle-of-string leg below forces that distinction: it moves the caret away from the end through the
        //◇  page's own click handler and requires the next insertion to land there, not at the string's end.
        [Fact]
        public void ChromeProvider_EnterTextInsertsAtAnEstablishedCaret_AndReachesItAsPerCharacterKeyEvents()
        {
            const string html = "<input id=field value='seed'><button id=midcaret type=button>mid</button><div id=log></div><script>"
                + "var log=document.getElementById('log'),f=document.getElementById('field'),m=document.getElementById('midcaret');"
                + "['keydown','keyup','input'].forEach(function(n){f.addEventListener(n,function(e){log.textContent+=n+(e.key?':'+e.key:'')+';';});});"
                + "f.focus();f.setSelectionRange(f.value.length,f.value.length);"
                + "m.addEventListener('click',function(){f.focus();f.setSelectionRange(4,4);});"
                + "</script>";
            WithReadPage(html, page =>
            {
                Assert.Equal("seed", Actual(Read(page, BrowserReadKind.ControlValue, "#field")));

                ProviderOperationOutcome typed = page.Execute(CommandIntent.EnterText, "#field", "XY", Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, typed.Status);
                Assert.True(typed.DeliveryObserved);

                //◆ the witnessed end-of-value caret receives the insertion: a replacing fill would read "XY".
                Assert.Equal("seedXY", Actual(Read(page, BrowserReadKind.ControlValue, "#field")));

                //◆ the page saw a keydown, an input and a keyup for each character, in that order: a
                //◆  replacing fill raises a single input and no key events.
                string events = Actual(Read(page, BrowserReadKind.TextContent, "#log"));
                Assert.Equal("keydown:X;input;keyup:X;keydown:Y;input;keyup:Y;", events);
                Assert.Equal(2, events.Split(';').Count(entry => entry == "input"));
                Assert.Equal(2, events.Split(';').Count(entry => entry.StartsWith("keydown:", StringComparison.Ordinal)));

                //◆ typing naturally leaves the caret right after what was just typed, so a further insertion
                //◆  continues at the end without any explicit re-positioning: the page is healthy afterwards.
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.EnterText, "#field", "Z", Cut(Budget), CancellationToken.None).Status);
                Assert.Equal("seedXYZ", Actual(Read(page, BrowserReadKind.ControlValue, "#field")));

                //◆ the page's own click handler moves the caret to position 4 (between "seed" and "XYZ"),
                //◆  exactly as a real page's own "jump to position" control would; the next insertion must land
                //◆  there, never at the string's end, discriminating insertion-at-caret from unconditional append.
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget, "#midcaret", null, Cut(Budget), CancellationToken.None).Status);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.EnterText, "#field", "M", Cut(Budget), CancellationToken.None).Status);
                Assert.Equal("seedMXYZ", Actual(Read(page, BrowserReadKind.ControlValue, "#field")));

                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget, "#field", null, Cut(Budget), CancellationToken.None).Status);
            });
        }

        [Fact]
        public void ChromeProvider_RoleTableUsesNamedKeyAndAuthoredColumnOrder_InAnIndependentBrowser()
        {
            WithReadPage("<div role=table id=t><div role=row><span role=columnheader>Total</span><span role=columnheader>Id</span><span role=columnheader>Name</span></div><div role=row><span role=cell>9</span><span role=cell>99</span><span role=cell>Beta</span></div><div role=row><span role=cell>7</span><span role=cell>42</span><span role=cell>Alpha</span></div></div>", page =>
            {
                ProviderObservation selected = Row(page, "#t", "Id", "42", "Name", "Total");
                Assert.Equal(ProviderOperationStatus.Completed, selected.Status);
                CommandDetail row = Assert.Single(selected.Details);
                Assert.Equal("42", row.Identity);
                Assert.Equal("#t", row.ParentIdentity);
                Assert.Equal(new[] { "Name", "Total" }, row.Cells.Select(cell => cell.Column).ToArray());
                Assert.Equal(new[] { "Alpha", "7" }, row.Cells.Select(cell => cell.ProtectedObserved).ToArray());
                Assert.All(row.Cells, cell => Assert.Equal(1, cell.Row));
            });
        }
        private static readonly TimeSpan Budget = TimeSpan.FromSeconds(60);
        //◆ a deliberately short cut for the one leg whose whole point is returning at its own cut, chosen
        //◆  to establish that cheaply (seconds, not a whole default budget). That the resolution round trip settles
        //◆  well inside it, leaving the action's own dispatch as what actually lapses it, is observed at the case's
        //◆  own ActivateTarget/Resolved call site, not a timing property this value guarantees by itself.
        private static readonly TimeSpan NeverActionableBudget = TimeSpan.FromSeconds(3);
        private static readonly OwnedScope Scope = new OwnedScope("scope-chrome", OwnedScopeKind.Execution);
        private static readonly SessionRef Session = new SessionRef("exec-1", "session-1", 1);

        private static MonotonicCut Cut(TimeSpan bound)
        {
            return new MonotonicCut(TimeProvider.System.GetTimestamp(), bound);
        }

        private static readonly FrameBounds Bounds = new FrameBounds(10000000, 800, 600, TimeSpan.FromMilliseconds(200), 60);

        private static BrowserLaunchTerms Terms()
        {
            return new BrowserLaunchTerms(PinnedChrome.Image, PinnedChrome.ProfileRoot(), 800, 600);
        }

        private static string GreetingPage()
        {
            const string html = "<title>mega</title><h1 id='greeting'>hello</h1><script>console.log('mega-console-fact')</script>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        private static IProviderPage Opened(ChromeProvider provider, JobLaunchedChrome launcher, BrowserLaunchTerms launch = null)
        {
            Assert.Equal(PinnedChrome.Sha256, PinnedChrome.ActualSha256());
            IProviderPage page;
            ImmutableArray<ProcessRef> members;
            string code;
            ProviderDiagnostics diagnostics;
            Assert.Equal(ProviderStatus.Done, provider.Open(launch ?? Terms(), Scope, new SessionRef("exec-provider", "session-1", 1), Cut(Budget), CancellationToken.None, out page, out members, out code, out diagnostics));
            Assert.NotNull(page);
            Assert.Same(launcher.Root, Assert.Single(members));
            return page;
        }

        //◇ a page that repaints continuously, so the screencast keeps producing frames.
        private static string AnimatedPage()
        {
            const string html = "<div id='tick'>0</div><script>setInterval(function () { document.getElementById('tick').textContent = String(Date.now()); }, 30)</script>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        //◆ a page whose load is held by a busy script for about 2.5 s; #act records a click in #result.
        private static string BusyPage()
        {
            const string html = "<button id='act' onclick=\"document.getElementById('result').textContent='clicked'\">act</button><div id='result'>none</div><script>var end = Date.now() + 2500; while (Date.now() < end) {}</script>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        //◆ a never-actionable target and an ordinary one, each recording its own arrival in #clicks, so a
        //◆  case can tell an action that never landed from one that did and can prove no late replay.
        private static string HiddenTargetPage()
        {
            const string html = "<div id='hidden' style='display:none' onclick=\"document.getElementById('clicks').textContent+='hidden;'\">hidden</div>"
                + "<button id='visible' type='button' onclick=\"document.getElementById('clicks').textContent+='visible;'\">visible</button>"
                + "<div id='clicks'></div>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        //◆ waits (bounded by the real-time watchdog, never throwing) until the condition holds.
        private static bool Within(Func<bool> condition)
        {
            DateTime deadline = DateTime.UtcNow + ArmedTimerClock.Watchdog;
            while (!condition())
            {
                if (DateTime.UtcNow >= deadline) return false;
                Thread.Sleep(20);
            }
            return true;
        }

        private void RetiredWithNothingLeft(ChromeProvider provider, JobLaunchedChrome launcher)
        {
            RetiredWithNothingLeft(provider, launcher, Cut(Budget));
        }

        //◆ what a failing retirement needs in its receipt: the exact driver-identification branch the
        //◆  provider recorded, its own answer, and where the witness asset was looked for and whether it was
        //◆  there. It reads only the provider's existing internal diagnostic and the test's own filesystem view;
        //◆  it is not a product seam and it establishes nothing by itself.
        //◆ the bounded retirement course: how many fresh-cut passes Retire may be asked for before the
        //◆  case fails, and the pause between them. A driver that never signals exhausts this and fails.
        private const int RetirePasses = 20;
        private const int RetirePauseMilliseconds = 100;

        private static string DriverDiagnosis(ChromeProvider provider, ProviderCloseOutcome retired, ProviderStatus firstStatus, int passes)
        {
            string identity;
            try { identity = provider.ReadDriverIdentity(); }
            catch (Exception) { identity = "unreadable"; }
            string asset = "unknown";
            try
            {
                string path = Path.Combine(AppContext.BaseDirectory, Path.Combine("MegaAssets", "DriverStartupWitness.js"));
                asset = (File.Exists(path) ? "present" : "absent") + " at " + path;
            }
            catch (Exception) { asset = "unresolved"; }
            return "provider retirement " + retired.Status.ToString()
                + ", callbacks still running " + retired.CallbacksStillRunning.ToString(CultureInfo.InvariantCulture)
                + "; first pass answered " + firstStatus.ToString()
                + "; passes spent " + passes.ToString(CultureInfo.InvariantCulture) + " of " + RetirePasses.ToString(CultureInfo.InvariantCulture)
                + "; driver identification branch '" + identity + "'"
                + "; witness asset " + asset
                + "; base directory " + AppContext.BaseDirectory;
        }

        //◆ every owned leaf's identifier, settled status and fixed reason code, for a receipt line or a
        //◆  failure message. It reads only the facts the port already returned and establishes nothing itself;
        //◆  an unestablished (default) array is named as such rather than read as empty.
        private static string Described(ImmutableArray<BrowserProfileCleanup> profiles)
        {
            if (profiles.IsDefault) return "unestablished";
            string described = profiles.Length.ToString(CultureInfo.InvariantCulture) + "[";
            foreach (BrowserProfileCleanup profile in profiles)
            {
                if (profile == null) { described += "unestablished;"; continue; }
                described += (profile.LeafId ?? "unestablished") + "=" + profile.Status.ToString();
                if (profile.Reason != null) described += "/" + profile.Reason;
                described += ";";
            }
            return described + "]";
        }

        private void RetiredWithNothingLeft(ChromeProvider provider, JobLaunchedChrome launcher, MonotonicCut cut)
        {
            var failures = new List<Exception>();
            try
            {
                if (provider != null)
                {
                    //◆ Retire is asked again while it answers unsettled, each pass on its own fresh cut,
                    //◆  which its contract permits ("Each retry uses its own cut and never publishes late setup").
                    //◆  The success bar is unchanged and is still an actual observed exit reaching Done: a pass that
                    //◆  answers Expired or Unknown is never accepted, and the bound below is what fails the case.
                    //◇ Neither the SDK's Dispose returning nor its closed flag is a join, so the driver may not
                    //◇  have signalled when the first pass polls once. Convergence across passes is the thing
                    //◇  shipping needs; one pass sufficing is deliberately not claimed here.
                    int passes = 0;
                    ProviderCloseOutcome retired = null;
                    ProviderStatus firstStatus = ProviderStatus.Unknown;
                    while (passes < RetirePasses)
                    {
                        //◆ no owned-scope fact is relayed anywhere in this course, so the provider's only
                        //◆  evidence for its driver is the release of its own pin. That is the direct native route
                        //◆  and it is what every case reaching here exercises; the relayed-fact route is covered
                        //◆  separately and never substitutes for this one.
                        retired = provider.Retire(null, null, passes == 0 ? cut : Cut(Budget), CancellationToken.None);
                        if (passes == 0) firstStatus = retired.Status;
                        passes++;
                        if (retired.Status == ProviderStatus.Done && retired.CallbacksStillRunning == 0) break;
                        if (retired.Status == ProviderStatus.Failed || retired.Status == ProviderStatus.Closed) break;
                        if (passes < RetirePasses) Thread.Sleep(RetirePauseMilliseconds);
                    }
                    //◆ Surfaced unconditionally, success included: a convergence regression that moves this
                    //◆  from pass 1 to pass 19 must be visible in an ordinary passing receipt, not only discoverable
                    //◆  by reading a failure that never happens. This writes to the test's own ordinary output and
                    //◆  asserts nothing.
                    _output.WriteLine("provider retirement first pass answered " + firstStatus.ToString()
                        + "; converged to " + retired.Status.ToString() + " after " + passes.ToString(CultureInfo.InvariantCulture)
                        + " of " + RetirePasses.ToString(CultureInfo.InvariantCulture) + " passes"
                        + "; callbacks still running " + retired.CallbacksStillRunning.ToString(CultureInfo.InvariantCulture));
                    //◆ The oracles below are unchanged. This only adds, on a retirement that never reached
                    //◆  Done, the branch the provider actually reached, the asset base it resolved, the first pass's
                    //◆  answer and how many passes were spent, so a receipt names the cause instead of leaving it to
                    //◆  be guessed. It asserts nothing and changes no cleanup.
                    if (retired.Status != ProviderStatus.Done || retired.CallbacksStillRunning != 0)
                        failures.Add(new InvalidOperationException(DriverDiagnosis(provider, retired, firstStatus, passes)));
                    Assert.Equal(ProviderStatus.Done, retired.Status);
                    Assert.Equal(0, retired.CallbacksStillRunning);
                }
            }
            catch (Exception failure) { failures.Add(failure); }
            try
            {
                Assert.Equal(RetireOwnedStatus.Retired, launcher.Retire(new RetireOwnedRequest(Scope, Cut(Budget)), CancellationToken.None).Status);
            }
            catch (Exception failure) { failures.Add(failure); }
            try
            {
                DateTime deadline = DateTime.UtcNow + TimeSpan.FromMilliseconds(JobLaunchedChrome.ExitWaitMilliseconds);
                while (launcher.ActiveProcesses() > 0 && DateTime.UtcNow < deadline) Thread.Sleep(20);
                Assert.Equal(0, launcher.ActiveProcesses());
            }
            catch (Exception failure) { failures.Add(failure); }
            //◆ The subject's filesystem work follows actual provider join and Job emptiness, before
            //◆  fixture disposal. This is Mechanism/owned-Job proof, never B1 containment or shipping-host proof.
            if (failures.Count == 0 && provider != null)
            {
                try
                {
                    //◆ The facts as they stand before the one removal attempt, then the attempt's own
                    //◆  answer. Both are surfaced unconditionally, because the two together are what identify a
                    //◆  refusal: RemoveOwnedProfiles answers the unchanged facts without attempting anything when
                    //◆  a removal is already acting, this provider has not retired, or a setup is still acting,
                    //◆  and in that case every leaf reads Pending. A Pending pair is therefore a provider that
                    //◆  did not attempt; any other answer is a provider that attempted and settled.
                    //◇ The oracle below is unchanged and deliberately stricter than the port's own promise.
                    //◇  Reading only the second answer, as this did before, could not tell those two apart, which
                    //◇  is exactly the distinction a receipt needs before anyone calls this environmental.
                    ImmutableArray<BrowserProfileCleanup> before = provider.ReadProfiles();
                    ImmutableArray<BrowserProfileCleanup> profiles = provider.RemoveOwnedProfiles();
                    _output.WriteLine("owned profiles before the removal attempt " + Described(before)
                        + "; after it " + Described(profiles));
                    Assert.False(profiles.IsDefault);
                    foreach (BrowserProfileCleanup profile in profiles)
                    {
                        //◆ Named in full, because a bare Assert.True here cannot say which leaf answered
                        //◆  what, nor why, and the port attempts each leaf once and keeps any non-Pending fact, so
                        //◆  a refused leaf is never reattempted and the reason is the whole of the evidence.
                        Assert.True(profile.Status == BrowserProfileCleanupStatus.Removed || profile.Status == BrowserProfileCleanupStatus.AlreadyAbsent,
                            "owned profile leaf '" + (profile.LeafId ?? "unestablished") + "' answered " + profile.Status
                            + " with reason '" + (profile.Reason ?? "none") + "'; before the attempt " + Described(before)
                            + "; RemoveOwnedProfiles attempts each leaf once and keeps any non-Pending fact, so this"
                            + " leaf is never reattempted and no retry here could change it");
                        Assert.False(Directory.Exists(Path.Combine(PinnedChrome.ProfileRoot(), profile.LeafId)),
                            "owned profile leaf '" + (profile.LeafId ?? "unestablished") + "' answered " + profile.Status
                            + " but its directory is still present under the profile root");
                    }
                }
                catch (Exception failure) { failures.Add(failure); }
            }
            if (failures.Count == 1) ExceptionDispatchInfo.Capture(failures[0]).Throw();
            if (failures.Count > 1) throw new AggregateException("provider retirement and owned Job cleanup failed", failures);
        }

        private static void Eventually(Func<bool> condition, string what)
        {
            DateTime deadline = DateTime.UtcNow + ArmedTimerClock.Watchdog;
            while (!condition())
            {
                if (DateTime.UtcNow >= deadline) throw new TimeoutException(what);
                Thread.Sleep(20);
            }
        }

        //◇ B1 observes the contained members after the Open and after the completed navigation, each on its own held
        //◇ task, so the case waits (bounded) for each count.
        [Fact]
        public void ChromeProvider_OpensABlankPageCapturesActsAndReads_AndJoinsEveryTailOnRetire()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var ingress = new RecordingIngress();
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), ingress, TimeProvider.System);
                Assert.Equal(BrowserLaunchContainment.None, provider.ReadBrowserLaunchContainment());
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProcessContainment.OwnedJob, launcher.Containment);
                Assert.Equal(BrowserLaunchContainment.Contained, provider.ReadBrowserLaunchContainment());
                Assert.True(Within(() => launcher.Observations == 1));
                ProviderObservation blank = page.Observe(new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty), "body *", Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, blank.Status);
                Assert.Equal(Disposition.Absent, Assert.Single(blank.Details).Observation);
                ScreencastOutcome cast = page.Subscribe(new FrameBounds(10000000, 800, 600, TimeSpan.FromMilliseconds(200), 60), Session, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderStatus.Done, cast.Status);
                Assert.Equal(1, ingress.Begins);
                page.BeginOperationSpan();
                ProviderOperationOutcome navigated = page.Execute(CommandIntent.Navigate, GreetingPage(), null, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, navigated.Status);
                Assert.True(navigated.DeliveryObserved);
                //◆ the page's console text is NOT in this command's answer: it is an asynchronous observation
                //◆  of the session, read on its own execution-scoped order with its own receipt time. The same
                //◆  entry, the same receipt-time requirement and the same no-fabrication rule are asserted there.
                Assert.DoesNotContain(navigated.Diagnostics, entry => entry.Kind == "console.log");
                SessionDiagnosticsReading logged = provider.ReadSessionDiagnostics(0);
                Assert.Equal(SessionDiagnosticsReadingStatus.Read, logged.Status);
                Assert.Contains(logged.Events, each => each.Kind == "console.log" && each.Message == "mega-console-fact"
                    && each.Observed != null && each.Sequence > 0 && each.Session != null);
                Assert.Equal(DiagnosticsCollection.Observed, logged.Collection);
                Assert.Equal(DiagnosticsCollection.Observed, navigated.Collection);
                Assert.True(Within(() => launcher.Observations == 2));
                FrameEvent frame = ingress.AwaitFrame();
                Assert.Equal(0xFF, frame.Jpeg[0]);
                Assert.Equal(0xD8, frame.Jpeg[1]);
                Assert.True(frame.Width > 0 && frame.Height > 0 && frame.Width <= 800 && frame.Height <= 600);
                Assert.Same(Session, frame.Session);
                Assert.Equal("exec-1", frame.ExecutionId);
                Assert.Equal(ScriptedHostObservation.Domain, frame.Source.ClockDomain);
                Assert.False(frame.Source.SourceKnown);
                ProviderObservation read = page.Observe(new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty), "#greeting", Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, read.Status);
                Assert.Equal("hello", Assert.Single(Assert.Single(read.Details).Cells).ProtectedObserved);
                ProviderOperationOutcome clicked = page.Execute(CommandIntent.ActivateTarget, "#greeting", null, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, clicked.Status);
                ProviderCloseOutcome unsubscribed = page.Unsubscribe(Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderStatus.Done, unsubscribed.Status);
                Assert.Equal(1, ingress.Ends);
                ProviderCloseOutcome closed = page.Close(Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderStatus.Done, closed.Status);
                Assert.False(page.ReadPageClosed().Closed);
                RetiredWithNothingLeft(provider, launcher);
                Assert.False(provider.ReadDisconnect().Disconnected);
                Assert.Equal(0, ingress.LateEnqueues);
                Assert.Equal(1, launcher.Launches);
            }
        }

        //◇ The early Retire returns at its own cut while the callback is still held: the hold ends by this case's
        //◇ release, never by its watchdog. Actual animated-page progress precedes arming; the held Frame's own
        //◇ completion, rather than a warmup frame, must precede the reservation's end.
        [Fact]
        public void ChromeProvider_RetireStaysUnfinished_WhileAScreencastCallbackIsHeld_ThenJoinsIt()
        {
            var launcher = new JobLaunchedChrome();
            var held = new Hold();
            var ingress = new RecordingIngress();
            ChromeProvider provider = null;
            BrowserLaunchTerms launch = null;
            var failures = new List<Exception>();
            try
            {
                provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), ingress, TimeProvider.System);
                launch = Terms();
                IProviderPage page = Opened(provider, launcher, launch);
                ProviderOperationOutcome navigation = page.Execute(CommandIntent.Navigate, AnimatedPage(), null, Cut(TimeSpan.FromSeconds(30)), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, navigation.Status);
                Assert.Equal(ProviderStatus.Done, page.Subscribe(Bounds, Session, Cut(Budget), CancellationToken.None).Status);
                AssertFrameForSession(ingress.AwaitFrame());
                ingress.HoldNext(held);
                held.AwaitEntered(() => ingress.Describe() + "; navigation status=" + navigation.Status + "; control lost=" + provider.ReadDisconnect().Disconnected + "; page closed=" + page.ReadPageClosed().Closed + "; root exited=" + launcher.RootExited);
                AssertFrameForSession(ingress.HeldEvent(held));
                int entered = ingress.HeldEnqueueIndex(held);
                Assert.True(entered >= 0, "the held frame has no enqueue order");
                Assert.Equal(-1, ingress.HeldCompletionIndex(held));
                ProviderCloseOutcome early = provider.Retire(null, null, Cut(TimeSpan.FromSeconds(3)), CancellationToken.None);
                Assert.NotEqual(ProviderStatus.Done, early.Status);
                Assert.True(early.CallbacksStillRunning > 0);
                Assert.Equal(-1, ingress.HeldCompletionIndex(held));
                held.Release();
                ProviderCloseOutcome joined = provider.Retire(null, null, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderStatus.Done, joined.Status);
                Assert.Equal(0, joined.CallbacksStillRunning);
                string[] order = ingress.Order();
                int completed = ingress.HeldCompletionIndex(held);
                Assert.True(completed > entered && completed < order.Length, "the held frame did not complete after its enqueue");
                Assert.Equal("enqueued", order[completed]);
                Assert.True(completed < Array.IndexOf(order, "end"), "the held frame completed after the reservation ended");
                Assert.Equal(1, ingress.Ends);
                Assert.Equal(0, ingress.LateEnqueues);
            }
            catch (Exception failure) { failures.Add(failure); }
            finally
            {
                try { held.Release(); }
                catch (Exception failure) { failures.Add(failure); }
                try { RetiredWithNothingLeft(provider, launcher); }
                catch (Exception failure) { failures.Add(failure); }
                try { launcher.Dispose(); }
                catch (Exception failure) { failures.Add(failure); }
            }
            if (failures.Count > 0)
                throw new AggregateException("held callback case at " + (launch == null ? "profile not created" : launch.ProfileRoot), failures);
        }

        //◆ actual frame identity/available bytes only; this is not a JPEG qualification.
        private static void AssertFrameForSession(FrameEvent frame)
        {
            Assert.NotNull(frame);
            Assert.Equal(FrameEventKind.Frame, frame.Kind);
            Assert.False(frame.Jpeg.IsDefaultOrEmpty);
            Assert.Same(Session, frame.Session);
            Assert.Equal("exec-1", frame.ExecutionId);
            Assert.InRange(frame.Width, 1, Bounds.MaxWidth);
            Assert.InRange(frame.Height, 1, Bounds.MaxHeight);
        }

        //◇ The clock is made to throw only while the case waits on the animated page's frames, when nothing else
        //◇ reads it, and no report exists before that.
        [Fact]
        public void ChromeProvider_ReportsAFrameItCouldNotProcess_AsAProviderLoss_WhenTheClockThrowsInTheCallback()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var observation = new ScriptedHostObservation(TimeProvider.System);
                var ingress = new RecordingIngress();
                var provider = new ChromeProvider(launcher, observation, ingress, TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProviderStatus.Done, page.Subscribe(Bounds, Session, Cut(Budget), CancellationToken.None).Status);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, AnimatedPage(), null, Cut(Budget), CancellationToken.None).Status);
                ingress.AwaitFrame();
                Assert.DoesNotContain(ingress.Events(), each => each.Kind == FrameEventKind.Degradation);
                observation.ThrowOnRead = true;
                FrameEvent report;
                try
                {
                    report = ingress.AwaitDegradation();
                }
                finally
                {
                    observation.ThrowOnRead = false;
                }
                Assert.Equal(FrameEventKind.Degradation, report.Kind);
                Assert.Equal("frame-unprocessed", report.DegradationStage);
                Assert.Same(Session, report.Session);
                Assert.Null(report.Source);
                Assert.Equal(FrameLossStage.Provider, report.Loss.Stage);
                Assert.Equal(1, report.Loss.KnownCount);
                Assert.True(report.Loss.CountComplete);
                Assert.Equal(1, report.Loss.Reports);
                Assert.Equal(0, report.Loss.UnknownCountReports);
                Assert.Equal(0, ingress.LateEnqueues);
                RetiredWithNothingLeft(provider, launcher);
                Assert.Equal(0, ingress.LateEnqueues);
            }
        }

        [Fact]
        public void ChromeProvider_ReportsAFrameWhoseEnqueueFailed_AsAProviderLossWithNoCount()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var ingress = new RecordingIngress { ThrowOnFrames = true };
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), ingress, TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProviderStatus.Done, page.Subscribe(Bounds, Session, Cut(Budget), CancellationToken.None).Status);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, AnimatedPage(), null, Cut(Budget), CancellationToken.None).Status);
                FrameEvent report = ingress.AwaitDegradation();
                Assert.DoesNotContain(ingress.Events(), each => each.Kind == FrameEventKind.Frame);
                ingress.ThrowOnFrames = false;
                Assert.Equal("enqueue-failed", report.DegradationStage);
                Assert.Same(Session, report.Session);
                Assert.Null(report.Source);
                Assert.Equal(FrameLossStage.Provider, report.Loss.Stage);
                Assert.Equal(0, report.Loss.KnownCount);
                Assert.False(report.Loss.CountComplete);
                Assert.Equal(1, report.Loss.Reports);
                Assert.Equal(1, report.Loss.UnknownCountReports);
                RetiredWithNothingLeft(provider, launcher);
                Assert.Equal(0, ingress.LateEnqueues);
            }
        }

        [Fact]
        public void ChromeProvider_KeepsTheControlLossAndAnswersConnectionLost_WhenTheRootIsKilled()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                Assert.False(provider.ReadDisconnect().Disconnected);
                launcher.KillRoot();
                Assert.True(launcher.RootExited);
                Eventually(() => provider.ReadDisconnect().Disconnected, "the control loss was never recorded");
                Assert.NotNull(provider.ReadDisconnect().Received);
                ProviderOperationOutcome after = page.Execute(CommandIntent.Navigate, GreetingPage(), null, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.ConnectionLost, after.Status);
                Assert.False(after.DeliveryObserved);
                RetiredWithNothingLeft(provider, launcher);
            }
        }

        [Fact]
        public void ChromeProvider_KeepsThePageClosureWithoutControlLoss_WhenThePageCrashes()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                page.Execute(CommandIntent.Navigate, "chrome://crash", null, Cut(TimeSpan.FromSeconds(10)), CancellationToken.None);
                Eventually(() => page.ReadPageClosed().Closed, "the page crash was never recorded");
                Assert.NotNull(page.ReadPageClosed().Received);
                Assert.False(provider.ReadDisconnect().Disconnected);
                Assert.False(launcher.RootExited);
                Assert.Equal(ProviderOperationStatus.PageClosed, page.Execute(CommandIntent.ActivateTarget, "#greeting", null, Cut(Budget), CancellationToken.None).Status);
                page.Close(Cut(Budget), CancellationToken.None);
                RetiredWithNothingLeft(provider, launcher);
            }
        }

        //◆ Close still answers Done with zero running callbacks when the page already crashed and closed
        //◆  before this call: the crash stays the recorded closure, never rewritten as Mega's own close, the
        //◆  control connection is never lost, and a later Execute still answers PageClosed.
        //◇ This proves Close drains to Done after a pre-existing crash closure. It does not, and cannot
        //◇  from these assertions alone, discriminate whether that Done came from the browser context's own
        //◇  observed closure or from the page's already-closed state: an implementation that answered Done purely
        //◇  from the page's closed flag would satisfy every assertion here too, because no observation exposed by
        //◇  this provider (ReadPageClosed, ReadDisconnect, ReadBinding, ReadBoundary,
        //◇  ReadBrowserLaunchContainment, ReadProfiles, ReadConsole, ReadDriverIdentity) reports the context's own
        //◇  closure, and adding one would be a new production observability seam. The nearest indirect catch is
        //◇  RetiredWithNothingLeft's drain to ActiveProcesses() == 0 in the shared cleanup, which would only red if
        //◇  a leaked-open context kept the browser process alive; that is plausible but is neither claimed nor
        //◇  asserted here as the mechanism.
        [Fact]
        public void ChromeProvider_CloseStillDrainsToDone_WhenThePageAlreadyCrashedBeforeClose()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                page.Execute(CommandIntent.Navigate, "chrome://crash", null, Cut(TimeSpan.FromSeconds(10)), CancellationToken.None);
                Eventually(() => page.ReadPageClosed().Closed, "the page crash was never recorded");
                Assert.False(provider.ReadDisconnect().Disconnected);

                ProviderCloseOutcome closed = page.Close(Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderStatus.Done, closed.Status);
                Assert.Equal(0, closed.CallbacksStillRunning);

                //◆ the crash stays the recorded closure: it is never rewritten as Mega's own close.
                Assert.True(page.ReadPageClosed().Closed);
                Assert.NotNull(page.ReadPageClosed().Received);
                Assert.False(provider.ReadDisconnect().Disconnected);
                Assert.Equal(ProviderOperationStatus.PageClosed, page.Execute(CommandIntent.ActivateTarget, "#greeting", null, Cut(Budget), CancellationToken.None).Status);
                RetiredWithNothingLeft(provider, launcher);
            }
        }

        //◆ A pin that is gone is not an exit. When the owner of the driver's pin has already retired the
        //◆  scope, this provider's own release answers NoPin, which by its port's own words "says nothing about
        //◆  physical exit" — so Retire must refuse Done on that evidence even though the adoption succeeded.
        //◆ The premise is established, not asserted: the pin is dropped without terminating anything and
        //◆  the arrangement reports, under the same lock, that the handle was not signalled at that instant, so
        //◆  the driver was provably still running when its pin went away. The provider is then required to answer
        //◆  Unknown, and its own disclosure must name the NoPin release as the reason.
        //◇ This is the control the private adapter never had, and its absence is why the first real stock-B1
        //◇  course went red on a freeze whose Unit cases were green: the adapter held its own pin independently of
        //◇  any scope retirement, so no case ever presented the provider with a pin another owner had taken away.
        //◇ It also guards the fix: any future change that lets NoPin alone, an empty member list, a returned
        //◇  Dispose or a disconnect stand in for an observed exit turns this case green and must not.
        //◇ The driver's own end after the provider disposes it is deliberately not asserted here: both
        //◇  Exited and NotPresent are possible by then and neither is this control's subject.
        [Fact]
        public void ChromeProvider_RefusesDone_WhenAnotherOwnerTookItsDriverPinWhileTheDriverStillRan()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                Opened(provider, launcher);
                Assert.True(launcher.DriverPinHeld, "the driver was never adopted, so this control has no premise: " + provider.ReadDriverIdentity());
                ProcessRef driver = launcher.Driver;
                Assert.NotNull(driver);
                Assert.Equal(1, launcher.Registrations);

                //◆ another owner retires the scope: the entry goes, nothing is terminated, and the handle
                //◆  was not signalled at that instant, so the driver was still running.
                bool wasSignalled;
                Assert.True(launcher.DropDriverPinWithoutTerminating(out wasSignalled));
                Assert.False(wasSignalled, "the driver had already exited, so this control cannot establish NoPin over a live driver");
                Assert.False(launcher.DriverPinHeld);
                Assert.Equal(0, launcher.Releases);
                Assert.Equal(ExitPinRelease.NoPin, launcher.ReleaseExited(driver, Cut(Budget), CancellationToken.None));

                //◆ the provider refuses Done on a pin it no longer holds, and says why.
                ProviderCloseOutcome refused = provider.Retire(null, null, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderStatus.Unknown, refused.Status);
                Assert.Contains("release NoPin", provider.ReadDriverIdentity());
                Assert.Contains("exitObserved false", provider.ReadDriverIdentity());

                //◆ owned cleanup still drains the launched tree, whatever the provider answered.
                Assert.Equal(RetireOwnedStatus.Retired, launcher.Retire(new RetireOwnedRequest(Scope, Cut(Budget)), CancellationToken.None).Status);
                DateTime deadline = DateTime.UtcNow + TimeSpan.FromMilliseconds(JobLaunchedChrome.ExitWaitMilliseconds);
                while (launcher.ActiveProcesses() > 0 && DateTime.UtcNow < deadline) Thread.Sleep(20);
                Assert.Equal(0, launcher.ActiveProcesses());
            }
        }

        //◆ A relayed owned-scope retirement that is not this driver's own settled scope establishes nothing,
        //◆  and each refusal is required separately. The premise is set up the way production actually reaches this
        //◆  point and not by assertion: the provider is asked to stop on a zero cut, which schedules its SDK
        //◆  disposal without joining it, then the scope's own owner really retires the scope, observes the driver's
        //◆  exit through its retained handle and returns that pin. From then on the provider's own release can only
        //◆  answer NoPin, so a relayed fact is its only remaining route and every leg below is a live question.
        //◆ The last leg is what stops the refusals from passing vacuously: the same provider, at the same
        //◆  moment, with nothing changed but the fact itself, must reach Done on the real answer. A provider wedged
        //◆  at Unknown would satisfy every refusal and fail here.
        [Fact]
        public void ChromeProvider_RefusesDone_WhenTheRelayedScopeFactIsAnotherScopeOrUnsettledOrUnestablished()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                Opened(provider, launcher);
                Assert.True(launcher.DriverPinHeld, "the driver was never adopted, so this control has no premise: " + provider.ReadDriverIdentity());
                ProcessRef driver = launcher.Driver;
                Assert.NotNull(driver);
                Assert.Equal(1, launcher.Registrations);

                //◆ the stop fan-out on a zero cut, exactly as the composition issues it before any scope
                //◆  retirement: it relays no fact, cannot join its own disposal inside that cut, and releases
                //◆  nothing, so the driver's exit is still unestablished here.
                Assert.NotEqual(ProviderStatus.Done, provider.Retire(null, null, Cut(TimeSpan.Zero), CancellationToken.None).Status);
                Assert.Equal(0, launcher.Releases);
                Assert.True(launcher.DriverPinHeld);

                //◆ the scope's own owner now retires it for real and returns the driver pin only after
                //◆  observing that exact handle signal. This is the fact, produced rather than fabricated.
                RetireOwnedResult settled = launcher.Retire(new RetireOwnedRequest(Scope, Cut(Budget)), CancellationToken.None);
                Assert.Equal(RetireOwnedStatus.Retired, settled.Status);
                Assert.False(settled.StillOwned.IsDefault);
                Assert.Empty(settled.StillOwned);
                Assert.Equal(1, launcher.Releases);
                Assert.False(launcher.DriverPinHeld);

                //◆ and the provider's own pin route is now genuinely dead, not merely assumed to be.
                Assert.Equal(ExitPinRelease.NoPin, launcher.ReleaseExited(driver, Cut(Budget), CancellationToken.None));

                //◆ none of these is that fact. A neighbouring scope id and the same id under another kind
                //◆  are both a different scope. Owed never settles a scope, least of all with an empty list. A
                //◆  default StillOwned is an unestablished list rather than an empty one, and Retired is that
                //◆  enumeration's zero value, so an unset result would otherwise read as the strongest fact there
                //◆  is. A non-empty list names something still owned. A missing scope or a missing result is no
                //◆  relay at all.
                var refused = new[]
                {
                    new KeyValuePair<OwnedScope, RetireOwnedResult>(new OwnedScope(Scope.ScopeId + "-other", Scope.Kind), settled),
                    new KeyValuePair<OwnedScope, RetireOwnedResult>(new OwnedScope(Scope.ScopeId, OwnedScopeKind.SharedWorker), settled),
                    new KeyValuePair<OwnedScope, RetireOwnedResult>(Scope, new RetireOwnedResult(RetireOwnedStatus.Owed, ImmutableArray<ProcessRef>.Empty)),
                    new KeyValuePair<OwnedScope, RetireOwnedResult>(Scope, new RetireOwnedResult(RetireOwnedStatus.Retired, default(ImmutableArray<ProcessRef>))),
                    new KeyValuePair<OwnedScope, RetireOwnedResult>(Scope, new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray.Create(driver))),
                    new KeyValuePair<OwnedScope, RetireOwnedResult>(Scope, null),
                    new KeyValuePair<OwnedScope, RetireOwnedResult>(null, settled)
                };
                foreach (KeyValuePair<OwnedScope, RetireOwnedResult> offered in refused)
                {
                    ProviderCloseOutcome answer = provider.Retire(offered.Key, offered.Value, Cut(Budget), CancellationToken.None);
                    string disclosed = provider.ReadDriverIdentity();
                    Assert.Equal(ProviderStatus.Unknown, answer.Status);
                    Assert.Contains("release NoPin", disclosed);
                    Assert.Contains("exitObserved false", disclosed);
                }

                //◆ the real answer for the real scope, and only now, establishes it.
                ProviderCloseOutcome accepted = provider.Retire(Scope, settled, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderStatus.Done, accepted.Status);
                Assert.Equal(0, accepted.CallbacksStillRunning);
                Assert.Contains("release scope-retired:Execution/scope-chrome", provider.ReadDriverIdentity());
                Assert.Contains("exitObserved true", provider.ReadDriverIdentity());

                //◆ and the fact released no pin of its own: the one release was the scope owner's.
                Assert.Equal(1, launcher.Releases);
                DateTime deadline = DateTime.UtcNow + TimeSpan.FromMilliseconds(JobLaunchedChrome.ExitWaitMilliseconds);
                while (launcher.ActiveProcesses() > 0 && DateTime.UtcNow < deadline) Thread.Sleep(20);
                Assert.Equal(0, launcher.ActiveProcesses());
            }
        }

        //◆ The whole healthy course in the order the composition actually runs it: stop fan-out, the scope's
        //◆  own retirement, then the provider's retirement carrying that answer. The driver's exit is established
        //◆  by the scope owner that still held its handle, every one of this provider's own SDK joins still
        //◆  completes, and only then is it Done with its owned profile leaves settled and its Job empty.
        //◆ This is the route the real composition takes, so it is the one that has to work. The provider
        //◆  never released a pin here and never could have: by the time it was asked, its scope's owner had already
        //◆  returned that pin after observing the exit.
        [Fact]
        public void ChromeProvider_ProgressesToDone_WhenItsOwnScopeRetirementEstablishedTheDriverExit_AndEverySdkJoinCompleted()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, GreetingPage(), null, Cut(Budget), CancellationToken.None).Status);
                Assert.True(launcher.DriverPinHeld, "the driver was never adopted, so this course proves nothing about it: " + provider.ReadDriverIdentity());
                Assert.Equal(1, launcher.Registrations);
                Assert.NotEmpty(provider.ReadProfiles());
                ProcessRef driver = launcher.Driver;
                Assert.NotNull(driver);

                provider.Retire(null, null, Cut(TimeSpan.Zero), CancellationToken.None);
                RetireOwnedResult settled = launcher.Retire(new RetireOwnedRequest(Scope, Cut(Budget)), CancellationToken.None);
                Assert.Equal(RetireOwnedStatus.Retired, settled.Status);
                Assert.False(settled.StillOwned.IsDefault);
                Assert.Empty(settled.StillOwned);
                //◆ the scope owner observed the exit and returned the pin; the provider never did, and
                //◆  asking for that exact adopted identity now proves its own route is gone.
                Assert.Equal(1, launcher.Releases);
                Assert.Equal(ExitPinRelease.NoPin, launcher.ReleaseExited(driver, Cut(Budget), CancellationToken.None));

                //◆ the same bounded course the direct native route uses, on fresh cuts, with the relayed
                //◆  answer supplied each pass. Convergence is the subject; one pass sufficing is not claimed.
                int passes = 0;
                ProviderCloseOutcome retired = null;
                ProviderStatus firstStatus = ProviderStatus.Unknown;
                while (passes < RetirePasses)
                {
                    retired = provider.Retire(Scope, settled, Cut(Budget), CancellationToken.None);
                    if (passes == 0) firstStatus = retired.Status;
                    passes++;
                    if (retired.Status == ProviderStatus.Done && retired.CallbacksStillRunning == 0) break;
                    if (retired.Status == ProviderStatus.Failed || retired.Status == ProviderStatus.Closed) break;
                    if (passes < RetirePasses) Thread.Sleep(RetirePauseMilliseconds);
                }
                _output.WriteLine("relayed-fact retirement first pass answered " + firstStatus.ToString()
                    + "; converged to " + retired.Status.ToString()
                    + " after " + passes.ToString(CultureInfo.InvariantCulture) + " of " + RetirePasses.ToString(CultureInfo.InvariantCulture)
                    + " passes; driver " + provider.ReadDriverIdentity());
                if (retired.Status != ProviderStatus.Done || retired.CallbacksStillRunning != 0)
                    throw new InvalidOperationException(DriverDiagnosis(provider, retired, firstStatus, passes));
                Assert.Equal(ProviderStatus.Done, retired.Status);
                Assert.Equal(0, retired.CallbacksStillRunning);
                Assert.Contains("release scope-retired:Execution/scope-chrome", provider.ReadDriverIdentity());
                Assert.Contains("exitObserved true", provider.ReadDriverIdentity());
                Assert.Equal(1, launcher.Releases);

                //◆ the provider's own filesystem work still had to happen, and did.
                ImmutableArray<BrowserProfileCleanup> profiles = provider.RemoveOwnedProfiles();
                Assert.False(profiles.IsDefault);
                Assert.NotEmpty(profiles);
                foreach (BrowserProfileCleanup profile in profiles)
                {
                    Assert.True(profile.Status == BrowserProfileCleanupStatus.Removed || profile.Status == BrowserProfileCleanupStatus.AlreadyAbsent);
                    Assert.False(Directory.Exists(Path.Combine(PinnedChrome.ProfileRoot(), profile.LeafId)));
                }
                DateTime deadline = DateTime.UtcNow + TimeSpan.FromMilliseconds(JobLaunchedChrome.ExitWaitMilliseconds);
                while (launcher.ActiveProcesses() > 0 && DateTime.UtcNow < deadline) Thread.Sleep(20);
                Assert.Equal(0, launcher.ActiveProcesses());
            }
        }

        //◆ The strongest possible relayed fact cannot stand in for this provider's own SDK join. It is
        //◆  offered on the very first retirement, on a zero cut, so the disposal that retirement has just scheduled
        //◆  is still acting when the answer is composed: Done is refused even though the driver's exit is now
        //◆  established and latched. The same provider then converges to Done once that work actually joins.
        //◆ The fact is built here rather than produced by a real scope retirement, deliberately: this
        //◆  control's subject is the SDK join, and handing the provider the most favourable driver evidence that
        //◆  exists makes the refusal stronger rather than weaker.
        //◇ This is the assertion that fails if a future change ever lets a relayed owned-scope answer short
        //◇  circuit the quiet join, the callback count or the profile work.
        [Fact]
        public void ChromeProvider_RefusesDone_WhenAValidScopeFactArrivesWhileItsOwnSdkWorkStillActs()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                Opened(provider, launcher);
                Assert.True(launcher.DriverPinHeld, "the driver was never adopted, so this control has no premise: " + provider.ReadDriverIdentity());
                var settled = new RetireOwnedResult(RetireOwnedStatus.Retired, ImmutableArray<ProcessRef>.Empty);

                //◆ first retirement, zero cut: the browser is still alive, so the disposal this call
                //◆  schedules cannot have joined inside a cut that is already spent.
                ProviderCloseOutcome unjoined = provider.Retire(Scope, settled, Cut(TimeSpan.Zero), CancellationToken.None);
                Assert.NotEqual(ProviderStatus.Done, unjoined.Status);
                //◆ the driver's exit was nonetheless established and latched by that fact, so what refused
                //◆  Done was this provider's own unfinished work and nothing else.
                Assert.Contains("exitObserved true", provider.ReadDriverIdentity());

                //◆ and once that work really joins, the same provider answers Done.
                RetiredWithNothingLeft(provider, launcher);
            }
        }

        //◇ The root is killed inside Retire's wait for the page close it requested, before the provider cuts the
        //◇ connection.
        [Fact]
        public void ChromeProvider_KeepsTheControlLoss_WhenTheRootIsKilledWhileRetireActs()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var clock = new HookedSystemClock();
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), clock);
                IProviderPage page = Opened(provider, launcher);
                Assert.False(provider.ReadDisconnect().Disconnected);
                bool killedInside = false;
                clock.AtNextTimer(() =>
                {
                    launcher.KillRoot();
                    killedInside = true;
                    Within(() => provider.ReadDisconnect().Disconnected);
                });
                ProviderCloseOutcome retired = provider.Retire(null, null, Cut(Budget), CancellationToken.None);
                Assert.True(killedInside);
                Assert.True(launcher.RootExited);
                Assert.True(provider.ReadDisconnect().Disconnected);
                Assert.NotNull(provider.ReadDisconnect().Received);
                Assert.Equal(ProviderStatus.Done, retired.Status);
                RetiredWithNothingLeft(provider, launcher);
            }
        }

        //◇ Message handling is held behind a screencast callback while the crash is caused; the hold is released
        //◇ inside Close's own wait, so the crash is handled while that Close acts.
        [Fact]
        public void ChromeProvider_KeepsACrashAsTheClosure_WhenItArrivesWhileItsOwnCloseActs()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var clock = new HookedSystemClock();
                var held = new Hold();
                var ingress = new RecordingIngress();
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), ingress, clock);
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, AnimatedPage(), null, Cut(Budget), CancellationToken.None).Status);
                Assert.Equal(ProviderStatus.Done, page.Subscribe(Bounds, Session, Cut(Budget), CancellationToken.None).Status);
                ingress.HoldNext(held);
                held.AwaitEntered();
                page.Execute(CommandIntent.Navigate, "chrome://crash", null, Cut(TimeSpan.FromSeconds(10)), CancellationToken.None);
                Assert.False(page.ReadPageClosed().Closed);
                clock.AtNextTimer(held.Release);
                ProviderCloseOutcome closed = page.Close(Cut(Budget), CancellationToken.None);
                Assert.True(held.Entered);
                Assert.Equal(ProviderStatus.Done, closed.Status);
                Assert.True(page.ReadPageClosed().Closed);
                Assert.NotNull(page.ReadPageClosed().Received);
                Assert.False(provider.ReadDisconnect().Disconnected);
                RetiredWithNothingLeft(provider, launcher);
            }
        }

        //◇ The cut is lapsed (by the clock's offset) inside that wait, and the earlier navigation completes before
        //◇ any timer fires; the click it would have sent never reaches the page.
        [Fact]
        public void ChromeProvider_DispatchesNothing_WhenItsCutLapsedWhileAnEarlierCallWasAwaited()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var clock = new HookedSystemClock();
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), clock);
                IProviderPage page = Opened(provider, launcher);
                using (var withdraw = new CancellationTokenSource(TimeSpan.FromMilliseconds(300)))
                {
                    ProviderOperationOutcome loading = page.Execute(CommandIntent.Navigate, BusyPage(), null, clock.Cut(TimeSpan.FromSeconds(30)), withdraw.Token);
                    Assert.Equal(ProviderOperationStatus.CompletionUnknown, loading.Status);
                }
                clock.AtNextTimer(() => clock.Jump(TimeSpan.FromHours(1)));
                ProviderOperationOutcome click = page.Execute(CommandIntent.ActivateTarget, "#act", null, clock.Cut(TimeSpan.FromSeconds(30)), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Expired, click.Status);
                Assert.False(click.DeliveryObserved);
                ProviderObservation after = page.Observe(new BrowserReadSelection(BrowserReadKind.TextContent, null, null, ImmutableArray<string>.Empty), "#result", clock.Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, after.Status);
                Assert.Equal("none", Assert.Single(Assert.Single(after.Details).Cells).ProtectedObserved);
                RetiredWithNothingLeft(provider, launcher, clock.Cut(Budget));
            }
        }

        //◆ Three different negatives, each positively established by the branch it actually reaches.
        //◆  Failed is only the settled negative: the provider's own pre-dispatch resolution found no node, so
        //◆  nothing was dispatched (target-missing). CompletionUnknown is an unresolved target, where the
        //◆  selector cannot be parsed at all: that establishes neither presence nor absence while this call's cut
        //◆  is still wide open (target-unresolved). Expired is this call returning at its own cut with the action
        //◆  still unsettled.
        //◆ The never-actionable target belongs to the Expired leg, not the unknown one. The provider gives
        //◆  each acting call an SDK timeout derived from its own remaining cut, so a target that never becomes
        //◆  actionable keeps the SDK waiting exactly as long as the cut allows and the cut lapses first, which is
        //◆  the contract's own meaning for Expired ("the call returned at its cut unsettled"). A deliberately
        //◆  short budget establishes that honestly and quickly instead of spending a whole default budget doing it.
        //◇ This leg previously expected CompletionUnknown from the hidden control, carried over from the old
        //◇  SDK, which failed a not-visible click immediately and well inside the cut. Playwright instead auto-waits
        //◇  actionability until the timeout it was given, so under the current mapping the cut always lapses first
        //◇  and CompletionUnknown is unreachable from this premise. Root's native run showed exactly that (Expired
        //◇  after the full budget). The classification is the contract's; the old premise was the defect.
        //◇ The missing and unresolved legs are pinned by their own ProviderCode because each is this
        //◇  provider's one documented code for that exact branch (Surface.Required___ChromeProvider.cs: ProviderCode
        //◇  is this call's own diagnostic, "never certifying anything beyond its own text"). The Expired leg is
        //◇  deliberately NOT pinned to a diagnostic string: Root's native run answered Expired through "call:timeout"
        //◇  (Classify read the exception after the native SDK's own action timeout fired), not "call:Expired" (Await
        //◇  observing the cut lapsed first). Both are this provider's own diagnostic for the same race at the same
        //◇  boundary -- native SDK timeout and this call's own cut answer, legitimately either order near it -- and
        //◇  the contract draws no business meaning from which one arrives; only Status does. Asserting one exact
        //◇  string here would make the case depend on which side of that race ran, not on the guarantee.
        [Fact]
        public void ChromeProvider_AnswersFailedOnlyForASettledNegative_UnknownForAnUnresolvedTarget_AndExpiredAtItsOwnCut()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, HiddenTargetPage(), null, Cut(Budget), CancellationToken.None).Status);

                //◆ settled negative: resolved to no node before anything was dispatched.
                ProviderOperationOutcome missing = page.Execute(CommandIntent.ActivateTarget, "#absent", null, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Failed, missing.Status);
                Assert.Equal("target-missing", missing.ProviderCode);
                Assert.False(missing.DeliveryObserved);

                //◆ unresolved while the cut is still open: neither presence nor absence was established.
                ProviderOperationOutcome unresolved = page.Execute(CommandIntent.ActivateTarget, "[", null, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.CompletionUnknown, unresolved.Status);
                Assert.Equal("target-unresolved", unresolved.ProviderCode);
                Assert.False(unresolved.DeliveryObserved);

                //◆ the never-actionable target returns at its own short cut, unsettled. One cut, stamped
                //◆  once and reused: the same object is read for "alive" before the call and reread for "lapsed"
                //◆  after it, in its own TimeProvider domain, so the evidence is this cut's own answer about
                //◆  itself rather than an independent wall-clock proxy that could disagree with it near a race.
                MonotonicCut hiddenCut = Cut(NeverActionableBudget);
                Assert.False(hiddenCut.Lapsed(TimeProvider.System.GetElapsedTime(hiddenCut.EntryTimestamp)),
                    "the never-actionable target's cut was already lapsed before its call was even made");
                ProviderOperationOutcome hidden = page.Execute(CommandIntent.ActivateTarget, "#hidden", null, hiddenCut, CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Expired, hidden.Status);
                Assert.False(hidden.DeliveryObserved);
                Assert.True(hiddenCut.Lapsed(TimeProvider.System.GetElapsedTime(hiddenCut.EntryTimestamp)),
                    "the call answered Expired but its own original cut has not lapsed, so that answer did not come from this cut");

                //◆ nothing was ever dispatched to either target, and no late replay arrives.
                Assert.Equal("", Actual(Read(page, BrowserReadKind.TextContent, "#clicks")));

                //◆ healthy progress afterwards, and only the one real action is recorded.
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget, "#visible", null, Cut(Budget), CancellationToken.None).Status);
                Assert.Equal("visible;", Actual(Read(page, BrowserReadKind.TextContent, "#clicks")));

                RetiredWithNothingLeft(provider, launcher);
            }
        }

        //◇ The navigation's observation is held 10 s by the launcher; the Navigate still answers Completed well
        //◇ inside that, the observation does happen, and Retire joins it.
        [Fact]
        public void ChromeProvider_AnswersACompletedNavigateWithoutWaitingForItsContainedObservation()
        {
            using (var launcher = new JobLaunchedChrome { SlowFrom = 2, SlowObservation = TimeSpan.FromSeconds(10) })
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                Assert.True(Within(() => launcher.Observations == 1));
                Stopwatch navigation = Stopwatch.StartNew();
                ProviderOperationOutcome navigated = page.Execute(CommandIntent.Navigate, GreetingPage(), null, Cut(Budget), CancellationToken.None);
                navigation.Stop();
                Assert.Equal(ProviderOperationStatus.Completed, navigated.Status);
                Assert.True(navigation.Elapsed < launcher.SlowObservation, "the Navigate waited " + navigation.Elapsed + " for its observation");
                Assert.True(Within(() => launcher.Observations == 2));
                RetiredWithNothingLeft(provider, launcher);
            }
        }

        //◆ The whole asynchronous-observation claim against a real page, in the one place the callbacks are
        //◆  actually taken. Console text emitted while NO command acts is retained and readable: the old route
        //◆  discarded exactly this at the next operation's BeginOperationSpan, so an idle log was silently lost.
        //◆  Text emitted between two commands is read once, after both, on its own order and never inside either
        //◆  command's answer. Two emissions of identical text stay two events with distinct sequences, because
        //◆  they are distinct occurrences and nothing de-duplicates by message. Reading alone releases nothing:
        //◆  the same events are handed out again until a cursor acknowledges them, and only then are they gone.
        //◆  Retirement clears none of it, so the tail stays readable after the browser is retired.
        //◇ Each leg waits for its own callback rather than assuming a receipt: a console callback is
        //◇  asynchronous, so the case bounds the wait and never reads an empty list as proof of nothing.
        [Fact]
        public void ChromeProvider_RetainsIdleAndCrossingConsoleAsSessionObservations_ReadableOnceAndAfterRetirement()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate,
                    "data:text/html;charset=utf-8," + Uri.EscapeDataString("<button id='go' onclick=\"console.log('same-text')\">go</button>"),
                    null, Cut(Budget), CancellationToken.None).Status);

                //◆ idle: no command acts, and the old route cleared exactly this at the next span.
                page.BeginOperationSpan();
                ProviderDiagnostics ended = page.EndOperationSpan();
                Assert.DoesNotContain(ended.Entries, each => each.Kind == "console.log");
                ProviderOperationOutcome idleEmit = page.Execute(CommandIntent.ActivateTarget, "#go", null, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Completed, idleEmit.Status);
                Assert.True(Within(() => provider.ReadSessionDiagnostics(0).Events.Length >= 1));

                //◆ a second emission of the SAME text from a distinct occurrence.
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.ActivateTarget, "#go", null, Cut(Budget), CancellationToken.None).Status);
                Assert.True(Within(() => provider.ReadSessionDiagnostics(0).Events.Length >= 2));

                SessionDiagnosticsReading read = provider.ReadSessionDiagnostics(0);
                Assert.Equal(SessionDiagnosticsReadingStatus.Read, read.Status);
                SessionDiagnosticEvent[] same = read.Events.Where(each => each.Message == "same-text").ToArray();
                Assert.True(same.Length >= 2, "identical console text from two occurrences collapsed into " + same.Length + " event(s)");
                Assert.NotEqual(same[0].Sequence, same[1].Sequence);
                Assert.True(same[1].Sequence > same[0].Sequence, "session diagnostics are not in first-observed order");
                foreach (SessionDiagnosticEvent each in same)
                {
                    Assert.Equal("console.log", each.Kind);
                    Assert.NotNull(each.Observed);
                    Assert.NotNull(each.Session);
                    Assert.Equal(Session.SessionId, each.Session.SessionId);
                }
                Assert.Equal(DiagnosticsCollection.Observed, read.Collection);
                Assert.False(read.Retired);

                //◆ reading alone acknowledges nothing: the same events come back.
                Assert.Equal(read.Events.Length, provider.ReadSessionDiagnostics(0).Events.Length);
                //◆ and a cursor does release them, exactly up to it.
                SessionDiagnosticsReading afterFirst = provider.ReadSessionDiagnostics(same[0].Sequence);
                Assert.DoesNotContain(afterFirst.Events, each => each.Sequence <= same[0].Sequence);
                Assert.Contains(afterFirst.Events, each => each.Sequence == same[1].Sequence);

                //◆ the tail survives retirement, which clears nothing.
                RetiredWithNothingLeft(provider, launcher);
                SessionDiagnosticsReading retired = provider.ReadSessionDiagnostics(same[0].Sequence);
                Assert.Equal(SessionDiagnosticsReadingStatus.Read, retired.Status);
                Assert.True(retired.Retired);
                Assert.Contains(retired.Events, each => each.Sequence == same[1].Sequence && each.Message == "same-text");
            }
        }

        [Fact]
        public void ChromeProvider_LaunchesNothing_WhenRetireClosedOpenAdmissionFirst()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                Assert.Equal(ProviderStatus.Done, provider.Retire(null, null, Cut(Budget), CancellationToken.None).Status);
                IProviderPage page;
                ImmutableArray<ProcessRef> members;
                string code;
            ProviderDiagnostics diagnostics;
                Assert.Equal(ProviderStatus.Failed, provider.Open(Terms(), Scope, new SessionRef("exec-provider", "session-1", 1), Cut(Budget), CancellationToken.None, out page, out members, out code, out diagnostics));
                Assert.Null(page);
                Assert.Empty(members);
                Assert.Equal(0, launcher.Launches);
                Assert.Equal(BrowserLaunchContainment.None, provider.ReadBrowserLaunchContainment());
            }
        }
    }
}
