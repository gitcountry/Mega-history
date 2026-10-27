// ◆ One owner for the browser's whole page lifetime: create the session and page, use it for each operation, retire it;
//   subscribes the screencast into ingress and keeps the first observed losses.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    // [Constraint] Creation, use and retirement of a page change together (provider behaviour, page lifetime), so one
    //   unit owns them. The provider page is reached only through the IProviderPage capability its Port returned;
    //   nothing looks it up by id. EstablishSession, one admitted operation: Open (blank page); IFrameSubscription.Read
    //   (the request's execution id): Active -> Subscribe(its exact FrameBounds, this session) before
    //   Navigate, so capture covers the login (REQ-030), and Capture Attached or Degraded by the Subscribe outcome;
    //   NotConfigured, Retired or OtherExecution -> no CDP Subscribe and Capture NotConfigured (neither success nor a
    //   claim about what was requested: capture's frozen terms decide whether that is a gap); then Execute Navigate to
    //   the authored start location. A session established while frames were not yet configured is not subscribed
    //   later; capture names the missing interval. Perform builds EffectFacts from its provider calls (one Execute, or
    //   a wait's or verification's Observe calls): Diagnostics are every entry those calls returned, in order and once
    //   each. Perform first calls BeginOperationSpan, so the first call's span starts at this operation's start and
    //   each later span at the operation's previous call: the spans cover the operation's whole represented interval
    //   (the moments before the first call and the gaps between polls included) and nothing before it, so a detach and
    //   reattach in the idle time before the line neither marks it Interrupted nor adds idle entries to it.
    //   DiagnosticsCollection is Observed only when every span was Observed, NotCollected when no span was attached at
    //   any point, and Interrupted otherwise (late attachment, a gap, loss or reconnection), whatever the action's
    //   outcome; omitted bytes stay with their entries. ReadBoundary merges the provider's recorded disconnect
    //   (IChromeProvider.ReadDisconnect, kept from the start of Open), the page's reported closure (ReadPageClosed)
    //   and Observes_HostMachine's exit observations of the members, keeping each loss once, in first-observed order,
    //   with the time this box received it and the exact session it concerns (an Ended session's exits included);
    //   that retained order survives RetireBrowser and stays readable. A loss that makes an operation's completion
    //   unknown is merged before that operation answers. An answer's EndedByLoss is set only from one of that
    //   operation's own provider calls answering ConnectionLost or PageClosed (Open: Closed), naming the merged loss
    //   of that kind (the provider's disconnect or the page's closure); never from a MemberExited, from a call that
    //   settled otherwise, or from a loss merely observed while the operation was outstanding.
    // [Constraint] Protocol: each establishing, ending or Perform operation takes its readings through the received
    //   IHostObservation.ReadClock (the composition's one clock). Started is the reading taken once its provider work
    //   is admitted (and, for a state-changing one, after FreshIssued); no provider call is dispatched until that
    //   reading succeeded. The answer's one closing reading decides it: its raw Timestamp gives
    //   TimeProvider.GetElapsedTime(Cut.EntryTimestamp, Timestamp) for MonotonicCut.End, elapsed first, and its
    //   Observed is EffectFacts.Ended or the session answer's Observed; no later read replaces it. A failed start or
    //   closing reading leaves the conclusion unestablished (CompletionUnknown, Unknown), never invented.
    // [Constraint] ReadClock answering null (no raw reading established) is never replaced: no 0, domain, second
    //   reading or fresh budget is manufactured. A null start reading dispatches no provider call; a null closing
    //   reading keeps the facts already known (issuance, delivery, completion, loss) with a null Observed/Ended; a
    //   null closure-began, loss-receipt or intervention reading stays null. No new effect is issued on that course.
    //   CompletionObserved is true only when the final provider call answered Completed or Failed (Open: Done or
    //   Failed), however late. DeliveryObserved is the provider's own positive confirmation: an operation's
    //   DeliveryObserved; for establishment, Open answering Done (the page opened) or Navigate's DeliveryObserved;
    //   for an end, Close answering Done. Members, a SessionRef or a call's Failed or Unknown status never stand in.
    // [Constraint] Owns: the whole page lifecycle of the execution's session: creation, use by effects, loss
    //   observation and retirement.
    // [Constraint] Excludes: admit commands, decide issuance or outcomes (Controls_LiveExecution,
    //   Maintains_ExecutionRecord), or keep frames (Collects_BrowserFramesAndResourceSamples). It asks the record for
    //   fresh issuance at the effect boundary, as a storage Adapter asks for a write tail; it never accepts an
    //   authorization from its caller.
    // [Constraint] Protocol: all establishing/ending/Perform operations register through the received
    //   IOutstandingOperations before issuance/provider work. Each provider dispatch asks its exact operation for
    //   admission and passes its operation token; a state-changing dispatch also requires FreshIssued. A stop during
    //   validation/setup/issuance latches closure; read-only polling never asks for issuance. Retain the
    //   establishment's exact binding in PageTable for subsequent read-only work. Finish the exact registration in the
    //   exit path; an unfinished provider/token use or cancellation tail stays governed. Intervene requests stop on the
    //   validated current binding and reports provider observations independently. RetireBrowser closes page and
    //   operation admission, then requests every stop before any wait: each idle page's Unsubscribe/Close and the
    //   provider's Retire under a zero internal request budget (StopRequestBudget: they request and return), then
    //   the scope's process cleanup through IOwnedProcessControl.Retire under the caller's original cut, even when no
    //   page or process was returned and even when that cut has lapsed or the token was withdrawn: B1 makes its
    //   irrevocable cleanup request whatever the cut, which bounds only B1's wait and answer, so there is no fallback
    //   and a returned request is never taken as an observed exit; only then are the provider, operation and page
    //   joins awaited under that same cut.
    //   Provider Done requires every partial Open, page, callback and disposal joined with zero callbacks still
    //   running, so it also covers a page whose own Close did not join. Owed from any owner blocks Retired, even when
    //   page uses/processes are zero. No memory gate is held across those calls.
    // [Constraint] Retired only when all of these are established (root-contained-retirement-decision-20261026.md):
    //   the page and provider activities joined (the provider's Retire Done with no callback running, which covers
    //   every page); outstanding browser operations and page uses joined (operations Retired, zero uses); admission
    //   closed (done first, unconditionally); and B1's Retire answering Retired for the scope under its exact
    //   contract (every resource, late acquisition and cleanup activity of the scope ended and released, its exact
    //   pins observed exited and its OwnedJob observed empty), with a present, empty StillOwned; with the provider's
    //   membership None or Contained. A cleanup request, a returned stop or Job termination request, kill-on-close
    //   intent, the root process returning, or the caller's cut lapsing is never that result. A missing (null or
    //   default), Partial or unknown fact never proves it: the answer stays Owed, or the caller's elapsed-first
    //   Expired/Cancelled.
    // [Constraint] Limits on Retired (owed, routed with the Contained decision): the provider's Done joins only what
    //   that file holds. A PuppeteerSharp message-dispatch flow outside its ledger is not joined: an event queued
    //   before the disconnect may still enter a handler after its Retire counted zero, and such a flow can still wait
    //   in the SDK's transport disposal (ChromeProvider N1 row 6). So Retired does not establish that no SDK flow
    //   still unwinds; B1's kill of the scope bounds them physically. Proving or bounding them is owed to the Pair.
    // [Constraint] Supported launch profile and its coverage limit, stated once: the ChromeProvider's one launch
    //   profile submits every browser launch into B1's own no-breakaway OwnedJob, and Contained is that conditional
    //   guarantee (B1: assignment before execution, no uncontained fallback, one Job per scope, late and unpublished
    //   resources still owned), not an enumerated member list; an observed-empty Job ends the browser it contains
    //   without per-process identities. A broker-created or delegated browser process outside that Job is outside
    //   this proof: a known such case keeps cleanup unestablished until a real owner exists or the profile refuses
    //   it, and is never folded into Retired. No machine scan stands in for it.
    // [Constraint] Bound: this host serves one execution binding. The first well-formed binding any operation brings
    //   (an Intervene or RetireBrowser before any establishment included) latches it in IOutstandingOperations; a
    //   later operation naming another binding is Foreign there and changes nothing.
    // [Constraint] Issuance bindings, each from one snapshot of the received request, never normalized: session lines
    //   consume no ProtectedValue or ExpectedValues, so they bind ValueDigest.Of the empty sequence whatever value the
    //   line authored; EstablishSession binds session id "" and its StartLocation as the exact authored target,
    //   EndSession its session id and the received AuthoredTarget (the line's exact authored target, never a selector
    //   or provider action: Session alone selects the closed session); Perform binds the session id, authored target
    //   and [Value, ExpectedValues...].
    // [Constraint] decision order of every operation: input validation (Refused Invalid, no reading), the session's
    //   standing and registration (Refused with its reason, Busy as OperationOwed), then the closing reading decides
    //   elapsed first: before provider work a lapse is Expired (Perform: Concluded Failed, a standalone wait
    //   WaitExpired), a withdrawal Cancelled, a non-fresh issuance NotStarted, a stop Refused SessionClosed; after it
    //   a lapse is Failed, a settled final call decides, anything else is Unknown/CompletionUnknown.
    internal sealed class PageLifecycle : IBrowserSessions, IBrowserEffects
    {
        private readonly IOwnedProcessControl _processes;
        private readonly IHostObservation _observation;
        private readonly IFrameSubscription _subscription;
        private readonly IChromeProvider _chrome;
        private readonly IEffectAuthorization _effects;
        private readonly IOutstandingOperations _operations;
        private readonly BrowserLaunchTerms _launch;
        private readonly TimeProvider _time;
        private readonly PageTable _pages = new PageTable();
        private readonly BoundaryLosses _losses = new BoundaryLosses();

        // [Constraint] a named internal budget for cleanup requests only: zero, so a call made under it requests its
        //   stop and returns at once; it never extends or replaces the caller's cut, which bounds every join.
        private static readonly TimeSpan StopRequestBudget = TimeSpan.Zero;

        internal PageLifecycle(IOwnedProcessControl processes, IHostObservation observation, IFrameSubscription subscription, IChromeProvider chrome, IEffectAuthorization effects, IOutstandingOperations operations, BrowserLaunchTerms launch, TimeProvider time)
        {
            if (processes == null) throw new ArgumentNullException(nameof(processes));
            if (observation == null) throw new ArgumentNullException(nameof(observation));
            if (subscription == null) throw new ArgumentNullException(nameof(subscription));
            if (chrome == null) throw new ArgumentNullException(nameof(chrome));
            if (effects == null) throw new ArgumentNullException(nameof(effects));
            if (operations == null) throw new ArgumentNullException(nameof(operations));
            if (launch == null) throw new ArgumentNullException(nameof(launch));
            if (time == null) throw new ArgumentNullException(nameof(time));
            _processes = processes;
            _observation = observation;
            _subscription = subscription;
            _chrome = chrome;
            _effects = effects;
            _operations = operations;
            _launch = launch;
            _time = time;
        }

        public SessionAnswer EstablishSession(EstablishSessionRequest request, CancellationToken cancellation)
        {
            var course = new Course(false);
            if (request == null || !Valid(request.Binding) || request.Scope == null || string.IsNullOrEmpty(request.StartLocation) || !Valid(request.Attempt)) return RefusedSession(course, BrowserRefusal.Invalid);
            IOutstandingOperation operation;
            OperationRegistrationStatus registered = _operations.Register(request.Binding, request.Cut, cancellation, out operation);
            if (registered != OperationRegistrationStatus.Registered) return UnregisteredSession(course, registered, request.Cut, cancellation);
            try
            {
                return Establish(request, operation, course, cancellation);
            }
            finally
            {
                operation.Finish(request.Cut, cancellation);
            }
        }

        public SessionEndAnswer EndSession(EndSessionRequest request, CancellationToken cancellation)
        {
            var course = new Course(false);
            if (request == null || request.Session == null || string.IsNullOrEmpty(request.Session.SessionId) || request.AuthoredTarget == null || !Valid(request.Attempt)) return EndAnswer(RefusedSession(course, BrowserRefusal.Invalid));
            ExecutionBinding binding;
            PageAdmission found = _pages.FindBinding(request.Session, out binding);
            if (found != PageAdmission.InUse) return EndAnswer(RefusedSession(course, Refusal(found)));
            IOutstandingOperation operation;
            OperationRegistrationStatus registered = _operations.Register(binding, request.Cut, cancellation, out operation);
            if (registered != OperationRegistrationStatus.Registered) return EndAnswer(UnregisteredSession(course, registered, request.Cut, cancellation));
            try
            {
                return EndAnswer(End(request, operation, course, cancellation));
            }
            finally
            {
                operation.Finish(request.Cut, cancellation);
            }
        }

        // [Constraint] Precondition: a request with its scope and a binding that is not malformed or foreign
        //   (ArgumentException before anything is latched or requested); an unbound host latches it.
        public BrowserRetireAnswer RetireBrowser(RetireBrowserRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (request.Scope == null) throw new ArgumentException("RetireBrowser needs its owned scope", nameof(request));
            BindingStanding standing = _operations.ReadBinding(request.Binding);
            if (standing == BindingStanding.Invalid || standing == BindingStanding.Foreign) throw new ArgumentException("RetireBrowser names a malformed or another execution binding than the owned one", nameof(request));
            MonotonicCut cut = request.Cut;
            var requestOnly = new MonotonicCut(cut.EntryTimestamp, StopRequestBudget);
            MergeProviderLosses();
            ClockReading began = _observation.ReadClock();
            _losses.BeginRetirement(began == null ? null : began.Observed);
            _pages.CloseAdmission();
            _operations.RequestStop(request.Binding);
            ClosePages(requestOnly, cancellation);
            _chrome.Retire(requestOnly, cancellation);
            RetireOwnedResult owned = _processes.Retire(new RetireOwnedRequest(request.Scope, cut), cancellation);
            ProviderCloseOutcome provider = _chrome.Retire(cut, cancellation);
            int outstanding;
            BrowserRetireStatus operations = _operations.Retire(request.Binding, cut, cancellation, out outstanding);
            ClosePages(cut, cancellation);
            MergeProviderLosses();
            ProcessMembership membership = _chrome.ReadMembership();
            int uses = _pages.UsesActing();
            ImmutableArray<ProcessRef> stillOwned = owned == null ? default(ImmutableArray<ProcessRef>) : owned.StillOwned;
            bool providerJoined = provider != null && provider.Status == ProviderStatus.Done && provider.CallbacksStillRunning == 0;
            bool processesRetired = owned != null && owned.Status == RetireOwnedStatus.Retired && !owned.StillOwned.IsDefault && owned.StillOwned.Length == 0;
            if (providerJoined && processesRetired && operations == BrowserRetireStatus.Retired && uses == 0 && membership != ProcessMembership.Partial)
                return new BrowserRetireAnswer(BrowserRetireStatus.Retired, stillOwned, 0, 0);
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            BrowserRetireStatus status = end == CutEnd.Expired ? BrowserRetireStatus.Expired : end == CutEnd.Withdrawn ? BrowserRetireStatus.Cancelled : BrowserRetireStatus.Owed;
            return new BrowserRetireAnswer(status, stillOwned, uses, outstanding);
        }

        // [Constraint] Unavailable for a malformed or foreign binding; Expired/Cancelled elapsed first at entry; each
        //   non-Read answer has a missing (default) loss list and LastSequence equal to the caller's AfterSequence.
        public BrowserBoundaryReading ReadBoundary(ReadBoundaryRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            BindingStanding standing = _operations.ReadBinding(request.Binding);
            if (standing == BindingStanding.Invalid || standing == BindingStanding.Foreign) return new BrowserBoundaryReading(BoundaryReadingStatus.Unavailable, default(ImmutableArray<BrowserLoss>), request.AfterSequence);
            CutEnd end = request.Cut.End(_time.GetElapsedTime(request.Cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return new BrowserBoundaryReading(BoundaryReadingStatus.Expired, default(ImmutableArray<BrowserLoss>), request.AfterSequence);
            if (end == CutEnd.Withdrawn) return new BrowserBoundaryReading(BoundaryReadingStatus.Cancelled, default(ImmutableArray<BrowserLoss>), request.AfterSequence);
            MergeProviderLosses();
            MergeMemberExits(request.Cut, cancellation);
            return _losses.Read(request.AfterSequence);
        }

        public EffectFacts Perform(PerformRequest request, CancellationToken cancellation)
        {
            if (!Valid(request)) return RefusedEffect(new Course(false), BrowserRefusal.Invalid);
            bool stateChanging = StateChanging(request.Intent);
            var course = new Course(request.Intent == CommandIntent.WaitCondition);
            ExecutionBinding binding;
            PageAdmission found = _pages.FindBinding(request.Session, out binding);
            if (found != PageAdmission.InUse) return RefusedEffect(course, Refusal(found));
            IOutstandingOperation operation;
            OperationRegistrationStatus registered = _operations.Register(binding, request.Cut, cancellation, out operation);
            if (registered != OperationRegistrationStatus.Registered) return UnregisteredEffect(course, registered, request.Cut, cancellation);
            try
            {
                IProviderPage page;
                PageAdmission use = _pages.TryBeginUse(request.Session, out page);
                if (use != PageAdmission.InUse) return RefusedEffect(course, Refusal(use));
                try
                {
                    page.BeginOperationSpan();
                    return stateChanging ? Act(request, operation, page, course, cancellation) : Observe(request, operation, page, course, cancellation);
                }
                finally
                {
                    _pages.EndUse(request.Session);
                }
            }
            finally
            {
                operation.Finish(request.Cut, cancellation);
            }
        }

        // [Constraint] Observed: the stop closed admission before any provider dispatch of the current registration;
        //   Unknown: one may already be acting; Failed: a malformed or foreign binding, nothing changed. Observed is
        //   the reading taken after the stop request.
        public BrowserInterveneAnswer Intervene(BrowserInterveneRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            OperationStopRequest stop = _operations.RequestStop(request.Binding);
            ClockReading reading = _observation.ReadClock();
            ObservationTime observed = reading == null ? null : reading.Observed;
            if (stop == OperationStopRequest.NothingRegistered) return new BrowserInterveneAnswer(BrowserInterveneStatus.NothingOutstanding, observed);
            if (stop == OperationStopRequest.ClosedBeforeAdmission) return new BrowserInterveneAnswer(BrowserInterveneStatus.Observed, observed);
            if (stop == OperationStopRequest.MayHaveStarted) return new BrowserInterveneAnswer(BrowserInterveneStatus.Unknown, observed);
            return new BrowserInterveneAnswer(BrowserInterveneStatus.Failed, observed);
        }

        private SessionAnswer Establish(EstablishSessionRequest request, IOutstandingOperation operation, Course course, CancellationToken cancellation)
        {
            MonotonicCut cut = request.Cut;
            EstablishAdmission open = _pages.CanEstablish();
            if (open != EstablishAdmission.Allowed) return RefusedSession(course, Refusal(open));
            var actual = new OperationBinding(CommandIntent.EstablishSession, "", request.StartLocation, ValueDigest.Of(ImmutableArray<string>.Empty));
            if (!Issued(request.Attempt, actual, cut, course, cancellation) || !Admitted(operation, course)) return DecideSession(course, cut, cancellation);
            SessionRef session;
            open = _pages.TryBeginEstablishment(request.Binding, out session);
            if (open != EstablishAdmission.Allowed) return RefusedSession(course, Refusal(open));
            course.Session = session;
            try
            {
                if (!Started(course)) return DecideSession(course, cut, cancellation);
                IProviderPage page;
                ImmutableArray<ProcessRef> members;
                string providerCode;
                ProviderStatus opened = _chrome.Open(_launch, request.Scope, cut, operation.Token, out page, out members, out providerCode);
                course.Members = members;
                course.ProviderCode = providerCode;
                bool usable = opened == ProviderStatus.Done && page != null;
                course.Settled(usable || opened == ProviderStatus.Failed, false, opened == ProviderStatus.Failed);
                course.DeliveryObserved = usable;
                _pages.RecordOpened(session, usable ? page : null, members);
                if (opened == ProviderStatus.Closed) course.EndedByLoss = MergeDisconnect();
                if (!usable) return ConcludedSession(course, cut, cancellation);
                FrameSubscriptionReading frames = _subscription.Read(request.Binding.ExecutionId);
                if (frames != null && frames.Status == FrameSubscriptionStatus.Active && frames.Bounds != null)
                {
                    course.Capture = CaptureAttachment.Degraded;
                    if (!Admitted(operation, course)) return ConcludedSession(course, cut, cancellation);
                    ScreencastOutcome subscribed = page.Subscribe(frames.Bounds, session, cut, operation.Token);
                    if (subscribed != null && subscribed.Status == ProviderStatus.Done) course.Capture = CaptureAttachment.Attached;
                }
                if (!Admitted(operation, course)) return ConcludedSession(course, cut, cancellation);
                ProviderOperationOutcome navigated = page.Execute(CommandIntent.Navigate, request.StartLocation, null, cut, operation.Token);
                if (navigated != null)
                {
                    course.ProviderCode = navigated.ProviderCode;
                    if (navigated.DeliveryObserved) course.DeliveryObserved = true;
                }
                Settle(course, session, navigated);
                return ConcludedSession(course, cut, cancellation);
            }
            finally
            {
                _pages.EndEstablishment(session);
            }
        }

        private SessionAnswer End(EndSessionRequest request, IOutstandingOperation operation, Course course, CancellationToken cancellation)
        {
            MonotonicCut cut = request.Cut;
            SessionRef session = request.Session;
            var actual = new OperationBinding(CommandIntent.EndSession, session.SessionId, request.AuthoredTarget, ValueDigest.Of(ImmutableArray<string>.Empty));
            if (!Issued(request.Attempt, actual, cut, course, cancellation) || !Admitted(operation, course) || !Started(course)) return DecideSession(course, cut, cancellation);
            IProviderPage page;
            PageAdmission ending = _pages.TryBeginEnd(session, out page);
            if (ending != PageAdmission.InUse) return RefusedSession(course, Refusal(ending));
            bool joined = false;
            try
            {
                MergeProviderLosses();
                _losses.BeginSessionClosure(session, course.Started);
                page.Unsubscribe(cut, operation.Token);
                if (!Admitted(operation, course)) return ConcludedSession(course, cut, cancellation);
                ProviderCloseOutcome closed = page.Close(cut, operation.Token);
                ProviderStatus status = closed == null ? ProviderStatus.Unknown : closed.Status;
                joined = status == ProviderStatus.Done && closed.CallbacksStillRunning == 0;
                course.Settled(status == ProviderStatus.Done || status == ProviderStatus.Failed, status == ProviderStatus.Done, status == ProviderStatus.Failed);
                course.DeliveryObserved = status == ProviderStatus.Done;
                if (status == ProviderStatus.Closed) course.EndedByLoss = MergeDisconnect();
                return ConcludedSession(course, cut, cancellation);
            }
            finally
            {
                _pages.EndEnd(session, joined);
            }
        }

        private EffectFacts Act(PerformRequest request, IOutstandingOperation operation, IProviderPage page, Course course, CancellationToken cancellation)
        {
            MonotonicCut cut = request.Cut;
            var actual = new OperationBinding(request.Intent, request.Session.SessionId, request.AuthoredTarget, ValueDigest.Of(Values(request)));
            if (!Issued(request.Attempt, actual, cut, course, cancellation) || !Admitted(operation, course) || !Started(course)) return DecideEffect(course, cut, cancellation);
            ProviderOperationOutcome outcome = page.Execute(request.Intent, request.AuthoredTarget, request.Value, cut, operation.Token);
            if (outcome != null)
            {
                course.ProviderCode = outcome.ProviderCode;
                course.DeliveryObserved = outcome.DeliveryObserved;
                course.Collect(outcome.Diagnostics, outcome.Collection);
            }
            Settle(course, request.Session, outcome);
            return ConcludedEffect(course, cut, cancellation);
        }

        // [Constraint] polls until satisfaction within the cut, a settled provider failure, a loss, a stop or the
        //   cut's lapse; each poll's own reading is its PollRecord time and, when it concludes, the closing reading. A
        //   CompletionUnknown poll is an unsatisfied observation and polling continues; a missing poll reading leaves
        //   the conclusion unestablished.
        private EffectFacts Observe(PerformRequest request, IOutstandingOperation operation, IProviderPage page, Course course, CancellationToken cancellation)
        {
            MonotonicCut cut = request.Cut;
            while (true)
            {
                if (!Admitted(operation, course) || course.Started == null && !Started(course)) return DecideEffect(course, cut, cancellation);
                ProviderObservation observed = page.Observe(request.ReadSelection, request.AuthoredTarget, cut, operation.Token);
                ClockReading reading = _observation.ReadClock();
                ProviderOperationStatus status = observed == null ? ProviderOperationStatus.CompletionUnknown : observed.Status;
                bool satisfied = false;
                if (observed != null)
                {
                    ImmutableArray<string> expected = ObservedComparison.Expected(request.ReadSelection, request.ExpectedValues);
                    ImmutableArray<CommandDetail> details = ObservedComparison.Compare(observed.Details, expected);
                    satisfied = status == ProviderOperationStatus.Completed && ObservedComparison.Satisfied(details, expected);
                    course.ProviderCode = observed.ProviderCode;
                    course.Details = details;
                    course.Collect(observed.Diagnostics, observed.Collection);
                }
                course.Settled(status == ProviderOperationStatus.Completed || status == ProviderOperationStatus.Failed, satisfied, status == ProviderOperationStatus.Failed);
                bool lost = status == ProviderOperationStatus.ConnectionLost || status == ProviderOperationStatus.PageClosed;
                if (lost)
                {
                    Settle(course, request.Session, status);
                    MergeMemberExits(cut, cancellation);
                }
                if (reading == null)
                {
                    course.ReadingFailed = true;
                    return DecideEffect(course, cut, cancellation);
                }
                course.AddPoll(satisfied, reading.Observed);
                if (lost) return DecideEffectAt(course, cut, cancellation, reading);
                if (satisfied || status == ProviderOperationStatus.Failed || cut.Lapsed(_time.GetElapsedTime(cut.EntryTimestamp, reading.Timestamp))) return DecideEffectAt(course, cut, cancellation, reading);
                operation.AwaitNextPoll(request.PollInterval);
            }
        }

        // [Constraint] asks the record once; only FreshIssued continues. Any other answer keeps its exact status; a
        //   missing answer leaves issuance unknown (CompletionUnknown), never a fresh permission.
        private bool Issued(EffectAttempt attempt, OperationBinding actual, MonotonicCut cut, Course course, CancellationToken cancellation)
        {
            IssueResult issued = _effects.AuthorizeEffect(new IssueRequest(attempt.Grant, attempt.Command, attempt.AttemptId, attempt.Reason, attempt.Justification, actual, cut), cancellation);
            if (issued == null)
            {
                course.IssuanceUnknown = true;
                return false;
            }
            course.Issuance = issued.Status;
            course.Issued = issued.Issuance;
            if (issued.Status == IssueStatus.FreshIssued) return true;
            course.NotStarted = true;
            return false;
        }

        private static bool Admitted(IOutstandingOperation operation, Course course)
        {
            ProviderUseAdmission admission = operation.TryAdmitProviderUse();
            if (admission == ProviderUseAdmission.Admitted)
            {
                course.ProviderWork = true;
                return true;
            }
            course.Stopped = admission == ProviderUseAdmission.Closed || admission == ProviderUseAdmission.Foreign;
            return false;
        }

        private bool Started(Course course)
        {
            ClockReading start = _observation.ReadClock();
            if (start == null)
            {
                course.ReadingFailed = true;
                return false;
            }
            course.Started = start.Observed;
            return true;
        }

        private void Settle(Course course, SessionRef session, ProviderOperationOutcome outcome)
        {
            ProviderOperationStatus status = outcome == null ? ProviderOperationStatus.CompletionUnknown : outcome.Status;
            course.Settled(status == ProviderOperationStatus.Completed || status == ProviderOperationStatus.Failed, status == ProviderOperationStatus.Completed, status == ProviderOperationStatus.Failed);
            Settle(course, session, status);
        }

        // [Constraint] a loss answered by the call itself is merged now, before the answer, and named: the provider's
        //   disconnect, else this answer recorded as that disconnect; the page's reported closure, else this answer.
        private void Settle(Course course, SessionRef session, ProviderOperationStatus status)
        {
            if (status == ProviderOperationStatus.ConnectionLost) course.EndedByLoss = MergeDisconnect();
            else if (status == ProviderOperationStatus.PageClosed)
            {
                MergeProviderLosses();
                long closed = _losses.PageClosedSequence(session);
                if (closed == 0)
                {
                    ClockReading received = _observation.ReadClock();
                    closed = _losses.RecordPageClosed(session, received == null ? null : received.Observed);
                }
                course.EndedByLoss = closed;
            }
        }

        private long MergeDisconnect()
        {
            MergeProviderLosses();
            long sequence = _losses.DisconnectSequence();
            if (sequence != 0) return sequence;
            ClockReading received = _observation.ReadClock();
            return _losses.RecordDisconnect(_pages.ConnectionSession(), received == null ? null : received.Observed);
        }

        // [Constraint] non-blocking provider readings only: the disconnect is attributed to the session its one
        //   connection serves now, each page's closure to that page's session.
        private void MergeProviderLosses()
        {
            ProviderDisconnect disconnect = _chrome.ReadDisconnect();
            if (disconnect != null && disconnect.Disconnected)
            {
                SessionRef concerned = _pages.ConnectionSession();
                if (concerned != null) _losses.RecordDisconnect(concerned, disconnect.Received);
            }
            SessionRef session;
            IProviderPage page;
            for (int at = 0; _pages.TryPageAt(at, out session, out page); at++)
            {
                ProviderPageClosure closure = page.ReadPageClosed();
                if (closure != null && closure.Closed) _losses.RecordPageClosed(session, closure.Received);
            }
        }

        // [Constraint] an operation whose final call did not settle merges every loss it can observe before answering.
        private void MergeLosses(MonotonicCut cut, CancellationToken cancellation)
        {
            MergeProviderLosses();
            MergeMemberExits(cut, cancellation);
        }

        // [Constraint] one bounded observation of every exact member not yet known exited, under the caller's cut.
        private void MergeMemberExits(MonotonicCut cut, CancellationToken cancellation)
        {
            ImmutableArray<ProcessRef> members = _pages.Members();
            var pending = new List<ProcessRef>();
            foreach (ProcessRef member in members)
            {
                if (!_losses.ExitRecorded(member)) pending.Add(member);
            }
            if (pending.Count == 0) return;
            ObserveProcessesResult observed = _observation.ObserveProcesses(new ObserveProcessesRequest(ImmutableArray.Create(pending.ToArray()), cut), cancellation);
            if (observed == null || observed.Status != ReadingStatus.Found || observed.Standings.IsDefault) return;
            foreach (ProcessStanding standing in observed.Standings)
            {
                if (standing == null || standing.State != ProcessState.Exited) continue;
                SessionRef session = _pages.SessionOf(standing.Process);
                if (session != null) _losses.RecordExit(session, standing);
            }
        }

        // [Constraint] cleanup, not an authored effect: one pass requests every unjoined page with no use acting
        //   (Unsubscribe, then Close), each once, a page that does not join never keeping a later page from its
        //   request; a page still in use is reached by its operation's stop and the provider's Retire, and closed by a
        //   later pass.
        private void ClosePages(MonotonicCut cut, CancellationToken cancellation)
        {
            int pass = _pages.BeginClosePass();
            SessionRef session;
            IProviderPage page;
            while (_pages.TryTakePageToClose(pass, out session, out page))
            {
                bool joined = false;
                try
                {
                    page.Unsubscribe(cut, cancellation);
                    ProviderCloseOutcome closed = page.Close(cut, cancellation);
                    joined = closed != null && closed.Status == ProviderStatus.Done && closed.CallbacksStillRunning == 0;
                }
                finally
                {
                    _pages.PageCloseReturned(session, joined);
                }
            }
        }

        private SessionAnswer ConcludedSession(Course course, MonotonicCut cut, CancellationToken cancellation)
        {
            if (!course.FinalSettled) MergeLosses(cut, cancellation);
            return DecideSession(course, cut, cancellation);
        }

        private EffectFacts ConcludedEffect(Course course, MonotonicCut cut, CancellationToken cancellation)
        {
            if (!course.FinalSettled) MergeLosses(cut, cancellation);
            return DecideEffect(course, cut, cancellation);
        }

        private SessionAnswer DecideSession(Course course, MonotonicCut cut, CancellationToken cancellation)
        {
            if (course.ReadingFailed || course.IssuanceUnknown) return Session(course, SessionStatus.Unknown, null);
            ClockReading closing = _observation.ReadClock();
            if (closing == null) return Session(course, SessionStatus.Unknown, null);
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp, closing.Timestamp), cancellation.IsCancellationRequested);
            if (!course.ProviderWork)
            {
                if (end == CutEnd.Expired) return Session(course, SessionStatus.Expired, closing.Observed);
                if (end == CutEnd.Withdrawn) return Session(course, SessionStatus.Cancelled, closing.Observed);
                if (course.NotStarted) return Session(course, SessionStatus.NotStarted, closing.Observed);
                if (course.Stopped) return RefusedSession(course, BrowserRefusal.SessionClosed);
                return Session(course, SessionStatus.Unknown, closing.Observed);
            }
            if (end == CutEnd.Expired) return Session(course, SessionStatus.Failed, closing.Observed);
            if (course.FinalSucceeded) return Session(course, SessionStatus.Established, closing.Observed);
            if (course.FinalFailed) return Session(course, SessionStatus.Failed, closing.Observed);
            return Session(course, SessionStatus.Unknown, closing.Observed);
        }

        private EffectFacts DecideEffect(Course course, MonotonicCut cut, CancellationToken cancellation)
        {
            if (course.ReadingFailed || course.IssuanceUnknown) return Effect(course, EffectStatus.CompletionUnknown, null);
            ClockReading closing = _observation.ReadClock();
            if (closing == null) return Effect(course, EffectStatus.CompletionUnknown, null);
            return DecideEffectAt(course, cut, cancellation, closing);
        }

        private EffectFacts DecideEffectAt(Course course, MonotonicCut cut, CancellationToken cancellation, ClockReading closing)
        {
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp, closing.Timestamp), cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return Effect(course, EffectStatus.Concluded, closing.Observed, course.Wait ? ObjectiveResultKind.WaitExpired : ObjectiveResultKind.Failed);
            if (!course.ProviderWork)
            {
                if (end == CutEnd.Withdrawn) return Effect(course, EffectStatus.Cancelled, closing.Observed);
                if (course.NotStarted) return Effect(course, EffectStatus.NotStarted, closing.Observed);
                if (course.Stopped) return RefusedEffect(course, BrowserRefusal.SessionClosed);
                return Effect(course, EffectStatus.CompletionUnknown, closing.Observed);
            }
            if (course.FinalSucceeded) return Effect(course, EffectStatus.Concluded, closing.Observed, ObjectiveResultKind.Succeeded);
            if (course.FinalFailed) return Effect(course, EffectStatus.Concluded, closing.Observed, ObjectiveResultKind.Failed);
            return Effect(course, EffectStatus.CompletionUnknown, closing.Observed);
        }

        private SessionAnswer UnregisteredSession(Course course, OperationRegistrationStatus registered, MonotonicCut cut, CancellationToken cancellation)
        {
            if (registered == OperationRegistrationStatus.Expired || registered == OperationRegistrationStatus.Cancelled) return DecideSession(course, cut, cancellation);
            if (registered == OperationRegistrationStatus.Unavailable) return Session(course, SessionStatus.Unknown, null);
            return RefusedSession(course, Refusal(registered));
        }

        private EffectFacts UnregisteredEffect(Course course, OperationRegistrationStatus registered, MonotonicCut cut, CancellationToken cancellation)
        {
            if (registered == OperationRegistrationStatus.Expired || registered == OperationRegistrationStatus.Cancelled) return DecideEffect(course, cut, cancellation);
            if (registered == OperationRegistrationStatus.Unavailable) return Effect(course, EffectStatus.CompletionUnknown, null);
            return RefusedEffect(course, Refusal(registered));
        }

        private static BrowserRefusal Refusal(OperationRegistrationStatus registered)
        {
            if (registered == OperationRegistrationStatus.Busy) return BrowserRefusal.OperationOwed;
            if (registered == OperationRegistrationStatus.Closed) return BrowserRefusal.SessionClosed;
            if (registered == OperationRegistrationStatus.Foreign) return BrowserRefusal.Foreign;
            return BrowserRefusal.Invalid;
        }

        private static BrowserRefusal Refusal(PageAdmission admission)
        {
            return admission == PageAdmission.Foreign ? BrowserRefusal.Foreign : BrowserRefusal.SessionClosed;
        }

        private static BrowserRefusal Refusal(EstablishAdmission admission)
        {
            return admission == EstablishAdmission.ActiveSessionExists ? BrowserRefusal.ActiveSessionExists : BrowserRefusal.SessionClosed;
        }

        private static SessionAnswer RefusedSession(Course course, BrowserRefusal refusal)
        {
            return new SessionAnswer(SessionStatus.Refused, course.Session, course.Members, course.Capture, null, null, false, false, null, refusal, course.Issuance, course.Issued, 0);
        }

        private static EffectFacts RefusedEffect(Course course, BrowserRefusal refusal)
        {
            return new EffectFacts(EffectStatus.Refused, null, false, false, null, ImmutableArray<CommandDetail>.Empty, ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.NotCollected, ImmutableArray<PollRecord>.Empty, null, null, refusal, course.Issuance, course.Issued, 0);
        }

        private static SessionAnswer Session(Course course, SessionStatus status, ObservationTime observed)
        {
            return new SessionAnswer(status, course.Session, course.Members, course.Capture, course.ProviderCode, course.Started, course.DeliveryObserved, course.CompletionObserved, observed, BrowserRefusal.None, course.Issuance, course.Issued, course.EndedByLoss);
        }

        // [Constraint] an end answer carries the session answer's own facts, Established read as Ended; an end has
        //   no provider code (Close returns none) and no members.
        private static SessionEndAnswer EndAnswer(SessionAnswer answer)
        {
            SessionEndStatus status;
            switch (answer.Status)
            {
                case SessionStatus.Established: status = SessionEndStatus.Ended; break;
                case SessionStatus.Failed: status = SessionEndStatus.Failed; break;
                case SessionStatus.Refused: status = SessionEndStatus.Refused; break;
                case SessionStatus.Expired: status = SessionEndStatus.Expired; break;
                case SessionStatus.Cancelled: status = SessionEndStatus.Cancelled; break;
                case SessionStatus.NotStarted: status = SessionEndStatus.NotStarted; break;
                default: status = SessionEndStatus.Unknown; break;
            }
            return new SessionEndAnswer(status, null, answer.Started, answer.DeliveryObserved, answer.CompletionObserved, answer.Observed, answer.Refusal, answer.Issuance, answer.Issued, answer.EndedByLoss);
        }

        private static EffectFacts Effect(Course course, EffectStatus status, ObservationTime ended)
        {
            return new EffectFacts(status, null, course.DeliveryObserved, course.CompletionObserved, course.ProviderCode, course.Details, course.Diagnostics(), course.Collection(), course.Polls(), course.Started, ended, BrowserRefusal.None, course.Issuance, course.Issued, course.EndedByLoss);
        }

        private static EffectFacts Effect(Course course, EffectStatus status, ObservationTime ended, ObjectiveResultKind conclusion)
        {
            return new EffectFacts(status, conclusion, course.DeliveryObserved, course.CompletionObserved, course.ProviderCode, course.Details, course.Diagnostics(), course.Collection(), course.Polls(), course.Started, ended, BrowserRefusal.None, course.Issuance, course.Issued, course.EndedByLoss);
        }

        private static bool StateChanging(CommandIntent intent)
        {
            return intent == CommandIntent.Navigate || intent == CommandIntent.ConfigureViewport || intent == CommandIntent.ActivateTarget || intent == CommandIntent.EnterText || intent == CommandIntent.SelectOption;
        }

        // [Constraint] Perform's bounded inputs, checked once: an exact session, a supported provider intent, present
        //   ExpectedValues, an Attempt exactly when state-changing, and a positive PollInterval for a read-only one.
        private static bool Valid(PerformRequest request)
        {
            if (request == null || request.Session == null || string.IsNullOrEmpty(request.Session.SessionId) || request.ExpectedValues.IsDefault || !ValidRead(request)) return false;
            if (StateChanging(request.Intent)) return Valid(request.Attempt);
            bool readOnly = request.Intent == CommandIntent.VerifyProperty || request.Intent == CommandIntent.VerifyCollection || request.Intent == CommandIntent.WaitCondition;
            return readOnly && request.Attempt == null && request.PollInterval > TimeSpan.Zero;
        }

        private static bool ValidRead(PerformRequest request)
        {
            BrowserReadSelection read = request.ReadSelection;
            if (read == null || read.Columns.IsDefault) return false;
            if (read.Kind == BrowserReadKind.TableRow)
            {
                if (request.Intent != CommandIntent.VerifyCollection || string.IsNullOrEmpty(read.KeyColumn)
                    || read.RowKey == null || read.Columns.Length == 0 || read.Columns.Length != request.ExpectedValues.Length) return false;
                for (int at = 0; at < read.Columns.Length; at++)
                {
                    if (string.IsNullOrEmpty(read.Columns[at])) return false;
                    for (int prior = 0; prior < at; prior++)
                        if (string.Equals(read.Columns[prior], read.Columns[at])) return false;
                }
            }
            else
            {
                if (read.KeyColumn != null || read.RowKey != null || read.Columns.Length != 0) return false;
                if (request.Intent == CommandIntent.VerifyProperty)
                {
                    if (read.Kind != BrowserReadKind.TextContent && read.Kind != BrowserReadKind.ControlValue
                        || request.ExpectedValues.Length != 1) return false;
                }
                else if (request.Intent == CommandIntent.WaitCondition)
                {
                    if (!(read.Kind == BrowserReadKind.Visibility && request.ExpectedValues.Length == 0
                        || read.Kind == BrowserReadKind.TextContent && request.ExpectedValues.Length == 1)) return false;
                }
                else if (read.Kind != BrowserReadKind.None || request.Intent == CommandIntent.VerifyCollection) return false;
            }
            if (request.Intent != CommandIntent.ConfigureViewport && string.IsNullOrEmpty(request.AuthoredTarget)) return false;
            if (read.Kind != BrowserReadKind.None)
                for (int at = 0; at < request.ExpectedValues.Length; at++) if (request.ExpectedValues[at] == null) return false;
            return true;
        }

        private static bool Valid(EffectAttempt attempt)
        {
            return attempt != null && attempt.Grant != null && attempt.Command != null && !string.IsNullOrEmpty(attempt.AttemptId);
        }

        private static bool Valid(ExecutionBinding binding)
        {
            return binding != null && binding.Root != null && !string.IsNullOrEmpty(binding.Root.Identity) && !string.IsNullOrEmpty(binding.ExecutionId);
        }

        // [Constraint] the ValueDigest order the record compares: Value, then ExpectedValues.
        private static ImmutableArray<string> Values(PerformRequest request)
        {
            var values = new string[request.ExpectedValues.Length + 1];
            values[0] = request.Value;
            for (int at = 0; at < request.ExpectedValues.Length; at++) values[at + 1] = request.ExpectedValues[at];
            return ImmutableArray.Create(values);
        }

        // [Constraint] one operation's facts as its calls return them; nothing here decides the status. The latest
        //   provider call is the final one: its settlement replaces an earlier call's.
        private sealed class Course
        {
            private readonly List<DiagnosticEntry> _diagnostics = new List<DiagnosticEntry>();
            private readonly List<PollRecord> _polls = new List<PollRecord>();
            private int _spans;
            private int _observedSpans;
            private int _attachedSpans;

            internal Course(bool wait)
            {
                Wait = wait;
                Members = ImmutableArray<ProcessRef>.Empty;
                Capture = CaptureAttachment.NotConfigured;
                Details = ImmutableArray<CommandDetail>.Empty;
            }

            internal bool Wait { get; }
            internal bool ProviderWork { get; set; }
            internal bool Stopped { get; set; }
            internal bool NotStarted { get; set; }
            internal bool IssuanceUnknown { get; set; }
            internal bool ReadingFailed { get; set; }
            internal IssueStatus? Issuance { get; set; }
            internal EffectIssuance Issued { get; set; }
            internal ObservationTime Started { get; set; }
            internal string ProviderCode { get; set; }
            internal bool DeliveryObserved { get; set; }
            internal bool CompletionObserved { get; private set; }
            internal bool FinalSucceeded { get; private set; }
            internal bool FinalFailed { get; private set; }
            internal bool FinalSettled { get { return FinalSucceeded || FinalFailed; } }
            internal long EndedByLoss { get; set; }
            internal SessionRef Session { get; set; }
            internal ImmutableArray<ProcessRef> Members { get; set; }
            internal CaptureAttachment Capture { get; set; }
            internal ImmutableArray<CommandDetail> Details { get; set; }

            // [Constraint] completed: the call returned its own settled answer; succeeded/failed: that answer
            //   concludes the operation (an Open that opened does not conclude an establishment, its Navigate does).
            internal void Settled(bool completed, bool succeeded, bool failed)
            {
                CompletionObserved = completed;
                FinalSucceeded = succeeded;
                FinalFailed = failed;
            }

            internal void Collect(ImmutableArray<DiagnosticEntry> diagnostics, DiagnosticsCollection collection)
            {
                if (!diagnostics.IsDefault)
                {
                    foreach (DiagnosticEntry entry in diagnostics) _diagnostics.Add(entry);
                }
                _spans++;
                if (collection == DiagnosticsCollection.Observed) _observedSpans++;
                if (collection == DiagnosticsCollection.Observed || collection == DiagnosticsCollection.Interrupted) _attachedSpans++;
            }

            internal void AddPoll(bool satisfied, ObservationTime observed)
            {
                _polls.Add(new PollRecord(_polls.Count, satisfied, observed));
            }

            internal ImmutableArray<PollRecord> Polls()
            {
                return ImmutableArray.Create(_polls.ToArray());
            }

            internal ImmutableArray<DiagnosticEntry> Diagnostics()
            {
                return ImmutableArray.Create(_diagnostics.ToArray());
            }

            // [Constraint] Observed only when every call's span was Observed; NotCollected when none was attached
            //   (or no call was made); Interrupted otherwise.
            internal DiagnosticsCollection Collection()
            {
                if (_spans == 0 || _attachedSpans == 0) return DiagnosticsCollection.NotCollected;
                return _observedSpans == _spans ? DiagnosticsCollection.Observed : DiagnosticsCollection.Interrupted;
            }
        }
    }
}
