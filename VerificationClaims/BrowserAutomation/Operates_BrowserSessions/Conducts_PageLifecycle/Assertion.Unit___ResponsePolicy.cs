//◆ Scope: Check immutable execution selection and closed policy facts without claiming native submission exclusion.
using System.Collections.Immutable;
using Mega.BrowserAutomation.Operates_BrowserSessions;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    public sealed class ResponsePolicyUnitTest
    {
        [Fact]
        public void Selection_FreezesDisabledOrOneNamedSnapshot_AndCannotSwitchOrReloadWithinTheExecution()
        {
            var disabled = new ResponsePolicy();
            ResponseProfileReadAnswer prior;
            Assert.Equal(ResponseProfileRoute.Denied, Observe(disabled, Session(1), "GET", "https://api.example/").Route);
            Assert.Equal(ResponseProfileSelection.Disabled, disabled.Select(null, out prior));
            Assert.Null(prior);
            Assert.Equal(ResponseProfileSelection.Refused, disabled.Select("sample", out prior));
            Assert.Equal(ResponseProfileRoute.Denied, Observe(disabled, Session(1), "GET", "https://api.example/").Route);
            Assert.Equal(ResponsePolicyClosureKind.Unprofiled, disabled.Close().Kind);

            var selected = new ResponsePolicy();
            Assert.Equal(ResponseProfileSelection.Load, selected.Select("sample", out prior));
            Assert.Equal(ResponseProfileSelection.Pending, selected.Select(null, out prior));
            var original = Snapshot("first");
            selected.Capture(original);
            Assert.Equal(ResponseProfileSelection.Ready, selected.Select("sample", out prior));
            Assert.Same(original, prior);
            selected.Capture(Snapshot("later-file-edit"));
            Assert.Equal(ResponseProfileSelection.Ready, selected.Select(null, out prior));
            Assert.Same(original, prior);
            Assert.Equal(ResponseProfileSelection.Refused, selected.Select("other", out prior));
            Assert.Equal(ResponseProfileSelection.Refused, selected.Select("Sample", out prior));
            Assert.Equal(ResponsePolicyClosureKind.Closed, selected.Close().Kind);
        }

        [Fact]
        public void Selection_RetainsAFailedRead_RatherThanReopeningAnEditedProfileForALaterSession()
        {
            var policy = new ResponsePolicy();
            ResponseProfileReadAnswer prior;
            Assert.Equal(ResponseProfileSelection.Load, policy.Select("sample", out prior));
            var failure = new ResponseProfileReadAnswer(ResponseProfileReadStatus.Refused, null, "invalid profile");
            policy.Capture(failure);
            Assert.Equal(ResponseProfileSelection.Refused, policy.Select(null, out prior));
            Assert.Same(failure, prior);
            policy.Capture(Snapshot("now-valid"));
            Assert.Equal(ResponseProfileSelection.Refused, policy.Select("sample", out prior));
            Assert.Same(failure, prior);
            Assert.Equal(ResponsePolicyClosureKind.Unestablished, policy.Close().Kind);
        }

        [Fact]
        public void Closure_RetainsTheFirstDeniedRequestsOwnSession_AndDoesNotPromiseItsSdkOutcome()
        {
            var policy = new ResponsePolicy();
            ResponseProfileReadAnswer prior;
            policy.Select("sample", out prior);
            policy.Capture(Snapshot("frozen"));
            SessionRef first = Session(1), second = Session(2);
            Assert.Equal(ResponseProfileRoute.Live, Observe(policy, first, "GET", "https://api.example/").Route);
            Assert.Equal(ResponseProfileRoute.Denied,
                Observe(policy, first, "GET", "https://user:password@other.example/a").Route);
            Assert.Equal(ResponseProfileRoute.Denied, Observe(policy, second, "POST", "https://last.example/b").Route);
            Assert.Equal(ResponseProfileRoute.Denied, Observe(policy, second, "GET", "https://api.example/").Route);
            Assert.Equal(ResponseProfileSelection.Refused, policy.Select(null, out prior));
            ResponsePolicyClosure closed = policy.Close();
            Assert.Equal(ResponsePolicyClosureKind.Fault, closed.Kind);
            Assert.Same(first, closed.FirstFault.Session);
            Assert.Equal("GET", closed.FirstFault.Method);
            Assert.Null(closed.FirstFault.Address);
            Assert.Null(closed.FirstFault.Observed);
            Assert.Same(closed, policy.Close());
            Assert.Equal(ResponseProfileRoute.Denied, Observe(policy, second, "GET", "https://api.example/").Route);
            Assert.Same(closed, policy.Close());
            Assert.Equal(ResponseProfileSelection.Refused, policy.Select(null, out prior));
        }

        [Fact]
        public void Closure_DuringAReadStaysUnestablished_AndALateSnapshotCannotReopenItsAdmission()
        {
            Assert.Equal(ResponsePolicyClosureKind.Unestablished, default(ResponsePolicyClosureKind));
            Assert.Equal(ResponsePolicyClosureKind.Unestablished,
                new BrowserInterveneAnswer(BrowserInterveneStatus.NothingOutstanding, null).ResponsePolicy.Kind);
            Assert.Equal(ResponsePolicyClosureKind.Unestablished,
                new BrowserInterveneAnswer(BrowserInterveneStatus.NothingOutstanding, null, null).ResponsePolicy.Kind);
            var policy = new ResponsePolicy();
            ResponseProfileReadAnswer prior;
            Assert.Equal(ResponseProfileSelection.Load, policy.Select("sample", out prior));
            ResponsePolicyClosure closed = policy.Close();
            Assert.Equal(ResponsePolicyClosureKind.Unestablished, closed.Kind);
            policy.Capture(Snapshot("late"));
            Assert.Same(closed, policy.Close());
            Assert.Equal(ResponseProfileSelection.Refused, policy.Select("sample", out prior));
            Assert.Equal(ResponseProfileRoute.Denied, Observe(policy, Session(1), "GET", "https://api.example/").Route);
            Assert.Null(closed.FirstFault);
        }

        [Fact]
        public void Closure_UnknownHandlerCompletionCannotBecomeClean_OrReplaceAnObservedDeniedRequest()
        {
            var uncertain = new ResponsePolicy();
            ResponseProfileReadAnswer prior;
            uncertain.Select("sample", out prior);
            uncertain.Capture(Snapshot("frozen"));
            uncertain.Unestablished();
            Assert.Equal(ResponsePolicyClosureKind.Unestablished, uncertain.Close().Kind);

            var denied = new ResponsePolicy();
            denied.Select("sample", out prior);
            denied.Capture(Snapshot("frozen"));
            Observe(denied, Session(1), "GET", "https://other.example/");
            denied.Unestablished();
            ResponsePolicyClosure closed = denied.Close();
            Assert.Equal(ResponsePolicyClosureKind.Fault, closed.Kind);
            denied.Unestablished();
            Assert.Same(closed, denied.Close());
        }

        [Fact]
        public void ChoosingReplies_OffersOnlyTheFaultLatchedByThatCall_AndNeverReoffersItAfterClosure()
        {
            var policy = new ResponsePolicy();
            policy.Select("sample", out _);
            policy.Capture(Snapshot("frozen"));
            var addresses = new ResponseProfileAddresses();
            SessionRef session = Session(1);
            Assert.Equal(ResponseProfileRoute.Live, policy.Choose(session, "GET", addresses.Parse("https://api.example/"),
                null, null, out ResponsePolicyFault absent).Route);
            Assert.Null(absent);
            Assert.Equal(ResponseProfileRoute.Denied, policy.Choose(session, "GET", addresses.Parse("https://other.example/a"),
                null, null, out ResponsePolicyFault first).Route);
            Assert.NotNull(first);
            Assert.Same(session, first.Session);
            foreach (string address in new[] { "https://another.example/", "https://api.example/" })
            {
                Assert.Equal(ResponseProfileRoute.Denied, policy.Choose(Session(2), "POST", addresses.Parse(address),
                    null, null, out absent).Route);
                Assert.Null(absent);
            }
            Assert.Same(first, policy.Close().FirstFault);
            policy.Choose(session, "GET", addresses.Parse("https://api.example/"), null, null, out absent);
            Assert.Null(absent);
        }

        private static ResponseProfileRouteAnswer Observe(ResponsePolicy policy, SessionRef session, string method, string address)
        { return policy.Choose(session, method, new ResponseProfileAddresses().Parse(address), null); }
        private static SessionRef Session(int occurrence)
        { return new SessionRef("execution", "session-" + occurrence, occurrence); }
        private static ResponseProfileReadAnswer Snapshot(string digest)
        { return new ResponseProfileReadAnswer(ResponseProfileReadStatus.Frozen, new ResponseProfile("sample", "json-hash", digest,
            ImmutableArray.Create("api.example"), ImmutableArray<ResponseProfileRule>.Empty), null); }
    }
}
