//◆ Scope: Adapts owned pages to browser operations, session-text admission, observations and screencast delivery.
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
        //◆ Precondition: Hold the provider gate; the caller owns its source callback or first-denial notification.
        private void RetainSessionDiagnosticLocked(SessionRef session, string kind, string kept, int omitted,
            ObservationTime observed, out bool accounted)
        {
            accounted = false;
            bool keep = _consoleWindow.AdmitConsole(2 * (kind.Length + (kept == null ? 0 : kept.Length)));
            accounted = true;
            if (keep) _sessionDiagnostics.Add(new SessionDiagnosticEvent(++_diagnosticSequence,
                session, kind, kept, omitted, observed));
        }

        //◆ Invariant:    One restart ordinal for every page of this provider, under _gate. It only grows, so a later
        //◆               restart of any page's cast outranks every earlier one; 0 stays the cast as first started.
        private long _restarts;

        //◆ Scope:        Hold one session’s SDK context and page. Its callbacks record diagnostics, request-window
        //◆               facts, loads and closure, or hand frames to ingress. They do not call the Protocol.
        //◆ Invariant:    An unsettled provider call retains its task. Execute and Observe wait under their own cut,
        //◆               dispatch nothing while it acts and recheck admission afterward. Close ends the context without
        //◆               waiting for that task. Operation token registration ends at call return.
        //◆ Invariant:    Per-page operation and idle windows retain only HTTP diagnostics. Console and page errors stay
        //◆               in the provider’s separate session stream until acknowledgement, including across operation
        //◆               boundaries. Console memory charges UTF-16 Kind and Message bytes; per-message omissions count
        //◆               UTF-8 bytes.
        //◆ BoundInference:
        //◆   From:       Page closure
        //◆   Warrants:   Keep the first closure and receipt unless it is an observed completion of Mega’s own Close. A
        //◆               crash takes precedence over an earlier Close event. Cleanup in progress does not attribute an
        //◆               external closure.
        private sealed partial class SdkPage : IProviderPage
        {
            private readonly ChromeProvider _owner;
            private readonly IBrowserContext _context;
            private readonly IPage _page;
            private readonly List<DiagnosticEntry> _entries = new List<DiagnosticEntry>();
            private int _cursor;
            private int _spanLosses;
            private int _operationLosses;
            private bool _operationAttached;
            private bool _operationEverAttached;
            private readonly SessionRef _diagnosticSession;
            private readonly BrowserDiagnosticWindow _diagnosticWindow;
            private readonly RequestObservationWindow _requestWindow;
            private bool _watching;
            private long _watchOrdinal;
            private string _watchMethod;
            private string _watchOrigin;
            private string _watchPath;
            private MonotonicCut _watchCut;
            private TimeSpan _watchClose;
            private IRequest _watchedRequest;
            private long _watchedTicket;
            private long _windowOrdinal;
            private long _responseOrdinal;
            private string _association;
            private int _httpCallbacks;
            private int _consoleCallbacks;
            private bool _diagnosticsAttached;
            private bool _windowAttachedAtStart;
            private bool _identityExact = true;
            private const string ScreencastFrameEvent = "Page.screencastFrame";
            private const string HttpResponseKind = "mega.http.response.v1";
            private const string HttpCollectionKind = "mega.http.collection.v1";
            private bool _attached = true;
            private bool _contextClosed;
            private ProviderPageClosure _closure = new ProviderPageClosure(false, null);
            private bool _closing;
            private bool _closureDuringOwnClose;
            private bool _closeCoverageSettled;
            private bool _crashed;
            private Task _close;
            private SessionRef _session;
            private ICDPSession _cast;
            private bool _reserved;
            private bool _castClosed;
            private bool _castEndPending;
            private bool _castEndsWithContext;
            private bool _ended;
            private bool _subscribing;
            private bool _starting;
            private FrameBounds _castBounds;
            private bool _castStarted;
            private long _castRestart;
            private bool _restarting;
            private int _loads;
            private int _castCallbacks;
            private Task _castStop;
            private Task _castDetach;
            private Task _unsettled;

            internal SdkPage(ChromeProvider owner, IBrowserContext context, IPage page, SessionRef session)
            {
                _owner = owner;
                _context = context;
                _page = page;
                _diagnosticSession = session;
                _diagnosticWindow = new BrowserDiagnosticWindow();
                _requestWindow = new RequestObservationWindow();
                page.Request += OnRequest;
                page.Response += OnResponse;
                page.Console += OnConsole;
                page.PageError += OnPageError;
                page.Close += OnClose;
                page.Crash += OnCrash;
                page.Load += OnLoad;
                context.Close += OnContextClosed;
                ObservationTime attached = HttpTime();
                lock (owner._gate)
                {
                    _diagnosticsAttached = true;
                    owner._diagnosticsEverAttached = true;
                    _operationEverAttached = true;
                    _spanLosses = owner._losses;
                    _operationLosses = _spanLosses;
                    _operationAttached = _attached && !owner._disconnect.Disconnected;
                    StartDiagnosticWindow("establish", attached);
                }
            }

            public ProviderOperationOutcome Execute(CommandIntent intent, string authoredTarget, string value,
                MonotonicCut cut, CancellationToken cancellation, ProviderRequestWatch watch = null,
                ServerRequestMethod serverMethod = ServerRequestMethod.None, string serverAdmissionId = null,
                AnswerSchemaCapture answerSchema = null, AccessibleRole role = AccessibleRole.None)
            {
                if (role != AccessibleRole.None && (!AccessibleCommand.HasName(authoredTarget) || !AccessibleCommand.Applies(role, intent)))
                    return Outcome(ProviderOperationStatus.Failed, false, "accessible-target:invalid");
                if (intent == CommandIntent.SendRequest)
                    lock (_owner._gate) _serverAnswer = null;
                if (watch != null && intent != CommandIntent.ActivateTarget)
                    return Outcome(ProviderOperationStatus.Failed, false, "watch:unsupported");
                if (intent != CommandIntent.SendRequest
                    && (serverMethod != ServerRequestMethod.None || serverAdmissionId != null))
                    return Outcome(ProviderOperationStatus.Failed, false, "server-send:unsupported");
                if (intent != CommandIntent.CheckAnswer && answerSchema != null)
                    return Outcome(ProviderOperationStatus.Failed, false, "server-answer:unsupported-schema");
                ProviderOperationStatus lost = Lost();
                if (lost != ProviderOperationStatus.Completed) return Outcome(lost, false, "lost-before-call");
                ProviderOperationStatus previous = AwaitPrevious(cut, cancellation);
                if (previous != ProviderOperationStatus.Completed) return Outcome(previous, false, "previous-call-acting");
                ProviderOperationStatus admitted = Admitted(cut, cancellation);
                if (admitted != ProviderOperationStatus.Completed) return Outcome(admitted, false, "not-admitted");
                int timeout = _owner.Milliseconds(cut);
                Task call;
                int width = 0;
                int height = 0;
                int loadsBefore = 0;
                switch (intent)
                {
                    case CommandIntent.Navigate:
                        lock (_owner._gate) loadsBefore = _loads;
                        call = _owner.Run(() => _page.GotoAsync(authoredTarget, new PageGotoOptions { Timeout = timeout, WaitUntil = WaitUntilState.Load }));
                        break;
                    case CommandIntent.ActivateTarget:
                    case CommandIntent.EnterText:
                    case CommandIntent.SelectOption:
                    case CommandIntent.ReplaceText:
                        //◆ Invariant:    Locator resolution takes a round trip. Read original cut and withdrawal again
                        //◆               before dispatch.
                        string resolution;
                        ProviderOperationStatus resolved = Resolved(authoredTarget, cut, cancellation, out resolution, role);
                        if (resolved != ProviderOperationStatus.Completed) return Outcome(resolved, false, resolution);
                        ProviderOperationStatus readmitted = Admitted(cut, cancellation);
                        if (readmitted != ProviderOperationStatus.Completed) return Outcome(readmitted, false, "not-admitted-after-resolve");
                        ProviderOperationStatus stillHeld = Lost();
                        if (stillHeld != ProviderOperationStatus.Completed) return Outcome(stillHeld, false, "lost-after-resolve");
                        timeout = _owner.Milliseconds(cut);
                        if (intent == CommandIntent.ReplaceText) return Replaced(authoredTarget, value, cut, cancellation);
                        if (watch != null) return Watched(authoredTarget, watch, timeout, cut, cancellation);
                        if (intent == CommandIntent.ActivateTarget) call = _owner.Run(() => Target(authoredTarget, role).ClickAsync(new LocatorClickOptions { Timeout = timeout }));
                        else if (intent == CommandIntent.EnterText) call = _owner.Run(() => Target(authoredTarget, role).PressSequentiallyAsync(value ?? "", new LocatorPressSequentiallyOptions { Timeout = timeout }));
                        else call = _owner.Run(() => Target(authoredTarget, role).SelectOptionAsync(new[] { value ?? "" }, new LocatorSelectOptionOptions { Timeout = timeout }));
                        break;
                    case CommandIntent.ConfigureViewport:
                        if (!Viewport(value, out width, out height)) return Outcome(ProviderOperationStatus.Failed, false, "viewport:invalid");
                        call = _owner.Run(() => _page.SetViewportSizeAsync(width, height));
                        break;
                    case CommandIntent.PressKey:
                        BrowserKey key = BrowserKey.FromName(value);
                        if (authoredTarget != null || key == null)
                            return Outcome(ProviderOperationStatus.Failed, false, "press:invalid");
                        call = _owner.Run(() => _page.Keyboard.PressAsync(key.Name));
                        break;
                    case CommandIntent.CheckHttpStatus:
                        return Checked(authoredTarget, timeout, cut, cancellation);
                    case CommandIntent.SendRequest:
                        return SendServerRequest(serverMethod, authoredTarget, value, serverAdmissionId, cut, cancellation);
                    case CommandIntent.CheckAnswer:
                        return ObserveServerAnswer(answerSchema, cut, cancellation);
                    default:
                        return Outcome(ProviderOperationStatus.Failed, false, "unsupported:" + intent.ToString());
                }
                Ended ended = _owner.Await(call, cut, cancellation);
                if (ended != Ended.Completed) Unsettled(call);
                if (ended == Ended.Expired) return Outcome(ProviderOperationStatus.Expired, false, "call:Expired");
                if (ended == Ended.Cancelled) return Outcome(ProviderOperationStatus.CompletionUnknown, false, "call:Cancelled");
                if (call.Status == TaskStatus.RanToCompletion)
                {
                    if (intent == CommandIntent.Navigate)
                    {
                        _owner.ObserveContained(cut);
                        RestartCast(loadsBefore, cut, cancellation);
                    }
                    if (intent == CommandIntent.ConfigureViewport)
                    {
                        Task fitting;
                        string fit;
                        ended = _owner.FitContents(_context, _page, width, height, cut, cancellation, out fitting, out fit);
                        if (ended != Ended.Completed && fitting != null) Unsettled(fitting);
                        if (ended == Ended.Expired) return Outcome(ProviderOperationStatus.Expired, false, fit + ":Expired");
                        if (ended == Ended.Cancelled) return Outcome(ProviderOperationStatus.CompletionUnknown, false, fit + ":Cancelled");
                        lost = Lost();
                        if (fit != null) return Outcome(lost != ProviderOperationStatus.Completed ? lost : ProviderOperationStatus.Failed, false, fit);
                    }
                    return Outcome(ProviderOperationStatus.Completed, true, "completed");
                }
                return Outcome(Classify(call.Exception, cut), false, "call:" + Describe(call.Exception));
            }

            //◆ Duty:
            //◆   Actor:      Provider
            //◆   Do:         Join the rooted path to the page's current http or https origin and fail before any
            //◆               request unless the joined address keeps that origin. Wait under the original cut for a
            //◆               fresh driver request context. If it arrives in time, read the cut and withdrawal again
            //◆               and, only while they still admit it, send one GET with no redirect or retry from this
            //◆               calling path, then dispose the context, unread answer included, inside the owned call. A
            //◆               context that arrives after the caller stopped waiting is only disposed, by owned late
            //◆               work that never sends. Only a completed call gives a status.
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     A fresh request context from the driver for each check, never the browser context's own.
            //◇   Because:    The browser context's request context shares the page's cookie jar both ways. A fresh one
            //◇               has its own empty store, which the check discards with it.
            private ProviderOperationOutcome Checked(string path, int timeout, MonotonicCut cut,
                CancellationToken cancellation)
            {
                string origin;
                string pagePath;
                string joinedOrigin;
                string joinedPath;
                if (!Address(_page.Url, out origin, out pagePath)
                    || !Address(origin + path, out joinedOrigin, out joinedPath)
                    || !string.Equals(joinedOrigin, origin, StringComparison.Ordinal))
                    return Outcome(ProviderOperationStatus.Failed, false, "check:origin");
                IPlaywright driver;
                lock (_owner._gate) driver = _owner._driver;
                if (driver == null) return Outcome(ProviderOperationStatus.Failed, false, "check:no-driver");
                string address = origin + path;
                if (_owner._responseProfile != null)
                {
                    ResponseProfileRouteAnswer choice;
                    ResponseProfileAddress responseAddress = _owner._responseAddresses.Parse(address);
                    lock (_owner._gate)
                    {
                        if (_owner._responseAdmissionClosed)
                            choice = new ResponseProfileRouteAnswer(ResponseProfileRoute.Denied, null);
                        else choice = _owner._responses.Choose(_diagnosticSession, "GET",
                            responseAddress, null);
                    }
                    if (choice.Route == ResponseProfileRoute.Denied)
                        return Outcome(ProviderOperationStatus.Failed, false, "response-profile:GET-not-admitted");
                    if (choice.Route == ResponseProfileRoute.Fake)
                    {
                        _owner.Pause(TimeSpan.FromMilliseconds(choice.Response.DelayMilliseconds), cut, cancellation);
                        Ended admitted;
                        lock (_owner._gate) admitted = _owner._responseAdmissionClosed || _closing ? Ended.Cancelled
                            : _owner.Admitted(cut, cancellation);
                        if (admitted != Ended.Completed)
                            return Outcome(admitted == Ended.Expired ? ProviderOperationStatus.Expired
                                : ProviderOperationStatus.CompletionUnknown, false, "response-profile:GET-not-observed");
                        return Outcome(ProviderOperationStatus.Completed, false, "response-profile:mock-status",
                            checkedStatus: new HttpStatusCheckFacts(origin, choice.Response.Status,
                                ResponseProfileEvidence.Origin(_owner._responseProfile, choice, true)));
                    }
                }
                Task<IAPIRequestContext> acquiring = _owner.Run(() => driver.APIRequest.NewContextAsync(
                    new APIRequestNewContextOptions { Timeout = timeout }));
                Ended ended = _owner.Await(acquiring, cut, cancellation);
                if (ended != Ended.Completed)
                {
                    Task discarded = _owner.Run(() => Discard(acquiring));
                    ReadFault(discarded);
                    Unsettled(discarded);
                    return Outcome(ended == Ended.Expired ? ProviderOperationStatus.Expired
                        : ProviderOperationStatus.CompletionUnknown, false, "check:" + ended.ToString());
                }
                if (acquiring.Status != TaskStatus.RanToCompletion)
                    return Outcome(Classify(acquiring.Exception, cut), false, "check:" + Describe(acquiring.Exception));
                Task<int> call = _owner.Run(() => Fetch(acquiring.Result, address, cut, cancellation));
                ReadFault(call);
                ended = _owner.Await(call, cut, cancellation);
                if (ended != Ended.Completed) Unsettled(call);
                if (ended == Ended.Expired) return Outcome(ProviderOperationStatus.Expired, false, "check:Expired");
                if (ended == Ended.Cancelled)
                    return Outcome(ProviderOperationStatus.CompletionUnknown, false, "check:Cancelled");
                if (call.Status != TaskStatus.RanToCompletion)
                    return Outcome(Classify(call.Exception, cut), false, "check:" + Describe(call.Exception));
                return Outcome(ProviderOperationStatus.Completed, true, "completed",
                    checkedStatus: new HttpStatusCheckFacts(origin, call.Result,
                        _owner.ResponseOrigin("GET", address, true, configured: false)));
            }

            //◇ CiteReliedOnFact:
            //◇   Source:     Pinned Playwright SDK
            //◇   Fact:       A context from IPlaywright.APIRequest has its own cookie storage. MaxRedirects 0 follows
            //◇               no redirect and MaxRetries 0 retries nothing. A status other than 2xx does not throw
            //◇               while FailOnStatusCode is false.
            //◆ Invariant:    Run invokes this on the calling path, which reaches GetAsync before the first await, so
            //◆               the caller is the GET's only issuer and issues it before it can answer. It issues it
            //◆               only while the original cut and withdrawal still admit it, with the remaining time as
            //◆               its timeout; a refused send ends the call cancelled. The context is disposed on every
            //◆               exit.
            private async Task<int> Fetch(IAPIRequestContext isolated, string address, MonotonicCut cut,
                CancellationToken cancellation)
            {
                try
                {
                    Task<IAPIResponse> sending;
                    var options = new APIRequestContextOptions
                    {
                        MaxRedirects = 0, MaxRetries = 0, Timeout = _owner.Milliseconds(cut),
                        FailOnStatusCode = false
                    };
                    lock (_owner._gate)
                    {
                        if (_owner.Admitted(cut, cancellation) != Ended.Completed
                            || _owner._responseAdmissionClosed || _owner.ResponseFaulted())
                            throw new OperationCanceledException("the check was no longer admitted with its context");
                        sending = isolated.GetAsync(address, options);
                    }
                    IAPIResponse answer = await sending.ConfigureAwait(false);
                    return answer.Status;
                }
                finally
                {
                    await isolated.DisposeAsync().ConfigureAwait(false);
                }
            }

            //◆ Invariant:    A request context that arrives after the caller stopped waiting is disposed and never
            //◆               used.
            private static async Task Discard(Task<IAPIRequestContext> acquiring)
            {
                IAPIRequestContext late = await acquiring.ConfigureAwait(false);
                await late.DisposeAsync().ConfigureAwait(false);
            }

            //◆ Duty:
            //◆   Actor:      Provider
            //◆   Do:         Open this page's request window after resolution and readmission, immediately before the
            //◆               one click. After a completed click, pause to the close point on the original cut and seal
            //◆               it closed, unless withdrawal or loss came first. Every other exit seals it unclosed.
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Open a local window under the page's always-on Request subscription.
            //◇   Because:    Subscribing here would send a fire-and-forget subscription the driver applies on its own
            //◇               schedule; the resolution round trip already separates earlier request events.
            private ProviderOperationOutcome Watched(string authoredTarget, ProviderRequestWatch watch, int timeout,
                MonotonicCut cut, CancellationToken cancellation)
            {
                string origin;
                string path;
                if (!Address(watch.Origin + watch.Path, out origin, out path) || string.IsNullOrEmpty(watch.Method)
                    || !UsableBody(watch))
                    return Outcome(ProviderOperationStatus.Failed, false, "watch:invalid");
                Arm(watch, origin, path, cut);
                RequestObservationFacts facts = null;
                try
                {
                    Task call = _owner.Run(() => Target(authoredTarget).ClickAsync(
                        new LocatorClickOptions { Timeout = timeout }));
                    Ended ended = _owner.Await(call, cut, cancellation);
                    if (ended != Ended.Completed) Unsettled(call);
                    if (ended == Ended.Expired) return Outcome(ProviderOperationStatus.Expired, false, "call:Expired");
                    if (ended == Ended.Cancelled)
                        return Outcome(ProviderOperationStatus.CompletionUnknown, false, "call:Cancelled");
                    if (call.Status != TaskStatus.RanToCompletion)
                        return Outcome(Classify(call.Exception, cut), false, "call:" + Describe(call.Exception));
                    while (!cancellation.IsCancellationRequested)
                    {
                        TimeSpan left = watch.CloseAfter - _owner._time.GetElapsedTime(cut.EntryTimestamp);
                        if (left <= TimeSpan.Zero) break;
                        _owner.Pause(left, cut, cancellation);
                    }
                    bool closed = !cancellation.IsCancellationRequested
                        && _owner._time.GetElapsedTime(cut.EntryTimestamp) >= watch.CloseAfter
                        && Lost() == ProviderOperationStatus.Completed;
                    facts = Disarm(watch, closed);
                    return Outcome(ProviderOperationStatus.Completed, true, "completed", facts);
                }
                finally
                {
                    if (facts == null) Disarm(watch, false);
                }
            }

            private void Arm(ProviderRequestWatch watch, string origin, string path, MonotonicCut cut)
            {
                lock (_owner._gate)
                {
                    _requestWindow.Open();
                    _watchOrdinal++;
                    _watchMethod = watch.Method;
                    _watchOrigin = origin;
                    _watchPath = path;
                    _watchCut = cut;
                    _watchClose = watch.CloseAfter;
                    _watchedRequest = null;
                    _watchedTicket = 0;
                    _watching = true;
                }
            }

            //◆ Invariant:    Body fields are compared only for the one match of a window that reached its close
            //◆               point; an ambiguous, empty or unclosed window compares none. Only that one decode of the
            //◆               body can name the match's operation for its profile origin; every other window, and a
            //◆               body that names none, leaves an operation rule's decision unattributed.
            private RequestObservationFacts Disarm(ProviderRequestWatch watch, bool closed)
            {
                IRequest watched;
                RequestObservationFacts facts;
                lock (_owner._gate)
                {
                    _watching = false;
                    watched = _watchedRequest;
                    _watchedRequest = null;
                    _watchedTicket = 0;
                    facts = _requestWindow.Seal(closed);
                }
                ImmutableArray<BodyFieldObservation> body = default(ImmutableArray<BodyFieldObservation>);
                string operation = null;
                if (watch.BodyFields.Length != 0 && facts.Matches == 1 && facts.ReachedClose)
                {
                    string text = ReadWatchedBody(watched);
                    using (JsonDocument compared = ComparisonBody(text)) body = CompareBody(compared, watch);
                    if (_owner._responseOperations) operation = RequestOperation(text);
                }
                CommandDetail profile = null;
                if (_owner._responseProfile != null)
                {
                    try { profile = facts.Matches == 1 && watched != null
                        ? operation != null
                            ? _owner.ResponseOrigin(watched.Method, watched.Url, operation, facts.Responded, true)
                            : _owner.ResponseOrigin(watched.Method, watched.Url, facts.Responded)
                        : ResponseProfileEvidence.Origin(_owner._responseProfile, null, false); }
                    catch (Exception) { profile = ResponseProfileEvidence.Origin(_owner._responseProfile, null, false); }
                }
                if (profile == null && body.IsDefault) return facts;
                return new RequestObservationFacts(facts.Matches, facts.Responded, facts.Status, facts.ReachedClose, profile,
                    body);
            }

            //◆ Precondition: The caller holds the owner gate with a window open.
            private bool PastClose()
            {
                return _owner._time.GetElapsedTime(_watchCut.EntryTimestamp) >= _watchClose;
            }

            //◆ Invariant:    The declared and the observed address pass the same parse: an absolute http or https URI
            //◆               gives its scheme, host and port, and its escaped path without query or fragment.
            private static bool Address(string url, out string origin, out string path)
            {
                origin = null;
                path = null;
                Uri address;
                if (url == null || !Uri.TryCreate(url, UriKind.Absolute, out address)) return false;
                if (address.Scheme != Uri.UriSchemeHttp && address.Scheme != Uri.UriSchemeHttps) return false;
                origin = address.GetComponents(UriComponents.SchemeAndServer, UriFormat.UriEscaped);
                path = address.AbsolutePath;
                return true;
            }

            public string WaitRefreshAddress()
            {
                string url = _page.Url;
                if (url == null || !Uri.TryCreate(url, UriKind.Absolute, out Uri address)
                    || (address.Scheme != Uri.UriSchemeHttp && address.Scheme != Uri.UriSchemeHttps)
                    || address.UserInfo.Length != 0) return null;
                return address.GetLeftPart(UriPartial.Query);
            }

            private static bool Matches(IRequest request, string method, string origin, string path)
            {
                if (request == null || !string.Equals(request.Method, method, StringComparison.Ordinal)) return false;
                string seenOrigin;
                string seenPath;
                return Address(request.Url, out seenOrigin, out seenPath)
                    && string.Equals(seenOrigin, origin, StringComparison.Ordinal)
                    && string.Equals(seenPath, path, StringComparison.Ordinal);
            }

            //◆ Invariant:    Subscribed once with the page. With no open window it returns at once, before callback
            //◆               accounting. While one is open, a request event received before the close point is offered
            //◆               to it. One whose method or address cannot be read counts as a match that can never be
            //◆               answered, so it can only leave the window unknown.
            private void OnRequest(object sender, IRequest args)
            {
                string method;
                string origin;
                string path;
                long window;
                lock (_owner._gate)
                {
                    if (!_watching || !_diagnosticsAttached || !_owner.EnterEvidenceCallback()) return;
                    method = _watchMethod;
                    origin = _watchOrigin;
                    path = _watchPath;
                    window = _watchOrdinal;
                }
                try
                {
                    bool readable = true;
                    bool matches;
                    try { matches = Matches(args, method, origin, path); }
                    catch (Exception) { matches = true; readable = false; }
                    lock (_owner._gate)
                    {
                        if (!_watching || window != _watchOrdinal || PastClose()) return;
                        long ticket = _requestWindow.AdmitRequest(matches);
                        if (ticket != 0 && readable)
                        {
                            _watchedRequest = args;
                            _watchedTicket = ticket;
                        }
                    }
                }
                finally
                {
                    _owner.ExitCallback();
                }
            }

            //◆ Duty:
            //◆   Actor:      Provider
            //◆   Do:         For replacement, focus, select all, delete and type as key events, one strict dispatch
            //◆               each. Recheck liveness and the original remaining cut/token before every step. The first
            //◆               uncompleted step answers for itself; no later step or replay follows.
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Use the same locator grammar for each strict dispatch.
            //◇   Because:    The prior count did not pin the DOM. Another count would change this course.
            private ProviderOperationOutcome Replaced(string authoredTarget, string value, MonotonicCut cut, CancellationToken cancellation)
            {
                bool delivered = false;
                for (int step = 0; step < 4; step++)
                {
                    if (step > 0)
                    {
                        ProviderOperationStatus held = Lost();
                        if (held != ProviderOperationStatus.Completed) return Outcome(held, delivered, "replace:lost-before-" + step);
                        ProviderOperationStatus again = Admitted(cut, cancellation);
                        if (again != ProviderOperationStatus.Completed) return Outcome(again, delivered, "replace:not-admitted-before-" + step);
                    }
                    int remaining = _owner.Milliseconds(cut);
                    ILocator target = Target(authoredTarget);
                    Task call = step == 0
                        ? _owner.Run(() => target.ClickAsync(new LocatorClickOptions { Timeout = remaining }))
                        : step == 1
                        ? _owner.Run(() => target.PressAsync("Control+a", new LocatorPressOptions { Timeout = remaining }))
                        : step == 2
                        ? _owner.Run(() => target.PressAsync("Backspace", new LocatorPressOptions { Timeout = remaining }))
                        : _owner.Run(() => target.PressSequentiallyAsync(value ?? "", new LocatorPressSequentiallyOptions { Timeout = remaining }));
                    Ended ended = _owner.Await(call, cut, cancellation);
                    if (ended != Ended.Completed) Unsettled(call);
                    if (ended == Ended.Expired) return Outcome(ProviderOperationStatus.Expired, delivered, "replace:Expired-at-" + step);
                    if (ended == Ended.Cancelled) return Outcome(ProviderOperationStatus.CompletionUnknown, delivered, "replace:Cancelled-at-" + step);
                    if (call.Status != TaskStatus.RanToCompletion)
                        return Outcome(Classify(call.Exception, cut), delivered, "replace:" + Describe(call.Exception) + "-at-" + step);
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Record delivery on any completed replacement step.
                    //◇   Because:    Click and selection can themselves change the page before a later step fails.
                    delivered = true;
                }
                return Outcome(ProviderOperationStatus.Completed, true, "completed");
            }

            //◆ Scope:
            //◆   Covers:     Observe one raw value or one unique scoped table row. Read textContent or native
            //◆               INPUT/SELECT/TEXTAREA value. A getter failure stays unknown.
            //◆   Excludes:   Expected values or treating unread/null as empty or absent.
            //◆ Invariant:    A table has one column-header row, equal widths and spans absent or literal 1. Cells
            //◆               belong to their closest table/row, including row headers. Compare headers and keys
            //◆               ordinally. Count data rows from zero; scan keys, then read only the unique row's cells.
            public ProviderObservation Observe(BrowserReadSelection selection, string authoredTarget, MonotonicCut cut, CancellationToken cancellation)
            {
                ProviderOperationStatus lost = Lost();
                if (lost != ProviderOperationStatus.Completed) return Observation(lost, ImmutableArray<CommandDetail>.Empty);
                bool probe = selection != null && (selection.Kind == BrowserReadKind.TextProbeFull
                    || selection.Kind == BrowserReadKind.TextProbePartial);
                bool choice = selection?.Kind == BrowserReadKind.SelectedOptionMatchCount;
                if (selection == null || selection.Kind == BrowserReadKind.None || selection.Columns.IsDefault
                    || selection.Kind == BrowserReadKind.Attribute && string.IsNullOrEmpty(selection.AttributeName)
                    || probe && (selection.ProbeValue == null || selection.ProbeText == null)
                    || (choice ? string.IsNullOrEmpty(selection.KeyElement) : selection.KeyElement != null
                        && (selection.Kind != BrowserReadKind.TableRow || selection.KeyElement.Length == 0)))
                    return Observation(ProviderOperationStatus.Failed, ImmutableArray<CommandDetail>.Empty, "read:unsupported-selection");
                ProviderOperationStatus previous = AwaitPrevious(cut, cancellation);
                if (previous != ProviderOperationStatus.Completed) return Observation(previous, ImmutableArray<CommandDetail>.Empty);
                ProviderOperationStatus admitted = Admitted(cut, cancellation);
                if (admitted != ProviderOperationStatus.Completed) return Observation(admitted, ImmutableArray<CommandDetail>.Empty);
            //◆ Invariant:    XPath 1.0 owns normalize-space and ASCII-only case folding over descendant-or-self value
            //◆               or text. Full is equality; Partial is containment.
            //◆ Duty:
            //◆   Actor:      Provider
            //◆   Do:         Pass probe sides as values and quote them as XPath data with bounded concat, never as
            //◆               executable JavaScript. Keep two concat arguments even without an apostrophe. Request the
            //◆               engine’s boolean result.
                const string script = @"(targets, {kind, keyColumn, rowKey, columns, attributeName, probeValue, probeText, keyElement, parents}) => {
                    const answer = (Code, Row = -1, Values = []) => ({Code, Row, Values});
                    const text = cell => { const value = cell.textContent; if (typeof value !== 'string') throw new Error('unreadable'); return value; };
                    const shown = node => {
                        const style = getComputedStyle(node), box = node.getBoundingClientRect();
                        return node.isConnected && style.display !== 'none' && style.visibility !== 'hidden' && style.visibility !== 'collapse' && box.width > 0 && box.height > 0;
                    };
                    const ownsOption = (parent, option) => {
                        for (let site = option; site; site = site.getRootNode().host) {
                            if (parent.contains(site)) return true;
                        }
                        return false;
                    };
                    try {
                        if (kind === 9) {
                            const matched = targets.length;
                            if (!Number.isInteger(matched) || matched < 0) return answer('query-unreadable');
                            return answer('observed', 0, [String(matched)]);
                        }
                        const keyed = kind === 4 && typeof keyElement === 'string';
                        const choice = kind === 13;
                        const scoped = keyed || choice;
                        const found = scoped ? parents : targets;
                        if (found.length === 0) return answer('target-missing');
                        if (found.length !== 1) return answer('target-duplicate');
                        const element = found[0];
                        if (scoped && (!element.isConnected || targets.some(child => choice
                            ? !ownsOption(element, child) : !element.contains(child)))) return answer('snapshot-unstable');
                        if (choice) return answer('observed', 0, [String(targets.length)]);
                        if (kind === 1) return answer('observed', 0, [text(element)]);
                        if (kind === 2) {
                            if (!['INPUT','SELECT','TEXTAREA'].includes(element.tagName)) return answer('control-unsupported');
                            const value = element.value;
                            return typeof value === 'string' ? answer('observed', 0, [value]) : answer('query-unreadable');
                        }
                        if (kind === 3) return answer('observed', 0, [shown(element) ? 'true' : 'false']);
                        if (kind === 5) {
                            const attribute = element.getAttribute(attributeName);
                            if (attribute === null) return answer('attribute-absent', 0);
                            return typeof attribute === 'string' ? answer('observed', 0, [attribute]) : answer('query-unreadable');
                        }
                        if (kind === 6) {
                            const children = element.children.length;
                            if (!Number.isInteger(children) || children < 0) return answer('query-unreadable');
                            return answer('observed', 0, [String(children)]);
                        }
                        if (kind === 10) {
                            const up = node => node.parentElement || (node.parentNode && node.parentNode.nodeType === 11 ? node.parentNode.host || null : null);
                            let disabled = element.matches(':disabled');
                            for (let node = element; !disabled && node; node = up(node)) {
                                const stated = node.getAttribute('aria-disabled');
                                const token = stated === null ? null : stated.replace(/[A-Z]/g, letter => letter.toLowerCase());
                                if (token === 'true') disabled = true;
                                if (token === 'true' || token === 'false') break;
                            }
                            return answer('observed', 0, [disabled ? 'true' : 'false']);
                        }
                        if (kind === 11) return answer('observed', 0, [element.matches(':focus') ? 'true' : 'false']);
                        if (kind === 12) {
                            if (element.tagName === 'INPUT' && ['checkbox', 'radio'].includes(element.type)) {
                                if (element.indeterminate) return answer('control-unsupported');
                                return answer('observed', 0, [element.checked ? 'true' : 'false']);
                            }
                            const role = element.getAttribute('role');
                            if (!['checkbox', 'menuitemcheckbox', 'option', 'radio', 'switch', 'menuitemradio', 'treeitem'].includes(role))
                                return answer('control-unsupported');
                            const checked = element.getAttribute('aria-checked');
                            return checked === 'true' || checked === 'false'
                                ? answer('observed', 0, [checked]) : answer('control-unsupported');
                        }
                        if (kind === 7 || kind === 8) {
                            const upper = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ', lower = 'abcdefghijklmnopqrstuvwxyz';
                            const apostrophe = String.fromCharCode(39), quoted = String.fromCharCode(34, 39, 34);
                            const literal = given => {
                                const parts = given.split(apostrophe);
                                let built = 'concat(';
                                for (let at = 0; at < parts.length; at++) {
                                    if (at > 0) built = built + ',' + quoted + ',';
                                    built = built + apostrophe + parts[at] + apostrophe;
                                }
                                return built + ',' + apostrophe + apostrophe + ')';
                            };
                            const fold = given => 'translate(' + given + ',' + apostrophe + upper + apostrophe + ',' + apostrophe + lower + apostrophe + ')';
                            const side = (axis, given) => kind === 7
                                ? fold('normalize-space(' + axis + ')') + '=' + fold(literal(given))
                                : 'contains(' + fold('normalize-space(' + axis + ')') + ',' + fold(literal(given)) + ')';
                            const expression = 'boolean(descendant-or-self::*[' + side('@value', probeValue) + ' or ' + side('.', probeText) + '])';
                            const owner = element.ownerDocument;
                            if (!owner || typeof owner.evaluate !== 'function') return answer('query-unreadable');
                            const booleanType = 3;
                            const held = owner.evaluate(expression, element, null, booleanType, null).booleanValue;
                            if (typeof held !== 'boolean') return answer('query-unreadable');
                            return answer('observed', 0, [held ? 'true' : 'false']);
                        }
                        if (kind !== 4 || !(element.tagName === 'TABLE' || element.getAttribute('role') === 'table')) return answer('table-unsupported');
                        const tableSelector = 'table,[role=table]', rowSelector = 'tr,[role=row]', cellSelector = 'th,td,[role=columnheader],[role=rowheader],[role=cell]';
                        const rows = Array.from(element.querySelectorAll(rowSelector)).filter(row => row.closest(tableSelector) === element);
                        const cells = row => Array.from(row.querySelectorAll(cellSelector)).filter(cell => cell.closest(rowSelector) === row && cell.closest(tableSelector) === element);
                        const columnHeader = cell => {
                            const role = cell.getAttribute('role');
                            if (role === 'columnheader') return true;
                            const scope = (cell.getAttribute('scope') || '').toLowerCase();
                            return cell.tagName === 'TH' && role !== 'rowheader' && role !== 'cell' && scope !== 'row';
                        };
                        const spans = cell => ['colspan','rowspan','aria-colspan','aria-rowspan'].some(name => cell.hasAttribute(name) && cell.getAttribute(name) !== '1');
                        let headerRow = null, headers = null;
                        for (const row of rows) {
                            const own = cells(row);
                            if (own.some(spans)) return answer('table-span-unsupported');
                            if (!own.some(columnHeader)) continue;
                            if (!own.every(columnHeader)) return answer('header-unsupported');
                            if (headerRow !== null) return answer('header-duplicate');
                            headerRow = row; headers = own.map(text);
                        }
                        if (headerRow === null || headers.length === 0) return answer('header-missing');
                        if (new Set(headers).size !== headers.length) return answer('header-duplicate');
                        const keyIndex = headers.indexOf(keyColumn);
                        if (keyIndex < 0) return answer('key-column-missing');
                        const indices = columns.map(column => headers.indexOf(column));
                        if (indices.some(index => index < 0)) return answer('column-missing');
                        const holders = keyed ? targets.filter(key => key.closest(tableSelector) === element && shown(key))
                            .map(key => key.closest(cellSelector)) : [];
                        let matched = null, ordinal = -1, at = 0;
                        for (const row of rows) {
                            if (row === headerRow) continue;
                            const own = cells(row);
                            if (own.length !== headers.length) return answer('row-shape-unsupported');
                            const held = keyed ? holders.filter(holder => holder === own[keyIndex]).length : text(own[keyIndex]) === rowKey ? 1 : 0;
                            if (held > 1) return answer('key-duplicate');
                            if (held === 1) {
                                if (matched !== null) return answer('row-duplicate');
                                matched = own; ordinal = at;
                            }
                            at++;
                        }
                        if (matched === null) return answer('row-missing');
                        return answer('observed', ordinal, indices.map(index => text(matched[index])));
                    } catch (_) { return answer('query-unreadable'); }
                }";
                //◆ Invariant:    A scoped read takes three SDK operations. Resolve the authored parent as handles.
                //◆               Query its descendants and evaluate them against those handles. A detached parent or
                //◆               a descendant outside its tree (including open shadow descendants for options) is
                //◆               unstable. Then confirm the held parent is still
                //◆               the only authored match. A descendant may change between query and evaluation; a
                //◆               parent may change and return between the first and third operations. The read does not
                //◆               establish either interval. Every exit releases the handles.
                //◆ Invariant:    Only a visible key whose closest table is the held table and whose closest cell is a
                //◆               data row's key-column cell keys that row. Two such keys in one cell refuse, as do two
                //◆               keyed rows.
                bool scoped = selection.KeyElement != null;
                Task<IReadOnlyList<IElementHandle>> found = null;
                if (scoped)
                {
                    found = _owner.Run(() => Target(authoredTarget).ElementHandlesAsync());
                    Ended located = _owner.Await(found, cut, cancellation);
                    if (located != Ended.Completed)
                    {
                        Unsettled(found);
                        Release(found, null);
                        return Observation(located == Ended.Expired ? ProviderOperationStatus.Expired : ProviderOperationStatus.CompletionUnknown, ImmutableArray<CommandDetail>.Empty);
                    }
                    if (found.Status != TaskStatus.RanToCompletion) return Observation(Classify(found.Exception, cut), ImmutableArray<CommandDetail>.Empty, "read:query-unreadable");
                    ProviderOperationStatus held = Admitted(cut, cancellation);
                    if (held == ProviderOperationStatus.Completed) held = Lost();
                    if (held != ProviderOperationStatus.Completed)
                    {
                        Release(found, null);
                        return Observation(held, ImmutableArray<CommandDetail>.Empty);
                    }
                }
                //◆ Invariant:    Playwright passes one argument object; authored values are data, including the
                //◆               attribute name and key element.
                var inputs = new Dictionary<string, object>
                {
                    { "kind", (int)selection.Kind },
                    { "keyColumn", selection.KeyColumn },
                    { "rowKey", selection.RowKey },
                    { "columns", selection.Columns.ToArray() },
                    { "attributeName", selection.AttributeName },
                    { "probeValue", selection.ProbeValue },
                    { "probeText", selection.ProbeText },
                    { "keyElement", selection.KeyElement },
                    { "parents", scoped ? found.Result : null }
                };
                //◆ Invariant:    Read through the same locator grammar as acts. The driver queries the matches in one
                //◆               page call and evaluates the script over those nodes in a second, so the script sees
                //◆               each node as it is then, attached or not. The script establishes absent, ambiguous
                //◆               or unreadable separately.
                Task<JsonElement> read = _owner.Run(() => (scoped ? Target(authoredTarget).Locator(selection.KeyElement, null)
                    : Target(authoredTarget)).EvaluateAllAsync<JsonElement>(script, inputs));
                Ended ended = _owner.Await(read, cut, cancellation);
                //◆ Invariant:    Only a completed scoped evaluation over one held parent that answered neither
                //◆               snapshot-unstable nor query-unreadable, the scoped script's only unknown answers,
                //◆               takes the third operation. It is admitted under the original cut and token first, and
                //◆               a refusal answers that status. It is awaited, left unsettled on a lapse and classified
                //◆               as the read is; the handles are released after it.
                Task<bool> same = null;
                JsonElement given;
                if (scoped && ended == Ended.Completed && read.Status == TaskStatus.RanToCompletion && found.Result.Count == 1
                    && read.Result.ValueKind == JsonValueKind.Object && read.Result.TryGetProperty("Code", out given)
                    && given.ValueKind == JsonValueKind.String && given.GetString() != "snapshot-unstable"
                    && given.GetString() != "query-unreadable")
                {
                    ProviderOperationStatus readmitted = Admitted(cut, cancellation);
                    if (readmitted == ProviderOperationStatus.Completed) readmitted = Lost();
                    if (readmitted != ProviderOperationStatus.Completed)
                    {
                        Release(found, read);
                        return Observation(readmitted, ImmutableArray<CommandDetail>.Empty);
                    }
                    same = _owner.Run(() => Target(authoredTarget).EvaluateAllAsync<bool>(
                        "(matches, held) => matches.length === 1 && matches[0] === held", found.Result[0]));
                    ended = _owner.Await(same, cut, cancellation);
                }
                Task last = same ?? (Task)read;
                if (scoped) Release(found, last);
                if (ended != Ended.Completed) Unsettled(last);
                if (ended == Ended.Expired) return Observation(ProviderOperationStatus.Expired, ImmutableArray<CommandDetail>.Empty);
                if (ended == Ended.Cancelled) return Observation(ProviderOperationStatus.CompletionUnknown, ImmutableArray<CommandDetail>.Empty);
                if (last.Status != TaskStatus.RanToCompletion)
                {
                    ProviderOperationStatus status = Classify(last.Exception, cut);
                    return Observation(status == ProviderOperationStatus.Failed ? ProviderOperationStatus.CompletionUnknown : status, ImmutableArray<CommandDetail>.Empty, "read:query-unreadable");
                }
                JsonElement result = read.Result;
                JsonElement codeValue;
                JsonElement rowValue;
                JsonElement values;
                if (result.ValueKind != JsonValueKind.Object || !result.TryGetProperty("Code", out codeValue) || codeValue.ValueKind != JsonValueKind.String || !result.TryGetProperty("Row", out rowValue) || rowValue.ValueKind != JsonValueKind.Number || !result.TryGetProperty("Values", out values) || values.ValueKind != JsonValueKind.Array || !rowValue.TryGetInt32(out int row)) return Observation(ProviderOperationStatus.CompletionUnknown, ImmutableArray<CommandDetail>.Empty, "read:unreadable-response");
                string code = same != null && !same.Result ? "snapshot-unstable" : codeValue.GetString();
                bool observed = code == "observed";
                bool attributeAbsent = code == "attribute-absent";
                bool missing = code == "target-missing" || code == "header-missing" || code == "key-column-missing" || code == "column-missing" || code == "row-missing";
                bool refused = code == "target-duplicate" || code == "control-unsupported" || code == "table-unsupported" || code == "table-span-unsupported" || code == "header-duplicate" || code == "header-unsupported" || code == "row-shape-unsupported" || code == "row-duplicate" || code == "key-duplicate";
                int count = selection.Kind == BrowserReadKind.TableRow ? selection.Columns.Length : 1;
                if (attributeAbsent && selection.Kind != BrowserReadKind.Attribute) return Observation(ProviderOperationStatus.CompletionUnknown, ImmutableArray<CommandDetail>.Empty, "read:unreadable-response");
                if ((observed || attributeAbsent) && (row < 0 || values.GetArrayLength() != (observed ? count : 0))) return Observation(ProviderOperationStatus.CompletionUnknown, ImmutableArray<CommandDetail>.Empty, "read:unreadable-response");
                ClockReading reading = _owner._observation.ReadClock();
                var compared = new ComparisonCell[observed ? count : attributeAbsent ? 1 : 0];
                for (int at = 0; at < compared.Length; at++)
                {
                    if (observed && values[at].ValueKind != JsonValueKind.String) return Observation(ProviderOperationStatus.CompletionUnknown, ImmutableArray<CommandDetail>.Empty, "read:unreadable-response");
                    string column = choice ? "selectedOptionMatchCount"
                        : selection.Kind == BrowserReadKind.CheckedState ? "checkedState"
                        : selection.Kind == BrowserReadKind.FocusedState ? "focusedState"
                        : selection.Kind == BrowserReadKind.TableRow ? selection.Columns[at] : selection.Kind == BrowserReadKind.Visibility ? "visibility" : selection.Kind == BrowserReadKind.ControlValue ? "value" : selection.Kind == BrowserReadKind.Attribute ? selection.AttributeName : selection.Kind == BrowserReadKind.ChildElementCount ? "childElementCount" : selection.Kind == BrowserReadKind.TextProbeFull ? "selfOrChildValueOrTextFull" : selection.Kind == BrowserReadKind.TextProbePartial ? "selfOrChildValueOrTextPartial" : selection.Kind == BrowserReadKind.SelectorMatchCount ? "selectorMatchCount" : selection.Kind == BrowserReadKind.DisabledState ? "disabledState" : "text";
                    compared[at] = new ComparisonCell(row, column, null, observed ? Disposition.Observed : Disposition.Absent, observed ? values[at].GetString() : null, null, false);
                }
                var detail = new CommandDetail(selection.Kind == BrowserReadKind.TableRow ? selection.RowKey ?? selection.KeyElement : authoredTarget, selection.Kind == BrowserReadKind.TableRow ? authoredTarget : null, code, observed ? Disposition.Observed : missing || attributeAbsent ? Disposition.Absent : Disposition.Unavailable, reading == null ? null : reading.Observed, ImmutableArray.Create(compared));
                return Observation(observed || missing || attributeAbsent ? ProviderOperationStatus.Completed : refused ? ProviderOperationStatus.Failed : ProviderOperationStatus.CompletionUnknown, ImmutableArray.Create(detail), "read:" + code);
            }

            public ScreencastOutcome Subscribe(FrameBounds bounds, SessionRef session, MonotonicCut cut, CancellationToken cancellation)
            {
                if (bounds == null || session == null) return new ScreencastOutcome(ProviderStatus.Failed, "subscribe:invalid");
                bool attached;
                bool retired;
                bool refused;
                lock (_owner._gate)
                {
                    attached = _reserved || _subscribing;
                    retired = _owner._retired;
                    refused = attached || _closing || retired;
                    if (!refused) _subscribing = true;
                }
                if (refused)
                {
                    var denied = new ScreencastOutcome(ProviderStatus.Failed, "subscribe:not-admitted");
                    return attached || retired ? denied : Unconfirmed(session, denied);
                }
                try
                {
                    Ended admitted = _owner.Admitted(cut, cancellation);
                    if (admitted != Ended.Completed) return Unconfirmed(session, new ScreencastOutcome(admitted == Ended.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown, "subscribe-not-admitted:" + admitted.ToString()));
                    if (!_owner._ingress.BeginSubscription()) return Unconfirmed(session, new ScreencastOutcome(ProviderStatus.Failed, "ingress:closed"));
                    bool closing;
                    lock (_owner._gate)
                    {
                        _reserved = true;
                        _session = session;
                        closing = _closing || _castClosed || _owner._retired;
                        if (closing) _castClosed = true;
                    }
                    if (closing) return Unconfirmed(session, new ScreencastOutcome(ProviderStatus.Unknown, "cast:closed-during-setup"));
                    return Unconfirmed(session, Subscribing(bounds, cut, cancellation));
                }
                finally
                {
                    lock (_owner._gate) _subscribing = false;
                }
            }

            //◆ Invariant:    Mark subscribing before reserving, so retirement cannot count setup as quiet. Before
            //◆               publication a stop attaches nothing. After publication a stop withholds unsubmitted start;
            //◆               during submission send stop afterward. Recheck admission for each later submission.
            private ScreencastOutcome Subscribing(FrameBounds bounds, MonotonicCut cut, CancellationToken cancellation)
            {
                Task<ICDPSession> create = _owner.Run(() => _context.NewCDPSessionAsync(_page));
                Ended ended = _owner.Await(create, cut, cancellation);
                if (ended != Ended.Completed) return new ScreencastOutcome(ended == Ended.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown, "cast-session:" + ended.ToString());
                if (create.Status != TaskStatus.RanToCompletion || create.Result == null) return new ScreencastOutcome(_owner.Disconnected() ? ProviderStatus.Closed : ProviderStatus.Failed, "cast-session:" + Describe(create.Exception));
                ICDPSession cast = create.Result;
                ended = _owner.Admitted(cut, cancellation);
                bool closing;
                bool retiring;
                lock (_owner._gate)
                {
                    retiring = _owner._retired;
                    closing = _closing || _castClosed || retiring;
                    if (ended == Ended.Completed && !closing)
                    {
                        _cast = cast;
                        _castBounds = bounds;
                        _starting = true;
                    }
                }
                if (ended != Ended.Completed || closing)
                {
                    if (!retiring) _owner.Run(() => cast.DetachAsync());
                    if (ended != Ended.Completed)
                        return new ScreencastOutcome(ended == Ended.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown, "cast-start-not-admitted:" + ended.ToString());
                    return new ScreencastOutcome(ProviderStatus.Unknown, "cast:closed-during-setup");
                }
                cast.Event(ScreencastFrameEvent).OnEvent += OnCastFrame;
                bool stopped;
                lock (_owner._gate) stopped = _castClosed;
                Task started = null;
                if (!stopped) started = _owner.Run(() => cast.SendAsync("Page.startScreencast", StartTerms(bounds)));
                lock (_owner._gate)
                {
                    _starting = false;
                    stopped = _castClosed;
                }
                if (stopped)
                {
                    EndCast(cast);
                    return new ScreencastOutcome(ProviderStatus.Unknown, "cast:closed-during-setup");
                }
                ended = _owner.Await(started, cut, cancellation);
                if (ended != Ended.Completed) return new ScreencastOutcome(ended == Ended.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown, "cast-start:" + ended.ToString());
                if (started.Status != TaskStatus.RanToCompletion) return new ScreencastOutcome(_owner.Disconnected() ? ProviderStatus.Closed : ProviderStatus.Failed, "cast-start:" + Describe(started.Exception));
                lock (_owner._gate) _castStarted = true;
                return new ScreencastOutcome(ProviderStatus.Done, "screencast");
            }

            private static Dictionary<string, object> StartTerms(FrameBounds bounds)
            {
                return new Dictionary<string, object> { { "format", "jpeg" }, { "quality", bounds.JpegQuality }, { "maxWidth", bounds.MaxWidth }, { "maxHeight", bounds.MaxHeight }, { "everyNthFrame", 1 } };
            }

            //◆ Duty:
            //◆   Actor:      The page owner
            //◆   Do:         Submit one live image under the existing cast session. Keep its SDK task in the provider
            //◆               ledger without placing it in the next authored operation's unsettled slot.
            public VerificationImageAnswer CaptureVerificationImage(MonotonicCut cut, CancellationToken cancellation)
            {
                var unavailable = new VerificationImageAnswer(VerificationImageStanding.Unavailable);
                ICDPSession cast;
                FrameBounds bounds;
                lock (_owner._gate)
                {
                    if (_owner.Admitted(cut, cancellation) != Ended.Completed)
                        return new VerificationImageAnswer(VerificationImageStanding.Expired);
                    if (_cast == null || !_castStarted || _castClosed || _closing || _crashed || _owner._retired)
                        return unavailable;
                    cast = _cast;
                    bounds = _castBounds;
                }
                var options = new Dictionary<string, object>
                {
                    { "format", "jpeg" }, { "quality", bounds.JpegQuality }, { "fromSurface", true },
                };
                var viewport = _page.ViewportSize;
                if (viewport != null && (viewport.Width > bounds.MaxWidth || viewport.Height > bounds.MaxHeight))
                {
                    double scale = Math.Min((double)bounds.MaxWidth / viewport.Width,
                        (double)bounds.MaxHeight / viewport.Height);
                    options["clip"] = new Dictionary<string, object>
                    {
                        { "x", 0 }, { "y", 0 }, { "width", viewport.Width }, { "height", viewport.Height },
                        { "scale", scale },
                    };
                }
                if (_owner.Admitted(cut, cancellation) != Ended.Completed)
                    return new VerificationImageAnswer(VerificationImageStanding.Expired);
                Task<JsonElement?> call = _owner.Run(() => cast.SendAsync("Page.captureScreenshot", options));
                ReadFault(call);
                Ended ended = _owner.Await(call, cut, cancellation);
                if (ended == Ended.Expired) return new VerificationImageAnswer(VerificationImageStanding.Expired);
                if (ended != Ended.Completed) return unavailable;
                ClockReading receipt = _owner._observation.ReadClock();
                if (receipt == null || call.Status != TaskStatus.RanToCompletion || call.Result == null
                    || !call.Result.Value.TryGetProperty("data", out JsonElement encoded)
                    || encoded.ValueKind != JsonValueKind.String
                    || (long)encoded.GetString().Length > (bounds.MaxBytes + 2) / 3 * 4
                    || !encoded.TryGetBytesFromBase64(out byte[] bytes) || bytes.Length > bounds.MaxBytes)
                    return new VerificationImageAnswer(VerificationImageStanding.Unknown);
                if (_owner.Admitted(cut, cancellation) != Ended.Completed)
                    return new VerificationImageAnswer(VerificationImageStanding.Expired);
                return new VerificationImageAnswer(VerificationImageStanding.Captured, _diagnosticSession,
                    receipt.Observed, ImmutableArray.Create(bytes));
            }

            //◆ Duty:
            //◆   Actor:      Provider
            //◆   Do:         After a Navigate settles Completed, restart the page's live cast once if the page's
            //◆               main-document Load count advanced between this Navigate's snapshot before submission and
            //◆               this admission after the SDK call completed, so the first qualifying callback frame after
            //◆               its restart reservation gets the cadence point. The navigation's cut and token, open cast
            //◆               and owner are checked before stop. RequestStop closes authored browser operations, but a
            //◆               stop that succeeded, however late, still reserves the one restorative start while the
            //◆               cast is open, even after that authored gate closed; the navigation's token alone never
            //◆               withholds it. A close or retirement published before the reservation prevents the start.
            //◆               A close published after it can meet the start's submission, and EndCast and the quiet
            //◆               join then end the cast. A stop that failed or was never answered by the owned close, and
            //◆               a start that was not confirmed, are each reported once, and nothing more is sent.
            //◆ Invariant:    The navigation's outcome is settled before this runs, and nothing here waits. The stop,
            //◆               the start and their continuations stay owned in the provider's ledger until they settle,
            //◆               never in _unsettled, so no later Execute waits for them. The restart counts as acting
            //◆               until its start settles, or until its stop fails or its start is withheld. Retirement,
            //◆               Unsubscribe and Close all read that, so an authored EndSession can wait for a restart in
            //◆               flight. A restart still in flight when the next Navigate settles means that navigation
            //◆               gets no restart.
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Let a confirmed stop reserve its start after authored browser operations closed.
            //◇   Because:    The execution's closing pass calls Intervene before it stops capture sources, and it can
            //◇               still authorize a failure tail (Product REQ-027), which needs the live cast.
            //◇ CiteReliedOnFact:
            //◇   Source:     Pinned Chrome 149.0.7827.55 PageHandler and Playwright dispatch
            //◇   Fact:       Chrome copies the encoder into an asynchronous task. Stop ends capture but does not join
            //◇               that task. Its encode completion can send after stop or restart, using the native id
            //◇               current at delivery. The callback ordinal therefore does not identify the capture's start.
            //◇               Playwright dispatches one connection's events and replies in arrival order; a callback
            //◇               already entered before the stop reply retains its old ordinal. A later callback can read
            //◇               the new ordinal and replace a newly buffered picture with older footage. Encode and
            //◇               delivery have no established latency or one-point bound; a static page need not send
            //◇               another frame. This cannot replay an authored effect or bypass custody.
            private void RestartCast(int loadsBefore, MonotonicCut cut, CancellationToken cancellation)
            {
                if (_owner.Admitted(cut, cancellation) != Ended.Completed) return;
                ICDPSession cast;
                lock (_owner._gate)
                {
                    if (_loads == loadsBefore || _cast == null || !_castStarted || _castClosed || _closing
                        || _owner._retired || _starting || _restarting) return;
                    cast = _cast;
                    _restarting = true;
                }
                Task stop = _owner.Run(() => cast.SendAsync("Page.stopScreencast", null));
                ReadFault(stop);
                _owner.Own(stop.ContinueWith(stopped => Restarted(cast, stopped), CancellationToken.None,
                    TaskContinuationOptions.None, TaskScheduler.Default));
            }

            //◆ Invariant:    Admission is ordered under the owner's gate, as in Subscribing. A close or retirement
            //◆               published before the open check withholds the start. The check, the ordinal advance and
            //◆               the start's reservation are one step under the gate. A close published after that
            //◆               reservation lets the start be submitted and then ends the cast through EndCast, and the
            //◆               quiet join waits for both.
            private void Restarted(ICDPSession cast, Task stop)
            {
                Task start = null;
                try
                {
                    SessionRef session;
                    FrameBounds bounds;
                    lock (_owner._gate)
                    {
                        session = _session;
                        bounds = _castBounds;
                    }
                    if (stop.Status != TaskStatus.RanToCompletion)
                    {
                        ReportCastUnconfirmed(session, "restart-stop-unconfirmed");
                        return;
                    }
                    lock (_owner._gate)
                    {
                        if (_castClosed || _closing || _owner._retired) return;
                        _castRestart = ++_owner._restarts;
                        _starting = true;
                    }
                    start = _owner.Run(() => cast.SendAsync("Page.startScreencast", StartTerms(bounds)));
                    ReadFault(start);
                    bool stopped;
                    lock (_owner._gate)
                    {
                        _starting = false;
                        stopped = _castClosed;
                    }
                    if (stopped) EndCast(cast);
                }
                finally
                {
                    if (start != null)
                    {
                        _owner.Own(start.ContinueWith(StartSettled, CancellationToken.None, TaskContinuationOptions.None,
                            TaskScheduler.Default));
                    }
                    else
                    {
                        lock (_owner._gate) _restarting = false;
                    }
                }
            }

            private void StartSettled(Task start)
            {
                try
                {
                    if (start.Status == TaskStatus.RanToCompletion) return;
                    SessionRef session;
                    lock (_owner._gate) session = _session;
                    ReportCastUnconfirmed(session, "restart-start-unconfirmed");
                }
                finally
                {
                    lock (_owner._gate) _restarting = false;
                }
            }

            public ImmutableArray<DiagnosticEntry> BeginOperationSpan()
            {
                ObservationTime observed = HttpTime();
                lock (_owner._gate)
                {
                    SealDiagnosticWindow(observed, "next-operation");
                    var prefix = new List<DiagnosticEntry>();
                    for (int at = _cursor; at < _entries.Count; at++)
                    {
                        DiagnosticEntry entry = _entries[at];
                        if (entry.Kind == HttpResponseKind || entry.Kind == HttpCollectionKind) prefix.Add(entry);
                    }
                    _entries.Clear();
                    _cursor = 0;
                    _spanLosses = _owner._losses;
                    _operationLosses = _owner._losses;
                    _operationAttached = _attached && !_owner._disconnect.Disconnected;
                    _operationEverAttached = _operationAttached;
                    StartDiagnosticWindow("operation", observed);
                    return ImmutableArray.CreateRange(prefix);
                }
            }

            //◆ BoundInference:
            //◆   From:       Opening diagnostics
            //◆   Warrants:   Read the attached establishment prefix without sealing it.
            //◆   LeavesOpen: Whether later SDK work joins.
            internal ProviderDiagnostics OpeningDiagnostics()
            {
                DiagnosticsCollection collection;
                ImmutableArray<DiagnosticEntry> entries = TakeEntries(out collection);
                return new ProviderDiagnostics(entries, collection);
            }

            public ProviderDiagnostics EndOperationSpan()
            {
                ObservationTime observed = HttpTime();
                lock (_owner._gate)
                {
                    SealDiagnosticWindow(observed, "returned-snapshot");
                    DiagnosticsCollection collection = !_operationEverAttached ? DiagnosticsCollection.NotCollected
                        : !_operationAttached || DiagnosticsInterruptedSince(_operationLosses) ? DiagnosticsCollection.Interrupted : DiagnosticsCollection.Observed;
                    var entries = new DiagnosticEntry[_entries.Count - _cursor];
                    for (int at = 0; at < entries.Length; at++) entries[at] = _entries[_cursor + at];
                    _entries.Clear();
                    _cursor = 0;
                    StartDiagnosticWindow("idle", observed);
                    return new ProviderDiagnostics(ImmutableArray.Create(entries), collection);
                }
            }

            public ProviderCloseOutcome Unsubscribe(MonotonicCut cut, CancellationToken cancellation)
            {
                RequestUnsubscribe();
                Ended ended = AwaitCast(cut, cancellation);
                int running = CastActing();
                if (ended == Ended.Completed && running == 0) return new ProviderCloseOutcome(ProviderStatus.Done, 0);
                return new ProviderCloseOutcome(ended == Ended.Cancelled ? ProviderStatus.Unknown : ProviderStatus.Expired, running);
            }

            public ProviderCloseOutcome Close(MonotonicCut cut, CancellationToken cancellation)
            {
                RequestClose();
                Ended ended = JoinOwnClose(cut, cancellation);
                Ended cast = AwaitCast(cut, cancellation);
                int running = CastActing();
                Task close;
                bool closedContext;
                lock (_owner._gate)
                {
                    close = _close;
                    closedContext = _contextClosed;
                    SettleDiagnosticClose(final: false);
                }
                bool done = ended == Ended.Completed && cast == Ended.Completed && running == 0 && close != null && (close.Status == TaskStatus.RanToCompletion || closedContext);
                if (done) return new ProviderCloseOutcome(ProviderStatus.Done, 0);
                if (ended == Ended.Completed && cast == Ended.Completed && close != null && close.Status != TaskStatus.RanToCompletion) return new ProviderCloseOutcome(_owner.Disconnected() ? ProviderStatus.Closed : ProviderStatus.Failed, running);
                return new ProviderCloseOutcome(ended == Ended.Cancelled || cast == Ended.Cancelled ? ProviderStatus.Unknown : ProviderStatus.Expired, running);
            }

            internal void SettleDiagnosticClose(bool final)
            {
                if (_closeCoverageSettled || _close == null || !_close.IsCompleted) return;
                bool joined = JoinedOwnContextCloseLocked();
                if (!joined && !final && _close.Status == TaskStatus.RanToCompletion) return;
                _closeCoverageSettled = true;
                if (joined && _closureDuringOwnClose) _closure = new ProviderPageClosure(false, null);
                if (!joined && !_crashed && !_owner._disconnect.Disconnected && (_attached || _closureDuringOwnClose))
                    _owner._losses++;
                _closureDuringOwnClose = false;
            }

            internal bool JoinedOwnContextCloseLocked()
            {
                return _close != null && _close.Status == TaskStatus.RanToCompletion && _contextClosed
                    && !_crashed && !_owner._disconnect.Disconnected;
            }

            public ProviderPageClosure ReadPageClosed()
            {
                lock (_owner._gate) return _closure;
            }

            internal bool RequestClose()
            {
                _owner.CloseResponseContext(_context);
                RequestUnsubscribe();
                lock (_owner._gate)
                {
                    if (_closing) return false;
                    _closing = true;
                    _serverAnswer = null;
                }
                Task close = _owner.Run(() => _context.CloseAsync());
                lock (_owner._gate) _close = close;
                return true;
            }

            //◆ Invariant:    One bounded join for this page's own close, used by an ordinary close and by retirement
            //◆               alike. A claim whose task is not published yet is still this page's acting close, so the
            //◆               join waits for that publication on the existing poll instead of reading no task and
            //◆               calling the close absent. It joins within the caller's own cut and token only, and
            //◆               requests nothing itself.
            //◆ BoundInference:
            //◆   From:       Completed
            //◆   Warrants:   Either no close was ever claimed, or the published task has settled. The settlement's own
            //◆               outcome and the context closure stay separate questions.
            internal Ended JoinOwnClose(MonotonicCut cut, CancellationToken cancellation)
            {
                while (true)
                {
                    Task close;
                    bool claimed;
                    lock (_owner._gate) { close = _close; claimed = _closing; }
                    if (close != null) return _owner.Await(close, cut, cancellation);
                    if (!claimed) return Ended.Completed;
                    Ended admitted = _owner.Admitted(cut, cancellation);
                    if (admitted != Ended.Completed) return admitted;
                    _owner.Pause(EndpointPoll, cut, cancellation);
                }
            }

            //◆ BoundInference:
            //◆   From:       Page retirement snapshot
            //◆   Warrants:   Actual cast, restart, callback, reservation, context and unsettled-task standing under the
            //◆               owner’s gate. A flag or task standing alone establishes neither operation outcome nor
            //◆               join.
            internal string RetirementStandingLocked()
            {
                return "cast=" + _castCallbacks.ToString(CultureInfo.InvariantCulture)
                    + " restarting=" + (_restarting ? "true" : "false")
                    + " stop=" + Standing(_castStop)
                    + " detach=" + Standing(_castDetach)
                    + " reserved=" + (_reserved ? "true" : "false")
                    + " ended=" + (_ended ? "true" : "false")
                    + " subscribing=" + (_subscribing ? "true" : "false")
                    + " castClosed=" + (_castClosed ? "true" : "false")
                    + " endPending=" + (_castEndPending ? "true" : "false")
                    + " endsWithContext=" + (_castEndsWithContext ? "true" : "false")
                    + " contextClosed=" + (_contextClosed ? "true" : "false")
                    + " close=" + Standing(_close)
                    + " unsettled=" + Standing(_unsettled);
            }

            internal int ActingLocked()
            {
                int acting = _castCallbacks;
                if (_closing && _close == null) acting++;
                if (_castStop != null && !_castStop.IsCompleted) acting++;
                if (_castDetach != null && !_castDetach.IsCompleted) acting++;
                if (_reserved && !_ended) acting++;
                if (_subscribing) acting++;
                if (_restarting) acting++;
                return acting;
            }

            private void RequestUnsubscribe()
            {
                ICDPSession cast;
                lock (_owner._gate)
                {
                    if (_castClosed) return;
                    _castClosed = true;
                    cast = _cast;
                    if (cast == null) return;
                    _castEndsWithContext = _owner._retired;
                    _castEndPending = true;
                    if (_starting) return;
                }
                EndCast(cast);
            }

            private void EndCast(ICDPSession cast)
            {
                cast.Event(ScreencastFrameEvent).OnEvent -= OnCastFrame;
                Task stop = null;
                Task detach = null;
                if (!_castEndsWithContext)
                {
                    stop = _owner.Run(() => cast.SendAsync("Page.stopScreencast", null));
                    detach = _owner.Run(() => cast.DetachAsync());
                }
                lock (_owner._gate)
                {
                    _castStop = stop;
                    _castDetach = detach;
                    _castEndPending = false;
                }
            }

            private Ended AwaitCast(MonotonicCut cut, CancellationToken cancellation)
            {
                while (true)
                {
                    if (TryEndCast()) return Ended.Completed;
                    CutEnd lapse = cut.End(_owner._time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                    if (lapse == CutEnd.Expired) return Ended.Expired;
                    if (lapse == CutEnd.Withdrawn) return Ended.Cancelled;
                    _owner.Pause(EndpointPoll, cut, cancellation);
                }
            }

            //◆ Invariant:    End the reservation once after actual quiet, and keep it owed until EndSubscription
            //◆               returns. Exact driver exit may replace missing context closure, but no quiet check.
            //◆ Invariant:    Detach and close cast admission before ending the reservation. Previously captured
            //◆               handlers stay counted but cannot enqueue. Done requires actual SDK/task and callback join.
            internal bool TryEndCast()
            {
                lock (_owner._gate)
                {
                    if (!_reserved || _ended) return true;
                    bool castEnded = _castEndsWithContext
                        ? _contextClosed || (_close != null && _close.Status == TaskStatus.RanToCompletion) || _owner._driverExitObserved
                        : (_castStop == null || _castStop.IsCompleted) && (_castDetach == null || _castDetach.IsCompleted);
                    bool quiet = _castClosed && !_subscribing && !_restarting && !_castEndPending && _castCallbacks == 0
                        && castEnded;
                    if (!quiet) return false;
                    _castEndPending = true;
                }
                _owner._ingress.EndSubscription();
                lock (_owner._gate)
                {
                    _ended = true;
                    _castEndPending = false;
                }
                return true;
            }

            private void Unsettled(Task call)
            {
                lock (_owner._gate) _unsettled = call;
            }

            //◆ Duty:
            //◆   Actor:      Provider
            //◆   Do:         Once the handle call and any later read have ended, release every handle it returned
            //◆               through owned SDK calls, including a first answer that arrives late. Read the fault of
            //◆               the joined calls and of each release, so no fault is left unobserved.
            private void Release(Task<IReadOnlyList<IElementHandle>> found, Task read)
            {
                _owner.Own(Task.WhenAll(found, read ?? found).ContinueWith(ended =>
                {
                    ReadFault(ended);
                    if (found.Status != TaskStatus.RanToCompletion) return;
                    foreach (IElementHandle handle in found.Result) ReadFault(_owner.Run(() => handle.DisposeAsync().AsTask()));
                }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default));
            }

            private static void ReadFault(Task task)
            {
                task.ContinueWith(ended => ended.Exception, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
            }

            //◆ Invariant:    Keep the authored text unchanged as a selector or the exact accessible name of its role.
            private ILocator Target(string authoredTarget, AccessibleRole role = AccessibleRole.None)
            {
                if (role == AccessibleRole.None) return _page.Locator(authoredTarget, null);
                AriaRole providerRole;
                switch (role)
                {
                    case AccessibleRole.Combobox: providerRole = AriaRole.Combobox; break;
                    case AccessibleRole.Button: providerRole = AriaRole.Button; break;
                    case AccessibleRole.Textbox: providerRole = AriaRole.Textbox; break;
                    default: throw new ArgumentOutOfRangeException(nameof(role));
                }
                return _page.GetByRole(providerRole, new PageGetByRoleOptions { Name = authoredTarget, Exact = true });
            }

            //◆ Duty:
            //◆   Actor:      Provider
            //◆   Do:         Count the strict locator under the original cut. Poll zero within that cut; two or more
            //◆               gives the settled target-duplicate refusal; one permits one strict dispatch. Check elapsed
            //◆               before interpreting a count. Withdrawal or a count failure leaves completion unknown;
            //◆               timeout proves neither absence nor that no effect was sent. Recheck admission before each
            //◆               count, including the first.
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Dispatch once without resolving again.
            //◇   Because:    The count cannot pin a changing DOM, and SDK exception text cannot establish a negative.
            private ProviderOperationStatus Resolved(string authoredTarget, MonotonicCut cut, CancellationToken cancellation,
                out string code, AccessibleRole role)
            {
                code = "target-unresolved";
                while (true)
                {
                    ProviderOperationStatus admitted = Admitted(cut, cancellation);
                    if (admitted != ProviderOperationStatus.Completed) return admitted;
                    Task<int> count = _owner.Run(() => Target(authoredTarget, role).CountAsync());
                    Ended ended = _owner.Await(count, cut, cancellation);
                    if (ended != Ended.Completed)
                    {
                        Unsettled(count);
                        return ended == Ended.Expired ? ProviderOperationStatus.Expired : ProviderOperationStatus.CompletionUnknown;
                    }
                    if (count.Status != TaskStatus.RanToCompletion) return Classify(count.Exception, cut) == ProviderOperationStatus.Expired ? ProviderOperationStatus.Expired : ProviderOperationStatus.CompletionUnknown;
                    CutEnd end = cut.End(_owner._time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                    if (end == CutEnd.Withdrawn) return ProviderOperationStatus.CompletionUnknown;
                    if (end == CutEnd.Expired)
                    {
                        if (count.Result == 0) code = "target-missing-at-lapse";
                        return ProviderOperationStatus.Expired;
                    }
                    if (count.Result > 1)
                    {
                        code = "target-duplicate";
                        return ProviderOperationStatus.Failed;
                    }
                    if (count.Result == 1)
                    {
                        code = "target-present";
                        return ProviderOperationStatus.Completed;
                    }
                    _owner.Pause(EndpointPoll, cut, cancellation);
                }
            }

            private ProviderOperationStatus AwaitPrevious(MonotonicCut cut, CancellationToken cancellation)
            {
                Task previous;
                lock (_owner._gate) previous = _unsettled;
                if (previous == null || previous.IsCompleted) return ProviderOperationStatus.Completed;
                Ended ended = _owner.Await(previous, cut, cancellation);
                if (ended == Ended.Completed) return ProviderOperationStatus.Completed;
                return ended == Ended.Expired ? ProviderOperationStatus.Expired : ProviderOperationStatus.CompletionUnknown;
            }

            private int CastActing()
            {
                lock (_owner._gate) return ActingLocked();
            }

            //◆ Duty:
            //◆   Actor:      Cast callback
            //◆   Do:         Attempt one frame-unprocessed report with known count one and unknown source/receipt if it
            //◆               cannot make a sample or submit ack. A throwing enqueue or arrival release instead warrants
            //◆               enqueue-failed with unknown count, since admission may already have happened. Attempt at
            //◆               most one report per callback; never reread the clock or throw into the SDK.
            //◆ BoundInference:
            //◆   From:       Late frame after admission closed
            //◆   Warrants:   Trailing, without loss. A refused report cannot be delivered; absent sessionId can prevent
            //◆               ack and further frames.
            //◇ CiteReliedOnFact:
            //◇   Source:     Playwright CDP events
            //◇   Fact:       Subscription already selects the event name. Ack has no fire-and-forget overload and
            //◇               remains in the ledger.
            //◆ Invariant:    The callback still pays SDK message handling, text extraction/copy and ack. Decode refusal
            //◆               belongs to the later ingress selection.
            //◆ Invariant:    Announce before the receipt read; release after enqueue or loss reporting.
            //◆               Native callback custody ends even if ingress release throws.
            private void OnCastFrame(object sender, JsonElement? message)
            {
                if (message == null) return;
                if (!_owner.EnterEvidenceCallback()) return;
                bool open;
                SessionRef session;
                ICDPSession cast;
                long restart;
                lock (_owner._gate)
                {
                    _castCallbacks++;
                    open = !_castClosed;
                    session = _session;
                    cast = _cast;
                    restart = _castRestart;
                }
                bool handedToIngress = false;
                bool arrival = false;
                bool reported = false;
                try
                {
                    if (!open) return;
                    JsonElement data = message.Value;
                    int frameSession;
                    JsonElement id;
                    if (data.TryGetProperty("sessionId", out id) && id.TryGetInt32(out frameSession) && cast != null)
                    {
                        var ack = new Dictionary<string, object> { { "sessionId", frameSession } };
                        _owner.Run(() => cast.SendAsync("Page.screencastFrameAck", ack));
                    }
                    _owner._ingress.BeginArrival();
                    arrival = true;
                    ClockReading reading = _owner._observation.ReadClock();
                    JsonElement encoded;
                    string image = data.TryGetProperty("data", out encoded) && encoded.ValueKind == JsonValueKind.String ? encoded.GetString() : null;
                    FrameEvent produced = reading == null ? Unstamped(session) : Frame(session, image, data, reading, restart);
                    handedToIngress = true;
                    _owner._ingress.Enqueue(produced);
                }
                catch (Exception)
                {
                    reported = true;
                    ReportUnprocessedFrame(session, handedToIngress);
                }
                finally
                {
                    try { if (arrival) _owner._ingress.EndArrival(); }
                    catch (Exception) { if (!reported) ReportUnprocessedFrame(session, true); }
                    finally
                    {
                        lock (_owner._gate) _castCallbacks--;
                        _owner.ExitCallback();
                    }
                }
            }

            //◆ Invariant:    Copy base64 from the SDK message. Local receipt is the represented sample point; browser
            //◆               timestamp is image production UTC only. Only delivery decodes and reads dimensions. The
            //◆               frame carries the provider's restart ordinal when the callback entered, not capture time.
            private static FrameEvent Frame(SessionRef session, string image, JsonElement data, ClockReading reading,
                long restart)
            {
                ObservationTime receipt = reading.Observed;
                Disposition utc = Disposition.Unavailable;
                DateTimeOffset produced = default(DateTimeOffset);
                JsonElement metadata;
                JsonElement timestamp;
                double seconds;
                if (data.TryGetProperty("metadata", out metadata) && metadata.TryGetProperty("timestamp", out timestamp) && timestamp.TryGetDouble(out seconds) && seconds > 0)
                {
                    produced = DateTimeOffset.FromUnixTimeMilliseconds((long)(seconds * 1000));
                    utc = Disposition.Observed;
                }
                var source = new ObservationTime(receipt.ClockDomain, false, 0, receipt.ReceiptTick, utc, produced, produced, TimeShape.Point, receipt.Precision);
                return new FrameEvent(FrameEventKind.Frame, session.ExecutionId, session, image, source, null, null, restart);
            }

            private ScreencastOutcome Unconfirmed(SessionRef session, ScreencastOutcome outcome)
            {
                if (outcome.Status != ProviderStatus.Done) ReportCastUnconfirmed(session, "subscribe-unconfirmed");
                return outcome;
            }

            private void ReportCastUnconfirmed(SessionRef session, string stage)
            {
                if (session == null) return;
                try
                {
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Carry StartUnconfirmed as a typed reason.
                    //◇   Because:    Loss summaries keep omitted byte counts rather than provider stage text; count and
                    //◇               extent remain unknown.
                    var loss = new FrameLoss(FrameLossStage.Provider, FrameLossGroup.Ordinary, FrameLossReason.Provider | FrameLossReason.StartUnconfirmed, 0, false, 1, 1, 0, false, null, null, null, null, 0);
                    _owner._ingress.Enqueue(new FrameEvent(FrameEventKind.Degradation, session.ExecutionId, session, null, null, stage, loss));
                }
                catch (Exception)
                {
                }
            }

            private void ReportUnprocessedFrame(SessionRef session, bool handedToIngress)
            {
                if (session == null) return;
                try
                {
                    FrameLoss loss = handedToIngress
                        ? new FrameLoss(FrameLossStage.Provider, FrameLossGroup.Ordinary, FrameLossReason.Provider, 0, false, 1, 1, 0, false, null, null, null, null, 0)
                        : new FrameLoss(FrameLossStage.Provider, FrameLossGroup.Ordinary, FrameLossReason.Provider, 1, true, 1, 0, 0, false, null, null, null, null, 0);
                    _owner._ingress.Enqueue(new FrameEvent(FrameEventKind.Degradation, session.ExecutionId, session, null, null, handedToIngress ? "enqueue-failed" : "frame-unprocessed", loss));
                }
                catch (Exception)
                {
                }
            }

            private static FrameEvent Unstamped(SessionRef session)
            {
                var loss = new FrameLoss(FrameLossStage.Provider, FrameLossGroup.Ordinary, FrameLossReason.Provider, 1, true, 1, 0, 0, false, null, null, null, null, 0);
                return new FrameEvent(FrameEventKind.Degradation, session.ExecutionId, session, null, null, "receipt-unread", loss);
            }

            //◆ Invariant:    A response callback crossing a snapshot belongs to the next HTTP window; the prior window
            //◆               discloses it. The SDK exposes no stable request id, so the diagnostic entry keeps an
            //◆               explicit null requestId. An open request window takes a status only from the response
            //◆               whose Request is its first match's own request object, never by URL.
            private void OnResponse(object sender, IResponse args)
            {
                lock (_owner._gate) { if (!_diagnosticsAttached || !_owner.EnterEvidenceCallback()) return; _httpCallbacks++; }
                bool accounted = false;
                try
                {
                    IResponse response = args;
                    string url = response == null ? null : response.Url;
                    int status = response == null ? 0 : response.Status;
                    IRequest request = response == null ? null : response.Request;
                    string method = request == null ? null : Convert.ToString(request.Method, CultureInfo.InvariantCulture);
                    string resource = request == null ? null : Convert.ToString(request.ResourceType, CultureInfo.InvariantCulture);
                    string requestId = null;
                    Uri address;
                    bool parsed = url != null && Uri.TryCreate(url, UriKind.Absolute, out address);
                    address = parsed ? new Uri(url, UriKind.Absolute) : null;
                    bool http = address != null && (address.Scheme == "http" || address.Scheme == "https");
                    string endpoint = http && status >= 500 && status <= 599 ? address.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped) : null;
                    ObservationTime observed = HttpTime();
                    lock (_owner._gate)
                    {
                        if (_watching && request != null && ReferenceEquals(request, _watchedRequest) && !PastClose())
                            _requestWindow.AdmitResponse(_watchedTicket, status);
                        if (_responseOrdinal == long.MaxValue) _identityExact = false;
                        else _responseOrdinal++;
                        string message = http && status >= 500 && status <= 599 && _identityExact
                            ? ResponseMessage(status, endpoint, method, resource, requestId) : null;
                        bool malformed = response == null || !parsed || http && (status < 100 || status > 599) || http && status >= 500 && message == null;
                        bool keep = _diagnosticWindow.Admit(http, status, malformed, message == null ? 0 : HttpResponseKind.Length + message.Length);
                        accounted = true;
                        if (keep) _entries.Add(new DiagnosticEntry(HttpResponseKind, message, 0, observed));
                    }
                }
                catch (Exception)
                {
                    lock (_owner._gate)
                    {
                        if (!accounted) _diagnosticWindow.Admit(true, 0, true, 0);
                        else _diagnosticWindow.MarkUncertain();
                    }
                }
                finally
                {
                    lock (_owner._gate) { _httpCallbacks--; _owner.ExitCallback(); }
                }
            }

            private ObservationTime HttpTime()
            {
                try { ClockReading reading = _owner._observation.ReadClock(); return reading == null ? null : reading.Observed; }
                catch (Exception) { return null; }
            }

            //◆ Invariant:    The owner gate guards the HTTP window and its cursors. Polling does not renew its quotas.
            //◆               Reserve begin and end marker space before admitting responses.
            private void StartDiagnosticWindow(string association, ObservationTime observed)
            {
                if (_windowOrdinal == long.MaxValue) _identityExact = false;
                else _windowOrdinal++;
                _association = association;
                _windowAttachedAtStart = _diagnosticsAttached && _attached && !_owner._disconnect.Disconnected;
                _diagnosticWindow.Reset();
                _entries.Add(new DiagnosticEntry(HttpCollectionKind, CollectionMessage(false, "attached", observed), 0, observed));
            }

            //◆ Scope:        Seal only the HTTP window. Console omission remains with session diagnostics.
            private void SealDiagnosticWindow(ObservationTime observed, string reason)
            {
                _entries.Add(new DiagnosticEntry(HttpCollectionKind, CollectionMessage(true, reason, observed), 0, observed));
            }

            private void Identity(Utf8JsonWriter writer)
            {
                writer.WriteNumber("version", 1);
                writer.WriteString("sessionId", _diagnosticSession.SessionId);
                writer.WriteNumber("sessionOccurrence", _diagnosticSession.Occurrence);
                writer.WriteNumber("windowOrdinal", _windowOrdinal);
                writer.WriteString("association", _association);
            }

            private string ResponseMessage(int status, string endpoint, string method, string resource, string requestId)
            {
                int endpointOmitted, methodOmitted, idOmitted, resourceOmitted;
                endpoint = HttpField(endpoint, 160, out endpointOmitted);
                method = HttpField(method, 16, out methodOmitted);
                resource = HttpField(resource, 16, out resourceOmitted);
                requestId = HttpField(requestId, 32, out idOmitted);
                using (var bytes = new MemoryStream())
                {
                    using (var writer = new Utf8JsonWriter(bytes))
                    {
                        writer.WriteStartObject(); Identity(writer);
                        writer.WriteNumber("responseOrdinal", _responseOrdinal);
                        writer.WriteNumber("status", status);
                        writer.WriteString("endpoint", endpoint);
                        writer.WriteNumber("endpointOmittedBytes", endpointOmitted);
                        writer.WriteBoolean("endpointComplete", endpoint != null && endpointOmitted == 0);
                        writer.WriteString("method", method); writer.WriteNumber("methodOmittedBytes", methodOmitted);
                        writer.WriteString("resourceType", resource); writer.WriteNumber("resourceTypeOmittedBytes", resourceOmitted);
                        writer.WriteString("requestId", requestId); writer.WriteNumber("requestIdOmittedBytes", idOmitted);
                        writer.WriteEndObject(); writer.Flush();
                    }
                    return bytes.Length > DiagnosticCharacters ? null : Encoding.UTF8.GetString(bytes.ToArray());
                }
            }

            private string CollectionMessage(bool end, string reason, ObservationTime observed)
            {
                HttpWindowCounts counts = _diagnosticWindow.Read();
                using (var bytes = new MemoryStream())
                {
                    using (var writer = new Utf8JsonWriter(bytes))
                    {
                        writer.WriteStartObject(); Identity(writer);
                        writer.WriteString("phase", end ? "end" : "begin");
                        writer.WriteNumber("previousWindowOrdinal", _windowOrdinal - 1);
                        writer.WriteNumber("limitResponses", BrowserDiagnosticWindow.MaximumResponses);
                        writer.WriteNumber("limitBytes", BrowserDiagnosticWindow.MaximumBytes);
                        writer.WriteString("byteUnit", "utf8");
                        writer.WriteNumber("reservedMarkerBytes", BrowserDiagnosticWindow.MarkerReservationBytes);
                        writer.WriteBoolean("attached", _windowAttachedAtStart);
                        if (end)
                        {
                            writer.WriteNumber("receivedCallbacks", counts.Received); writer.WriteNumber("retained", counts.Retained);
                            writer.WriteNumber("dropped", counts.Dropped); writer.WriteNumber("malformed", counts.Malformed);
                            writer.WriteNumber("excludedNonHttp", counts.ExcludedNonHttp); writer.WriteNumber("excludedByStatus", counts.ExcludedByStatus);
                            writer.WriteNumber("retainedBytes", counts.RetainedBytes); writer.WriteNumber("lastResponseOrdinal", _responseOrdinal);
                            writer.WriteNumber("callbacksAtCut", _httpCallbacks);
                            writer.WriteBoolean("countsExact", counts.Exact && _identityExact && _httpCallbacks == 0);
                            writer.WriteBoolean("interrupted", !_windowAttachedAtStart || DiagnosticsInterruptedSince(_operationLosses) || _httpCallbacks != 0);
                            writer.WriteBoolean("timeKnown", observed != null); writer.WriteString("closeReason", reason);
                        }
                        writer.WriteEndObject(); writer.Flush();
                    }
                    if (bytes.Length > DiagnosticCharacters) throw new InvalidOperationException("HTTP marker exceeds reserved payload");
                    return Encoding.UTF8.GetString(bytes.ToArray());
                }
            }


            private static string HttpField(string text, int limit, out int omittedBytes)
            {
                omittedBytes = 0;
                if (text == null || text.Length <= limit) return text;
                if (char.IsHighSurrogate(text[limit - 1]) && char.IsLowSurrogate(text[limit])) limit--;
                omittedBytes = CountOmittedUtf8(text, limit);
                return text.Substring(0, limit);
            }

            //◇ CiteReliedOnFact:
            //◇   Source:     Playwright console API
            //◇   Fact:       Kind arrives as text; keep the established lowercase category mapping.
            private void OnConsole(object sender, IConsoleMessage args)
            {
                if (args == null || args.Type == null) return;
                Record("console." + args.Type.ToLowerInvariant(), args.Text);
            }

            //◆ Precondition: Hold the provider gate while inspecting attachment and session identity.
            internal bool DiagnosticsAttachedFor(SessionRef session)
            {
                return _diagnosticsAttached && session != null && _diagnosticSession != null
                    && session.ExecutionId == _diagnosticSession.ExecutionId
                    && session.SessionId == _diagnosticSession.SessionId
                    && session.Occurrence == _diagnosticSession.Occurrence;
            }

            private void OnPageError(object sender, string args)
            {
                if (args == null) return;
                Record("pageerror", args);
            }

            //◆ Invariant:    A retained console or page-error callback keeps its exact page session and one sequence
            //◆               under the provider gate. Operation entries do not carry it.
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Charge the provider’s console window.
            //◇   Because:    Renewing that budget at a page’s operation boundary could discard unacknowledged events.
            private void Record(string kind, string text)
            {
                lock (_owner._gate)
                {
                    if (!_diagnosticsAttached || !_owner.EnterEvidenceCallback()) return;
                    _consoleCallbacks++;
                    _owner._consoleActing++;
                }
                bool accounted = false;
                try
                {
                    int omitted;
                    string kept = Bounded(text, out omitted);
                    ClockReading reading = _owner._observation.ReadClock();
                    lock (_owner._gate)
                    {
                        _owner.RetainSessionDiagnosticLocked(_diagnosticSession, kind, kept, omitted,
                            reading == null ? null : reading.Observed, out accounted);
                    }
                }
                catch (Exception)
                {
                    lock (_owner._gate)
                    {
                        if (accounted) _owner._consoleWindow.MarkUncertain();
                        else _owner._consoleWindow.ConsoleUnprocessed();
                    }
                }
                finally
                {
                    lock (_owner._gate) { _consoleCallbacks--; _owner._consoleActing--; _owner.ExitCallback(); }
                }
            }

            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Wait for the owned context’s actual closure event.
            //◇   Because:    A page can close or crash while its context remains open, and the SDK has no context
            //◇               closed-state poll.
            private void OnContextClosed(object sender, IBrowserContext args)
            {
                if (!_owner.EnterEvidenceCallback()) return;
                try
                {
                    lock (_owner._gate)
                    {
                        _contextClosed = true;
                        _serverAnswer = null;
                    }
                }
                finally
                {
                    _owner.ExitCallback();
                }
            }

            //◇ CiteReliedOnFact:
            //◇   Source:     Pinned Playwright SDK and driver
            //◇   Fact:       Load is raised for each load event of the main frame's document, and the driver delivers
            //◇               it before the answer of a GotoAsync that waits for Load. The count is not tied to one
            //◇               navigation: a same-document GotoAsync issued while an earlier document still loads
            //◇               completes on that document's Load.
            private void OnLoad(object sender, IPage args)
            {
                if (!_owner.EnterEvidenceCallback()) return;
                try
                {
                    lock (_owner._gate) _loads++;
                }
                finally
                {
                    _owner.ExitCallback();
                }
            }

            private void OnClose(object sender, IPage args)
            {
                Closed(false);
            }

            private void OnCrash(object sender, IPage args)
            {
                Closed(true);
            }

            //◆ Invariant: A crash takes precedence. An ordinary close during owned close waits for context join.
            private void Closed(bool crash)
            {
                bool duringOwnClose;
                lock (_owner._gate)
                {
                    if (!_owner.EnterEvidenceCallback()) return;
                    duringOwnClose = _closing && !crash;
                }
                try
                {
                    ClockReading reading = _owner._observation.ReadClock();
                    lock (_owner._gate)
                    {
                        _attached = false;
                        if (crash) _crashed = true;
                        if (!duringOwnClose) _owner._losses++;
                        if (_closure.Closed || duringOwnClose && JoinedOwnContextCloseLocked()) return;
                        _closure = new ProviderPageClosure(true, reading == null ? null : reading.Observed);
                        _closureDuringOwnClose = duringOwnClose && !_closeCoverageSettled;
                    }
                }
                finally
                {
                    _owner.ExitCallback();
                }
            }

            private ProviderOperationStatus Lost()
            {
                lock (_owner._gate)
                {
                    if (_owner._disconnect.Disconnected) return ProviderOperationStatus.ConnectionLost;
                    if (_closure.Closed || !_attached) return ProviderOperationStatus.PageClosed;
                    return ProviderOperationStatus.Completed;
                }
            }

            //◆ BoundInference:
            //◆   From:       SDK failure
            //◆   Warrants:   Report observed loss or closure first, then expiry only from the original cut, otherwise
            //◆               CompletionUnknown. SDK failure or timeout cannot establish a settled negative. Acting
            //◆               Failed requires pre-dispatch resolution; exception text supplies no facts.
            private ProviderOperationStatus Classify(Exception failure, MonotonicCut cut)
            {
                ProviderOperationStatus lost = Lost();
                if (lost != ProviderOperationStatus.Completed) return lost;
                if (cut.Lapsed(_owner._time.GetElapsedTime(cut.EntryTimestamp))) return ProviderOperationStatus.Expired;
                return ProviderOperationStatus.CompletionUnknown;
            }

            private ProviderOperationStatus Admitted(MonotonicCut cut, CancellationToken cancellation)
            {
                Ended admitted = _owner.Admitted(cut, cancellation);
                if (admitted == Ended.Completed) return ProviderOperationStatus.Completed;
                return admitted == Ended.Expired ? ProviderOperationStatus.Expired : ProviderOperationStatus.CompletionUnknown;
            }

            private ProviderOperationOutcome Outcome(ProviderOperationStatus status, bool delivered, string code,
                RequestObservationFacts requests = null, HttpStatusCheckFacts checkedStatus = null)
            {
                if (status == ProviderOperationStatus.Completed && _owner.ResponseFaulted())
                { status = ProviderOperationStatus.Failed; code = "response-profile:denied-request"; }
                DiagnosticsCollection collection;
                return new ProviderOperationOutcome(status, delivered, code, TakeEntries(out collection), collection,
                    requests, checkedStatus);
            }

            private ProviderObservation Observation(ProviderOperationStatus status, ImmutableArray<CommandDetail> details, string code = null)
            {
                if (status == ProviderOperationStatus.Completed && _owner.ResponseFaulted())
                { status = ProviderOperationStatus.Failed; code = "response-profile:denied-request"; }
                DiagnosticsCollection collection;
                ImmutableArray<DiagnosticEntry> entries = TakeEntries(out collection);
                return new ProviderObservation(status, details, entries, collection, code);
            }

            private ImmutableArray<DiagnosticEntry> TakeEntries(out DiagnosticsCollection collection)
            {
                lock (_owner._gate)
                {
                    var taken = new DiagnosticEntry[_entries.Count - _cursor];
                    for (int at = 0; at < taken.Length; at++) taken[at] = _entries[_cursor + at];
                    _cursor = _entries.Count;
                    collection = DiagnosticsInterruptedSince(_spanLosses) ? DiagnosticsCollection.Interrupted : DiagnosticsCollection.Observed;
                    _spanLosses = _owner._losses;
                    return ImmutableArray.Create(taken);
                }
            }

            private bool DiagnosticsInterruptedSince(int losses)
            {
                return _owner._losses != losses || _owner._disconnect.Disconnected || _crashed
                    || (!_attached && !_closureDuringOwnClose && !(_closeCoverageSettled && !_closure.Closed));
            }

            private static bool Viewport(string value, out int width, out int height)
            {
                width = 0;
                height = 0;
                if (string.IsNullOrEmpty(value)) return false;
                string[] parts = value.Split('x');
                return parts.Length == 2 && int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out width) && int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out height) && width > 0 && height > 0;
            }
        }
    }
}
