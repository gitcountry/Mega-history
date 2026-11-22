//◆ Scope: Check ordered frozen fake selection and literal host permission without making a browser no-leak claim.
using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Microsoft.Extensions.Time.Testing;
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

        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.ResponseProfiles@1
        //◇   Fact: Frozen bytes and digests survive edits; a later read observes them without changing the first.
        [Fact]
        public void Read_FreezesInlineAndFileBodiesHeadersAndDigests_AndRetirementClosesFurtherAdmission()
        {
            ResponseProfileFileCase.Run(files =>
            {
                files.Text("body.txt", "original");
                string declaration = Rule("one", "\"bodyFile\":\"body.txt\"", ",\"delayMs\":15,\"headers\":{\"Content-Type\":\"text/plain\"}")
                    + "," + Rule("two", "\"body\":\"inline\"");
                files.Text("sample.json", Profile(declaration, "\"api.example\""));
                ResponseProfileFiles reader = files.Reader(TimeProvider.System);
                ProfileReadAnswer read = reader.Read(files.Root, "sample", Cut(TimeProvider.System), CancellationToken.None);
                Assert.Equal(ProfileReadStatus.Frozen, read.Status);
                Assert.Equal("api.example", Assert.Single(read.Profile.LiveHosts));
                ProfileResponse first = read.Profile.Responses[0];
                Assert.Equal("original", System.Text.Encoding.UTF8.GetString(first.Body.ToArray()));
                Assert.Equal("inline", System.Text.Encoding.UTF8.GetString(read.Profile.Responses[1].Body.ToArray()));
                Assert.Equal("text/plain", Assert.Single(first.Headers).Value);
                Assert.Equal(15, first.DelayMilliseconds);
                Assert.Equal(64, first.BodySha256.Length);
                Assert.Equal(64, read.Profile.SourceSha256.Length);
                files.Text("body.txt", "changed");
                ProfileReadAnswer later = reader.Read(files.Root, "sample", Cut(TimeProvider.System), CancellationToken.None);
                Assert.Equal(ProfileReadStatus.Frozen, later.Status);
                Assert.Equal(read.Profile.SourceSha256, later.Profile.SourceSha256);
                Assert.NotEqual(read.Profile.SnapshotDigest, later.Profile.SnapshotDigest);
                Assert.NotEqual(first.BodySha256, later.Profile.Responses[0].BodySha256);
                Assert.Equal("original", System.Text.Encoding.UTF8.GetString(first.Body.ToArray()));
                Assert.True(reader.Retire(Cut(TimeProvider.System), CancellationToken.None));
                Assert.Equal(ProfileReadStatus.Refused,
                    reader.Read(files.Root, "sample", Cut(TimeProvider.System), CancellationToken.None).Status);
            });
        }

        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.ResponseProfiles@1
        //◇   Fact: Invalid or unsupported configuration supplies no partially permissive profile.
        [Fact]
        public void Read_RefusesUnknownDuplicateEscapingAndProtocolChangingInput_WithoutAPartialSnapshot()
        {
            ResponseProfileFileCase.Run(files =>
            {
                ResponseProfileFiles reader = files.Reader(TimeProvider.System);
                foreach (string invalid in new[]
                {
                    Profile(Rule("one", "\"body\":\"\\ud800\"")),
                    "{\"version\":1,\"liveHosts\":[],\"rules\":[],\"\\ud800\":0}",
                    Profile(Rule("one", "\"body\":\"\""), "\"*.example\""),
                    Profile(Rule("one", "\"body\":\"\""), "\"host,EXCLUDE other\""),
                    Profile(Rule("one", "\"body\":\"\""), "\"[::1]\""),
                    Profile(Rule("one", "\"body\":\"\""), "\"127.1\""),
                    Profile(Rule("one", "\"bodyFile\":\"../outside\"")),
                    Profile(Rule("one", "\"bodyFile\":\"C:/outside\"")),
                    Profile(Rule("one", "\"bodyFile\":\"body:stream\"")),
                    Profile(Rule("one", "\"body\":\"\",\"bodyFile\":\"body\"")),
                    Profile(Rule("one", "\"body\":\"\"", ",\"status\":200")),
                    Profile(Rule("one", "\"body\":\"\"", ",\"surprise\":true")),
                    Profile(Rule("one", "\"body\":\"\"", ",\"headers\":{\"X-One\":\"1\",\"x-one\":\"2\"}")),
                    Profile(Rule("one", "\"body\":\"\"", ",\"headers\":{\"Content-Length\":\"0\"}")),
                    Profile(Rule("one", "\"body\":\"\"", ",\"headers\":{\"X-One\":\"line\\r\\nnext\"}")),
                    Profile(Rule("one", "\"body\":\"\"").Replace("200", "302")),
                    Profile(Rule("one", "\"body\":\"x\"").Replace("200", "204")),
                    Profile(Rule("one", "\"body\":\"\"").Replace("\"GET\"", "\"get\"")),
                    Profile(Rule("one", "\"body\":\"\"").Replace("200", "\"200\"")),
                    Profile(Rule("one", "\"body\":\"\"", ",\"delayMs\":60001")),
                    Profile(Rule("one", "\"body\":\"\"", ",\"delayMs\":-1")),
                    Profile(Rule("one", "\"body\":\"\"").Replace("https://api.example/data", "https://u:p@api.example/data")),
                    Profile(Rule("one", "\"body\":\"\"").Replace("https://api.example/data", "https://api.example/data#part")),
                    Profile(Rule("one", "\"body\":\"\"").Replace("https://api.example/data", "file:///body")),
                    Profile(Rule("one", "\"body\":\"\"") + "," + Rule("one", "\"body\":\"\"")),
                    "{\"version\":1,\"version\":1,\"liveHosts\":[],\"rules\":[]}",
                    "{\"version\":1,\"liveHosts\":[]}"
                })
                {
                    files.Text("sample.json", invalid);
                    ProfileReadAnswer answer = reader.Read(files.Root, "sample", Cut(TimeProvider.System), CancellationToken.None);
                    Assert.Equal(ProfileReadStatus.Refused, answer.Status);
                    Assert.Null(answer.Profile);
                    Assert.NotEmpty(answer.Reason);
                }
                files.Bytes("sample.json", new byte[] { 0xff, 0xfe, 0x00 });
                Assert.Equal(ProfileReadStatus.Refused,
                    reader.Read(files.Root, "sample", Cut(TimeProvider.System), CancellationToken.None).Status);
                files.Text("sample.json", Profile(""));
                foreach (string name in new[] { "../sample", "sample.json", "bad,name", "", "a/b" })
                    Assert.Equal(ProfileReadStatus.Refused,
                        reader.Read(files.Root, name, Cut(TimeProvider.System), CancellationToken.None).Status);
                Assert.Equal(ProfileReadStatus.Frozen,
                    reader.Read(files.Root, "sample", Cut(TimeProvider.System), CancellationToken.None).Status);
            });
        }

        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.ResponseProfiles@1
        //◇   Fact: File and aggregate byte bounds refuse before an unbounded payload allocation or partial snapshot.
        [Fact]
        public void Read_EnforcesJsonAndTotalBodyBounds_AndRecoversForTheNextValidRead()
        {
            ResponseProfileFileCase.Run(files =>
            {
                ResponseProfileFiles reader = files.Reader(TimeProvider.System);
                files.Sized("sample.json", 256 * 1024 + 1);
                Assert.Equal(ProfileReadStatus.Refused,
                    reader.Read(files.Root, "sample", Cut(TimeProvider.System), CancellationToken.None).Status);
                files.Text("sample.json", Profile(Rule("one", "\"bodyFile\":\"large\"")));
                files.Sized("large", 16 * 1024 * 1024);
                Assert.Equal(ProfileReadStatus.Refused,
                    reader.Read(files.Root, "sample", Cut(TimeProvider.System), CancellationToken.None).Status);
                files.Text("sample.json", Profile(Rule("one", "\"body\":\"healthy\"")));
                Assert.Equal(ProfileReadStatus.Frozen,
                    reader.Read(files.Root, "sample", Cut(TimeProvider.System), CancellationToken.None).Status);
            });
        }

        //◇ CiteReliedOnFact:
        //◇   Source: Windows.FileOplock@1
        //◇   Fact: A signalled native open remains owned while held; a late return cannot establish frozen bytes.
        [Fact]
        public void Read_HeldNativeOpenKeepsRetirementOwed_ThenExpiresWithoutPublishingAndReleasesItsHandle()
        {
            ResponseProfileFileCase.Run(files =>
            {
                var time = new FakeTimeProvider();
                string path = files.Text("sample.json", Profile(Rule("one", "\"body\":\"healthy\"")));
                var hold = files.Hold(path);
                ResponseProfileFiles reader = files.Reader(time);
                using (var cancellation = new CancellationTokenSource())
                {
                    MonotonicCut cut = Cut(time);
                    var call = files.Begin(() => reader.Read(files.Root, "sample", cut, cancellation.Token));
                    Assert.True(hold.WaitBreak(TimeSpan.FromSeconds(5)), "the real profile open did not reach the native hold");
                    Assert.False(call.IsCompleted);
                    time.Advance(TimeSpan.FromSeconds(11));
                    cancellation.Cancel();
                    Assert.False(reader.Retire(Cut(time), CancellationToken.None));
                    hold.Close();
                    Assert.True(call.Wait(TimeSpan.FromSeconds(10)), "the released read did not join");
                    Assert.Equal(ProfileReadStatus.Expired, call.Result.Status);
                    Assert.Null(call.Result.Profile);
                    Assert.True(reader.Retire(Cut(time), CancellationToken.None));
                    ResponseProfileFiles healthy = files.Reader(time);
                    Assert.Equal(ProfileReadStatus.Frozen,
                        healthy.Read(files.Root, "sample", Cut(time), CancellationToken.None).Status);
                }
            });
        }

        private static string Profile(string rules, string hosts = "")
        { return "{\"version\":1,\"liveHosts\":[" + hosts + "],\"rules\":[" + rules + "]}"; }
        private static string Rule(string id, string body, string extra = "")
        { return "{\"id\":\"" + id + "\",\"method\":\"GET\",\"url\":\"https://api.example/data\",\"status\":200," + body + extra + "}"; }
        private static MonotonicCut Cut(TimeProvider time)
        { return new MonotonicCut(time.GetTimestamp(), TimeSpan.FromSeconds(10)); }
        private static ProfileResponse Response(string id, string method, string url, bool prefix)
        { return new ProfileResponse(id, method, url, prefix, 200,
            ImmutableArray<ProfileHeader>.Empty, ImmutableArray.Create((byte)1), "body-hash", 0); }
    }
}
