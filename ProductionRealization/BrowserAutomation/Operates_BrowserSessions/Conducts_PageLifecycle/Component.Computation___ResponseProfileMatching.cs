//◆ Scope: Select the first frozen fake or an explicit host grant, with no fallback for an unmatched request.
using System;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal static class ResponseProfileMatching
    {
        //◆ Precondition: Address is the common mechanism's paired canonical HTTP(S) address and host.
        //◆ Invariant:    A host grant covers all its paths and ports. A fake on that host is an answer, not a promise
        //◆               that the granted backend is unreachable through another browser path.
        internal static ResponseProfileRouteAnswer Choose(ResponseProfile profile, string method, ResponseProfileAddress address)
        {
            if (profile == null || string.IsNullOrEmpty(method) || address == null)
                return new ResponseProfileRouteAnswer(ResponseProfileRoute.Denied, null);
            foreach (ResponseProfileRule response in profile.Responses)
                if (string.Equals(method, response.Method, StringComparison.Ordinal)
                    && (response.Prefix ? address.Url.StartsWith(response.Url, StringComparison.Ordinal)
                        : string.Equals(address.Url, response.Url, StringComparison.Ordinal)))
                    return new ResponseProfileRouteAnswer(ResponseProfileRoute.Fake, response);
            foreach (string allowed in profile.LiveHosts)
                if (string.Equals(address.Host, allowed, StringComparison.Ordinal))
                    return new ResponseProfileRouteAnswer(ResponseProfileRoute.Live, null);
            return new ResponseProfileRouteAnswer(ResponseProfileRoute.Denied, null);
        }
    }
}
