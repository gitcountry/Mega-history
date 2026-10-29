// ◆ Real-child Unit cases for the ChromeProvider Mechanism on the pinned Chrome 149 image under test-owned Job
//   containment; native-slot runs only. A Mechanism result: never the B1 Pair, Box or shipping proof.
using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Collections.Immutable;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    // [Constraint] each case launches its own Chrome into its own Job, verifies the pinned image hash first, and ends
    //   with the provider's Retire, the Job's retirement and zero active Job processes; profiles go under this run's
    //   TEMP.
    public sealed class ChromeProviderUnitTest
    {
        // [Constraint] Every read case has an independent real browser and Job. Preserve the primary assertion if
        //   provider retirement also fails; the Job's disposal still owns all native process cleanup.
        private static void WithReadPage(string html, Action<IProviderPage> body)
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

        // [Constraint] a page that repaints continuously, so the screencast keeps producing frames.
        private static string AnimatedPage()
        {
            const string html = "<div id='tick'>0</div><script>setInterval(function () { document.getElementById('tick').textContent = String(Date.now()); }, 30)</script>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        // [Constraint] a page whose load is held by a busy script for about 2.5 s; #act records a click in #result.
        private static string BusyPage()
        {
            const string html = "<button id='act' onclick=\"document.getElementById('result').textContent='clicked'\">act</button><div id='result'>none</div><script>var end = Date.now() + 2500; while (Date.now() < end) {}</script>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        private static string HiddenTargetPage()
        {
            const string html = "<div id='hidden' style='display:none'>hidden</div>";
            return "data:text/html," + Uri.EscapeDataString(html);
        }

        // [Constraint] waits (bounded by the real-time watchdog, never throwing) until the condition holds.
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

        private static void RetiredWithNothingLeft(ChromeProvider provider, JobLaunchedChrome launcher)
        {
            RetiredWithNothingLeft(provider, launcher, Cut(Budget));
        }

        private static void RetiredWithNothingLeft(ChromeProvider provider, JobLaunchedChrome launcher, MonotonicCut cut)
        {
            var failures = new List<Exception>();
            try
            {
                if (provider != null)
                {
                    ProviderCloseOutcome retired = provider.Retire(cut, CancellationToken.None);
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
            // [Constraint] The subject's filesystem work follows actual provider join and Job emptiness, before
            //   fixture disposal. This is Mechanism/owned-Job proof, never B1 containment or shipping-host proof.
            if (failures.Count == 0 && provider != null)
            {
                try
                {
                    ImmutableArray<BrowserProfileCleanup> profiles = provider.RemoveOwnedProfiles();
                    Assert.False(profiles.IsDefault);
                    foreach (BrowserProfileCleanup profile in profiles)
                    {
                        Assert.True(profile.Status == BrowserProfileCleanupStatus.Removed || profile.Status == BrowserProfileCleanupStatus.AlreadyAbsent);
                        Assert.False(Directory.Exists(Path.Combine(PinnedChrome.ProfileRoot(), profile.LeafId)));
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

        // [Constraint] the initial proof as far as the Mechanism reaches: an actual blank page, capture attached before
        //   navigation, one effect and one read, a real frame and a real console fact, then every owned tail joined.
        //   The provider's own disconnect on Retire is its own act and is never recorded as a control loss (M2). The
        //   root is requested into the scope's OwnedJob, membership is then Contained, and B1 is asked to observe the
        //   contained members after the Open and after the completed navigation (containment course (a)), each on its
        //   own held task, so the case waits (bounded) for each count.
        [Fact]
        public void ChromeProvider_OpensABlankPageCapturesActsAndReads_AndJoinsEveryTailOnRetire()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var ingress = new RecordingIngress();
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), ingress, TimeProvider.System);
                Assert.Equal(ProcessMembership.None, provider.ReadMembership());
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProcessContainment.OwnedJob, launcher.Containment);
                Assert.Equal(ProcessMembership.Contained, provider.ReadMembership());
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
                Assert.Contains(navigated.Diagnostics, entry => entry.Kind == "console.log" && entry.Message == "mega-console-fact" && entry.Observed != null);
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

        // [Constraint] discriminates disposal-as-join: while a screencast callback is held inside ingress the
        //   provider's Retire cannot answer Done; once it returns, Retire joins and the reservation ends after it.
        //   The early Retire returns at its own cut while the callback is still held (N1): the hold ends by this
        //   case's release, never by its watchdog. Actual animated-page progress precedes arming; the held Frame's
        //   own completion, rather than a warmup frame, must precede the reservation's end.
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
                ProviderCloseOutcome early = provider.Retire(Cut(TimeSpan.FromSeconds(3)), CancellationToken.None);
                Assert.NotEqual(ProviderStatus.Done, early.Status);
                Assert.True(early.CallbacksStillRunning > 0);
                Assert.Equal(-1, ingress.HeldCompletionIndex(held));
                held.Release();
                ProviderCloseOutcome joined = provider.Retire(Cut(Budget), CancellationToken.None);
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

        // [Constraint] actual frame identity/available bytes only; this is not a JPEG qualification.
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

        // [Constraint] discriminates the silent drop: a real screencast frame whose callback cannot read the clock is
        //   reported through ingress as a provider loss of one known frame (unknown source and receipt), not swallowed.
        //   The clock is made to throw only while the case waits on the animated page's frames, when nothing else
        //   reads it, and no report exists before that.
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

        // [Constraint] discriminates the same silent drop for an ingress that throws: the frame's fate there is
        //   unknown, so the provider reports a loss with no count (one unknown-count report) and keeps reporting, and
        //   the Navigate call that caused the frames still completes.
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

        // [Constraint] a native loss of the exact root is observed by the provider as its control connection's loss
        //   (with this box's receipt), and a later call answers ConnectionLost; the provider still joins everything.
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

        // [Constraint] a page crash is the page's closure, distinct from control and native loss: the connection and
        //   root stay up, the closure is kept with its receipt, and later calls answer PageClosed.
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

        // [Constraint] M2: a control loss the provider's own disconnect did not raise is kept even while Retire acts.
        //   The root is killed inside Retire's wait for the page close it requested, before the provider cuts the
        //   connection; the loss is recorded with its receipt and Retire still joins everything.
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
                ProviderCloseOutcome retired = provider.Retire(Cut(Budget), CancellationToken.None);
                Assert.True(killedInside);
                Assert.True(launcher.RootExited);
                Assert.True(provider.ReadDisconnect().Disconnected);
                Assert.NotNull(provider.ReadDisconnect().Received);
                Assert.Equal(ProviderStatus.Done, retired.Status);
                RetiredWithNothingLeft(provider, launcher);
            }
        }

        // [Constraint] M3: a renderer crash that arrives while Mega's own Close acts stays the page's closure after
        //   that Close answers Done. Message handling is held behind a screencast callback while the crash is caused;
        //   the hold is released inside Close's own wait, so the crash is handled while that Close acts.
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

        // [Constraint] M1: a call whose cut lapses while it waits for this page's earlier unsettled call dispatches
        //   nothing once that call completes. The cut is lapsed (by the clock's offset) inside that wait, and the
        //   earlier navigation completes before any timer fires; the click it would have sent never reaches the page.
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

        // [Constraint] M6: only the SDK's settled negatives answer Failed. A selector that matches nothing is Failed;
        //   a click the SDK gives up on for an element it cannot click (a plain PuppeteerException) is
        //   CompletionUnknown, never a concluded negative.
        [Fact]
        public void ChromeProvider_AnswersFailedOnlyForASettledNegative_AndCompletionUnknownOtherwise()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                IProviderPage page = Opened(provider, launcher);
                Assert.Equal(ProviderOperationStatus.Completed, page.Execute(CommandIntent.Navigate, HiddenTargetPage(), null, Cut(Budget), CancellationToken.None).Status);
                ProviderOperationOutcome missing = page.Execute(CommandIntent.ActivateTarget, "#absent", null, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.Failed, missing.Status);
                ProviderOperationOutcome hidden = page.Execute(CommandIntent.ActivateTarget, "#hidden", null, Cut(Budget), CancellationToken.None);
                Assert.Equal(ProviderOperationStatus.CompletionUnknown, hidden.Status);
                Assert.False(hidden.DeliveryObserved);
                RetiredWithNothingLeft(provider, launcher);
            }
        }

        // [Constraint] review 12febff R1: the contained-member observation runs on its own held task, so a completed
        //   Navigate answers without waiting for it. The navigation's observation is held 10 s by the launcher; the
        //   Navigate still answers Completed well inside that, the observation does happen, and Retire joins it.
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

        [Fact]
        public void ChromeProvider_LaunchesNothing_WhenRetireClosedOpenAdmissionFirst()
        {
            using (var launcher = new JobLaunchedChrome())
            {
                var provider = new ChromeProvider(launcher, new ScriptedHostObservation(TimeProvider.System), new RecordingIngress(), TimeProvider.System);
                Assert.Equal(ProviderStatus.Done, provider.Retire(Cut(Budget), CancellationToken.None).Status);
                IProviderPage page;
                ImmutableArray<ProcessRef> members;
                string code;
            ProviderDiagnostics diagnostics;
                Assert.Equal(ProviderStatus.Failed, provider.Open(Terms(), Scope, new SessionRef("exec-provider", "session-1", 1), Cut(Budget), CancellationToken.None, out page, out members, out code, out diagnostics));
                Assert.Null(page);
                Assert.Empty(members);
                Assert.Equal(0, launcher.Launches);
                Assert.Equal(ProcessMembership.None, provider.ReadMembership());
            }
        }
    }
}
