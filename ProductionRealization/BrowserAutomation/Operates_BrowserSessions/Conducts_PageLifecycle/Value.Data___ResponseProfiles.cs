//◆ Scope: Carry frozen response-profile inputs and closed route decisions without native handles or SDK objects.
using System.Collections.Immutable;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal sealed class ResponseProfile
    {
        internal ResponseProfile(string name, string sourceSha256, string snapshotDigest,
            ImmutableArray<string> liveHosts, ImmutableArray<ResponseProfileRule> responses)
        {
            Name = name; SourceSha256 = sourceSha256; SnapshotDigest = snapshotDigest;
            LiveHosts = liveHosts; Responses = responses;
        }
        internal string Name { get; }
        internal string SourceSha256 { get; }
        internal string SnapshotDigest { get; }
        internal ImmutableArray<string> LiveHosts { get; }
        internal ImmutableArray<ResponseProfileRule> Responses { get; }
    }

    internal sealed class ResponseProfileRule
    {
        internal ResponseProfileRule(string id, string method, string url, bool prefix, string operation, int status,
            ImmutableArray<ResponseProfileHeader> headers, ImmutableArray<byte> body, string bodySha256, int delayMilliseconds)
        {
            Id = id; Method = method; Url = url; Prefix = prefix; Operation = operation; Status = status; Headers = headers;
            Body = body; BodySha256 = bodySha256; DelayMilliseconds = delayMilliseconds;
        }
        internal string Id { get; }
        internal string Method { get; }
        internal string Url { get; }
        internal bool Prefix { get; }
        //◆ Invariant: Null admits any request body; a name admits only that exact top-level JSON operation name.
        internal string Operation { get; }
        internal int Status { get; }
        internal ImmutableArray<ResponseProfileHeader> Headers { get; }
        internal ImmutableArray<byte> Body { get; }
        internal string BodySha256 { get; }
        internal int DelayMilliseconds { get; }
    }

    internal sealed class ResponseProfileHeader
    {
        internal ResponseProfileHeader(string name, string value) { Name = name; Value = value; }
        internal string Name { get; }
        internal string Value { get; }
    }

    internal sealed class ResponseProfileAddress
    {
        internal ResponseProfileAddress(string url, string host, bool credentials, bool fragment)
        { Url = url; Host = host; Credentials = credentials; Fragment = fragment; }
        internal string Url { get; }
        internal string Host { get; }
        internal bool Credentials { get; }
        internal bool Fragment { get; }
    }

    internal enum ResponseProfileRoute { Fake, Live, Denied }
    internal sealed class ResponseProfileRouteAnswer
    {
        internal ResponseProfileRouteAnswer(ResponseProfileRoute route, ResponseProfileRule response)
        { Route = route; Response = response; }
        internal ResponseProfileRoute Route { get; }
        internal ResponseProfileRule Response { get; }
    }

    internal enum ResponseProfileReadStatus { Frozen, Refused, Unavailable, Expired, Cancelled }
    internal sealed class ResponseProfileReadAnswer
    {
        internal ResponseProfileReadAnswer(ResponseProfileReadStatus status, ResponseProfile profile, string reason)
        { Status = status; Profile = profile; Reason = reason; }
        internal ResponseProfileReadStatus Status { get; }
        internal ResponseProfile Profile { get; }
        internal string Reason { get; }
    }
}
