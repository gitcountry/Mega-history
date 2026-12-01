//◆ Scope: Own session creation, exact effect issuance, provider observations and physical retirement.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_DeploymentFiles;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal sealed partial class PageLifecycle : IBrowserSessions, IBrowserEffects
    {
        private readonly IHostObservation _observation;
        private readonly IFrameSubscription _subscription;
        private readonly IChromeProvider _chrome;
        private readonly ITextPatternMatch _patterns;
        private readonly IEffectAuthorization _effects;
        private readonly IOutstandingOperations _operations;
        private readonly IBrowserCleanup _cleanup;
        private readonly BrowserLaunchTerms _launch;
        private readonly TimeProvider _time;
        private readonly PageTable _pages;
        private readonly BoundaryLosses _losses;
        private readonly ResponsePolicy _responsePolicy;
        private readonly IResponseProfiles _responseProfiles;

        internal PageLifecycle(IHostObservation observation, IFrameSubscription subscription, IChromeProvider chrome, ITextPatternMatch patterns, IEffectAuthorization effects, IOutstandingOperations operations, IBrowserCleanup cleanup, PageTable pages, BoundaryLosses losses, BrowserLaunchTerms launch, TimeProvider time, ResponsePolicy responsePolicy = null, IResponseProfiles responseProfiles = null)
        {
            if (observation == null) throw new ArgumentNullException(nameof(observation));
            if (subscription == null) throw new ArgumentNullException(nameof(subscription));
            if (chrome == null) throw new ArgumentNullException(nameof(chrome));
            if (patterns == null) throw new ArgumentNullException(nameof(patterns));
            if (effects == null) throw new ArgumentNullException(nameof(effects));
            if (operations == null) throw new ArgumentNullException(nameof(operations));
            if (launch == null) throw new ArgumentNullException(nameof(launch));
            if (time == null) throw new ArgumentNullException(nameof(time));
            _observation = observation;
            _subscription = subscription;
            _chrome = chrome;
            _patterns = patterns;
            _effects = effects;
            _operations = operations;
            _cleanup = cleanup;
            _pages = pages;
            _losses = losses;
            _launch = launch;
            _time = time;
            _responsePolicy = responsePolicy;
            _responseProfiles = responseProfiles;
        }

        public SessionAnswer EstablishSession(EstablishSessionRequest request, CancellationToken cancellation)
        {
            var course = new Course(false, false);
            if (request == null || !Valid(request.Binding) || request.Scope == null || string.IsNullOrEmpty(request.StartLocation) || !Valid(request.Attempt)) return RefusedSession(course, BrowserRefusal.Invalid);
            if (!_cleanup.Admit(request.Binding, request.Scope)) return RefusedSession(course, BrowserRefusal.SessionClosed);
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
            var course = new Course(false, false);
            if (request == null || request.Session == null || string.IsNullOrEmpty(request.Session.SessionId) || request.AuthoredTarget == null || !Valid(request.Attempt)) return EndAnswer(RefusedSession(course, BrowserRefusal.Invalid));
            ExecutionBinding binding;
            PageAdmission found = _pages.FindBinding(request.Session, out binding);
            if (found != PageAdmission.InUse) return EndAnswer(RefusedSession(course, Refusal(found)));
            IOutstandingOperation operation;
            OperationRegistrationStatus registered = _operations.Register(binding, request.Cut, cancellation, out operation);
            if (registered != OperationRegistrationStatus.Registered) return EndAnswer(UnregisteredSession(course, registered, request.Cut, cancellation));
            try
            {
                return EndAnswer(End(binding, request, operation, course, cancellation));
            }
            finally
            {
                operation.Finish(request.Cut, cancellation);
            }
        }
        public BrowserRetireAnswer RetireBrowser(RetireBrowserRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (request.Scope == null) throw new ArgumentException("RetireBrowser needs its owned scope", nameof(request));
            BindingStanding standing = _operations.ReadBinding(request.Binding);
            if (standing == BindingStanding.Invalid || standing == BindingStanding.Foreign) throw new ArgumentException("RetireBrowser names a malformed or another execution binding than the owned one", nameof(request));
            long ticket = _cleanup.Request(request.Binding, request.Scope);
            try { MergeProviderLosses(); }
            catch (Exception) { }
            BrowserRetireAnswer answer = _cleanup.Await(ticket, request.Cut, cancellation, request.ReleaseEligibilityEndsWait);
            try { MergeProviderLosses(); }
            catch (Exception) { }
            return answer;
        }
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

        //◆ Invariant:    Guard the exact binding and cut before forwarding the provider’s retained session diagnostics.
        //◆               The diagnostic cursor is independent of boundary loss.
        public SessionDiagnosticsReading ReadSessionDiagnostics(ReadSessionDiagnosticsRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            BindingStanding standing = _operations.ReadBinding(request.Binding);
            if (standing == BindingStanding.Invalid || standing == BindingStanding.Foreign) return Unread(SessionDiagnosticsReadingStatus.Unavailable, request.AfterSequence);
            CutEnd end = request.Cut.End(_time.GetElapsedTime(request.Cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return Unread(SessionDiagnosticsReadingStatus.Expired, request.AfterSequence);
            if (end == CutEnd.Withdrawn) return Unread(SessionDiagnosticsReadingStatus.Cancelled, request.AfterSequence);
            return _chrome.ReadSessionDiagnostics(request.AfterSequence);
        }

        //◆ BoundInference:
        //◆   From:       Unread diagnostics
        //◆   Warrants:   The cursor stays unchanged and events are unestablished. A returned empty array cannot
        //◆               establish observation or coverage.
        private static SessionDiagnosticsReading Unread(SessionDiagnosticsReadingStatus status, long afterSequence)
        {
            return new SessionDiagnosticsReading(status, default(ImmutableArray<SessionDiagnosticEvent>), afterSequence,
                DiagnosticsCollection.NotApplicable, 0, 0, 0, false, 0, false);
        }

        public VerificationImageAnswer CaptureVerificationImage(SessionRef session, MonotonicCut cut,
            CancellationToken cancellation)
        {
            var unavailable = new VerificationImageAnswer(VerificationImageStanding.Unavailable);
            if (session == null || _pages.FindBinding(session, out ExecutionBinding binding) != PageAdmission.InUse)
                return unavailable;
            OperationRegistrationStatus registered = _operations.Register(binding, cut, cancellation,
                out IOutstandingOperation operation);
            if (registered != OperationRegistrationStatus.Registered) return unavailable;
            try
            {
                if (_pages.TryBeginUse(session, out IProviderPage page) != PageAdmission.InUse) return unavailable;
                try
                {
                    if (operation.TryAdmitProviderUse() != ProviderUseAdmission.Admitted) return unavailable;
                    return page.CaptureVerificationImage(cut, operation.Token);
                }
                finally { _pages.EndUse(session); }
            }
            finally { operation.Finish(cut, cancellation); }
        }

        public EffectFacts Perform(PerformRequest request, CancellationToken cancellation)
        {
            if (!Valid(request)) return RefusedEffect(new Course(false, false), BrowserRefusal.Invalid);
            bool issued = Issued(request.Intent);
            var course = new Course(request.Intent == CommandIntent.WaitCondition || request.Intent == CommandIntent.WaitUntil,
                Counting(request.ReadSelection),
                request.Intent == CommandIntent.SendRequest);
            ExecutionBinding binding;
            PageAdmission found = _pages.FindBinding(request.Session, out binding);
            if (found != PageAdmission.InUse) return RefusedEffect(course, Refusal(found));
            IOutstandingOperation operation;
            OperationRegistrationStatus registered = _operations.Register(binding, request.Cut, cancellation, out operation);
            if (registered != OperationRegistrationStatus.Registered) return UnregisteredEffect(course, registered, request.Cut, cancellation);
            try
            {
                //◆ Invariant:    Validate patterns after original-cut admission and before taking a page. Literal
                //◆               requests never invoke the engine.
                if (!PatternsValid(request)) return RefusedEffect(course, BrowserRefusal.Invalid);
                IProviderPage page;
                PageAdmission use = _pages.TryBeginUse(request.Session, out page);
                if (use != PageAdmission.InUse) return RefusedEffect(course, Refusal(use));
                try
                {
                    course.Page = page;
                    course.Append(page.BeginOperationSpan());
                    if (request.Intent == CommandIntent.WaitUntil)
                        return WaitUntil(binding, request, operation, page, course, cancellation);
                    if (issued) return Act(binding, request, operation, page, course, cancellation);
                    if (request.Intent == CommandIntent.CheckAnswer) return CheckAnswer(request, operation, page, course, cancellation);
                    return Observe(request, operation, page, course, cancellation);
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
        public BrowserInterveneAnswer Intervene(BrowserInterveneRequest request, CancellationToken cancellation)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            BindingStanding standing = _operations.ReadBinding(request.Binding);
            if (standing == BindingStanding.Invalid || standing == BindingStanding.Foreign)
                return new BrowserInterveneAnswer(BrowserInterveneStatus.Failed, _observation.ReadClock()?.Observed);
            ResponsePolicyClosure policy = _chrome.CloseResponsePolicy();
            if (_responsePolicy != null)
            {
                ResponsePolicyClosure own = _responsePolicy.Close();
                if (policy == null || own.Kind != policy.Kind || !ReferenceEquals(own.FirstFault, policy.FirstFault))
                    policy = new ResponsePolicyClosure(ResponsePolicyClosureKind.Unestablished, null);
            }
            if (_responseProfiles != null) _responseProfiles.Retire(request.Cut, cancellation);
            OperationStopStatus stop = _operations.RequestStop(request.Binding);
            ClockReading reading = _observation.ReadClock();
            ObservationTime observed = reading == null ? null : reading.Observed;
            if (stop == OperationStopStatus.NothingRegistered) return new BrowserInterveneAnswer(BrowserInterveneStatus.NothingOutstanding, observed, policy);
            if (stop == OperationStopStatus.ClosedBeforeAdmission) return new BrowserInterveneAnswer(BrowserInterveneStatus.ClosedBeforeAdmission, observed, policy);
            if (stop == OperationStopStatus.MayHaveStarted) return new BrowserInterveneAnswer(BrowserInterveneStatus.Unknown, observed, policy);
            return new BrowserInterveneAnswer(BrowserInterveneStatus.Failed, observed, policy);
        }

        //◆ Invariant:    Attach frames only at establishment; never retroactively attach an unconfigured session.
        private SessionAnswer Establish(EstablishSessionRequest request, IOutstandingOperation operation, Course course, CancellationToken cancellation)
        {
            MonotonicCut cut = request.Cut;
            EstablishAdmission open = _pages.CanEstablish();
            if (open != EstablishAdmission.Allowed) return RefusedSession(course, Refusal(open));
            var actual = new OperationBinding(request.Binding, CommandIntent.EstablishSession, "", request.StartLocation,
                ValueDigest.Of(string.IsNullOrEmpty(request.ResponseProfileName) ? ImmutableArray<string>.Empty
                    : ImmutableArray.Create(request.ResponseProfileName)));
            if (!AuthorizeEffect(request.Attempt, actual, cut, course, cancellation) || !AdmitProviderUse(operation, course)) return DecideSession(course, cut, cancellation);
            ResponseProfile responseProfile;
            SessionAnswer profileRefusal = SelectResponseProfile(request, course, operation.Token, out responseProfile);
            if (profileRefusal != null) return profileRefusal;
            SessionRef session;
            open = _pages.TryBeginEstablishment(request.Binding, out session);
            if (open != EstablishAdmission.Allowed) return RefusedSession(course, Refusal(open));
            course.Session = session;
            try
            {
                if (!RecordStartObservation(course)) return DecideSession(course, cut, cancellation);
                IProviderPage page;
                ImmutableArray<ProcessRef> members;
                string providerCode;
                ProviderDiagnostics opening;
                ProviderStatus opened = _chrome.Open(_launch, request.Scope, session, cut, operation.Token, out page, out members, out providerCode, out opening, responseProfile);
                course.Members = members;
                course.ProviderCode = providerCode;
                bool usable = opened == ProviderStatus.Done && page != null;
                course.Settled(usable || opened == ProviderStatus.Failed, false, opened == ProviderStatus.Failed);
                course.DeliveryObserved = usable;
                _pages.RecordOpened(session, usable ? page : null, members);
                if (opening == null) return null;
                course.Collect(opening.Entries, opening.Collection);
                if (opened == ProviderStatus.Closed) course.EndedByLoss = MergeDisconnect();
                if (!usable) return ConcludedSession(course, cut, cancellation);
                course.Page = page;
                FrameSubscriptionReading frames = _subscription.Read(request.Binding.ExecutionId);
                //◆ Invariant:    Use only the active configuration’s exact bounds. An unconfirmed reserved start is the
                //◆               provider’s degradation, not a failed session or a second report.
                if (frames != null && frames.Status == FrameSubscriptionStatus.Active && frames.Bounds != null)
                {
                    if (!AdmitProviderUse(operation, course)) return ConcludedSession(course, cut, cancellation);
                    page.Subscribe(frames.Bounds, session, cut, operation.Token);
                }
                if (!AdmitProviderUse(operation, course)) return ConcludedSession(course, cut, cancellation);
                ProviderOperationOutcome navigated = page.Execute(CommandIntent.Navigate, request.StartLocation, null, cut, operation.Token);
                if (navigated != null)
                {
                    course.ProviderCode = navigated.ProviderCode;
                    course.Collect(navigated.Diagnostics, navigated.Collection);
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

        private SessionAnswer SelectResponseProfile(EstablishSessionRequest request, Course course,
            CancellationToken cancellation, out ResponseProfile profile)
        {
            profile = null;
            string name = string.IsNullOrEmpty(request.ResponseProfileName) ? null : request.ResponseProfileName;
            if (_responsePolicy == null)
                return name == null ? null : RefusedSession(course, BrowserRefusal.Invalid);
            ResponseProfileReadAnswer captured;
            ResponseProfileSelection selection = _responsePolicy.Select(name, out captured);
            if (selection == ResponseProfileSelection.Disabled) return null;
            if (selection == ResponseProfileSelection.Load)
            {
                captured = _responseProfiles == null
                    ? new ResponseProfileReadAnswer(ResponseProfileReadStatus.Unavailable, null,
                        "the response profile reader is unavailable")
                    : _responseProfiles.Read(_launch.ResponseProfilesDirectory, name, request.Cut, cancellation);
                _responsePolicy.Capture(captured);
                selection = _responsePolicy.Select(null, out captured);
            }
            if (selection != ResponseProfileSelection.Ready || captured == null
                || captured.Status != ResponseProfileReadStatus.Frozen || captured.Profile == null)
            {
                course.ProviderCode = captured?.Reason ?? "the execution's response selection is not admitted";
                if (captured != null && (captured.Status == ResponseProfileReadStatus.Expired
                    || captured.Status == ResponseProfileReadStatus.Cancelled))
                    return Session(course, captured.Status == ResponseProfileReadStatus.Expired
                        ? SessionStatus.Expired : SessionStatus.Cancelled, null);
                return RefusedSession(course, BrowserRefusal.Invalid);
            }
            profile = captured.Profile;
            course.Details = ResponseProfileEvidence.Frozen(profile);
            return null;
        }

        private SessionAnswer End(ExecutionBinding binding, EndSessionRequest request, IOutstandingOperation operation, Course course, CancellationToken cancellation)
        {
            MonotonicCut cut = request.Cut;
            SessionRef session = request.Session;
            var actual = new OperationBinding(binding, CommandIntent.EndSession, session.SessionId, request.AuthoredTarget, ValueDigest.Of(ImmutableArray<string>.Empty));
            if (!AuthorizeEffect(request.Attempt, actual, cut, course, cancellation) || !AdmitProviderUse(operation, course) || !RecordStartObservation(course)) return DecideSession(course, cut, cancellation);
            IProviderPage page;
            PageAdmission ending = _pages.TryBeginEnd(session, out page);
            if (ending != PageAdmission.InUse) return RefusedSession(course, Refusal(ending));
            try
            {
                course.Page = page;
                course.Append(page.BeginOperationSpan());
                MergeProviderLosses();
                _losses.BeginSessionClosure(session, course.Started);
                page.Unsubscribe(cut, operation.Token);
                if (!AdmitProviderUse(operation, course)) return ConcludedSession(course, cut, cancellation);
                ProviderCloseOutcome closed = page.Close(cut, operation.Token);
                ProviderStatus status = closed == null ? ProviderStatus.Unknown : closed.Status;
                course.Settled(status == ProviderStatus.Done || status == ProviderStatus.Failed, status == ProviderStatus.Done, status == ProviderStatus.Failed);
                course.DeliveryObserved = status == ProviderStatus.Done;
                if (status == ProviderStatus.Closed) course.EndedByLoss = MergeDisconnect();
                return ConcludedSession(course, cut, cancellation);
            }
            finally
            {
                _pages.EndEnd(session);
            }
        }

        private EffectFacts Act(ExecutionBinding binding, PerformRequest request, IOutstandingOperation operation, IProviderPage page, Course course, CancellationToken cancellation)
        {
            MonotonicCut cut = request.Cut;
            var actual = new OperationBinding(binding, request.Intent, request.Session.SessionId, request.AuthoredTarget,
                ValueDigest.Of(Values(request)), request.Role);
            if (!AuthorizeEffect(request.Attempt, actual, cut, course, cancellation) || !AdmitProviderUse(operation, course) || !RecordStartObservation(course)) return DecideEffect(course, cut, cancellation);
            ExpectedRequest declared = request.ExpectedRequest;
            ProviderRequestWatch watch = declared == null ? null
                : new ProviderRequestWatch(declared.Method, declared.Origin, declared.Path, declared.CloseAfter,
                    declared.BodyFields, request.ExpectedValues);
            ProviderOperationOutcome outcome = page.Execute(request.Intent, request.AuthoredTarget, request.Value, cut,
                operation.Token, watch, request.ServerMethod,
                request.Intent == CommandIntent.SendRequest ? request.Attempt.Command.AdmissionId : null, role: request.Role);
            SettleCall(course, request.Session, outcome);
            if (watch != null && course.FinalSucceeded) Judge(course, declared, outcome.Requests);
            if (request.Intent == CommandIntent.CheckHttpStatus && course.FinalSucceeded)
                JudgeCheck(course, request, outcome.Checked);
            if (request.Intent == CommandIntent.SendRequest && course.FinalSucceeded)
                JudgeServerAnswer(course, null, outcome.Checked, null);
            return ConcludedEffect(course, cut, cancellation);
        }

        private void SettleCall(Course course, SessionRef session, ProviderOperationOutcome outcome)
        {
            if (outcome != null)
            {
                course.ProviderCode = outcome.ProviderCode;
                course.DeliveryObserved = outcome.DeliveryObserved;
                course.Collect(outcome.Diagnostics, outcome.Collection);
            }
            Settle(course, session, outcome);
        }

        private EffectFacts CheckAnswer(PerformRequest request, IOutstandingOperation operation, IProviderPage page,
            Course course, CancellationToken cancellation)
        {
            MonotonicCut cut = request.Cut;
            if (!AdmitProviderUse(operation, course) || !RecordStartObservation(course))
                return DecideEffect(course, cut, cancellation);
            string schemaName = request.ExpectedValues.Length == 2 ? request.ExpectedValues[1] : null;
            AnswerSchemaCapture schema = schemaName == null ? null
                : _responseProfiles?.ReadAnswerSchema(_launch.ResponseProfilesDirectory, schemaName, cut, operation.Token)
                    ?? new AnswerSchemaCapture(default, null);
            ProviderOperationOutcome outcome = page.Execute(request.Intent, null, null, cut, operation.Token, answerSchema: schema);
            SettleCall(course, request.Session, outcome);
            if (course.FinalSucceeded) JudgeServerAnswer(course, request.ExpectedValues[0], outcome.Checked, schemaName);
            return ConcludedEffect(course, cut, cancellation);
        }

        private static void JudgeServerAnswer(Course course, string expected, HttpStatusCheckFacts facts, string schemaName)
        {
            CommandDetail status = HttpStatusCheck.ServerDetail(expected, facts);
            CommandDetail schema = schemaName == null ? null : HttpStatusCheck.SchemaDetail(schemaName, status.Identity, facts?.Schema);
            course.Details = ResponseProfileEvidence.WithOrigin(status, facts?.ResponseProfile, schema);
            if (facts == null) course.RequestUnobservable = true;
            else if (expected != null && !HttpStatusCheck.Equal(expected, facts)) course.Settled(true, false, true);
            if (schema == null || facts == null) return;
            course.ProviderCode = "server-answer:" + schema.Stage;
            if (schema.Stage == "schema-matches" || !course.FinalSucceeded) return;
            if (schema.Observation == Disposition.Observed) course.Settled(true, false, true);
            else course.RequestUnobservable = true;
        }

        //◆ Invariant:    Only a completed check's own answer decides, and it records one status detail. An equal status
        //◆               keeps success and another status fails. A completed answer without a status is Unobservable.
        private static void JudgeCheck(Course course, PerformRequest request, HttpStatusCheckFacts facts)
        {
            string expected = request.ExpectedValues[0];
            course.Details = ResponseProfileEvidence.WithOrigin(HttpStatusCheck.Detail(request.AuthoredTarget, expected, facts),
                facts?.ResponseProfile);
            if (facts == null) course.RequestUnobservable = true;
            else if (!HttpStatusCheck.Equal(expected, facts)) course.Settled(true, false, true);
        }

        //◆ Invariant:    Only a completed action's own sealed window decides, and it records one status detail. One
        //◆               answered match with the declared status keeps success. A different status or no match fails.
        //◆               Several matches, no answer by the close point or a window that never closed are
        //◆               Unobservable. With declared body paths, a child detail follows: on a passing status a
        //◆               differing or missing member fails, and an unavailable or uncompared body is Unobservable.
        private static void Judge(Course course, ExpectedRequest declared, RequestObservationFacts facts)
        {
            RequestObservationVerdict verdict = RequestEvidence.Verdict(declared, facts);
            CommandDetail status = RequestEvidence.Observed(declared, facts, verdict);
            CommandDetail body = RequestEvidence.Body(declared, facts, verdict, status.Identity);
            course.Details = ResponseProfileEvidence.WithOrigin(status, facts?.ResponseProfile, body);
            if (verdict == RequestObservationVerdict.StatusDiffers || verdict == RequestObservationVerdict.NotObserved)
                course.Settled(true, false, true);
            else if (verdict != RequestObservationVerdict.Observed) course.RequestUnobservable = true;
            else if (body != null && body.Stage == RequestEvidence.BodyDiffers) course.Settled(true, false, true);
            else if (body != null && body.Stage != RequestEvidence.BodyMatches) course.RequestUnobservable = true;
        }
        private EffectFacts Observe(PerformRequest request, IOutstandingOperation operation, IProviderPage page, Course course, CancellationToken cancellation)
        {
            MonotonicCut cut = request.Cut;
            while (true)
            {
                if (!AdmitProviderUse(operation, course) || course.Started == null && !RecordStartObservation(course)) return DecideEffect(course, cut, cancellation);
                ProviderObservation observed = page.Observe(request.ReadSelection, request.AuthoredTarget, cut, operation.Token);
                ClockReading reading = _observation.ReadClock();
                ProviderOperationStatus status = observed == null ? ProviderOperationStatus.CompletionUnknown : observed.Status;
                bool finished = status == ProviderOperationStatus.Completed || status == ProviderOperationStatus.Failed;
                bool satisfied = false;
                bool undecided = false;
                bool countObserved = false;
                if (observed != null)
                {
                    ImmutableArray<string> expected = ObservedComparison.Expected(request.ReadSelection, request.ExpectedValues);
                    //◆ Invariant:    Protocol evaluates only flagged paired values that were actually read.
                    //◆               ObservedComparison alone pairs and applies per-cell polarity.
                    ImmutableArray<TextPatternDecision> decisions = Decide(request, observed.Details, expected,
                        cut, cancellation, out undecided);
                    //◇ JustifyNonobviousChoice:
                    //◇   Choice:     Read the closing clock again after pattern evaluation.
                    //◇   Because:    External work can cross the cut. A failed reread leaves the observation time
                    //◇               unestablished; it cannot reuse the earlier time.
                    if (!decisions.IsDefault) reading = _observation.ReadClock();
                    ImmutableArray<CommandDetail> details = ObservedComparison.Compare(observed.Details, expected,
                        request.ReadSelection, request.Match, request.Negated, request.ExpectedPatternFlags,
                        decisions);
                    satisfied = status == ProviderOperationStatus.Completed
                        && (request.Intent == CommandIntent.ObserveValue
                            ? ObservedComparison.Qualified(details, request.ReadSelection)
                            : ObservedComparison.Satisfied(details, expected));
                    //◆ Invariant:    Keep a count first observed at expiry as evidence, but it satisfies neither
                    //◆               polarity. Withdrawal keeps its independent standing.
                    countObserved = status == ProviderOperationStatus.Completed
                        && CountEstablished(details, request.ReadSelection)
                        && reading != null
                        && !cut.Lapsed(_time.GetElapsedTime(cut.EntryTimestamp, reading.Timestamp));
                    course.ProviderCode = observed.ProviderCode;
                    //◆ Invariant:    A finished poll's details replace earlier ones. An unfinished poll's details
                    //◆               stand only while none has finished, so a later expired or unknown poll keeps
                    //◆               the cells an earlier one established.
                    if (finished || !course.DetailsEstablished) course.Details = details;
                    if (finished) course.DetailsEstablished = true;
                    course.Collect(observed.Diagnostics, observed.Collection);
                }
                //◆ Invariant:    A single settled negative needs a qualifying observation. An undecided pattern or
                //◆               count with no usable reading is unestablished under either polarity.
                bool settledNegative = request.SingleObservation && status == ProviderOperationStatus.Completed
                    && !satisfied && !undecided
                    && (!course.Counting || countObserved);
                course.Settled(finished, satisfied, status == ProviderOperationStatus.Failed || settledNegative);
                //◆ Invariant:    Conclusion uses the last attempt. An undecided pattern or absent count replaces any
                //◆               earlier usable observation; the details stay those of the last finished poll.
                course.Undecided = undecided;
                course.CountObserved = countObserved;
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
                //◆ Invariant:    A single-observation request returns after its first read, including unknown.
                if (request.SingleObservation || satisfied || status == ProviderOperationStatus.Failed || cut.Lapsed(_time.GetElapsedTime(cut.EntryTimestamp, reading.Timestamp))) return DecideEffectAt(course, cut, cancellation, reading);
                operation.AwaitNextPoll(request.PollInterval);
            }
        }
        private bool AuthorizeEffect(EffectAttempt attempt, OperationBinding actual, MonotonicCut cut, Course course, CancellationToken cancellation)
        {
            IssueAnswer issued = _effects.Issue(attempt.Command, actual, attempt.AttemptId,
                attempt.Reason, attempt.Justification, cut, cancellation);
            if (issued == null)
            {
                course.IssuanceUnknown = true;
                return false;
            }
            course.IssueAnswer = issued.Status;
            course.Issued = issued.Issuance;
            if (issued.Status == IssueStatus.FreshIssued) return true;
            course.NotStarted = true;
            return false;
        }

        private static bool AdmitProviderUse(IOutstandingOperation operation, Course course)
        {
            ProviderUseAdmission admission = operation.TryAdmitProviderUse();
            if (admission == ProviderUseAdmission.Admitted)
            {
                course.ProviderWork = true;
                return true;
            }
            course.Stopped = admission == ProviderUseAdmission.Closed;
            return false;
        }

        private bool RecordStartObservation(Course course)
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
        private void MergeLosses(MonotonicCut cut, CancellationToken cancellation)
        {
            MergeProviderLosses();
            MergeMemberExits(cut, cancellation);
        }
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
                if (end == CutEnd.Expired) return Session(course, SessionStatus.Expired, closing.Observed, budgetExpired: true);
                if (end == CutEnd.Withdrawn) return Session(course, SessionStatus.Cancelled, closing.Observed);
                if (course.NotStarted) return Session(course, SessionStatus.NotStarted, closing.Observed);
                if (course.Stopped) return RefusedSession(course, BrowserRefusal.SessionClosed);
                return Session(course, SessionStatus.Unknown, closing.Observed);
            }
            if (end == CutEnd.Expired) return Session(course, SessionStatus.Failed, closing.Observed, budgetExpired: true);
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
            if (end == CutEnd.Expired && course.ServerSend && course.ProviderWork && !course.FinalSettled)
                return Effect(course, EffectStatus.CompletionUnknown, closing.Observed, budgetExpired: true);
            if (course.Counting && course.FinalFailed && !course.CountObserved || course.RequestUnobservable)
                return Effect(course, EffectStatus.Concluded, closing.Observed,
                    ObjectiveResultKind.Unobservable, budgetExpired: end == CutEnd.Expired);
            //◆ Invariant:    At expiry, an undecided pattern or unusable last count remains unestablished. Expiry
            //◆               between polls preserves the last usable count.
            if (end == CutEnd.Expired)
                return course.Undecided || course.Counting && !course.CountObserved
                    ? Effect(course, EffectStatus.CompletionUnknown, closing.Observed, budgetExpired: true)
                    : Effect(course, EffectStatus.Concluded, closing.Observed, course.Wait ? ObjectiveResultKind.WaitExpired : ObjectiveResultKind.Failed, budgetExpired: true);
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
            return new SessionAnswer(SessionStatus.Refused, course.Session, course.Members, course.ProviderCode, null, false, false, null, refusal, course.IssueAnswer, course.Issued, 0);
        }

        private static EffectFacts RefusedEffect(Course course, BrowserRefusal refusal)
        {
            return new EffectFacts(EffectStatus.Refused, null, false, false, null, ImmutableArray<CommandDetail>.Empty, ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.NotCollected, ImmutableArray<PollRecord>.Empty, null, null, refusal, course.IssueAnswer, course.Issued, 0);
        }

        private SessionAnswer Session(Course course, SessionStatus status, ObservationTime observed, bool budgetExpired = false)
        {
            FinishDiagnostics(course);
            return new SessionAnswer(status, course.Session, course.Members, course.ProviderCode, course.Started, course.DeliveryObserved, course.CompletionObserved, observed, BrowserRefusal.None, course.IssueAnswer, course.Issued, course.EndedByLoss, course.Diagnostics(), course.Collection(), budgetExpired, course.Details);
        }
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
            return new SessionEndAnswer(status, null, answer.Started, answer.DeliveryObserved, answer.CompletionObserved, answer.Observed, answer.Refusal, answer.IssueAnswer, answer.Issued, answer.EndedByLoss, answer.Diagnostics, answer.DiagnosticsCollection, answer.BudgetExpired);
        }

        //◆ BoundInference:
        //◆   From:       Unconcluded effect
        //◆   Warrants:   Preserve BudgetExpired for the caller’s deadline rule. No objective conclusion stands.
        private EffectFacts Effect(Course course, EffectStatus status, ObservationTime ended, bool budgetExpired = false)
        {
            FinishDiagnostics(course);
            return new EffectFacts(status, null, course.DeliveryObserved, course.CompletionObserved, course.ProviderCode, course.Details, course.Diagnostics(), course.Collection(), course.Polls(), course.Started, ended, BrowserRefusal.None, course.IssueAnswer, course.Issued, course.EndedByLoss, budgetExpired);
        }

        private EffectFacts Effect(Course course, EffectStatus status, ObservationTime ended, ObjectiveResultKind conclusion, bool budgetExpired = false)
        {
            FinishDiagnostics(course);
            return new EffectFacts(status, conclusion, course.DeliveryObserved, course.CompletionObserved, course.ProviderCode, course.Details, course.Diagnostics(), course.Collection(), course.Polls(), course.Started, ended, BrowserRefusal.None, course.IssueAnswer, course.Issued, course.EndedByLoss, budgetExpired);
        }

        private static bool StateChanging(CommandIntent intent)
        {
            return intent == CommandIntent.Navigate || intent == CommandIntent.ConfigureViewport
                || intent == CommandIntent.ActivateTarget || intent == CommandIntent.EnterText
                || intent == CommandIntent.SelectOption || intent == CommandIntent.ReplaceText || intent == CommandIntent.PressKey;
        }

        //◆ Invariant:    A status check changes no page state, yet its request may change the server's, so it is issued
        //◆               like a state change and never sent again once its issuance stands.
        private static bool Issued(CommandIntent intent)
        {
            return StateChanging(intent) || intent == CommandIntent.CheckHttpStatus || intent == CommandIntent.SendRequest;
        }
        //◆ Invariant:    HTTP spans include pre-first-call and inter-poll time. Idle facts retain their own window.
        private static void FinishDiagnostics(Course course)
        {
            if (course.Page == null || course.DiagnosticsFinished) return;
            course.DiagnosticsFinished = true;
            ProviderDiagnostics ending = course.Page.EndOperationSpan();
            if (ending != null) course.Collect(ending.Entries, ending.Collection);
        }
        private static bool Valid(PerformRequest request)
        {
            if (request == null || request.Session == null || string.IsNullOrEmpty(request.Session.SessionId) || request.ExpectedValues.IsDefault || !ValidRead(request)) return false;
            if (request.ExpectedRequest != null && !Declarable(request)) return false;
            //◆ Invariant:    An activation's expected values are only its declared body paths' values.
            if (request.Intent == CommandIntent.ActivateTarget && request.ExpectedRequest == null
                && request.ExpectedValues.Length != 0) return false;
            //◆ Invariant:    An undeclared rule is refused on every intent, even if a typed request bypassed vocabulary
            //◆               and wire validation.
            if (!ObservedComparison.Declared(request.Match)) return false;
            //◆ Invariant:    Nondefault rules and polarity are property-verification only, except exact negated count
            //◆               comparisons on verification and waits. Pure reads compare nothing.
            bool countingComparison = Counting(request.ReadSelection)
                && (request.Intent == CommandIntent.VerifyProperty
                    || request.Intent == CommandIntent.WaitCondition);
            //◆ Invariant:    A collection verification may use partial literal Contains, with ordinary polarity.
            bool partialCollection = request.Intent == CommandIntent.VerifyCollection
                && request.ReadSelection != null
                && request.ReadSelection.Kind == BrowserReadKind.TableRow
                && request.Match == MatchRule.Contains && !request.Negated;
            if (request.Intent != CommandIntent.VerifyProperty && !partialCollection
                && (request.Match != MatchRule.OrdinalEquals
                    || request.Negated && !countingComparison)) return false;
            if ((Counting(request.ReadSelection) || Stated(request.ReadSelection))
                && request.Match != MatchRule.OrdinalEquals) return false;
            //◆ Invariant:    A pattern replaces the base matcher only for text. Use the default rule except unflagged
            //◆               cells in a partial collection, which retain Contains.
            if (Patterned(request))
            {
                if (!partialCollection && request.Match != MatchRule.OrdinalEquals) return false;
                BrowserReadSelection read = request.ReadSelection;
                if (read == null || Counting(read) || Probe(read) || Stated(read)
                    || read.Kind == BrowserReadKind.Visibility || read.Kind == BrowserReadKind.None) return false;
                if (request.Intent != CommandIntent.VerifyProperty
                    && request.Intent != CommandIntent.VerifyCollection
                    && request.Intent != CommandIntent.WaitCondition) return false;
            }
            if (Probe(request.ReadSelection)
                && (request.Match != MatchRule.OrdinalEquals || request.Negated)) return false;
            if (request.Role != AccessibleRole.None && (!AccessibleCommand.HasName(request.AuthoredTarget)
                || request.ExpectedRequest != null || !AccessibleCommand.Applies(request.Role, request.Intent))) return false;
            //◆ Invariant:    A status check carries one rooted plain path, no value and one canonical status, even if a
            //◆               typed request bypassed vocabulary and wire validation.
            if (request.Intent == CommandIntent.CheckHttpStatus
                && !HttpStatusCheck.Checkable(request.AuthoredTarget, request.Value, request.ExpectedValues)) return false;
            if (request.Intent == CommandIntent.SendRequest)
                return request.ServerMethod >= ServerRequestMethod.Get && request.ServerMethod <= ServerRequestMethod.Delete
                    && request.ExpectedValues.Length == 0 && !request.SingleObservation
                    && HttpStatusCheck.RootedPath(request.AuthoredTarget)
                    && (request.AuthoredTarget.Length == 1 || request.AuthoredTarget[1] != '/')
                    && (string.IsNullOrEmpty(request.Value) || request.Value.Length <= 8192
                        && request.ServerMethod != ServerRequestMethod.Get && request.ServerMethod != ServerRequestMethod.Head)
                    && Valid(request.Attempt) && !string.IsNullOrEmpty(request.Attempt.Command.AdmissionId);
            if (request.ServerMethod != ServerRequestMethod.None) return false;
            if (request.Intent == CommandIntent.WaitUntil)
                return WaitUntilEvidence.Admits(request) && (request.WaitUntil.RefreshInterval.HasValue
                    ? Valid(request.Attempt) : request.Attempt == null);
            if (request.WaitUntil != null) return false;
            if (request.Intent == CommandIntent.CheckAnswer)
                return request.Attempt == null && request.SingleObservation && request.PollInterval == TimeSpan.Zero
                    && request.AuthoredTarget == null && string.IsNullOrEmpty(request.Value)
                    && (request.ExpectedValues.Length == 1 || request.ExpectedValues.Length == 2
                        && DeploymentFileName.IsLiteral(request.ExpectedValues[1]))
                    && HttpStatusCheck.CanonicalStatus(request.ExpectedValues[0]);
            if (request.Intent == CommandIntent.PressKey)
                return request.AuthoredTarget == null && BrowserKey.FromName(request.Value) != null
                    && request.ExpectedValues.Length == 0 && !request.SingleObservation && Valid(request.Attempt);
            if (Issued(request.Intent)) return Valid(request.Attempt);
            bool readOnly = request.Intent == CommandIntent.VerifyProperty || request.Intent == CommandIntent.VerifyCollection || request.Intent == CommandIntent.WaitCondition || request.Intent == CommandIntent.ObserveValue;
            if (!readOnly || request.Attempt != null) return false;
            return request.SingleObservation ? request.PollInterval == TimeSpan.Zero : request.PollInterval > TimeSpan.Zero;
        }

        //◆ Invariant:    A declared request rides only an activation, even if a typed request bypassed the rules, and
        //◆               closes strictly inside the original cut, with nonempty method and origin, a rooted path and a
        //◆               status from 100 to 599. Its body paths are well formed, each with exactly one expected value
        //◆               within the literal bound.
        private static bool Declarable(PerformRequest request)
        {
            ExpectedRequest declared = request.ExpectedRequest;
            if (request.Intent != CommandIntent.ActivateTarget
                || string.IsNullOrEmpty(declared.Method) || string.IsNullOrEmpty(declared.Origin)
                || string.IsNullOrEmpty(declared.Path) || declared.Path[0] != '/'
                || declared.Status < 100 || declared.Status > 599
                || declared.CloseAfter <= TimeSpan.Zero || declared.CloseAfter >= request.Cut.Bound
                || !declared.BodyFieldsWellFormed() || request.ExpectedValues.Length != declared.BodyFields.Length)
                return false;
            foreach (string value in request.ExpectedValues)
                if (!ExpectedRequest.BodyLiteral(value)) return false;
            return true;
        }

        private static bool ValidRead(PerformRequest request)
        {
            BrowserReadSelection read = request.ReadSelection;
            if (read == null || read.Columns.IsDefault) return false;
            if (read.Kind == BrowserReadKind.TableRow)
            {
                //◆ Invariant:    A row is keyed by exactly one of a whole-cell RowKey or a nonempty key element.
                if (request.Intent != CommandIntent.VerifyCollection || string.IsNullOrEmpty(read.KeyColumn)
                    || (read.RowKey == null) == (read.KeyElement == null) || read.KeyElement == ""
                    || read.Columns.Length == 0 || read.Columns.Length != request.ExpectedValues.Length) return false;
                for (int at = 0; at < read.Columns.Length; at++)
                {
                    if (string.IsNullOrEmpty(read.Columns[at])) return false;
                    for (int prior = 0; prior < at; prior++)
                        if (string.Equals(read.Columns[prior], read.Columns[at])) return false;
                }
            }
            else
            {
                bool selectedOption = read.Kind == BrowserReadKind.SelectedOptionMatchCount;
                if (read.KeyColumn != null || read.RowKey != null
                    || (selectedOption ? string.IsNullOrEmpty(read.KeyElement) : read.KeyElement != null)
                    || read.Columns.Length != 0) return false;
                if (selectedOption && (request.Intent != CommandIntent.VerifyProperty || !request.SingleObservation
                    || request.Match != MatchRule.OrdinalEquals || request.Negated || Patterned(request)
                    || request.ExpectedValues.Length != 1 || request.ExpectedValues[0] != "1")) return false;
                //◆ Invariant:    A text probe has the owner’s fixed true expectation. A supplied expected value is
                //◆               refused.
                if (request.Intent == CommandIntent.VerifyProperty && Probe(read))
                {
                    if (request.ExpectedValues.Length != 0) return false;
                }
                else if (request.Intent == CommandIntent.VerifyProperty)
                {
                    if (read.Kind != BrowserReadKind.TextContent && read.Kind != BrowserReadKind.ControlValue
                        && read.Kind != BrowserReadKind.Attribute && read.Kind != BrowserReadKind.ChildElementCount
                        && read.Kind != BrowserReadKind.SelectorMatchCount && !selectedOption && !Stated(read)
                        || request.ExpectedValues.Length != 1) return false;
                }
                else if (request.Intent == CommandIntent.WaitUntil)
                {
                    if (read.Kind != BrowserReadKind.Visibility || request.ExpectedValues.Length != 0) return false;
                }
                else if (request.Intent == CommandIntent.WaitCondition)
                {
                    if (!(read.Kind == BrowserReadKind.Visibility && request.ExpectedValues.Length == 0
                        || read.Kind == BrowserReadKind.TextContent && request.ExpectedValues.Length == 1
                        || (read.Kind == BrowserReadKind.SelectorMatchCount || read.Kind == BrowserReadKind.DisabledState)
                            && request.ExpectedValues.Length == 1)) return false;
                }
                else if (request.Intent == CommandIntent.ObserveValue)
                {
                    if (read.Kind != BrowserReadKind.TextContent && read.Kind != BrowserReadKind.ControlValue
                        && read.Kind != BrowserReadKind.Attribute && read.Kind != BrowserReadKind.ChildElementCount
                        && read.Kind != BrowserReadKind.SelectorMatchCount
                        || request.ExpectedValues.Length != 0) return false;
                }
                else if (read.Kind != BrowserReadKind.None || request.Intent == CommandIntent.VerifyCollection) return false;
            }
            if (read.Kind == BrowserReadKind.Attribute
                ? string.IsNullOrEmpty(read.AttributeName) : read.AttributeName != null) return false;
            //◆ Invariant:    Both sides belong only to text probes. Reject empty or XML-whitespace-only sides before
            //◆               evaluation; U+00A0 remains real text.
            if (Probe(read)
                ? Blank(read.ProbeValue) || Blank(read.ProbeText)
                : read.ProbeValue != null || read.ProbeText != null) return false;
            //◆ Invariant:    Authored and observed counts use one canonical nonnegative ASCII Int32 spelling. Refuse
            //◆               malformed input before dispatch.
            if (read.Kind == BrowserReadKind.SelectorMatchCount)
                for (int at = 0; at < request.ExpectedValues.Length; at++)
                    if (!CanonicalCount(request.ExpectedValues[at])) return false;
            //◆ Invariant:    An expected disabled, focused or checked state is exactly true or false before dispatch.
            if (Stated(read))
                for (int at = 0; at < request.ExpectedValues.Length; at++)
                    if (request.ExpectedValues[at] != "true" && request.ExpectedValues[at] != "false") return false;
            //◆ Invariant:    A present pattern vector aligns one-to-one with expected values and flags at least one
            //◆               nonempty textual value.
            if (!request.ExpectedPatternFlags.IsDefault)
            {
                if (request.ExpectedPatternFlags.Length != request.ExpectedValues.Length) return false;
                bool any = false;
                for (int at = 0; at < request.ExpectedPatternFlags.Length; at++)
                {
                    if (!request.ExpectedPatternFlags[at]) continue;
                    any = true;
                    if (string.IsNullOrEmpty(request.ExpectedValues[at])) return false;
                }
                if (!any) return false;
            }
            if (request.Intent != CommandIntent.ConfigureViewport && request.Intent != CommandIntent.CheckAnswer
                && request.Intent != CommandIntent.PressKey
                && string.IsNullOrEmpty(request.AuthoredTarget)) return false;
            if (read.Kind != BrowserReadKind.None)
                for (int at = 0; at < request.ExpectedValues.Length; at++) if (request.ExpectedValues[at] == null) return false;
            return true;
        }

        private static bool Counting(BrowserReadSelection read)
        {
            return read != null && read.Kind == BrowserReadKind.SelectorMatchCount;
        }

        private static bool Stated(BrowserReadSelection read)
        {
            return read != null && (read.Kind == BrowserReadKind.DisabledState || read.Kind == BrowserReadKind.FocusedState
                || read.Kind == BrowserReadKind.CheckedState);
        }

        //◆ BoundInference:
        //◆   From:       CountEstablished
        //◆   Warrants:   Exactly one detail and one genuinely observed cell with canonical count spelling. Missing,
        //◆               absent, unread or extra cells never establish zero.
        private static bool CountEstablished(ImmutableArray<CommandDetail> details, BrowserReadSelection read)
        {
            if (!Counting(read) || !ObservedComparison.Qualified(details, read)) return false;
            return CanonicalCount(details[0].Cells[0].ProtectedObserved);
        }

        //◆ Invariant:    Canonical spelling is zero or nonzero leading ASCII digit followed by digits, without sign,
        //◆               space, separator or Int32 overflow.
        private static bool CanonicalCount(string count)
        {
            if (string.IsNullOrEmpty(count)) return false;
            if (count == "0") return true;
            if (count[0] < '1' || count[0] > '9') return false;
            long value = 0;
            for (int at = 0; at < count.Length; at++)
            {
                char digit = count[at];
                if (digit < '0' || digit > '9') return false;
                value = value * 10 + (digit - '0');
                if (value > int.MaxValue) return false;
            }
            return true;
        }

        //◆ Invariant:    Compile only flagged patterns and check original elapsed cut before and after the batch. An
        //◆               ended budget leaves validation undecided.
        private bool PatternsValid(PerformRequest request)
        {
            ImmutableArray<bool> flags = request.ExpectedPatternFlags;
            if (flags.IsDefault || flags.Length == 0) return true;
            if (Ended(request.Cut, false)) return true;
            for (int at = 0; at < flags.Length && at < request.ExpectedValues.Length; at++)
            {
                if (!flags[at]) continue;
                if (!_patterns.IsValid(request.ExpectedValues[at])) return false;
                if (Ended(request.Cut, false)) return true;
            }
            return true;
        }

        //◆ Invariant:    Use the one pairing and evaluate only flagged positions with text. Each call spends remaining
        //◆               original budget, checked elapsed-first around evaluation. Unasked or late results remain
        //◆               Undecided and cannot satisfy either polarity.
        //◆ BoundInference:
        //◆   From:       anyUnestablished
        //◆   Warrants:   A requested pattern decision could not be established. A flagged unread cell is not evaluated
        //◆               and keeps the ordinary unread law.
        private ImmutableArray<TextPatternDecision> Decide(PerformRequest request,
            ImmutableArray<CommandDetail> observed, ImmutableArray<string> expected, MonotonicCut cut,
            CancellationToken cancellation, out bool undecided)
        {
            undecided = false;
            ImmutableArray<bool> flags = request.ExpectedPatternFlags;
            if (flags.IsDefault || flags.Length == 0 || expected.IsDefault || expected.Length == 0)
                return default(ImmutableArray<TextPatternDecision>);
            ImmutableArray<string> paired = ObservedComparison.PairedValues(observed, expected);
            var decisions = new TextPatternDecision[expected.Length];
            for (int at = 0; at < decisions.Length; at++)
                decisions[at] = TextPatternDecision.Undecided;
            bool anyUnestablished = false;
            for (int at = 0; at < decisions.Length; at++)
            {
                if (at >= flags.Length || !flags[at] || paired[at] == null) continue;
                if (Ended(cut, cancellation.IsCancellationRequested))
                {
                    anyUnestablished = true;
                    break;
                }
                TextPatternDecision answer = _patterns.Decide(expected[at], paired[at],
                    cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp)));
                if (Ended(cut, cancellation.IsCancellationRequested))
                {
                    anyUnestablished = true;
                    break;
                }
                decisions[at] = answer;
                if (answer == TextPatternDecision.Undecided) anyUnestablished = true;
            }
            undecided = anyUnestablished;
            return ImmutableArray.Create(decisions);
        }

        private bool Ended(MonotonicCut cut, bool withdrawn)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), withdrawn) != CutEnd.None;
        }

        private static bool Patterned(PerformRequest request)
        {
            ImmutableArray<bool> flags = request.ExpectedPatternFlags;
            if (flags.IsDefault) return false;
            for (int at = 0; at < flags.Length; at++) if (flags[at]) return true;
            return false;
        }

        private static bool Probe(BrowserReadSelection read)
        {
            return read != null && (read.Kind == BrowserReadKind.TextProbeFull
                || read.Kind == BrowserReadKind.TextProbePartial);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Check XML whitespace explicitly.
        //◇   Because:    Char.IsWhiteSpace would discard real predicate input such as U+00A0.
        private static bool Blank(string probe)
        {
            if (probe == null) return true;
            for (int at = 0; at < probe.Length; at++)
            {
                char unit = probe[at];
                if (unit != ' ' && unit != '\t' && unit != '\r' && unit != '\n') return false;
            }
            return true;
        }

        private static bool Valid(EffectAttempt attempt)
        {
            return attempt != null && attempt.Command != null && !string.IsNullOrEmpty(attempt.AttemptId);
        }

        private static bool Valid(ExecutionBinding binding)
        {
            return binding != null && binding.Root != null && !string.IsNullOrEmpty(binding.Root.Identity)
                && ExecutionIdentity.IsAsciiExecutionId(binding.ExecutionId);
        }
        private static ImmutableArray<string> Values(PerformRequest request)
        {
            if (request.Intent == CommandIntent.SendRequest)
                return HttpStatusCheck.ServerInputs(request.ServerMethod, request.AuthoredTarget, request.Value);
            var values = new string[request.ExpectedValues.Length + 1];
            values[0] = request.Value;
            for (int at = 0; at < request.ExpectedValues.Length; at++) values[at + 1] = request.ExpectedValues[at];
            return ImmutableArray.Create(values);
        }
        private sealed class Course
        {
            private readonly List<DiagnosticEntry> _diagnostics = new List<DiagnosticEntry>();
            private readonly List<PollRecord> _polls = new List<PollRecord>();
            private int _spans;
            private int _observedSpans;
            private int _attachedSpans;

            internal Course(bool wait, bool counting, bool serverSend = false)
            {
                Wait = wait;
                Counting = counting;
                ServerSend = serverSend;
                Members = ImmutableArray<ProcessRef>.Empty;
                Details = ImmutableArray<CommandDetail>.Empty;
            }

            internal IProviderPage Page { get; set; }
            internal bool DiagnosticsFinished { get; set; }
            internal bool Wait { get; }
            internal bool ProviderWork { get; set; }
            internal bool Stopped { get; set; }
            internal bool NotStarted { get; set; }
            internal bool IssuanceUnknown { get; set; }
            internal bool ReadingFailed { get; set; }
            internal bool Undecided { get; set; }
            internal bool Counting { get; }
            internal bool ServerSend { get; }
            internal bool CountObserved { get; set; }
            internal bool RequestUnobservable { get; set; }
            internal IssueStatus? IssueAnswer { get; set; }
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
            internal ImmutableArray<CommandDetail> Details { get; set; }
            internal bool DetailsEstablished { get; set; }
            internal void Settled(bool completed, bool succeeded, bool failed)
            {
                CompletionObserved = completed;
                FinalSucceeded = succeeded;
                FinalFailed = failed;
            }

            internal void Append(ImmutableArray<DiagnosticEntry> diagnostics)
            {
                if (!diagnostics.IsDefault) foreach (DiagnosticEntry entry in diagnostics) _diagnostics.Add(entry);
            }

            internal void Collect(ImmutableArray<DiagnosticEntry> diagnostics, DiagnosticsCollection collection)
            {
                Append(diagnostics);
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
            internal DiagnosticsCollection Collection()
            {
                if (_spans == 0 || _attachedSpans == 0) return DiagnosticsCollection.NotCollected;
                return _observedSpans == _spans ? DiagnosticsCollection.Observed : DiagnosticsCollection.Interrupted;
            }
        }
    }
}
