//◆ Scope: Carry frozen response-profile inputs and closed route decisions without native handles or SDK objects.
using System.Collections.Immutable;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal sealed class ResponseProfile
    {
        internal ResponseProfile(string name, string sourceSha256, string snapshotDigest,
            ImmutableArray<string> liveHosts, ImmutableArray<ProfileResponse> responses)
        {
            Name = name; SourceSha256 = sourceSha256; SnapshotDigest = snapshotDigest;
            LiveHosts = liveHosts; Responses = responses;
        }
        internal string Name { get; }
        internal string SourceSha256 { get; }
        internal string SnapshotDigest { get; }
        internal ImmutableArray<string> LiveHosts { get; }
        internal ImmutableArray<ProfileResponse> Responses { get; }
    }

    internal sealed class ProfileResponse
    {
        internal ProfileResponse(string id, string method, string url, bool prefix, int status,
            ImmutableArray<ProfileHeader> headers, ImmutableArray<byte> body, string bodySha256, int delayMilliseconds)
        {
            Id = id; Method = method; Url = url; Prefix = prefix; Status = status; Headers = headers;
            Body = body; BodySha256 = bodySha256; DelayMilliseconds = delayMilliseconds;
        }
        internal string Id { get; }
        internal string Method { get; }
        internal string Url { get; }
        internal bool Prefix { get; }
        internal int Status { get; }
        internal ImmutableArray<ProfileHeader> Headers { get; }
        internal ImmutableArray<byte> Body { get; }
        internal string BodySha256 { get; }
        internal int DelayMilliseconds { get; }
    }

    internal sealed class ProfileHeader
    {
        internal ProfileHeader(string name, string value) { Name = name; Value = value; }
        internal string Name { get; }
        internal string Value { get; }
    }

    internal enum ProfileRoute { Unprofiled, Fake, Live, Denied }
    internal sealed class ProfileRouteAnswer
    {
        internal ProfileRouteAnswer(ProfileRoute route, ProfileResponse response)
        { Route = route; Response = response; }
        internal ProfileRoute Route { get; }
        internal ProfileResponse Response { get; }
    }

    internal enum ProfileReadStatus { Frozen, Refused, Unavailable, Expired, Cancelled }
    internal sealed class ProfileReadAnswer
    {
        internal ProfileReadAnswer(ProfileReadStatus status, ResponseProfile profile, string reason)
        { Status = status; Profile = profile; Reason = reason; }
        internal ProfileReadStatus Status { get; }
        internal ResponseProfile Profile { get; }
        internal string Reason { get; }
    }
}
