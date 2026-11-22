//◆ Scope: Describe frozen response identities and distinguish configured mock answers from permitted live traffic.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal static class ResponseProfileEvidence
    {
        internal static ImmutableArray<CommandDetail> Frozen(ResponseProfile profile)
        {
            string identity = "response-profile:" + profile.Name;
            var details = new CommandDetail[3 + profile.Responses.Length];
            details[0] = Detail(identity, null, "frozen");
            details[1] = Detail("source-sha256:" + profile.SourceSha256, identity, "identity");
            details[2] = Detail("snapshot-sha256:" + profile.SnapshotDigest, identity, "identity");
            for (int at = 0; at < profile.Responses.Length; at++)
            {
                ResponseProfileRule rule = profile.Responses[at];
                details[3 + at] = Detail("body-sha256:" + rule.Id + ":" + rule.BodySha256, identity, "identity");
            }
            return ImmutableArray.Create(details);
        }

        internal static CommandDetail Origin(ResponseProfile profile, ResponseProfileRouteAnswer answer,
            bool statusObserved)
        {
            if (profile == null) return null;
            string origin = answer == null || answer.Route == ResponseProfileRoute.Denied && statusObserved
                ? "unattributed" : answer.Route == ResponseProfileRoute.Fake ? "mock"
                : answer.Route == ResponseProfileRoute.Live ? "permitted-live" : "denied";
            return Detail("response-profile:" + profile.Name
                + (answer == null || answer.Response == null ? "" : ":rule:" + answer.Response.Id), null,
                origin + (statusObserved ? "-status-observed" : "-no-status"));
        }

        internal static ImmutableArray<CommandDetail> WithOrigin(CommandDetail root, CommandDetail origin)
        {
            return origin == null ? ImmutableArray.Create(root) : ImmutableArray.Create(root,
                new CommandDetail(origin.Identity, root.Identity, origin.Stage, origin.Observation,
                    origin.Observed, origin.Cells));
        }

        private static CommandDetail Detail(string identity, string parent, string stage)
        { return new CommandDetail(identity, parent, stage, Disposition.Observed, null,
            ImmutableArray<ComparisonCell>.Empty); }
    }
}
