//◆ Scope: Check ordered frozen fake selection and literal host permission without making a browser no-leak claim.
using System.Collections.Immutable;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Xunit;

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    public sealed class ResponseProfilesUnitTest
    {
        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.ResponseProfiles@1
        //◇   Fact: File order selects a fake before any host grant; an ungranted request is denied, never live.
        [Fact]
        public void Match_UsesFirstMethodAndUrlMatch_BeforeLiteralHostGrants_AndDeniesEverythingUnmatched()
        {
            var broad = Response("first", "GET", "https://api.example/data", true);
            var exact = Response("second", "GET", "https://api.example/data/one", false);
            var profile = new ResponseProfile("sample", "json-hash", "snapshot-hash",
                ImmutableArray.Create("api.example"), ImmutableArray.Create(broad, exact));
            ProfileRouteAnswer match = ResponseProfileMatching.Choose(profile, "GET", exact.Url, "api.example");
            Assert.Equal(ProfileRoute.Fake, match.Route);
            Assert.Same(broad, match.Response);
            Assert.Equal(ProfileRoute.Live,
                ResponseProfileMatching.Choose(profile, "POST", exact.Url, "api.example").Route);
            Assert.Equal(ProfileRoute.Live,
                ResponseProfileMatching.Choose(profile, "GET", "https://api.example:9443/other", "api.example").Route);
            Assert.Equal(ProfileRoute.Denied,
                ResponseProfileMatching.Choose(profile, "GET", "https://api.example.attacker/other", "api.example.attacker").Route);
            Assert.Equal(ProfileRoute.Denied,
                ResponseProfileMatching.Choose(profile, "GET", "https://other.example/data", "other.example").Route);
            Assert.Equal(ProfileRoute.Denied, ResponseProfileMatching.Choose(profile, "GET", null, null).Route);
            Assert.Equal(ProfileRoute.Unprofiled, ResponseProfileMatching.Choose(null, "GET", exact.Url, "api.example").Route);
            var exactOnly = new ResponseProfile("sample", "json-hash", "snapshot-hash",
                ImmutableArray<string>.Empty, ImmutableArray.Create(exact));
            Assert.Same(exact, ResponseProfileMatching.Choose(exactOnly, "GET", exact.Url, "api.example").Response);
            Assert.Equal(ProfileRoute.Denied,
                ResponseProfileMatching.Choose(exactOnly, "POST", exact.Url, "api.example").Route);
            Assert.Equal(ProfileRoute.Denied,
                ResponseProfileMatching.Choose(exactOnly, "GET", exact.Url + "?extra=1", "api.example").Route);
        }

        private static ProfileResponse Response(string id, string method, string url, bool prefix)
        { return new ProfileResponse(id, method, url, prefix, 200, "text/plain", ImmutableArray.Create((byte)1), "body-hash", 0); }
    }
}
