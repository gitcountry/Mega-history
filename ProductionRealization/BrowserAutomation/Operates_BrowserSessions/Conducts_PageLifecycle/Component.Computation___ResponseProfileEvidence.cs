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
            return ImmutableArray.Create(Detail(identity, null, "frozen"),
                Detail("source-sha256:" + profile.SourceSha256, identity, "identity"),
                Detail("snapshot-sha256:" + profile.SnapshotDigest, identity, "identity"));
        }

        internal static CommandDetail Origin(ResponseProfile profile, ResponseProfileRouteAnswer answer,
            bool statusObserved, bool configured = false)
        {
            if (profile == null) return null;
            if (answer == null) return Detail("response-profile:" + profile.Name, null, "unattributed");
            if (answer.Route == ResponseProfileRoute.Denied && statusObserved)
                return Detail("response-profile:" + profile.Name, null, "status-observed-despite-denied-configuration");
            string origin = answer.Route == ResponseProfileRoute.Fake ? "mock"
                : answer.Route == ResponseProfileRoute.Live ? "permitted-live" : "denied";
            return Detail("response-profile:" + profile.Name
                + (answer == null || answer.Response == null ? "" : ":rule:" + answer.Response.Id), null,
                (configured ? "configured-" : "") + origin + (statusObserved ? "-status-observed" : "-no-status"));
        }

        internal static ImmutableArray<CommandDetail> WithOrigin(CommandDetail root, CommandDetail origin,
            CommandDetail compared = null)
        {
            if (origin == null) return compared == null ? ImmutableArray.Create(root) : ImmutableArray.Create(root, compared);
            var attributed = new CommandDetail(origin.Identity, root.Identity, origin.Stage, origin.Observation,
                origin.Observed, origin.Cells);
            return compared == null ? ImmutableArray.Create(root, attributed) : ImmutableArray.Create(root, attributed, compared);
        }

        private static CommandDetail Detail(string identity, string parent, string stage)
        { return new CommandDetail(identity, parent, stage, Disposition.Observed, null,
            ImmutableArray<ComparisonCell>.Empty); }
    }
}
