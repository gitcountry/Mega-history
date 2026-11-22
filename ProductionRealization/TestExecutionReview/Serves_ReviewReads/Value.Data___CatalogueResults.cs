//◆ Scope: Keep native result words, supported attempt history, source comparison and input/evidence provenance.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public enum CatalogueOutcome { None, Pass, Fail, Skip, Skeleton, Flaky, Broken }
    public enum CatalogueResultStanding { Established, NoResult, Unmapped, Contradictory, Incomplete }
    public enum CatalogueVersionMatch { Same, Different, Unknown }

    public sealed class CatalogueRunResult
    {
        public CatalogueRunResult(string run, string sourceVersion, CatalogueVersionMatch versionMatch,
            DateTimeOffset? observedAt, string rawOutcome, CatalogueOutcome outcome,
            CatalogueResultStanding standing, ImmutableArray<CatalogueAttempt> attempts, CatalogueEvidenceLink evidence)
        {
            Run = run; SourceVersion = sourceVersion; VersionMatch = versionMatch; ObservedAt = observedAt;
            RawOutcome = rawOutcome; Outcome = outcome; Standing = standing; Attempts = attempts; Evidence = evidence;
        }
        public string Run { get; }
        public string SourceVersion { get; }
        public CatalogueVersionMatch VersionMatch { get; }
        public DateTimeOffset? ObservedAt { get; }
        public string RawOutcome { get; }
        public CatalogueOutcome Outcome { get; }
        public CatalogueResultStanding Standing { get; }
        public ImmutableArray<CatalogueAttempt> Attempts { get; }
        public CatalogueEvidenceLink Evidence { get; }
    }

    public sealed class CatalogueAttempt
    {
        public CatalogueAttempt(int ordinal, string rawOutcome, CatalogueOutcome outcome,
            DateTimeOffset? startedAt, DateTimeOffset? endedAt, string message)
        { Ordinal = ordinal; RawOutcome = rawOutcome; Outcome = outcome; StartedAt = startedAt; EndedAt = endedAt; Message = message; }
        public int Ordinal { get; }
        public string RawOutcome { get; }
        public CatalogueOutcome Outcome { get; }
        public DateTimeOffset? StartedAt { get; }
        public DateTimeOffset? EndedAt { get; }
        public string Message { get; }
    }

    //◆ Invariant: A native binding points to review; it does not authorize importing media from an external URI.
    public sealed class CatalogueEvidenceLink
    {
        public CatalogueEvidenceLink(ExecutionBinding nativeBinding, string externalUri, string label)
        { NativeBinding = nativeBinding; ExternalUri = externalUri; Label = label; }
        public ExecutionBinding NativeBinding { get; }
        public string ExternalUri { get; }
        public string Label { get; }
    }

    public sealed class CatalogueInput
    {
        public CatalogueInput(string home, string role, string path, long? length, string sha256,
            string sourceVersion, DateTimeOffset? observedAt, string note)
        {
            Home = home; Role = role; Path = path; Length = length; Sha256 = sha256;
            SourceVersion = sourceVersion; ObservedAt = observedAt; Note = note;
        }
        public string Home { get; }
        public string Role { get; }
        public string Path { get; }
        public long? Length { get; }
        public string Sha256 { get; }
        public string SourceVersion { get; }
        public DateTimeOffset? ObservedAt { get; }
        public string Note { get; }
    }
}
