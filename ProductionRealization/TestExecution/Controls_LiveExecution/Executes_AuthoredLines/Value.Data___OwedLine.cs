// ◆ One admitted line's facts still owed to the record and capture (provisional until its answer is frozen): its
//   conclusion and frozen values, their standings, and the read-back and claim vocabularies that settle them.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    // [Constraint] Nothing: the answer records nothing (a refusal, NotStarted, an unissued state-changing
    //   withdrawal, or a settled read-back proving non-issuance). Result: one objective result. Uncertainty: one
    //   typed uncertainty. Unasked: no answer exists and no provider call was made for the line (an exception before
    //   it), so nothing was issued and nothing is recorded. Unanswered: the provider call was made and threw or
    //   returned no answer (null), so issuance may or may not have happened; only the exact read-back of the
    //   committed command settles what is recorded. Unresolved: no answer and nothing the record can hold for it (a
    //   read-only line whose provider call threw or returned none: no response to keep, and none is fabricated);
    //   the command stays as committed, unfinished, and its protection closes EndFailed with no class and no
    //   endpoint.
    internal enum LineRecording { Nothing, Result, Uncertainty, Unasked, Unanswered, Unresolved }

    // [Constraint] Owed: not yet established. Durable: its receiver answered it established: the record for a
    //   Participant, result or uncertainty (also an exact retry), capture's answer for the closing boundary.
    //   Refused: the record refused it for good; it is kept, never dropped.
    internal enum FactStanding { Owed, Durable, Refused }

    // [Constraint] what the exact read-back of the line's committed command establishes. Issued: it holds this line's
    //   own original attempt. NotIssued: a Found, settled revision holds it Admitted with no issuance. Foreign: it
    //   holds another attempt, or no command with the full reference exists. Owed: the read was not Found.
    internal enum ReadBackVerdict { Issued, NotIssued, Foreign, Owed }

    // [Constraint] Nothing: no owed line is held. Claimed: the caller now alone sends it. Busy: another caller holds
    //   it.
    internal enum OwedLineClaim { Nothing, Claimed, Busy }

    // [Constraint] the outcome one returned answer's own facts decide, frozen once: Result holds the objective result
    //   with its observations; Uncertainty its kind and the returned observations (null only for an Unanswered line
    //   settled as issued, which returned none). AttemptId is the issued attempt it is recorded under, null without
    //   issuance. Withdrawn: the answer was the caller's withdrawal (Cancelled).
    internal sealed class LineConclusion
    {
        internal LineConclusion(LineRecording recording, ObjectiveResult result, UncertaintyKind uncertainty, CommandObservations observations, string attemptId, bool withdrawn)
        { Recording = recording; Result = result; Uncertainty = uncertainty; Observations = observations; AttemptId = attemptId; Withdrawn = withdrawn; }
        internal LineRecording Recording { get; }
        internal ObjectiveResult Result { get; }
        internal UncertaintyKind Uncertainty { get; }
        internal CommandObservations Observations { get; }
        internal string AttemptId { get; }
        internal bool Withdrawn { get; }
    }

    // [Constraint] one admitted line's facts in their settlement order: its Participant facts, then its result or
    //   uncertainty, then its closing boundary at the frozen End (the answer's own closing observation, null when
    //   none was obtained). The values are frozen when the answer returns and every resend uses them with the
    //   sending call's own cut; only the standings, the receipt and the recorded attempt advance. OriginalAttempt is
    //   the attempt this line asked issuance for (null for a line that asks none); RecordedAttempt the attempt the
    //   result is sent under, which only an Issued read-back changes from null to OriginalAttempt. Receipt is the
    //   record's receipt once the result is durable.
    internal sealed class OwedLine
    {
        internal OwedLine(WriterGrant grant, CommandReference command, long admissionRevision, EffectiveClassification classification, bool verification, TimeSpan lineTimeout, ImmutableArray<LifecycleFact> participants, ImmutableArray<FactStanding> participantStandings, LineConclusion conclusion, string originalAttempt, string recordedAttempt, bool readBackOwed, FactStanding resultStanding, CommandReceipt receipt, ObservationTime end, FactStanding boundaryStanding)
        {
            Grant = grant; Command = command; AdmissionRevision = admissionRevision; Classification = classification; Verification = verification; LineTimeout = lineTimeout;
            Participants = participants; ParticipantStandings = participantStandings; Conclusion = conclusion; OriginalAttempt = originalAttempt; RecordedAttempt = recordedAttempt;
            ReadBackOwed = readBackOwed; ResultStanding = resultStanding; Receipt = receipt; End = end; BoundaryStanding = boundaryStanding;
        }
        internal WriterGrant Grant { get; }
        internal CommandReference Command { get; }
        internal long AdmissionRevision { get; }
        internal EffectiveClassification Classification { get; }
        internal bool Verification { get; }
        internal TimeSpan LineTimeout { get; }
        internal ImmutableArray<LifecycleFact> Participants { get; }
        internal ImmutableArray<FactStanding> ParticipantStandings { get; }
        internal LineConclusion Conclusion { get; }
        internal string OriginalAttempt { get; }
        internal string RecordedAttempt { get; }
        internal bool ReadBackOwed { get; }
        internal FactStanding ResultStanding { get; }
        internal CommandReceipt Receipt { get; }
        internal ObservationTime End { get; }
        internal FactStanding BoundaryStanding { get; }
    }
}
