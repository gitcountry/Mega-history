//◆ Scope: Submit an admitted session request and retain only its latest timely answer under page ownership.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Microsoft.Playwright;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal sealed partial class ChromeProvider
    {
        private sealed partial class SdkPage
        {
            private const int MaximumServerBodyBytes = 256 * 1024;
            private ServerAnswer _serverAnswer;

            private sealed class ServerAnswer
            {
                internal ServerAnswer(HttpStatusCheckFacts facts, byte[] body, bool bodyOverBound = false)
                {
                    Facts = facts;
                    BodyOverBound = bodyOverBound || body != null && body.Length > MaximumServerBodyBytes;
                    Body = BodyOverBound ? null : body;
                }
                internal HttpStatusCheckFacts Facts { get; }
                internal byte[] Body { get; }
                internal bool BodyOverBound { get; }
            }

            //◆ Invariant: The caller alone can publish the answer. Late tasks only observe and dispose their response.
            private ProviderOperationOutcome SendServerRequest(ServerRequestMethod method, string path, string body,
                string admissionId, MonotonicCut cut, CancellationToken cancellation)
            {
                if (!HttpStatusCheck.RootedPath(path) || path.Length > 1 && path[1] == '/'
                    || method < ServerRequestMethod.Get || method > ServerRequestMethod.Delete
                    || string.IsNullOrEmpty(admissionId))
                    return Outcome(ProviderOperationStatus.Failed, false, "server-send:invalid-request");
                if (!string.IsNullOrEmpty(body) && (body.Length > 8192
                    || method == ServerRequestMethod.Get || method == ServerRequestMethod.Head || !ValidServerJson(body)))
                    return Outcome(ProviderOperationStatus.Failed, false, "server-send:invalid-json");
                if (!Address(_page.Url, out string origin, out _)
                    || !Address(origin + path, out string joinedOrigin, out _)
                    || !string.Equals(origin, joinedOrigin, StringComparison.Ordinal))
                    return Outcome(ProviderOperationStatus.Failed, false, "server-send:origin");

                string address = origin + path;
                string name = method.ToString().ToUpperInvariant();
                string operation = _owner._responseOperations && !string.IsNullOrEmpty(body)
                    ? RequestOperation(Encoding.UTF8.GetBytes(body)) : null;
                ResponseProfileRouteAnswer choice = null;
                if (_owner._responseProfile != null)
                {
                    ResponseProfileAddress parsed = _owner._responseAddresses.Parse(address);
                    lock (_owner._gate)
                        choice = _owner._responseAdmissionClosed
                            ? new ResponseProfileRouteAnswer(ResponseProfileRoute.Denied, null)
                            : _owner._responses.Choose(_diagnosticSession, name, parsed, operation, null, out _);
                    if (choice.Route == ResponseProfileRoute.Denied)
                        return Outcome(ProviderOperationStatus.Failed, false, "server-send:profile-denied");
                    if (choice.Route == ResponseProfileRoute.Fake)
                    {
                        ResponseProfileRule rule = choice.Response;
                        _owner.Pause(TimeSpan.FromMilliseconds(rule.DelayMilliseconds), cut, cancellation);
                        bool overBound = rule.Body.Length > MaximumServerBodyBytes;
                        var facts = new HttpStatusCheckFacts(origin, rule.Status,
                            ResponseProfileEvidence.Origin(_owner._responseProfile, choice, true), admissionId);
                        var local = new ServerAnswer(facts, overBound ? null : rule.Body.ToArray(), overBound);
                        return EstablishServerAnswer(local, false, cut, cancellation);
                    }
                }

                Task<ServerAnswer> sending = _owner.Run(() => FetchServer(name, address, origin, body, operation, admissionId,
                    cut, cancellation));
                ReadFault(sending);
                Ended ended = _owner.Await(sending, cut, cancellation);
                if (ended != Ended.Completed) Unsettled(sending);
                if (ended == Ended.Expired) return Outcome(ProviderOperationStatus.Expired, false, "server-send:expired");
                if (ended == Ended.Cancelled)
                    return Outcome(ProviderOperationStatus.CompletionUnknown, false, "server-send:withdrawn");
                if (sending.Status != TaskStatus.RanToCompletion)
                    return Outcome(ProviderOperationStatus.CompletionUnknown, false, "server-send:unestablished");
                return EstablishServerAnswer(sending.Result, true, cut, cancellation);
            }

            private ProviderOperationOutcome EstablishServerAnswer(ServerAnswer answer, bool delivered,
                MonotonicCut cut, CancellationToken cancellation)
            {
                lock (_owner._gate)
                {
                    Ended admitted = _owner.Admitted(cut, cancellation);
                    if (admitted == Ended.Expired)
                        return Outcome(ProviderOperationStatus.Expired, delivered, "server-send:expired");
                    if (admitted != Ended.Completed || _closing || _contextClosed
                        || _owner._responseAdmissionClosed || _owner.ResponseFaulted())
                        return Outcome(ProviderOperationStatus.CompletionUnknown, delivered, "server-send:unestablished");
                    if (answer.Facts.Status < 100 || answer.Facts.Status > 599)
                        return Outcome(ProviderOperationStatus.CompletionUnknown, delivered, "server-send:no-status");
                    _serverAnswer = answer;
                    string code = answer.BodyOverBound ? "server-send:body-too-large"
                        : answer.Body == null ? "server-send:body-unavailable" : "server-send:answered";
                    return Outcome(ProviderOperationStatus.Completed, delivered, code, checkedStatus: answer.Facts);
                }
            }

            private ProviderOperationOutcome ObserveServerAnswer(AnswerSchemaCapture schema, MonotonicCut cut,
                CancellationToken cancellation)
            {
                ServerAnswer answer;
                lock (_owner._gate) answer = _serverAnswer;
                HttpStatusCheckFacts facts = answer?.Facts;
                if (facts != null && schema != null)
                {
                    AnswerSchemaVerdict verdict;
                    //◆ Invariant: A third-party evaluation or binding failure establishes no comparison.
                    try { verdict = EvaluateAnswer(answer, schema); }
                    catch (Exception error) when (!(error is OutOfMemoryException))
                    { verdict = new AnswerSchemaVerdict(AnswerSchemaStatus.EvaluationUnavailable, schema.Sha256); }
                    facts = new HttpStatusCheckFacts(facts.Origin, facts.Status, facts.ResponseProfile,
                        facts.ServerAdmissionId, verdict);
                }
                //◆ Invariant: Evaluation leaves the gate free. Only the same still-admitted answer may be observed.
                lock (_owner._gate)
                {
                    ProviderOperationStatus admitted = Admitted(cut, cancellation);
                    if (admitted != ProviderOperationStatus.Completed)
                        return Outcome(admitted, false, "server-answer:cut-ended");
                    if (!ReferenceEquals(answer, _serverAnswer) || _closing || _contextClosed)
                        facts = null;
                    return Outcome(ProviderOperationStatus.Completed, false, "server-answer:observed",
                        checkedStatus: facts);
                }
            }

            private async Task<ServerAnswer> FetchServer(string method, string address, string origin, string body,
                string operation, string admissionId, MonotonicCut cut, CancellationToken cancellation)
            {
                Task<IAPIResponse> sending;
                lock (_owner._gate)
                {
                    if (_owner.Admitted(cut, cancellation) != Ended.Completed || _closing || _contextClosed
                        || _owner._responseAdmissionClosed || _owner.ResponseFaulted())
                        throw new OperationCanceledException();
                    var options = new APIRequestContextOptions
                    {
                        Method = method, MaxRedirects = 0, MaxRetries = 0,
                        Timeout = _owner.Milliseconds(cut), FailOnStatusCode = false
                    };
                    if (!string.IsNullOrEmpty(body))
                    {
                        options.Data = body;
                        options.Headers = new[] { new KeyValuePair<string, string>("Content-Type", "application/json") };
                    }
                    sending = _context.APIRequest.FetchAsync(address, options);
                }
                IAPIResponse response = await sending.ConfigureAwait(false);
                try
                {
                    byte[] bytes = null;
                    if (_owner.Admitted(cut, cancellation) == Ended.Completed)
                    {
                        try { bytes = await response.BodyAsync().ConfigureAwait(false); }
                        catch (PlaywrightException) { }
                    }
                    return new ServerAnswer(new HttpStatusCheckFacts(origin, response.Status,
                        _owner.ResponseOrigin(method, address, operation, true, false), admissionId),
                        bytes);
                }
                finally { await response.DisposeAsync().ConfigureAwait(false); }
            }

            private static bool ValidServerJson(string body)
            {
                try
                {
                    byte[] bytes = new UTF8Encoding(false, true).GetBytes(body);
                    using (JsonDocument.Parse(bytes)) return true;
                }
                catch (JsonException) { return false; }
                catch (EncoderFallbackException) { return false; }
            }
        }
    }
}
