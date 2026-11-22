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
            ProfileReadAnswer prior;
            Assert.Equal(ProfileRoute.Denied, disabled.Choose(Session(1), "GET", "https://api.example/", "api.example", null).Route);
            Assert.Equal(ProfileSelection.Disabled, disabled.Select(null, out prior));
            Assert.Null(prior);
            Assert.Equal(ProfileSelection.Refused, disabled.Select("sample", out prior));
            Assert.Equal(ProfileRoute.Unprofiled, disabled.Choose(Session(1), "GET", "https://api.example/", "api.example", null).Route);
            Assert.Equal(ResponsePolicyClosureKind.Unprofiled, disabled.Close().Kind);

            var selected = new ResponsePolicy();
            Assert.Equal(ProfileSelection.Load, selected.Select("sample", out prior));
            Assert.Equal(ProfileSelection.Pending, selected.Select(null, out prior));
            var original = Snapshot("first");
            selected.Capture(original);
            Assert.Equal(ProfileSelection.Ready, selected.Select("sample", out prior));
            Assert.Same(original, prior);
            selected.Capture(Snapshot("later-file-edit"));
            Assert.Equal(ProfileSelection.Ready, selected.Select(null, out prior));
            Assert.Same(original, prior);
            Assert.Equal(ProfileSelection.Refused, selected.Select("other", out prior));
            Assert.Equal(ProfileSelection.Refused, selected.Select("Sample", out prior));
            Assert.Equal(ResponsePolicyClosureKind.Closed, selected.Close().Kind);
        }

        [Fact]
        public void Selection_RetainsAFailedRead_RatherThanReopeningAnEditedProfileForALaterSession()
        {
            var policy = new ResponsePolicy();
            ProfileReadAnswer prior;
            Assert.Equal(ProfileSelection.Load, policy.Select("sample", out prior));
            var failure = new ProfileReadAnswer(ProfileReadStatus.Refused, null, "invalid profile");
            policy.Capture(failure);
            Assert.Equal(ProfileSelection.Ready, policy.Select(null, out prior));
            Assert.Same(failure, prior);
            policy.Capture(Snapshot("now-valid"));
            Assert.Equal(ProfileSelection.Ready, policy.Select("sample", out prior));
            Assert.Same(failure, prior);
        }

        [Fact]
        public void Closure_RetainsTheFirstDeniedRequestsOwnSession_AndDoesNotPromiseItsSdkOutcome()
        {
            var policy = new ResponsePolicy();
            ProfileReadAnswer prior;
            policy.Select("sample", out prior);
            policy.Capture(Snapshot("frozen"));
            SessionRef first = Session(1), second = Session(2);
            Assert.Equal(ProfileRoute.Live, policy.Choose(first, "GET", "https://api.example/", "api.example", null).Route);
            Assert.Equal(ProfileRoute.Denied, policy.Choose(first, "GET", "https://other.example/a", "other.example", null).Route);
            Assert.Equal(ProfileRoute.Denied, policy.Choose(second, "POST", "https://last.example/b", "last.example", null).Route);
            ResponsePolicyClosure closed = policy.Close();
            Assert.Equal(ResponsePolicyClosureKind.Fault, closed.Kind);
            Assert.Same(first, closed.FirstFault.Session);
            Assert.Equal("GET", closed.FirstFault.Method);
            Assert.Equal("https://other.example/a", closed.FirstFault.Address);
            Assert.Null(closed.FirstFault.Observed);
            Assert.Same(closed, policy.Close());
            Assert.Equal(ProfileRoute.Denied, policy.Choose(second, "GET", "https://api.example/", "api.example", null).Route);
            Assert.Same(closed, policy.Close());
            Assert.Equal(ProfileSelection.Refused, policy.Select(null, out prior));
        }

        [Fact]
        public void Closure_DuringAReadStaysUnestablished_AndALateSnapshotCannotReopenItsAdmission()
        {
            var policy = new ResponsePolicy();
            ProfileReadAnswer prior;
            Assert.Equal(ProfileSelection.Load, policy.Select("sample", out prior));
            ResponsePolicyClosure closed = policy.Close();
            Assert.Equal(ResponsePolicyClosureKind.Unestablished, closed.Kind);
            policy.Capture(Snapshot("late"));
            Assert.Same(closed, policy.Close());
            Assert.Equal(ProfileSelection.Refused, policy.Select("sample", out prior));
            Assert.Equal(ProfileRoute.Denied, policy.Choose(Session(1), "GET", "https://api.example/", "api.example", null).Route);
            Assert.Null(closed.FirstFault);
        }

        private static SessionRef Session(int occurrence)
        { return new SessionRef("execution", "session-" + occurrence, occurrence); }
        private static ProfileReadAnswer Snapshot(string digest)
        { return new ProfileReadAnswer(ProfileReadStatus.Frozen, new ResponseProfile("sample", "json-hash", digest,
            ImmutableArray.Create("api.example"), ImmutableArray<ProfileResponse>.Empty), null); }
    }
}
