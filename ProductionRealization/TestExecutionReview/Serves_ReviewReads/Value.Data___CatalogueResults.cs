//◆ Scope: Carry selected result facts, reported page elapsed time and the provenance of inputs and evidence.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public enum CatalogueOutcome { None, Pass, Fail, Skip, Skeleton, Flaky, Broken }
    public enum CatalogueResultStanding { Established, NoResult, Unmapped, Contradictory, Incomplete }
    public enum CatalogueInputRole { Homes, Definitions, Results, Source, Rules, Selection }

    public sealed class CatalogueResult
    {
        public CatalogueResult(string run, DateTimeOffset? observedAt, string rawOutcome, CatalogueOutcome outcome,
            string message, ImmutableArray<CatalogueAttempt> attempts, CatalogueEvidenceLink evidence,
            string attemptLabel = null, TerminalSnapshot nativeTerminal = null, int? reportedPageElapsedMilliseconds = null)
        {
            Run = run; ObservedAt = observedAt; RawOutcome = rawOutcome; Outcome = outcome;
            Message = message; Attempts = attempts; Evidence = evidence; AttemptLabel = attemptLabel;
            NativeTerminal = nativeTerminal;
            ReportedPageElapsedMilliseconds = reportedPageElapsedMilliseconds;
        }
        public string Run { get; }
        public DateTimeOffset? ObservedAt { get; }
        public string RawOutcome { get; }
        public CatalogueOutcome Outcome { get; }
        public string Message { get; }
        public ImmutableArray<CatalogueAttempt> Attempts { get; }
        public CatalogueEvidenceLink Evidence { get; }
        public string AttemptLabel { get; }
        public TerminalSnapshot NativeTerminal { get; }
        public int? ReportedPageElapsedMilliseconds { get; }
    }

    public sealed class CatalogueAttempt
    {
        public CatalogueAttempt(int ordinal, string rawOutcome, string message)
        { Ordinal = ordinal; RawOutcome = rawOutcome; Message = message; }
        public int Ordinal { get; }
        public string RawOutcome { get; }
        public string Message { get; }
    }

    //◆ Invariant: A native binding points to review, not to evidence availability or artifact qualification.
    public sealed class CatalogueEvidenceLink
    {
        public CatalogueEvidenceLink(ExecutionBinding nativeBinding, string externalUri)
        { NativeBinding = nativeBinding; ExternalUri = externalUri; }
        public ExecutionBinding NativeBinding { get; }
        public string ExternalUri { get; }
    }

    public sealed class CatalogueInput
    {
        public CatalogueInput(string home, CatalogueInputRole role, string path, long? length, string sha256,
            string sourceVersion, DateTimeOffset? observedAt, string note)
        {
            Home = home; Role = role; Path = path; Length = length; Sha256 = sha256;
            SourceVersion = sourceVersion; ObservedAt = observedAt; Note = note;
        }
        public string Home { get; }
        public CatalogueInputRole Role { get; }
        public string Path { get; }
        public long? Length { get; }
        public string Sha256 { get; }
        public string SourceVersion { get; }
        public DateTimeOffset? ObservedAt { get; }
        public string Note { get; }
    }
}
