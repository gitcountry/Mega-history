// ◆ Authored command meaning, admission, the actual operation binding and inert issuance facts; no effect right is ever
//   Data.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;

namespace Mega.TestExecution.Maintains_ExecutionRecord
{
    public enum CommandIntent { EstablishSession, EndSession, Navigate, SetOperationTimeout, ResetOperationTimeout, ConfigureViewport, ActivateTarget, EnterText, SelectOption, VerifyProperty, VerifyCollection, WaitCondition }
    public enum WaitIntent { NotAWait, Neutral, Verification }
    public enum EffectiveClassification { Blocking, ContinuationPermitted, Neutral }

    public sealed class ProtectedCommandMeaning
    {
        public ProtectedCommandMeaning(string authoredId, int row, CommandIntent intent, string originalCommand, string originalTarget, string group, string sessionId, string protectedInputDigest, WaitIntent waitIntent, string page, ImmutableArray<string> originalFields, string collectionRowKey, TimeSpan effectiveTimeout, string timeoutSource, BrowserReadSelection readSelection)
        { AuthoredId = authoredId; Row = row; Intent = intent; OriginalCommand = originalCommand; OriginalTarget = originalTarget; Group = group; SessionId = sessionId; ProtectedInputDigest = protectedInputDigest; WaitIntent = waitIntent; Page = page; OriginalFields = originalFields; CollectionRowKey = collectionRowKey; EffectiveTimeout = effectiveTimeout; TimeoutSource = timeoutSource; ReadSelection = readSelection; }
        public string AuthoredId { get; }
        public int Row { get; }
        public CommandIntent Intent { get; }
        public string OriginalCommand { get; }
        public string OriginalTarget { get; }
        public string Group { get; }
        // [Constraint] the session this line acts in, as it was when admitted; empty for an establish-session line,
        //   because no session exists before its creation (the session its answer names is recorded in its result's
        //   Session).
        public string SessionId { get; }
        // [Constraint] ValueDigest.Of(the line's value inputs) (SharedPrimitives/Computes_ValueDigests); the record
        //   keeps this digest for the protected value payload. Required ReadSelection facts and verbatim authored
        //   trace remain explicit fields; the digest never substitutes for them.
        public string ProtectedInputDigest { get; }
        public WaitIntent WaitIntent { get; }
        public string Page { get; }
        public ImmutableArray<string> OriginalFields { get; }
        public string CollectionRowKey { get; }
        public TimeSpan EffectiveTimeout { get; }
        public string TimeoutSource { get; }
        // [Constraint] The actual requested observation, independent of raw authored fields and of later results.
        //   Null means it was not retained by an earlier format; no reader reconstructs it from those fields.
        public BrowserReadSelection ReadSelection { get; }
    }

    // [Constraint] a browser session as the record and evidence know it, mapped at the boundary from the browser's own
    //   session reference: its id within the execution and its occurrence (1 for the first session established, 2 for
    //   the next, and so on), so two sequential sessions are always distinct. Neutral data: no session lifetime belongs
    //   to its holder.
    public sealed class ObservedSession
    {
        public ObservedSession(string sessionId, int occurrence) { SessionId = sessionId; Occurrence = occurrence; }
        public string SessionId { get; }
        public int Occurrence { get; }
    }

    public sealed class CommandReference
    {
        public CommandReference(string executionId, string admissionId, long sequence) { ExecutionId = executionId; AdmissionId = admissionId; Sequence = sequence; }
        public string ExecutionId { get; }
        public string AdmissionId { get; }
        public long Sequence { get; }
    }

    public sealed class CommandAdmission
    {
        public CommandAdmission(CommandReference reference, ProtectedCommandMeaning meaning, EffectiveClassification classification, ObservationTime started, long revision)
        { Reference = reference; Meaning = meaning; Classification = classification; Started = started; Revision = revision; }
        public CommandReference Reference { get; }
        public ProtectedCommandMeaning Meaning { get; }
        public EffectiveClassification Classification { get; }
        public ObservationTime Started { get; }
        public long Revision { get; }
    }

    public sealed class AdmitRequest
    {
        public AdmitRequest(WriterGrant grant, ProtectedCommandMeaning meaning, ObservationTime started, MonotonicCut cut) { Grant = grant; Meaning = meaning; Started = started; Cut = cut; }
        public WriterGrant Grant { get; }
        public ProtectedCommandMeaning Meaning { get; }
        public ObservationTime Started { get; }
        public MonotonicCut Cut { get; }
    }

    public enum AdmitStatus { Accepted, Existing, Refused, Uncertain, StaleAuthority, Unavailable, Expired, Cancelled }

    public sealed class AdmitResult
    {
        public AdmitResult(AdmitStatus status, CommandAdmission admission, RefusalExplanation refusal) { Status = status; Admission = admission; Refusal = refusal; }
        public AdmitStatus Status { get; }
        public CommandAdmission Admission { get; }
        public RefusalExplanation Refusal { get; }
    }

    public enum EffectReason { First, ConclusiveBeforeEffect, ProvenIdempotent }

    // [Constraint] the operation the consumer is about to perform, built from one snapshot of its actual inputs: the
    //   intent, the session, the authored target and ValueDigest.Of the values in canonical order (Value, then
    //   ExpectedValues). The record compares it with the admitted command's frozen meaning; the same snapshot is then
    //   used for the provider call.
    public sealed class OperationBinding
    {
        public OperationBinding(CommandIntent intent, string sessionId, string authoredTarget, string protectedInputDigest)
        { Intent = intent; SessionId = sessionId; AuthoredTarget = authoredTarget; ProtectedInputDigest = protectedInputDigest; }
        public CommandIntent Intent { get; }
        public string SessionId { get; }
        public string AuthoredTarget { get; }
        public string ProtectedInputDigest { get; }
    }

    // [Constraint] the inert, durable fact that one attempt was issued. It grants nothing: only a FreshIssued answer
    //   from IEffectAuthorization, received by the component about to act, permits an effect. Readers and history
    //   decoding may build it.
    public sealed class EffectIssuance
    {
        public EffectIssuance(string attemptId, EffectReason reason, string justification, long issuedRevision) { AttemptId = attemptId; Reason = reason; Justification = justification; IssuedRevision = issuedRevision; }
        public string AttemptId { get; }
        public EffectReason Reason { get; }
        public string Justification { get; }
        public long IssuedRevision { get; }
    }

    public sealed class IssueRequest
    {
        public IssueRequest(WriterGrant grant, CommandReference command, string attemptId, EffectReason reason, string justification, OperationBinding actual, MonotonicCut cut)
        { Grant = grant; Command = command; AttemptId = attemptId; Reason = reason; Justification = justification; Actual = actual; Cut = cut; }
        public WriterGrant Grant { get; }
        public CommandReference Command { get; }
        public string AttemptId { get; }
        public EffectReason Reason { get; }
        public string Justification { get; }
        public OperationBinding Actual { get; }
        public MonotonicCut Cut { get; }
    }

    // [Constraint] only FreshIssued permits the asking consumer to act, once, now.
    public enum IssueStatus { FreshIssued, ExistingResult, UncertainIssued, Refused, Uncertain, StaleAuthority, Unavailable, Expired, Cancelled }

    public sealed class IssueResult
    {
        public IssueResult(IssueStatus status, EffectIssuance issuance, CommandFact existing, RefusalExplanation refusal) { Status = status; Issuance = issuance; Existing = existing; Refusal = refusal; }
        public IssueStatus Status { get; }
        public EffectIssuance Issuance { get; }
        public CommandFact Existing { get; }
        public RefusalExplanation Refusal { get; }
    }
}
