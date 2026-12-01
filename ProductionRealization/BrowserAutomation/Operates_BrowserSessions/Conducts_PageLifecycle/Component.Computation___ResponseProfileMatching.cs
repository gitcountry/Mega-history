//◆ Scope: Select the first frozen fake or an explicit host grant, with no fallback for an unmatched request.
using System;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal static class ResponseProfileMatching
    {
        //◆ Precondition: Address is the common mechanism's paired canonical HTTP(S) address and host. Operation is
        //◆               the provider's bounded read of the request body's top-level operation name, or null.
        //◆ Invariant:    A host grant covers all its paths and ports. A fake on that host is an answer, not a promise
        //◆               that the granted backend is unreachable through another browser path. An operation rule
        //◆               answers only its exact name; every other request continues in file order.
        internal static ResponseProfileRouteAnswer Choose(ResponseProfile profile, string method, ResponseProfileAddress address,
            string operation)
        { return Match(profile, method, address, operation, true); }

        //◆ BoundInference:
        //◆   From:       A null answer.
        //◆   Warrants:   An operation rule on this method and address is reached before any other match, so a request
        //◆               whose body was not read is credited to no rule.
        internal static ResponseProfileRouteAnswer AttributeWithoutBody(ResponseProfile profile, string method,
            ResponseProfileAddress address)
        { return Match(profile, method, address, null, false); }

        private static ResponseProfileRouteAnswer Match(ResponseProfile profile, string method, ResponseProfileAddress address,
            string operation, bool bodyRead)
        {
            if (profile == null || string.IsNullOrEmpty(method) || address == null)
                return new ResponseProfileRouteAnswer(ResponseProfileRoute.Denied, null);
            foreach (ResponseProfileRule response in profile.Responses)
                if (string.Equals(method, response.Method, StringComparison.Ordinal)
                    && (response.Prefix ? address.Url.StartsWith(response.Url, StringComparison.Ordinal)
                        : string.Equals(address.Url, response.Url, StringComparison.Ordinal)))
                {
                    if (response.Operation == null || string.Equals(operation, response.Operation, StringComparison.Ordinal))
                        return new ResponseProfileRouteAnswer(ResponseProfileRoute.Fake, response);
                    if (!bodyRead) return null;
                }
            foreach (string allowed in profile.LiveHosts)
                if (string.Equals(address.Host, allowed, StringComparison.Ordinal))
                    return new ResponseProfileRouteAnswer(ResponseProfileRoute.Live, null);
            return new ResponseProfileRouteAnswer(ResponseProfileRoute.Denied, null);
        }
    }
}
