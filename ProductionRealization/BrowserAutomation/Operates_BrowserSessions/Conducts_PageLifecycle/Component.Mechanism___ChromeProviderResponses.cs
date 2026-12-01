//◆ Scope: Own frozen context response routes, their delayed callbacks and native submission closure.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Microsoft.Playwright;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal sealed partial class ChromeProvider
    {
        private readonly ResponsePolicy _responses;
        private readonly IResponseProfileAddresses _responseAddresses;
        private readonly List<ResponseScope> _responseScopes = new List<ResponseScope>();
        private ResponseProfile _responseProfile;
        private const int MaximumOperationBodyBytes = 256 * 1024;
        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);
        private Dictionary<ResponseProfileRule, byte[]> _responseBodies;
        private bool _responseOperations;
        private bool _responseAdmissionClosed;

        private bool PrepareResponses(ResponseProfile profile)
        {
            lock (_gate)
            {
                if (_responseAdmissionClosed || _retired) return false;
                if (_responseProfile != null) return ReferenceEquals(profile, _responseProfile);
                if (profile == null) return true;
                if (_responses == null || _responseAddresses == null || _driverCreated) return false;
            }
            var bodies = new Dictionary<ResponseProfileRule, byte[]>();
            foreach (ResponseProfileRule rule in profile.Responses) bodies.Add(rule, rule.Body.ToArray());
            lock (_gate)
            {
                if (_responseAdmissionClosed || _retired) return false;
                if (_responseProfile != null) return ReferenceEquals(profile, _responseProfile);
                _responseProfile = profile;
                _responseBodies = bodies;
                _responseOperations = profile.Responses.Any(rule => rule.Operation != null);
                return true;
            }
        }

        //◆ Invariant:    Close decisions and synchronous native submissions share the provider gate. Cancel outside
        //◆               it; no grace, await, body conversion or new foreground join belongs to this observation.
        public ResponsePolicyClosure CloseResponsePolicy()
        {
            ResponseScope[] scopes;
            ResponsePolicyClosure reading;
            lock (_gate)
            {
                _responseAdmissionClosed = true;
                reading = _responses == null
                    ? new ResponsePolicyClosure(ResponsePolicyClosureKind.Unprofiled, null) : _responses.Close();
                scopes = _evidenceCallbacksClosed ? new ResponseScope[0] : _responseScopes.ToArray();
                if (scopes.Length != 0) _callbacks++;
                foreach (ResponseScope scope in scopes) scope.Closed = true;
            }
            try { foreach (ResponseScope scope in scopes) scope.Cancel.Cancel(); }
            finally { if (scopes.Length != 0) ExitCallback(); }
            return reading;
        }

        private ProviderStatus InstallResponses(IBrowserContext context, SessionRef session, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (_responseProfile == null) return ProviderStatus.Done;
            var scope = new ResponseScope(context);
            lock (_gate)
            {
                if (_retired || _responseAdmissionClosed) { scope.Cancel.Dispose(); return ProviderStatus.Failed; }
                _responseScopes.Add(scope);
            }
            context.Close += (sender, args) => CloseResponseContext(context);
            Task routes = Run(() => context.RouteAsync("**/*", (Func<IRoute, Task>)(route => Routed(scope, session, route))));
            Ended ended = Await(routes, cut, cancellation);
            if (ended != Ended.Completed) return ended == Ended.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown;
            if (routes.Status != TaskStatus.RanToCompletion) return ProviderStatus.Failed;
            Task sockets = Run(() => context.RouteWebSocketAsync("**/*", socket => DenySocket(scope, socket)));
            ended = Await(sockets, cut, cancellation);
            return ended != Ended.Completed ? ended == Ended.Expired ? ProviderStatus.Expired : ProviderStatus.Unknown
                : sockets.Status == TaskStatus.RanToCompletion ? ProviderStatus.Done : ProviderStatus.Failed;
        }

        //◆ Invariant:    The callback count owns the whole handler, including MEGA's delay. Only each submitted SDK
        //◆               call uses Run and its driver-exit rule. A refused or cancelled callback submits nothing.
        private async Task Routed(ResponseScope scope, SessionRef session, IRoute route)
        {
            if (!EnterEvidenceCallback()) return;
            try
            {
                ResponseProfileAddress address = _responseAddresses.Parse(route.Request.Url);
                string method = route.Request.Method;
                string operation = _responseOperations ? RequestOperation(route.Request.PostDataBuffer) : null;
                ObservationTime observed = ResponseTime();
                ResponseProfileRouteAnswer answer;
                lock (_gate)
                {
                    if (scope.Closed || _responseAdmissionClosed) return;
                    answer = _responses.Choose(session, method, address, operation, observed, out ResponsePolicyFault first);
                    if (first != null) RecordResponseFaultLocked(first);
                }
                if (answer.Route == ResponseProfileRoute.Fake && answer.Response.DelayMilliseconds != 0)
                    await _time.Delay(TimeSpan.FromMilliseconds(answer.Response.DelayMilliseconds), scope.Token)
                        .ConfigureAwait(false);
                RouteFulfillOptions options = answer.Route != ResponseProfileRoute.Fake ? null
                    : new RouteFulfillOptions { Status = answer.Response.Status,
                        BodyBytes = _responseBodies[answer.Response],
                        Headers = answer.Response.Headers.ToDictionary(header => header.Name, header => header.Value) };
                Task submitted;
                lock (_gate)
                {
                    if (scope.Closed || _responseAdmissionClosed) return;
                    submitted = answer.Route == ResponseProfileRoute.Fake ? Run(() => route.FulfillAsync(options))
                        : answer.Route == ResponseProfileRoute.Live ? Run(() => route.ContinueAsync())
                        : Run(() => route.AbortAsync("blockedbyclient"));
                }
                await submitted.ConfigureAwait(false);
            }
            catch (OperationCanceledException) { }
            catch (Exception) { lock (_gate) if (!scope.Closed && !_responseAdmissionClosed) _responses.Unestablished(); }
            finally { ExitCallback(); }
        }

        //◆ Precondition: Hold the provider gate inside the already counted route callback.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Charge the first denial to the existing session-text budget.
        //◇   Because:    Optional detail needs the same bounds, sequence and acknowledgement as console diagnostics;
        //◇               its own kind and the required failed ending remain separate facts.
        private void RecordResponseFaultLocked(ResponsePolicyFault fault)
        {
            bool attached = false;
            foreach (SdkPage page in _pages)
                if (page.DiagnosticsAttachedFor(fault.Session)) { attached = true; break; }
            if (!attached) return;
            bool accounted = false;
            try
            {
                string address = fault.Address;
                if (address != null)
                {
                    int query = address.IndexOf('?'), fragment = address.IndexOf('#');
                    int end = query < 0 ? fragment : fragment < 0 ? query : Math.Min(query, fragment);
                    if (end >= 0) address = address.Substring(0, end);
                }
                string kept = Bounded((fault.Method ?? "[method unavailable]") + " "
                    + (address ?? "[address unavailable]"), out int omitted);
                RetainSessionDiagnosticLocked(fault.Session, "response-profile.denied", kept, omitted,
                    fault.Observed, out accounted);
            }
            catch (Exception)
            {
                if (accounted) _consoleWindow.MarkUncertain();
                else _consoleWindow.ConsoleUnprocessed();
            }
        }

        private void DenySocket(ResponseScope scope, IWebSocketRoute socket)
        {
            if (!EnterEvidenceCallback()) return;
            try
            {
                lock (_gate)
                {
                    if (scope.Closed || _responseAdmissionClosed) return;
                    Run(() => socket.CloseAsync(new WebSocketRouteCloseOptions { Code = 1008,
                        Reason = "response profile does not admit WebSockets" }));
                }
            }
            finally { ExitCallback(); }
        }

        private void CloseResponseContext(IBrowserContext context)
        {
            ResponseScope scope;
            lock (_gate)
            {
                scope = _responseScopes.Find(item => ReferenceEquals(item.Context, context));
                if (scope == null || scope.Closed || _evidenceCallbacksClosed) return;
                scope.Closed = true;
                _callbacks++;
            }
            try { scope.Cancel.Cancel(); }
            finally { ExitCallback(); }
        }

        private ObservationTime ResponseTime()
        {
            try { return _observation.ReadClock()?.Observed; }
            catch (Exception) { return null; }
        }

        private void CloseResponseContexts()
        {
            ResponseScope[] scopes;
            lock (_gate) scopes = _responseScopes.ToArray();
            foreach (ResponseScope scope in scopes) CloseResponseContext(scope.Context);
        }

        //◆ Invariant:    Matching for a carried origin never grants permission or relatches a fault. It describes
        //◆               the immutable configuration of the exact request whose status the SDK actually observed.
        //◆               Without its body, a request that an operation rule could decide is unattributed.
        private CommandDetail ResponseOrigin(string method, string address, bool statusObserved, bool configured = true)
        {
            if (_responseProfile == null) return null;
            return ResponseProfileEvidence.Origin(_responseProfile,
                ResponseProfileMatching.AttributeWithoutBody(_responseProfile, method, _responseAddresses.Parse(address)),
                statusObserved, configured);
        }

        private CommandDetail ResponseOrigin(string method, string address, string operation, bool statusObserved,
            bool configured)
        {
            if (_responseProfile == null) return null;
            return ResponseProfileEvidence.Origin(_responseProfile,
                ResponseProfileMatching.Choose(_responseProfile, method, _responseAddresses.Parse(address), operation),
                statusObserved, configured);
        }

        //◆ Invariant:    A body parsed for matching is at most 256 KiB; obtaining the SDK buffer precedes that check.
        //◆               Only strict UTF-8 throughout, forming a JSON object with exactly one top-level string
        //◆               operationName, names an operation. Any other body, including absent, larger, malformed,
        //◆               batched or nested, names none.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Read the one top-level name; never parse the query document or its variables.
        //◇   Because:    The rule distinguishes operations sharing one address. A query parser would add a second
        //◇               reading of the document that no consumer needs.
        private static string RequestOperation(byte[] body)
        {
            if (body == null || body.Length == 0 || body.Length > MaximumOperationBodyBytes) return null;
            try
            {
                //◇ CiteReliedOnFact:
                //◇   Source:     The raw 0xFF twin in ResponseProfileBrowserUnitTest on the pinned System.Text.Json.
                //◇   Fact:       Parsing accepts malformed UTF-8 inside a string value it never decodes.
                StrictUtf8.GetCharCount(body);
                using (JsonDocument document = JsonDocument.Parse(body))
                {
                    if (document.RootElement.ValueKind != JsonValueKind.Object) return null;
                    string name = null;
                    int names = 0;
                    foreach (JsonProperty property in document.RootElement.EnumerateObject())
                        if (property.NameEquals("operationName") && ++names == 1
                            && property.Value.ValueKind == JsonValueKind.String)
                            name = property.Value.GetString();
                    return names == 1 ? name : null;
                }
            }
            catch (DecoderFallbackException) { return null; }
            catch (JsonException) { return null; }
            catch (InvalidOperationException) { return null; }
        }

        private bool ResponseFaulted()
        { return _responses != null && _responses.ReadFault() != null; }

        //◆ Precondition: Evidence admission closed atomically with zero acting callbacks and SDK work.
        private void DisposeResponseScopes()
        {
            lock (_gate)
            {
                foreach (ResponseScope scope in _responseScopes) scope.Cancel.Dispose();
                _responseScopes.Clear();
            }
        }

        private sealed class ResponseScope
        {
            internal ResponseScope(IBrowserContext context)
            { Context = context; Cancel = new CancellationTokenSource(); Token = Cancel.Token; }
            internal readonly IBrowserContext Context;
            internal readonly CancellationTokenSource Cancel;
            internal readonly CancellationToken Token;
            internal bool Closed;
        }
    }
}
