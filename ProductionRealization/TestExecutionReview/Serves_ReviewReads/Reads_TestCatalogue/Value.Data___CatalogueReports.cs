//◆ Scope: Carry bounded report identities, outcome elements, attempt facts and reported page elapsed time.
using System;
using System.Collections.Immutable;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    internal sealed class CatalogueReportedCase
    {
        internal CatalogueReportedCase(string container, string className, string member, string file,
            int firstLine, int lastLine, string sourceHash, bool skeleton, bool hasResult, bool contradictory,
            string rawOutcome, string message, ImmutableArray<CatalogueAttempt> attempts, int? assertions = null,
            int declarationLine = 0, int? reportedPageElapsedMilliseconds = null)
        {
            Container = container; ClassName = className; Member = member; File = file;
            FirstLine = firstLine; LastLine = lastLine; DeclarationLine = declarationLine;
            SourceHash = sourceHash; Skeleton = skeleton;
            HasResult = hasResult; Contradictory = contradictory; RawOutcome = rawOutcome;
            Message = message; Attempts = attempts; Assertions = assertions;
            ReportedPageElapsedMilliseconds = reportedPageElapsedMilliseconds;
        }
        internal string Container { get; }
        internal string ClassName { get; }
        internal string Member { get; }
        internal string File { get; }
        internal int FirstLine { get; }
        internal int LastLine { get; }
        internal int DeclarationLine { get; }
        internal string SourceHash { get; }
        internal bool Skeleton { get; }
        internal bool HasResult { get; }
        internal bool Contradictory { get; }
        internal string RawOutcome { get; }
        internal string Message { get; }
        internal ImmutableArray<CatalogueAttempt> Attempts { get; }
        internal int? Assertions { get; }
        internal int? ReportedPageElapsedMilliseconds { get; }
    }

    internal sealed class CatalogueParsedReport
    {
        internal CatalogueParsedReport(ImmutableArray<CatalogueReportedCase> cases, string version,
            string scope, string reason, string run = null, DateTimeOffset? observedAt = null, bool capacity = false)
        { Cases = cases; Version = version; Scope = scope; Reason = reason; Run = run; ObservedAt = observedAt; Capacity = capacity; }
        internal ImmutableArray<CatalogueReportedCase> Cases { get; }
        internal string Version { get; }
        internal string Scope { get; }
        internal string Reason { get; }
        internal string Run { get; }
        internal DateTimeOffset? ObservedAt { get; }
        internal bool Capacity { get; }
    }

    internal sealed class CatalogueProjection
    {
        internal CatalogueProjection(CatalogueOutcome outcome, CatalogueResultStanding standing)
        { Outcome = outcome; Standing = standing; }
        internal CatalogueOutcome Outcome { get; }
        internal CatalogueResultStanding Standing { get; }
    }
}
