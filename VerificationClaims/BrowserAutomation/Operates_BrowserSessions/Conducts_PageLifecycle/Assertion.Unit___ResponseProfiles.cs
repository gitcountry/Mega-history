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
            ResponseProfileRouteAnswer match = Choose(profile, "GET", exact.Url);
            Assert.Equal(ResponseProfileRoute.Fake, match.Route);
            Assert.Same(broad, match.Response);
            Assert.Equal(ResponseProfileRoute.Live,
                Choose(profile, "POST", exact.Url).Route);
            Assert.Equal(ResponseProfileRoute.Live,
                Choose(profile, "GET", "https://api.example:9443/other").Route);
            Assert.Equal(ResponseProfileRoute.Denied,
                Choose(profile, "GET", "https://api.example.attacker/other").Route);
            Assert.Equal(ResponseProfileRoute.Denied,
                Choose(profile, "GET", "https://other.example/data").Route);
            Assert.Equal(ResponseProfileRoute.Denied, Choose(profile, "GET", null).Route);
            Assert.Equal(ResponseProfileRoute.Denied, Choose(null, "GET", exact.Url).Route);
            var exactOnly = new ResponseProfile("sample", "json-hash", "snapshot-hash",
                ImmutableArray<string>.Empty, ImmutableArray.Create(exact));
            Assert.Same(exact, Choose(exactOnly, "GET", exact.Url).Response);
            Assert.Equal(ResponseProfileRoute.Denied,
                Choose(exactOnly, "POST", exact.Url).Route);
            Assert.Equal(ResponseProfileRoute.Denied,
                Choose(exactOnly, "GET", exact.Url + "?extra=1").Route);
        }

        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.ResponseProfiles@1
        //◇   Fact: An operation rule answers only its exact operation; any other continues in file order.
        [Fact]
        public void Match_GivesEachOperationOnOneAddressItsOwnRule_AndAnyOtherOperationContinuesInFileOrder()
        {
            const string url = "https://api.example/graphql";
            var orders = Operation("orders", url, "Orders");
            var customer = Operation("customer", url, "Customer");
            var generic = Response("generic", "POST", url, false);
            var profile = Profile(ImmutableArray<string>.Empty, orders, customer, generic);
            Assert.Same(orders, Choose(profile, "POST", url, "Orders").Response);
            Assert.Same(customer, Choose(profile, "POST", url, "Customer").Response);
            foreach (string other in new[] { "Missing", "orders", "Orders ", null })
                Assert.Same(generic, Choose(profile, "POST", url, other).Response);
            Assert.Equal(ResponseProfileRoute.Denied, Choose(profile, "PUT", url, "Orders").Route);
            Assert.Equal(ResponseProfileRoute.Denied, Choose(profile, "POST", url + "/other", "Orders").Route);

            var named = Profile(ImmutableArray<string>.Empty, orders, customer);
            Assert.Equal(ResponseProfileRoute.Denied, Choose(named, "POST", url, "Missing").Route);
            Assert.Equal(ResponseProfileRoute.Denied, Choose(named, "POST", url, null).Route);
            var granted = Profile(ImmutableArray.Create("api.example"), orders, customer);
            Assert.Equal(ResponseProfileRoute.Live, Choose(granted, "POST", url, "Missing").Route);
            Assert.Same(orders, Choose(granted, "POST", url, "Orders").Response);
            Assert.Same(generic, Choose(Profile(ImmutableArray<string>.Empty, generic, orders), "POST", url, "Orders").Response);
        }

        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.ResponseProfiles@1
        //◇   Fact: A label for a request whose body was not read names no rule that an operation could replace.
        [Fact]
        public void Attribute_WithoutTheBody_NamesNoRuleWhereAnOperationCouldDecide_AndMatchesAsBeforeElsewhere()
        {
            const string url = "https://api.example/graphql";
            var orders = Operation("orders", url, "Orders");
            var generic = Response("generic", "POST", url, false);
            var api = Response("api", "GET", "https://api.example/data", false);
            var profile = Profile(ImmutableArray.Create("api.example"), orders, generic, api);
            Assert.Null(Attribute(profile, "POST", url));
            Assert.Same(api, Attribute(profile, "GET", api.Url).Response);
            Assert.Equal(ResponseProfileRoute.Live, Attribute(profile, "POST", "https://api.example/other").Route);
            Assert.Equal(ResponseProfileRoute.Denied, Attribute(profile, "POST", "https://other.example/graphql").Route);
            Assert.Same(generic, Attribute(Profile(ImmutableArray<string>.Empty, generic, orders), "POST", url).Response);
        }

        [Fact]
        public void Match_SharesCanonicalAddressAndHost_WithoutImposingTheAuthoredRuleLimitOnLiveRequests()
        {
            ResponseProfileAddress authored = new ResponseProfileAddresses().Parse("HTTPS://API.EXAMPLE:443/data");
            Assert.Equal("https://api.example/data", authored.Url);
            var rule = Response("one", "GET", authored.Url, false);
            var profile = new ResponseProfile("sample", "json", "snapshot", ImmutableArray.Create("api.example"),
                ImmutableArray.Create(rule));
            Assert.Equal(ResponseProfileRoute.Fake, Choose(profile, "GET", "https://api.example/data").Route);
            string longRequest = "https://api.example/other?query=" + new string('x', 9000);
            Assert.True(longRequest.Length > 4096);
            Assert.Equal(ResponseProfileRoute.Live, Choose(profile, "GET", longRequest).Route);
            Assert.Equal(ResponseProfileRoute.Denied, Choose(profile, "GET", "https://api.example.attacker/data").Route);
            Assert.Equal(ResponseProfileRoute.Denied, Choose(profile, "GET", "file:///data").Route);
            ResponseProfileAddress unicode = new ResponseProfileAddresses().Parse("https://\u00e9xample.test/data?q=\u00e9");
            ResponseProfileAddress ascii = new ResponseProfileAddresses().Parse("https://xn--xample-9ua.test/data?q=%C3%A9");
            Assert.Equal(ascii.Url, unicode.Url);
            Assert.Equal(ascii.Host, unicode.Host);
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
                byte[] json = new System.Text.UTF8Encoding(true).GetPreamble()
                    .Concat(System.Text.Encoding.UTF8.GetBytes(Profile(declaration, "\"api.example\""))).ToArray();
                files.Bytes("sample.json", json);
                ResponseProfileFiles reader = files.Reader(TimeProvider.System);
                ResponseProfileReadAnswer read = reader.Read(files.Root, "sample", Cut(TimeProvider.System), CancellationToken.None);
                Assert.Equal(ResponseProfileReadStatus.Frozen, read.Status);
                Assert.Equal("api.example", Assert.Single(read.Profile.LiveHosts));
                ResponseProfileRule first = read.Profile.Responses[0];
                Assert.Equal("original", System.Text.Encoding.UTF8.GetString(first.Body.ToArray()));
                Assert.Equal("inline", System.Text.Encoding.UTF8.GetString(read.Profile.Responses[1].Body.ToArray()));
                Assert.Equal("text/plain", Assert.Single(first.Headers).Value);
                Assert.Equal(15, first.DelayMilliseconds);
                Assert.Equal(64, first.BodySha256.Length);
                Assert.Equal(64, read.Profile.SourceSha256.Length);
                Assert.Equal(Mega.SharedPrimitives.Computes_ValueDigests.HexText.Sha256Of(json), read.Profile.SourceSha256);
                files.Text("body.txt", "changed");
                ResponseProfileReadAnswer later = reader.Read(files.Root, "sample", Cut(TimeProvider.System), CancellationToken.None);
                Assert.Equal(ResponseProfileReadStatus.Frozen, later.Status);
                Assert.Equal(read.Profile.SourceSha256, later.Profile.SourceSha256);
                Assert.NotEqual(read.Profile.SnapshotDigest, later.Profile.SnapshotDigest);
                Assert.NotEqual(first.BodySha256, later.Profile.Responses[0].BodySha256);
                Assert.Equal("original", System.Text.Encoding.UTF8.GetString(first.Body.ToArray()));
                Assert.True(reader.Retire(Cut(TimeProvider.System), CancellationToken.None));
                Assert.Equal(ResponseProfileReadStatus.Refused,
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
                    Profile(Rule("one", "\"body\":\"\"", ",\"headers\":{\"X-One\":\"\\u00e9\"}")),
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
                    ResponseProfileReadAnswer answer = reader.Read(files.Root, "sample", Cut(TimeProvider.System), CancellationToken.None);
                    Assert.True(answer.Status == ResponseProfileReadStatus.Refused,
                        "expected Refused, got " + answer.Status + " for " + invalid);
                    Assert.Null(answer.Profile);
                    Assert.NotEmpty(answer.Reason);
                }
                files.Bytes("sample.json", new byte[] { 0xff, 0xfe, 0x00 });
                Assert.Equal(ResponseProfileReadStatus.Refused,
                    reader.Read(files.Root, "sample", Cut(TimeProvider.System), CancellationToken.None).Status);
                files.Text("sample.json", Profile(""));
                foreach (string name in new[] { "../sample", "sample.json", "bad,name", "", "a/b" })
                    Assert.Equal(ResponseProfileReadStatus.Refused,
                        reader.Read(files.Root, name, Cut(TimeProvider.System), CancellationToken.None).Status);
                Assert.Equal(ResponseProfileReadStatus.Frozen,
                    reader.Read(files.Root, "sample", Cut(TimeProvider.System), CancellationToken.None).Status);
            });
        }

        //◇ CiteReliedOnFact:
        //◇   Source: MEGA.ResponseProfiles@1
        //◇   Fact: An operation name is part of its rule and snapshot; a malformed one supplies no profile.
        [Fact]
        public void Read_FreezesAnExactOperationNamePerRule_AndRefusesAMalformedOrBodilessOperationRule()
        {
            ResponseProfileFileCase.Run(files =>
            {
                ResponseProfileFiles reader = files.Reader(TimeProvider.System);
                string maximum = "_" + new string('a', 127);
                files.Text("sample.json", Profile(Post("orders", ",\"operationName\":\"Orders\"") + ","
                    + Post("customer", ",\"operationName\":\"" + maximum + "\"") + "," + Post("generic", "")));
                ResponseProfileReadAnswer read = reader.Read(files.Root, "sample", Cut(TimeProvider.System), CancellationToken.None);
                Assert.Equal(ResponseProfileReadStatus.Frozen, read.Status);
                Assert.Equal(new[] { "Orders", maximum, null }, read.Profile.Responses.Select(rule => rule.Operation));
                Assert.Single(read.Profile.Responses.Select(rule => rule.Url).Distinct());
                files.Text("sample.json", Profile(Post("orders", ",\"operationName\":\"Customer\"") + ","
                    + Post("customer", ",\"operationName\":\"" + maximum + "\"") + "," + Post("generic", "")));
                ResponseProfileReadAnswer renamed = reader.Read(files.Root, "sample", Cut(TimeProvider.System), CancellationToken.None);
                Assert.Equal(ResponseProfileReadStatus.Frozen, renamed.Status);
                Assert.NotEqual(read.Profile.SourceSha256, renamed.Profile.SourceSha256);
                Assert.NotEqual(read.Profile.SnapshotDigest, renamed.Profile.SnapshotDigest);
                foreach (string invalid in new[]
                {
                    Post("bad", ",\"operationName\":1"),
                    Post("bad", ",\"operationName\":null"),
                    Post("bad", ",\"operationName\":\"\""),
                    Post("bad", ",\"operationName\":\"Get-Orders\""),
                    Post("bad", ",\"operationName\":\"1Orders\""),
                    Post("bad", ",\"operationName\":\"Orders \""),
                    Post("bad", ",\"operationName\":\"\\u00c9tat\""),
                    Post("bad", ",\"operationName\":\"_" + new string('a', 128) + "\""),
                    Post("bad", ",\"operationName\":\"Orders\"").Replace("\"POST\"", "\"GET\""),
                    Post("bad", ",\"operationName\":\"Orders\"").Replace("\"POST\"", "\"HEAD\"").Replace("\"x\"", "\"\"")
                })
                {
                    files.Text("sample.json", Profile(invalid));
                    ResponseProfileReadAnswer answer = reader.Read(files.Root, "sample", Cut(TimeProvider.System), CancellationToken.None);
                    Assert.True(answer.Status == ResponseProfileReadStatus.Refused,
                        "expected Refused, got " + answer.Status + " for " + invalid);
                    Assert.Null(answer.Profile);
                    Assert.StartsWith("rule bad: ", answer.Reason);
                }
                files.Text("sample.json", Profile(Post("bad", ",\"operationName\":\"A\",\"operationName\":\"B\"")));
                Assert.Equal(ResponseProfileReadStatus.Refused,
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
                Assert.Equal(ResponseProfileReadStatus.Refused,
                    reader.Read(files.Root, "sample", Cut(TimeProvider.System), CancellationToken.None).Status);
                files.Text("sample.json", Profile(Rule("one", "\"bodyFile\":\"large\"")));
                files.Sized("large", 16 * 1024 * 1024);
                Assert.Equal(ResponseProfileReadStatus.Refused,
                    reader.Read(files.Root, "sample", Cut(TimeProvider.System), CancellationToken.None).Status);
                files.Text("sample.json", Profile(Rule("one", "\"body\":\"healthy\"")));
                Assert.Equal(ResponseProfileReadStatus.Frozen,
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
                    Assert.Equal(ResponseProfileReadStatus.Expired, call.Result.Status);
                    Assert.Null(call.Result.Profile);
                    Assert.True(reader.Retire(Cut(time), CancellationToken.None));
                    ResponseProfileFiles healthy = files.Reader(time);
                    Assert.Equal(ResponseProfileReadStatus.Frozen,
                        healthy.Read(files.Root, "sample", Cut(time), CancellationToken.None).Status);
                }
            });
        }

        //◇ CiteReliedOnFact:
        //◇   Source: Windows.DirectoryJunction@1
        //◇   Fact: A lexically contained path can open a handle outside the admitted directory.
        [Fact]
        public void Read_RefusesAnActuallyEscapedOpenedBodyHandle_AndCanReadTheNextContainedBody()
        {
            ResponseProfileFileCase.Run(files =>
            {
                files.OutsideBodyJunction();
                files.Text("sample.json", Profile(Rule("one", "\"bodyFile\":\"escape/payload.txt\"")));
                ResponseProfileFiles reader = files.Reader(TimeProvider.System);
                ResponseProfileReadAnswer refused = reader.Read(files.Root, "sample", Cut(TimeProvider.System), CancellationToken.None);
                Assert.Equal(ResponseProfileReadStatus.Refused, refused.Status);
                Assert.Null(refused.Profile);
                Assert.Contains("opened profile file leaves its real directory", refused.Reason);
                Assert.Contains("rule one:", refused.Reason);
                files.Text("payload.txt", "inside sentinel");
                files.Text("sample.json", Profile(Rule("one", "\"bodyFile\":\"payload.txt\"")));
                ResponseProfileReadAnswer healthy = reader.Read(files.Root, "sample", Cut(TimeProvider.System), CancellationToken.None);
                Assert.Equal(ResponseProfileReadStatus.Frozen, healthy.Status);
                Assert.Equal("inside sentinel", System.Text.Encoding.UTF8.GetString(healthy.Profile.Responses[0].Body.ToArray()));
            });
        }

        private static ResponseProfileRouteAnswer Choose(ResponseProfile profile, string method, string address,
            string operation = null)
        { return ResponseProfileMatching.Choose(profile, method, new ResponseProfileAddresses().Parse(address), operation); }
        private static ResponseProfileRouteAnswer Attribute(ResponseProfile profile, string method, string address)
        { return ResponseProfileMatching.AttributeWithoutBody(profile, method, new ResponseProfileAddresses().Parse(address)); }
        private static ResponseProfile Profile(ImmutableArray<string> hosts, params ResponseProfileRule[] rules)
        { return new ResponseProfile("sample", "json-hash", "snapshot-hash", hosts, ImmutableArray.Create(rules)); }
        private static string Profile(string rules, string hosts = "")
        { return "{\"version\":1,\"liveHosts\":[" + hosts + "],\"rules\":[" + rules + "]}"; }
        private static string Rule(string id, string body, string extra = "")
        { return "{\"id\":\"" + id + "\",\"method\":\"GET\",\"url\":\"https://api.example/data\",\"status\":200," + body + extra + "}"; }
        private static string Post(string id, string extra)
        { return "{\"id\":\"" + id + "\",\"method\":\"POST\",\"url\":\"https://api.example/graphql\",\"status\":200,\"body\":\"x\""
            + extra + "}"; }
        private static MonotonicCut Cut(TimeProvider time)
        { return new MonotonicCut(time.GetTimestamp(), TimeSpan.FromSeconds(10)); }
        private static ResponseProfileRule Response(string id, string method, string url, bool prefix)
        { return new ResponseProfileRule(id, method, url, prefix, null, 200,
            ImmutableArray<ResponseProfileHeader>.Empty, ImmutableArray.Create((byte)1), "body-hash", 0); }
        private static ResponseProfileRule Operation(string id, string url, string operation)
        { return new ResponseProfileRule(id, "POST", url, false, operation, 200,
            ImmutableArray<ResponseProfileHeader>.Empty, ImmutableArray.Create((byte)1), "body-hash", 0); }
    }
}
