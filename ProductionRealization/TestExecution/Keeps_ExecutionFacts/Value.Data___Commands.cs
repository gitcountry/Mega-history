//◆ Authored command meaning, immutable admission and effect issuance without a transferable writer grant.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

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
            //◆ Replace an editable target's whole contents with the authored text, as one bounded course of
            //◆  real key events: focus, select all, delete, then type. It is NOT EnterText with a clearing
            //◆  step bolted on -- EnterText keeps its own caret-and-insertion meaning untouched -- and it is not
            //◆  a value assignment, so a page that only reacts to key events sees the same events a person makes.
            ReplaceText }

    public enum WaitIntent { NotAWait, Neutral, Verification }

    //◆ How one authored expected value is compared with one observed value, and the closed set of comparisons
    //◆  Mega supports. OrdinalEquals is every existing operation's rule and this type's default, so a line that
    //◆  states no rule keeps exactly the comparison it had. Contains and StartsWith are ordinal over code units.
    //◆  EqualsAsciiIgnoreCase folds only A-Z against a-z, so it is the same comparison on every host and in every
    //◆  culture, and it folds no other alphabet.
    //◆ None of these is a pattern: the authored value is literal text throughout, so no expected cell is ever
    //◆  read as an expression and no member of this set accepts one.
    public enum MatchRule { OrdinalEquals, Contains, StartsWith, EqualsAsciiIgnoreCase }

    public enum EffectiveClassification { Blocking, ContinuationPermitted, Neutral }

    public enum EffectReason { First, ConclusiveBeforeEffect, ProvenIdempotent }

    //◆ The answer to ONE ask for permission to issue a state-changing effect for one exact command, and the caller
    //◆  duty each answer carries. FreshIssued permits this attempt. ExistingResult and ExistingIssuance permit no
    //◆  second effect and name what already stands. Refused, Uncertain, Unavailable, Expired and Cancelled are
    //◆  negatives: every one of them authorizes no new effect and no replay.
    //◆ A negative proves no historical absence. It is this ask's own outcome, not a finding that no effect was ever
    //◆  issued for the command, so a caller may not read one as permission to retry, as evidence the command never
    //◆  acted, or as a conclusion about the command's result.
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
            ImmutableArray<bool> expectedPatternFlags = default(ImmutableArray<bool>))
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
        //◆ This row observes once and decides on that observation, frozen with the rest of its meaning. It is a
        //◆  decision rule, not a budget: EffectiveTimeout stays this row's whole finite budget and TimeoutSource
        //◆  still names where that budget came from.
        public bool SingleObservation { get; }
        //◆ How this row compares its authored expected value with what was observed, and whether it asserts the
        //◆  comparison holds or that it does not. Both are frozen meaning: two rows alike in everything else but
        //◆  one of these are different requests, and the comparison a recorded row was decided by is readable from
        //◆  the row itself rather than inferred from its outcome.
        //◆ Negation is a property of the comparison, never of the row's verdict: it is applied to each genuinely
        //◆  observed value, so an absent attribute, a missing target or an unreadable page satisfies neither
        //◆  polarity. A row carrying no comparison at all leaves both at their defaults.
        public MatchRule Match { get; }
        public bool Negated { get; }
        //◆ Which of this row's expected values are patterns rather than literals, aligned by position and frozen
        //◆  with the rest of its meaning. The pattern text stays in the expected value itself, so what a recorded
        //◆  row asked for is readable from the row: the same spelling read as a literal and read as a pattern are
        //◆  two different requests, and the raw authored cells are still in OriginalFields either way.
        //◆ Default means every value is a literal, which is what every row written before this format carried.
        public ImmutableArray<bool> ExpectedPatternFlags { get; }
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
            string protectedInputDigest)
        {
            Binding = binding;
            Intent = intent;
            SessionId = sessionId;
            AuthoredTarget = authoredTarget;
            ProtectedInputDigest = protectedInputDigest;
        }
        public ExecutionBinding Binding { get; }
        public CommandIntent Intent { get; }
        public string SessionId { get; }
        public string AuthoredTarget { get; }
        public string ProtectedInputDigest { get; }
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
