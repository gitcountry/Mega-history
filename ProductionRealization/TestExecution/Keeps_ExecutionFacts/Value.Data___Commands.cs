//◆ Scope: Authored command meaning, immutable admission and effect issuance without a transferable writer grant.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public enum CommandIntent { EstablishSession,
            EndSession,
            Navigate,
            SetOperationTimeout,
            ResetOperationTimeout,
            ConfigureViewport,
            ActivateTarget,
            EnterText,
            SelectOption,
            VerifyProperty,
            VerifyCollection,
            WaitCondition,
            ObserveValue,
            SetVerificationPoint,
            //◆ BoundInference:
            //◆   From:       ReplaceText.
            //◆   Warrants:   Focus, select all, delete and type the new contents as one bounded course of real key
            //◆               events.
            //◆               It is neither value assignment nor EnterText's caret insertion.
            ReplaceText,
            //◆ BoundInference:
            //◆   From:       CheckHttpStatus.
            //◆   Warrants:   One read-only GET of one rooted path on the page's own origin, sent once with no
            //◆               redirect, retry, cookie, added header or body, and its answer's status alone.
            //◆               It reads no response body, header or field, and observes nothing the page itself sent.
            CheckHttpStatus,
            SendRequest,
            CheckAnswer,
            WaitUntil,
            PressKey }

    public enum ServerRequestMethod { None, Get, Head, Post, Put, Patch, Delete }

    //◆ Scope: Carry the authored visibility failure target and fixed optional refresh under one wait limit.
    public sealed class WaitUntilOptions
    {
        public const int MinimumMilliseconds = 100;
        public const int MaximumMilliseconds = 110000;
        public const int MinimumRefreshMilliseconds = 1000;
        public const int MaximumTargetLength = 2048;

        public WaitUntilOptions(TimeSpan limit, string failureTarget, TimeSpan? refreshInterval)
        { Limit = limit; FailureTarget = failureTarget; RefreshInterval = refreshInterval; }

        public TimeSpan Limit { get; }
        public string FailureTarget { get; }
        public TimeSpan? RefreshInterval { get; }
    }

    public enum WaitIntent { NotAWait, Neutral, Verification }

    //◆ Invariant:    OrdinalEquals is the default literal comparison. Contains and StartsWith compare ordinal code
    //◆               units, and EqualsAsciiIgnoreCase folds only ASCII A through Z.
    //◆ BoundInference:
    //◆   From:       An authored pattern.
    //◆   Warrants:   The separate expected pattern flag selects its interpretation.
    //◆               No mode is inferred from MatchRule or the expected text.
    public enum MatchRule { OrdinalEquals, Contains, StartsWith, EqualsAsciiIgnoreCase }

    public enum EffectiveClassification { Blocking, ContinuationPermitted, Neutral }

    public enum EffectReason { First, ConclusiveBeforeEffect, ProvenIdempotent }

    //◆ BoundInference:
    //◆   From:       FreshIssued.
    //◆   Warrants:   It permits this exact attempt.
    //◆ BoundInference:
    //◆   From:       ExistingResult or ExistingIssuance.
    //◆   Warrants:   It reports the previously established result or issuance.
    //◆               It authorizes no second effect.
    //◆ BoundInference:
    //◆   From:       Refused, Uncertain, Unavailable, Expired or Cancelled.
    //◆   Warrants:   This ask did not authorize a new effect.
    //◆               It carries no replay authority, no historical absence and no command result.
    public enum IssueStatus { FreshIssued,
            ExistingResult,
            ExistingIssuance,
            Refused,
            Uncertain,
            Unavailable,
            Expired,
            Cancelled }

    public sealed class ProtectedCommandMeaning
    {
        public ProtectedCommandMeaning(
            string authoredId,
            int row,
            CommandIntent intent,
            string originalCommand,
            string originalTarget,
            string group,
            string sessionId,
            string protectedInputDigest,
            WaitIntent waitIntent,
            string page,
            ImmutableArray<string> originalFields,
            string collectionRowKey,
            TimeSpan effectiveTimeout,
            string timeoutSource,
            BrowserReadSelection readSelection,
            bool singleObservation = false,
            MatchRule match = MatchRule.OrdinalEquals,
            bool negated = false,
            ImmutableArray<bool> expectedPatternFlags = default(ImmutableArray<bool>),
            ExpectedRequest expectedRequest = null)
        {
            AuthoredId = authoredId;
            Row = row;
            Intent = intent;
            OriginalCommand = originalCommand;
            OriginalTarget = originalTarget;
            Group = group;
            SessionId = sessionId;
            ProtectedInputDigest = protectedInputDigest;
            WaitIntent = waitIntent;
            Page = page;
            OriginalFields = originalFields;
            CollectionRowKey = collectionRowKey;
            EffectiveTimeout = effectiveTimeout;
            TimeoutSource = timeoutSource;
            ReadSelection = readSelection;
            SingleObservation = singleObservation;
            Match = match;
            Negated = negated;
            ExpectedPatternFlags = expectedPatternFlags;
            ExpectedRequest = expectedRequest;
        }
        public string AuthoredId { get; }
        public int Row { get; }
        public CommandIntent Intent { get; }
        public string OriginalCommand { get; }
        public string OriginalTarget { get; }
        public string Group { get; }
        public string SessionId { get; }
        public string ProtectedInputDigest { get; }
        public WaitIntent WaitIntent { get; }
        public string Page { get; }
        public ImmutableArray<string> OriginalFields { get; }
        public string CollectionRowKey { get; }
        public TimeSpan EffectiveTimeout { get; }
        public string TimeoutSource { get; }
        public BrowserReadSelection ReadSelection { get; }
        //◆ BoundInference:
        //◆   From:       SingleObservation.
        //◆   Warrants:   This frozen decision rule evaluates one observation. EffectiveTimeout and TimeoutSource still
        //◆               carry the whole budget and origin.
        public bool SingleObservation { get; }
        //◆ Invariant:    Match and negation are frozen meaning. Negation applies only to a genuine observed value.
        //◆               Missing target, attribute or readable page satisfies neither polarity. A row with no
        //◆               comparison leaves the defaults.
        public MatchRule Match { get; }
        public bool Negated { get; }
        //◆ BoundInference:
        //◆   From:       ExpectedPatternFlags.
        //◆   Warrants:   The frozen flags align with expected values. Raw authored cells remain in OriginalFields.
        //◆               Identical text with different interpretation is a different request. A default vector is
        //◆               all-literal.
        public ImmutableArray<bool> ExpectedPatternFlags { get; }
        //◆ BoundInference:
        //◆   From:       ExpectedRequest.
        //◆   Warrants:   The frozen declaration of one browser request this action's window must observe. It is
        //◆               meaning, not a consumed value, so it stays out of the input digest and distinguishes
        //◆               otherwise equal requests. Null on rows that declare none. Its body paths' expected values
        //◆               are consumed protected values: digested, never kept here.
        public ExpectedRequest ExpectedRequest { get; }
    }

    public sealed class ObservedSession
    {
        public ObservedSession(
            string sessionId,
            int occurrence)
        {
            SessionId = sessionId;
            Occurrence = occurrence;
        }
        public string SessionId { get; }
        public int Occurrence { get; }
    }

    public sealed class CommandReference
    {
        public CommandReference(
            string executionId,
            string admissionId,
            long sequence)
        {
            ExecutionId = executionId;
            AdmissionId = admissionId;
            Sequence = sequence;
        }
        public string ExecutionId { get; }
        public string AdmissionId { get; }
        public long Sequence { get; }
    }

    public sealed class CommandAdmission
    {
        public CommandAdmission(
            CommandReference reference,
            ProtectedCommandMeaning meaning,
            EffectiveClassification classification,
            ObservationTime started,
            long revision)
        {
            Reference = reference;
            Meaning = meaning;
            Classification = classification;
            Started = started;
            Revision = revision;
        }
        public CommandReference Reference { get; }
        public ProtectedCommandMeaning Meaning { get; }
        public EffectiveClassification Classification { get; }
        public ObservationTime Started { get; }
        public long Revision { get; }
    }

    public sealed class OperationBinding
    {
        public OperationBinding(
            ExecutionBinding binding,
            CommandIntent intent,
            string sessionId,
            string authoredTarget,
            string protectedInputDigest, AccessibleRole role = AccessibleRole.None)
        {
            Binding = binding;
            Intent = intent;
            SessionId = sessionId;
            AuthoredTarget = authoredTarget;
            ProtectedInputDigest = protectedInputDigest;
            Role = role;
        }
        public ExecutionBinding Binding { get; }
        public CommandIntent Intent { get; }
        public string SessionId { get; }
        public string AuthoredTarget { get; }
        public string ProtectedInputDigest { get; }
        public AccessibleRole Role { get; }
    }

    public sealed class EffectIssuance
    {
        public EffectIssuance(
            string attemptId,
            EffectReason reason,
            string justification,
            long issuedRevision)
        {
            AttemptId = attemptId;
            Reason = reason;
            Justification = justification;
            IssuedRevision = issuedRevision;
        }
        public string AttemptId { get; }
        public EffectReason Reason { get; }
        public string Justification { get; }
        public long IssuedRevision { get; }
    }

    public sealed class IssueAnswer
    {
        public IssueAnswer(
            IssueStatus status,
            EffectIssuance issuance,
            ObjectiveResult existingResult,
            FactWriteAnswer write)
        {
            Status = status;
            Issuance = issuance;
            ExistingResult = existingResult;
            Write = write;
        }
        public IssueStatus Status { get; }
        public EffectIssuance Issuance { get; }
        public ObjectiveResult ExistingResult { get; }
        public FactWriteAnswer Write { get; }
    }

    public sealed class CommandWriteAnswer
    {
        public CommandWriteAnswer(
            FactWriteAnswer write,
            CommandFact command,
            TerminalSnapshot terminal)
        {
            Write = write;
            Command = command;
            Terminal = terminal;
        }
        public FactWriteAnswer Write { get; }
        public CommandFact Command { get; }
        public TerminalSnapshot Terminal { get; }
    }
}
