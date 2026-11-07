//◆ Own browser session creation, exact effect issuance, provider observations and physical retirement.
//◆ Best-known arts: explicit resource lifetime; least-authority issuance; elapsed-first original cuts.
//◇ Minimal sufficiency: no command classification, outcome policy, record writer grant or retained frame catalog.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions.Delivers_ScreencastFrames;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal sealed class PageLifecycle : IBrowserSessions, IBrowserEffects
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

        internal PageLifecycle(IHostObservation observation, IFrameSubscription subscription, IChromeProvider chrome, ITextPatternMatch patterns, IEffectAuthorization effects, IOutstandingOperations operations, IBrowserCleanup cleanup, PageTable pages, BoundaryLosses losses, BrowserLaunchTerms launch, TimeProvider time)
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
            BrowserRetireAnswer answer = _cleanup.Await(ticket, request.Cut, cancellation);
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

        //◆ The provider's own retained console and page-error observations, behind this box's binding and
        //◆  cut guards only. Nothing is merged with the boundary-loss ledger and no cursor is shared with it: the
        //◆  two orders are independent, so one reader's progress can never skip the other's unread observations.
        //◆ The provider answers Read for its own retention even after retirement; this call never asks an
        //◆  operation for the events and never attributes one to a command.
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

        //◆ A refusal of this reading, not a coverage claim: the events stay unestablished (default) rather
        //◆  than empty, the cursor is returned unmoved, and nothing about collection or drops is asserted.
        private static SessionDiagnosticsReading Unread(SessionDiagnosticsReadingStatus status, long afterSequence)
        {
            return new SessionDiagnosticsReading(status, default(ImmutableArray<SessionDiagnosticEvent>), afterSequence,
                DiagnosticsCollection.NotApplicable, 0, 0, 0, false, 0, false);
        }

        public EffectFacts Perform(PerformRequest request, CancellationToken cancellation)
        {
            if (!Valid(request)) return RefusedEffect(new Course(false, false), BrowserRefusal.Invalid);
            bool stateChanging = StateChanging(request.Intent);
            var course = new Course(request.Intent == CommandIntent.WaitCondition, Counting(request.ReadSelection));
            ExecutionBinding binding;
            PageAdmission found = _pages.FindBinding(request.Session, out binding);
            if (found != PageAdmission.InUse) return RefusedEffect(course, Refusal(found));
            IOutstandingOperation operation;
            OperationRegistrationStatus registered = _operations.Register(binding, request.Cut, cancellation, out operation);
            if (registered != OperationRegistrationStatus.Registered) return UnregisteredEffect(course, registered, request.Cut, cancellation);
            try
            {
                //◆ A pattern the engine cannot compile is this request's own refusal, and it is decided HERE:
                //◆  after the operation's cut was admitted, so a lapsed budget is never reported as a bad
                //◆  pattern, and before any page is taken into use, so an invalid pattern reaches no browser.
                //◆  A literal-only request asks the engine nothing at all.
                if (!PatternsValid(request)) return RefusedEffect(course, BrowserRefusal.Invalid);
                IProviderPage page;
                PageAdmission use = _pages.TryBeginUse(request.Session, out page);
                if (use != PageAdmission.InUse) return RefusedEffect(course, Refusal(use));
                try
                {
                    course.Page = page;
                    course.Append(page.BeginOperationSpan());
                    return stateChanging ? Act(binding, request, operation, page, course, cancellation) : Observe(request, operation, page, course, cancellation);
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
            OperationStopStatus stop = _operations.RequestStop(request.Binding);
            ClockReading reading = _observation.ReadClock();
            ObservationTime observed = reading == null ? null : reading.Observed;
            if (stop == OperationStopStatus.NothingRegistered) return new BrowserInterveneAnswer(BrowserInterveneStatus.NothingOutstanding, observed);
            if (stop == OperationStopStatus.ClosedBeforeAdmission) return new BrowserInterveneAnswer(BrowserInterveneStatus.ClosedBeforeAdmission, observed);
            if (stop == OperationStopStatus.MayHaveStarted) return new BrowserInterveneAnswer(BrowserInterveneStatus.Unknown, observed);
            return new BrowserInterveneAnswer(BrowserInterveneStatus.Failed, observed);
        }

        //◆ Decide frame attachment only during establishment; never retroactively attach an unconfigured session.
        private SessionAnswer Establish(EstablishSessionRequest request, IOutstandingOperation operation, Course course, CancellationToken cancellation)
        {
            MonotonicCut cut = request.Cut;
            EstablishAdmission open = _pages.CanEstablish();
            if (open != EstablishAdmission.Allowed) return RefusedSession(course, Refusal(open));
            var actual = new OperationBinding(request.Binding, CommandIntent.EstablishSession, "", request.StartLocation, ValueDigest.Of(ImmutableArray<string>.Empty));
            if (!AuthorizeEffect(request.Attempt, actual, cut, course, cancellation) || !AdmitProviderUse(operation, course)) return DecideSession(course, cut, cancellation);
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
                ProviderStatus opened = _chrome.Open(_launch, request.Scope, session, cut, operation.Token, out page, out members, out providerCode, out opening);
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
                //◆ ask only on an active configuration, with that configuration's own exact bounds. The ask's
                //◆  outcome is the provider's own to disclose, as a degradation of its reserved but unconfirmed
                //◆  start; this session's answer neither carries nor re-states it, and a session is not failed by it.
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

        private SessionAnswer End(ExecutionBinding binding, EndSessionRequest request, IOutstandingOperation operation, Course course, CancellationToken cancellation)
        {
            MonotonicCut cut = request.Cut;
            SessionRef session = request.Session;
            var actual = new OperationBinding(binding, CommandIntent.EndSession, session.SessionId, request.AuthoredTarget, ValueDigest.Of(ImmutableArray<string>.Empty));
            if (!AuthorizeEffect(request.Attempt, actual, cut, course, cancellation) || !AdmitProviderUse(operation, course) || !RecordStartObservation(course)) return DecideSession(course, cut, cancellation);
            IProviderPage page;
            PageAdmission ending = _pages.TryBeginEnd(session, out page);
            if (ending != PageAdmission.InUse) return RefusedSession(course, Refusal(ending));
            bool joined = false;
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

        private EffectFacts Act(ExecutionBinding binding, PerformRequest request, IOutstandingOperation operation, IProviderPage page, Course course, CancellationToken cancellation)
        {
            MonotonicCut cut = request.Cut;
            var actual = new OperationBinding(binding, request.Intent, request.Session.SessionId, request.AuthoredTarget, ValueDigest.Of(Values(request)));
            if (!AuthorizeEffect(request.Attempt, actual, cut, course, cancellation) || !AdmitProviderUse(operation, course) || !RecordStartObservation(course)) return DecideEffect(course, cut, cancellation);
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
        private EffectFacts Observe(PerformRequest request, IOutstandingOperation operation, IProviderPage page, Course course, CancellationToken cancellation)
        {
            MonotonicCut cut = request.Cut;
            while (true)
            {
                if (!AdmitProviderUse(operation, course) || course.Started == null && !RecordStartObservation(course)) return DecideEffect(course, cut, cancellation);
                ProviderObservation observed = page.Observe(request.ReadSelection, request.AuthoredTarget, cut, operation.Token);
                ClockReading reading = _observation.ReadClock();
                ProviderOperationStatus status = observed == null ? ProviderOperationStatus.CompletionUnknown : observed.Status;
                bool satisfied = false;
                //◆ True when this read asked the engine about a position and the engine established nothing
                //◆  there. It is NOT a mismatch, so it must not be read as one; it is why this observation left
                //◆  the comparison unfinished.
                bool undecided = false;
                //◆ True when THIS attempt established a count this operation may still conclude from, by
                //◆  CountEstablished's rule and within this operation's own cut. Both halves below.
                bool countObserved = false;
                if (observed != null)
                {
                    ImmutableArray<string> expected = ObservedComparison.Expected(request.ReadSelection, request.ExpectedValues);
                    //◆ The rule and polarity this request's own frozen meaning decided reach the one comparison
                    //◆  owner, which applies the polarity per observed cell. This box never negates a verdict.
                    //◆ Pattern positions are decided here, because the engine is external work the comparison
                    //◆  owner may not do: the owner supplies the one pairing, this box evaluates only the
                    //◆  flagged positions that actually read text, and the owner then pairs the decisions.
                    ImmutableArray<TextPatternDecision> decisions = Decide(request, observed.Details, expected,
                        cut, cancellation, out undecided);
                    //◆ The engine is real external work, so the closing reading of this poll is taken AFTER it
                    //◆  rather than before: the recorded observation time and the elapsed-first cut decision
                    //◆  below must both account for the time the evaluation actually took. A literal read asks
                    //◆  the engine nothing, so its reading stays exactly the one it always was.
                    //◆ A failed re-read leaves NO reading rather than the pre-engine one. Keeping that one would
                    //◆  decide this operation's cut on a clock taken before real external work ran, so a budget
                    //◆  that has in fact lapsed could read as remaining; an unreadable clock is already this
                    //◆  box's own unknown, reached below with the observation it did make.
                    if (!decisions.IsDefault) reading = _observation.ReadClock();
                    //◆ The read's own typed selection goes with them, because one narrowing of a stated rule is
                    //◆  a collection row's alone and the comparison owner has no other way to know which it is.
                    ImmutableArray<CommandDetail> details = ObservedComparison.Compare(observed.Details, expected,
                        request.ReadSelection, request.Match, request.Negated, request.ExpectedPatternFlags,
                        decisions);
                    //◆ A pure read has no expectation to satisfy, so it qualifies on the observation's own shape
                    //◆  instead; every comparing read keeps the one matcher rule.
                    satisfied = status == ProviderOperationStatus.Completed
                        && (request.Intent == CommandIntent.ObserveValue
                            ? ObservedComparison.Qualified(details, request.ReadSelection)
                            : ObservedComparison.Satisfied(details, expected));
                    //◆ A count is usable only if this operation's own cut still permitted the reading that
                    //◆  closes the attempt that read it. A number that first arrives AT expiry is kept as
                    //◆  evidence in the details below, but it establishes neither polarity: the operation was
                    //◆  already over, so "this many" and "not this many" are both claims about a page state
                    //◆  nobody was still entitled to read. Elapsed only, so a withdrawal is decided where
                    //◆  withdrawals are decided and cancellation keeps exactly its own answer.
                    countObserved = status == ProviderOperationStatus.Completed
                        && CountEstablished(details, request.ReadSelection)
                        && reading != null
                        && !cut.Lapsed(_time.GetElapsedTime(cut.EntryTimestamp, reading.Timestamp));
                    course.ProviderCode = observed.ProviderCode;
                    course.Details = details;
                    course.Collect(observed.Diagnostics, observed.Collection);
                }
                //◆ One observation decides, so a settled provider answer that did not qualify is this operation's
                //◆  own negative rather than an unknown: a positively observed missing or unqualified target is a
                //◆  fact, not uncertainty. An unsettled answer still leaves the conclusion unestablished.
                //◆ A read whose own pattern evaluation established nothing is such an unsettled answer, however
                //◆  settled the provider's part of it was: the page was read, but what the row asked about it was
                //◆  never decided, under either polarity. So it is not this operation's negative, and a single
                //◆  observation of it leaves the conclusion unestablished rather than failing the row.
                //◆ A COUNTING read's negative rests on the same countObserved above, polarity-blind: with no
                //◆  usable count this single observation is unknown, not "not this many", and not "this many".
                bool settledNegative = request.SingleObservation && status == ProviderOperationStatus.Completed
                    && !satisfied && !undecided
                    && (!Counting(request.ReadSelection) || countObserved);
                course.Settled(status == ProviderOperationStatus.Completed || status == ProviderOperationStatus.Failed, satisfied, status == ProviderOperationStatus.Failed || settledNegative);
                //◆ Carried to the one conclusion so the cut's own expiry can tell "this did not match" from "what
                //◆  the row asked was never decided"; it is the LAST read's, which is the read the answer is of.
                course.Undecided = undecided;
                //◆ The same, per attempt: an attempt that established no usable count replaces an earlier one's.
                course.CountObserved = countObserved;
                //◆ A definite provider failure on a COUNTING read has settled something, but not a count: the
                //◆  provider states it could not carry out the evaluation, which is an inability to observe, not
                //◆  an answer about how many targets there are. It is this operation's conclusion either way, so
                //◆  it is kept as a fact of the last attempted read rather than left to the cut to interpret.
                course.CountUnobservable = course.Counting && status == ProviderOperationStatus.Failed;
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
                //◆ A single-observation request returns on its first read whatever it found, so its Polls list
                //◆  holds exactly one entry and an Unknown is never read again. The decision still uses this
                //◆  read's own closing reading against the one supplied cut, elapsed first.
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
            course.Stopped = admission == ProviderUseAdmission.Closed || admission == ProviderUseAdmission.Foreign;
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
            //◆ An expired cut concludes this operation, and for a verification that conclusion is Failed: the
            //◆  budget ran out without the comparison holding, which is the established law and is exactly what
            //◆  an unread, unreachable or mismatching page gives. A wait says so as WaitExpired.
            //◆ The ONE exception is an operation whose last read asked the engine about a position and got
            //◆  nothing back. There the budget ending says nothing about the row: the page was read and the
            //◆  value observed, but what was asked of it was never decided, under either polarity. Concluding
            //◆  Failed would record a mismatch that was never established, so it stays this box's own existing
            //◆  uncertainty -- still carrying the observation, the polls and the expired budget itself.
            //◆ The exception covers a WAIT too, and must. WaitExpired is not neutral on its own: what an expiry
            //◆  MEANS is the authored line's own policy, and under every WaitIntent but Neutral that policy
            //◆  reduces WaitExpired to a definite continuation-permitted failure. So an engine that answered
            //◆  nothing would arrive there as a proven negative. This box states no policy and takes none away;
            //◆  it declines to conclude what was never decided, and the authored owner keeps its own reduction.
            //◇ Literal reading is untouched by construction: Undecided is set only where an engine was asked,
            //◇  and a literal row asks none, so an ordinary verification's and an ordinary wait's expiry law
            //◇  are both exactly the one above.
            //◆ A COUNTING read answers one further conclusion of its own, BEFORE the cut is consulted at all: a
            //◆  definite provider failure. The provider has settled that it could not carry out the evaluation,
            //◆  which is an inability to OBSERVE, not an answer about how many targets there are -- so it is
            //◆  neither a count predicate nor an unknown, and the same provider answer must not become one
            //◆  thing inside the budget and another at its edge. Unobservable states exactly that, carries the
            //◆  observations the read did make, and states the budget's own fact as it actually stands.
            //◇ Decided first so a coincident expiry cannot overwrite it, and scoped by Counting, so a text read,
            //◇  an action and a session keep the Failed conclusion a provider failure has always given them.
            if (course.CountUnobservable)
                return Effect(course, EffectStatus.Concluded, closing.Observed,
                    ObjectiveResultKind.Unobservable, budgetExpired: end == CutEnd.Expired);
            //◆ A COUNTING read also has the same expiry exception for the same reason, on its own fact: a
            //◆  count's negative may rest only on a count this operation may conclude from. So an expiry before
            //◆  registration or before the first read, an operation whose every attempt answered no count, one
            //◆  whose LAST attempted read answered none, and one whose number first arrived at expiry each
            //◆  conclude nothing -- there is no usable observed number to be wrong about.
            //◆ An expiry merely BETWEEN polls after a count was read within the cut keeps the ordinary law: that
            //◆  operation has its observed count, nothing later put it in doubt, and the budget then ran out,
            //◆  which is exactly WaitExpired. What differs from that is a read, not the passage of time.
            //◇ Scoped to this read kind by Counting alone, so no other read, no action and no session path can
            //◇  reach it. A SATISFIED count needs no exclusion here: one read within the cut never reaches this
            //◇  branch, because the branch is decided from that same reading; one whose number first arrived at
            //◇  expiry has CountObserved false and is deliberately unknown rather than a pass.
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
            return new SessionAnswer(SessionStatus.Refused, course.Session, course.Members, null, null, false, false, null, refusal, course.IssueAnswer, course.Issued, 0);
        }

        private static EffectFacts RefusedEffect(Course course, BrowserRefusal refusal)
        {
            return new EffectFacts(EffectStatus.Refused, null, false, false, null, ImmutableArray<CommandDetail>.Empty, ImmutableArray<DiagnosticEntry>.Empty, DiagnosticsCollection.NotCollected, ImmutableArray<PollRecord>.Empty, null, null, refusal, course.IssueAnswer, course.Issued, 0);
        }

        private SessionAnswer Session(Course course, SessionStatus status, ObservationTime observed, bool budgetExpired = false)
        {
            FinishDiagnostics(course);
            return new SessionAnswer(status, course.Session, course.Members, course.ProviderCode, course.Started, course.DeliveryObserved, course.CompletionObserved, observed, BrowserRefusal.None, course.IssueAnswer, course.Issued, course.EndedByLoss, course.Diagnostics(), course.Collection(), budgetExpired);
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

        //◆ An answer with no objective conclusion. It still states whether the cut decided expiry, because that
        //◆  is a fact about the budget rather than about the objective, and the caller's own execution-deadline
        //◆  rule reads it: an unconcluded expiry that dropped it would be read as an ordinary unknown instead.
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
            return intent == CommandIntent.Navigate || intent == CommandIntent.ConfigureViewport || intent == CommandIntent.ActivateTarget || intent == CommandIntent.EnterText || intent == CommandIntent.SelectOption || intent == CommandIntent.ReplaceText;
        }
        //◆ Spans cover the operation's pre-first-call and inter-poll time; idle HTTP keeps its own marked context.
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
            //◆ A rule this box's one comparison does not declare is refused on EVERY intent, before any
            //◆  provider use: a typed request can carry an undeclared code even though the authored row
            //◆  vocabulary and the wire each bound it, and no operation may run under a comparison that does
            //◆  not exist.
            if (!ObservedComparison.Declared(request.Match)) return false;
            //◆ A comparison rule other than the ordinary one, and the negated polarity, belong to a property
            //◆  verification alone. Every other operation supplies their defaults, and one carrying either is
            //◆  refused here with nothing dispatched rather than performed with the input ignored.
            //◆ The one exception is a selector count's own comparison: a count wait states "not this many" as
            //◆  its whole condition, so the negated polarity is admitted for a counting verification or wait --
            //◆  and for nothing else, a counting pure read included, which compares nothing at all.
            bool countingComparison = Counting(request.ReadSelection)
                && (request.Intent == CommandIntent.VerifyProperty
                    || request.Intent == CommandIntent.WaitCondition);
            //◆ One further rule reaches another intent: a collection verification may state partial literal
            //◆  matching for its row, which is the only Contains this box admits outside a property
            //◆  verification. Its polarity is NOT widened -- a negated collection row is still refused.
            bool partialCollection = request.Intent == CommandIntent.VerifyCollection
                && request.ReadSelection != null
                && request.ReadSelection.Kind == BrowserReadKind.TableRow
                && request.Match == MatchRule.Contains && !request.Negated;
            if (request.Intent != CommandIntent.VerifyProperty && !partialCollection
                && (request.Match != MatchRule.OrdinalEquals
                    || request.Negated && !countingComparison)) return false;
            //◆ A count is compared by exact equality alone, under either polarity: the three searching rules are
            //◆  about text and mean nothing over a number, so one carrying them is refused rather than performed
            //◆  with a comparison that would answer by accident.
            if (Counting(request.ReadSelection) && request.Match != MatchRule.OrdinalEquals) return false;
            //◆ A pattern occupies the match slot itself, so the row's own base rule must be the ordinary one --
            //◆  except for a partial collection row, whose unflagged cells still need their literal Contains.
            //◆  A pattern is refused on anything that is not actual text: a count, a fixed boolean probe, a
            //◆  visibility answer, and every effect, which has no expected value to read at all.
            if (Patterned(request))
            {
                if (!partialCollection && request.Match != MatchRule.OrdinalEquals) return false;
                BrowserReadSelection read = request.ReadSelection;
                if (read == null || Counting(read) || Probe(read)
                    || read.Kind == BrowserReadKind.Visibility || read.Kind == BrowserReadKind.None) return false;
                if (request.Intent != CommandIntent.VerifyProperty
                    && request.Intent != CommandIntent.VerifyCollection
                    && request.Intent != CommandIntent.WaitCondition) return false;
            }
            //◆ A text probe answers one fixed boolean, so no rule and no polarity attach to it either: its own
            //◆  verdict is that the predicate held, and a negated one would read an unobserved page as a pass.
            if (Probe(request.ReadSelection)
                && (request.Match != MatchRule.OrdinalEquals || request.Negated)) return false;
            if (StateChanging(request.Intent)) return Valid(request.Attempt);
            bool readOnly = request.Intent == CommandIntent.VerifyProperty || request.Intent == CommandIntent.VerifyCollection || request.Intent == CommandIntent.WaitCondition || request.Intent == CommandIntent.ObserveValue;
            //◆ A single observation never waits between reads, so it carries no interval and one is refused;
            //◆  every polling read still requires a positive one. Neither admits an interval the other would use.
            if (!readOnly || request.Attempt != null) return false;
            return request.SingleObservation ? request.PollInterval == TimeSpan.Zero : request.PollInterval > TimeSpan.Zero;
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
                //◆ A property verification compares one observed value with one authored value, over the same
                //◆  closed selection set a pure read observes: the raw text, the native control value, one named
                //◆  DOM attribute or the immediate element-children count.
                //◆ A text probe verifies the same way but supplies no authored value at all: its expected result
                //◆  is the fixed true this box's own comparison owner states, so a supplied value is refused
                //◆  rather than ignored, exactly as a visibility wait's is.
                if (request.Intent == CommandIntent.VerifyProperty && Probe(read))
                {
                    if (request.ExpectedValues.Length != 0) return false;
                }
                else if (request.Intent == CommandIntent.VerifyProperty)
                {
                    if (read.Kind != BrowserReadKind.TextContent && read.Kind != BrowserReadKind.ControlValue
                        && read.Kind != BrowserReadKind.Attribute && read.Kind != BrowserReadKind.ChildElementCount
                        && read.Kind != BrowserReadKind.SelectorMatchCount
                        || request.ExpectedValues.Length != 1) return false;
                }
                //◆ A selector count is also a wait's own condition, with one authored count: that is how "this
                //◆  many", and under the negated polarity "not this many", is waited for. Every other wait shape
                //◆  is exactly as it was.
                else if (request.Intent == CommandIntent.WaitCondition)
                {
                    if (!(read.Kind == BrowserReadKind.Visibility && request.ExpectedValues.Length == 0
                        || read.Kind == BrowserReadKind.TextContent && request.ExpectedValues.Length == 1
                        || read.Kind == BrowserReadKind.SelectorMatchCount
                            && request.ExpectedValues.Length == 1)) return false;
                }
                //◆ A pure read asks for one value and compares nothing, so it supplies no expected value at all
                //◆  and a supplied one is refused rather than ignored.
                else if (request.Intent == CommandIntent.ObserveValue)
                {
                    if (read.Kind != BrowserReadKind.TextContent && read.Kind != BrowserReadKind.ControlValue
                        && read.Kind != BrowserReadKind.Attribute && read.Kind != BrowserReadKind.ChildElementCount
                        && read.Kind != BrowserReadKind.SelectorMatchCount
                        || request.ExpectedValues.Length != 0) return false;
                }
                else if (read.Kind != BrowserReadKind.None || request.Intent == CommandIntent.VerifyCollection) return false;
            }
            //◆ The attribute name belongs to the Attribute kind alone: that kind refuses an absent one and every
            //◆  other kind refuses a supplied one, so a misplaced name is never carried as an unread field.
            if (read.Kind == BrowserReadKind.Attribute
                ? string.IsNullOrEmpty(read.AttributeName) : read.AttributeName != null) return false;
            //◆ Both probe sides belong to the two probe kinds alone, and each must carry text the predicate can
            //◆  actually ask for: a side that is empty or only XML whitespace normalizes away to nothing and
            //◆  would make the predicate hold of any empty node, so it is refused here rather than polled to a
            //◆  settled negative. A non-breaking space is NOT XML whitespace and is a real one-character side.
            if (Probe(read)
                ? Blank(read.ProbeValue) || Blank(read.ProbeText)
                : read.ProbeValue != null || read.ProbeText != null) return false;
            //◆ A count is compared against authored text by exact equality, so the authored side must be the one
            //◆  spelling this box's own provider answers in: invariant decimal digits, no sign, no separator, no
            //◆  leading zero, and within Int32. Anything else is refused here with nothing dispatched, because a
            //◆  value the provider could never answer would otherwise poll to a settled negative and read as a
            //◆  real count mismatch.
            if (read.Kind == BrowserReadKind.SelectorMatchCount)
                for (int at = 0; at < request.ExpectedValues.Length; at++)
                    if (!CanonicalCount(request.ExpectedValues[at])) return false;
            //◆ A pattern vector is aligned to the expected values by position, so it must have exactly as many
            //◆  entries, and a present one must mark at least one: a vector of all literals changes nothing and
            //◆  is a shape this box refuses rather than reads as absent. A flagged value must be real text the
            //◆  engine can be asked about, so a null or empty one is refused before the engine is reached.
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
            if (request.Intent != CommandIntent.ConfigureViewport && string.IsNullOrEmpty(request.AuthoredTarget)) return false;
            if (read.Kind != BrowserReadKind.None)
                for (int at = 0; at < request.ExpectedValues.Length; at++) if (request.ExpectedValues[at] == null) return false;
            return true;
        }

        //◆ Whether this selection counts the target's own matches rather than reading one element.
        private static bool Counting(BrowserReadSelection read)
        {
            return read != null && read.Kind == BrowserReadKind.SelectorMatchCount;
        }

        //◆ Whether a counting read's own observation actually carries the count. It is the comparison owner's
        //◆  existing read qualification -- exactly one detail holding exactly one genuinely Observed cell with
        //◆  text -- and then this box's own existing canonical spelling applied to that cell's observed value.
        //◆  No second parser and no new carrier: the two rules already in use decide it between them.
        //◆ So a completed call that answered no cell, more than one cell, a cell this read did not ask for, an
        //◆  Absent or Unavailable cell, or text that is not a count, each establish NO count. The qualification
        //◆  is what makes the one cell below reachable by position rather than by search.
        //◇ Only ever asked of a counting selection; any other read answers false and is left entirely alone.
        private static bool CountEstablished(ImmutableArray<CommandDetail> details, BrowserReadSelection read)
        {
            if (!Counting(read) || !ObservedComparison.Qualified(details, read)) return false;
            return CanonicalCount(details[0].Cells[0].ProtectedObserved);
        }

        //◆ The one canonical spelling of a count: "0", or a nonzero leading digit then digits, all ASCII, with
        //◆  no sign, space or separator, and representable as a nonnegative Int32. Parsed by this rule rather
        //◆  than by a culture-sensitive conversion, so the admitted set is the same on every host.
        //◆ The same rule answers both sides, deliberately: it says which authored value is a count to ask for,
        //◆  and which observed value is a count that was answered. One spelling, so neither side can be a count
        //◆  the other would not recognise.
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

        //◆ Whether every pattern this request carries compiles. Only flagged positions are asked, so a
        //◆  literal-only request makes no engine call at all, and the cut is read elapsed-first before and
        //◆  after the batch: a budget that ended during validation leaves the patterns unjudged rather than
        //◆  calling a bad one good or a good one bad.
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

        //◆ This observation's own decision for each pattern position: the comparison owner's one pairing says
        //◆  which observed text belongs to each expected value, and only a flagged position that actually read
        //◆  text is evaluated. Every other position stays Undecided, which that owner reads as no match under
        //◆  either polarity rather than as a mismatch.
        //◆ The whole batch shares this operation's one cut: the remaining budget is recomputed for each call so
        //◆  a slow pattern cannot outlive the operation, and the cut and the caller's withdrawal are read
        //◆  elapsed-first before and after each evaluation. Once ended, the rest stays Undecided.
        //◆ undecided answers whether any position this read actually ASKED about came back unestablished. A
        //◆  flagged position whose cell read no text was never asked, so it is not that: it stays the unread
        //◆  cell it already was, under the same law a literal unread cell has.
        //◇ Every slot is Undecided until an evaluation writes it, which is also the enum's own zero value. That
        //◇ matters at the break below: positions after it were never evaluated, and some of them DID read text,
        //◇ so a default that asserted a match would have made them false match evidence.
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
                    //◆ The budget ended before this position was asked, and every position after it is in the
                    //◆  same state: each read text and none of them was evaluated, so this observation did not
                    //◆  establish what the row asked.
                    anyUnestablished = true;
                    break;
                }
                TextPatternDecision answer = _patterns.Decide(expected[at], paired[at],
                    cut.Remaining(_time.GetElapsedTime(cut.EntryTimestamp)));
                if (Ended(cut, cancellation.IsCancellationRequested))
                {
                    //◆ An answer that arrived only after the budget ended is not this operation's own, so it is
                    //◆  withdrawn rather than kept, and the rest stays unevaluated.
                    anyUnestablished = true;
                    break;
                }
                decisions[at] = answer;
                if (answer == TextPatternDecision.Undecided) anyUnestablished = true;
            }
            undecided = anyUnestablished;
            return ImmutableArray.Create(decisions);
        }

        //◆ Whether this operation's own cut has ended, elapsed first, or the caller withdrew.
        private bool Ended(MonotonicCut cut, bool withdrawn)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), withdrawn) != CutEnd.None;
        }

        //◆ Whether this request states any pattern at all.
        private static bool Patterned(PerformRequest request)
        {
            ImmutableArray<bool> flags = request.ExpectedPatternFlags;
            if (flags.IsDefault) return false;
            for (int at = 0; at < flags.Length; at++) if (flags[at]) return true;
            return false;
        }

        //◆ Whether this selection asks the fixed text predicate rather than selecting a value.
        private static bool Probe(BrowserReadSelection read)
        {
            return read != null && (read.Kind == BrowserReadKind.TextProbeFull
                || read.Kind == BrowserReadKind.TextProbePartial);
        }

        //◆ Nothing for the predicate to ask for: absent, empty, or only the four characters XML whitespace
        //◆  normalization itself collapses. Char.IsWhiteSpace is deliberately not used, because it would also
        //◆  swallow U+00A0 and every other Unicode space the predicate must keep as real text.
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
            return binding != null && binding.Root != null && !string.IsNullOrEmpty(binding.Root.Identity) && !string.IsNullOrEmpty(binding.ExecutionId);
        }
        private static ImmutableArray<string> Values(PerformRequest request)
        {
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

            internal Course(bool wait, bool counting)
            {
                Wait = wait;
                Counting = counting;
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
            //◆ The last observation asked the engine about a position and the engine established nothing there.
            //◆  Assigned per observation rather than accumulated, because the conclusion is the LAST read's: a
            //◆  poll that was undecided and a later one that decided leave a decided operation.
            internal bool Undecided { get; set; }
            //◆ This request reads a selector count, decided once from its own selection. It is what scopes the
            //◆  three count facts here to that read kind; no other read, action or session path sets them.
            internal bool Counting { get; }
            //◆ The LAST attempted read established a count this operation may conclude from. False until an
            //◆  attempt does, so an expiry before registration or before the first read has it false with
            //◆  nothing to undo; assigned per attempt, never accumulated. Observe states the rule.
            internal bool CountObserved { get; set; }
            //◆ The LAST attempted read of a counting request ended in a definite provider failure, which is a
            //◆  settled inability to observe rather than any answer about the count. Observe states the rule.
            internal bool CountUnobservable { get; set; }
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
