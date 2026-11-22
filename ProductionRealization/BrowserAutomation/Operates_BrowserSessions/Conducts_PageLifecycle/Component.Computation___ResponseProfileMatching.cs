//◆ Scope: Select the first frozen fake or an explicit host grant, with no fallback for an unmatched request.
using System;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal static class ResponseProfileMatching
    {
        //◆ Precondition: Method, absolute HTTP(S) URL and host already use the loader/provider's canonical spelling.
        //◆ Invariant:    A host grant covers all its paths and ports. A fake on that host is an answer, not a promise
        //◆               that the granted backend is unreachable through another browser path.
        internal static ProfileRouteAnswer Choose(ResponseProfile profile, string method, string url, string host)
        {
            if (profile == null) return new ProfileRouteAnswer(ProfileRoute.Unprofiled, null);
            if (string.IsNullOrEmpty(method) || string.IsNullOrEmpty(url) || string.IsNullOrEmpty(host))
                return new ProfileRouteAnswer(ProfileRoute.Denied, null);
            foreach (ProfileResponse response in profile.Responses)
                if (string.Equals(method, response.Method, StringComparison.Ordinal)
                    && (response.Prefix ? url.StartsWith(response.Url, StringComparison.Ordinal)
                        : string.Equals(url, response.Url, StringComparison.Ordinal)))
                    return new ProfileRouteAnswer(ProfileRoute.Fake, response);
            foreach (string allowed in profile.LiveHosts)
                if (string.Equals(host, allowed, StringComparison.Ordinal))
                    return new ProfileRouteAnswer(ProfileRoute.Live, null);
            return new ProfileRouteAnswer(ProfileRoute.Denied, null);
        }
    }
}
