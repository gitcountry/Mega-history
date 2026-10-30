// ◆ The exact, machine-readable text of one recorded lifecycle fact: boundary, observation, effect, command, session.
using System.IO;
using System.Collections.Immutable;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    // [Constraint] The review rows timeline appends this after a lifecycle line's unchanged display prefix, in
    //   FactValueText's token grammar and this fixed key order: identity, boundary, observation, effect, delivery,
    //   participant-id, participant, command, source, own-closure-began, closure-scope, closure-target, session,
    //   authority-end. The keys source and own-closure-began hold a time (the prefix keeps observed), and no other key
    //   does. boundary and observation are the recorded BoundaryKind and BoundaryObservationKind enum names for every
    //   kind, so None is a recorded value, never an absent one; a missing object, string or time is none.
    //   A reader anchors on " identity ", never on the raw identity in the prefix.
    //   Groups: participant ( pid N start-ticks N start-offset-ticks N role STRING ), command ( execution STRING
    //   admission STRING sequence N ), authority-end ( original-epoch N superseding-epoch N ). start-ticks are the
    //   ticks of the start's clock time, not of UTC: UTC ticks are start-ticks minus start-offset-ticks.
    internal static class LifecycleFactText
    {
        internal static ImmutableArray<string> Parts(LifecycleFact fact, long maxBytes)
        {
            TextAllocation allocation = MeasureParts(fact);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (fact == null)
                return ImmutableArray.Create(parts);
            parts[at++] = " identity ";
            foreach (string part in FactValueText.QuoteParts(fact.Identity, maxBytes))
                parts[at++] = part;
            parts[at++] = " boundary " + fact.Boundary + " observation " + fact.Observation + " effect " + fact.Effect + " delivery " + fact.Delivery + " participant-id ";
            foreach (string part in FactValueText.QuoteParts(fact.ParticipantId, maxBytes))
                parts[at++] = part;
            parts[at++] = " participant ";
            foreach (string part in Participant(fact.Participant, maxBytes))
                parts[at++] = part;
            parts[at++] = " command ";
            foreach (string part in Command(fact.Command, maxBytes))
                parts[at++] = part;
            parts[at++] = " source ";
            foreach (string part in FactValueText.TimeParts(fact.Source, maxBytes))
                parts[at++] = part;
            parts[at++] = " own-closure-began ";
            foreach (string part in FactValueText.TimeParts(fact.OwnClosureBegan, maxBytes))
                parts[at++] = part;
            parts[at++] = " closure-scope " + fact.ClosureScope + " closure-target ";
            foreach (string part in FactValueText.SessionParts(fact.ClosureTarget, maxBytes))
                parts[at++] = part;
            parts[at++] = " session ";
            foreach (string part in FactValueText.SessionParts(fact.Session, maxBytes))
                parts[at++] = part;
            parts[at++] = " authority-end " + AuthorityEnd(fact.AuthorityEnd);
            return ImmutableArray.Create(parts);
        }

        internal static TextAllocation MeasureParts(LifecycleFact fact)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (fact == null)
                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = FactValueText.MeasureQuoteParts(fact.Identity);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + (40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + (40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + (40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((57 + FactValueText.MaximumEnumCharacters + FactValueText.MaximumEnumCharacters + FactValueText.MaximumEnumCharacters + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(9)));
            }

            {
                TextAllocation child = FactValueText.MeasureQuoteParts(fact.ParticipantId);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = MeasureParticipant(fact.Participant);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = MeasureCommand(fact.Command);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = FactValueText.MeasureTimeParts(fact.Source);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = FactValueText.MeasureTimeParts(fact.OwnClosureBegan);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + ((40 + FactValueText.TextBytes(FactValueText.MaximumEnumCharacters)) + FactValueText.TextBytes((31 + FactValueText.MaximumEnumCharacters)) + FactValueText.ArrayBytes(3)));
            }

            {
                TextAllocation child = FactValueText.MeasureSessionParts(fact.ClosureTarget);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = FactValueText.MeasureSessionParts(fact.Session);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + (AuthorityEndBytes(fact.AuthorityEnd) + FactValueText.TextBytes((15 + AuthorityEndCharacters(fact.AuthorityEnd))) + FactValueText.ArrayBytes(2)));
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        private static ImmutableArray<string> Participant(ParticipantIdentity participant, long maxBytes)
        {
            TextAllocation allocation = MeasureParticipant(participant);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (participant == null)
            {
                parts[at++] = "none";
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "( pid " + FactValueText.Number(participant.Pid) + " start-ticks " + FactValueText.Number(participant.StartTime.Ticks) + " start-offset-ticks " + FactValueText.Number(participant.StartTime.Offset.Ticks) + " role ";
            foreach (string part in FactValueText.QuoteParts(participant.Role, maxBytes))
                parts[at++] = part;
            parts[at++] = " )";
            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasureParticipant(ParticipantIdentity participant)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (participant == null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.TextBytes(20) + FactValueText.TextBytes(20) + FactValueText.TextBytes(105) + FactValueText.ArrayBytes(7)));
            }

            {
                TextAllocation child = FactValueText.MeasureQuoteParts(participant.Role);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        private static ImmutableArray<string> Command(CommandReference command, long maxBytes)
        {
            TextAllocation allocation = MeasureCommand(command);
            FactValueText.Require(allocation.Bytes, maxBytes);
            var parts = new string[allocation.Count];
            int at = 0;
            if (command == null)
            {
                parts[at++] = "none";
                return ImmutableArray.Create(parts);
            }

            parts[at++] = "( execution ";
            foreach (string part in FactValueText.QuoteParts(command.ExecutionId, maxBytes))
                parts[at++] = part;
            parts[at++] = " admission ";
            foreach (string part in FactValueText.QuoteParts(command.AdmissionId, maxBytes))
                parts[at++] = part;
            parts[at++] = " sequence " + FactValueText.Number(command.Sequence) + " )";
            return ImmutableArray.Create(parts);
        }

        private static TextAllocation MeasureCommand(CommandReference command)
        {
            int fragmentCount = 0;
            long allocationBytes = 0;
            if (command == null)
            {
                {
                    fragmentCount = checked(fragmentCount + 1);
                    allocationBytes = checked(allocationBytes + 0);
                }

                return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = FactValueText.MeasureQuoteParts(command.ExecutionId);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + 0);
            }

            {
                TextAllocation child = FactValueText.MeasureQuoteParts(command.AdmissionId);
                fragmentCount = checked(fragmentCount + child.Count);
                allocationBytes = checked(allocationBytes + child.Bytes);
            }

            {
                fragmentCount = checked(fragmentCount + 1);
                allocationBytes = checked(allocationBytes + (FactValueText.TextBytes(20) + FactValueText.TextBytes(32) + FactValueText.ArrayBytes(3)));
            }

            return new TextAllocation(fragmentCount, checked(allocationBytes + 2 * FactValueText.ArrayBytes(fragmentCount)));
        }

        private static string AuthorityEnd(LiveAuthorityEnd end)
        {
            return end == null ? "none" : "( original-epoch " + FactValueText.Number(end.OriginalEpoch) + " superseding-epoch " + FactValueText.Number(end.SupersedingEpoch) + " )";
        }

        private static long AuthorityEndCharacters(LiveAuthorityEnd end)
        {
            return (end == null ? 4 : 78);
        }

        private static long AuthorityEndBytes(LiveAuthorityEnd end)
        {
            return (end == null ? 0 : (FactValueText.TextBytes(20) + FactValueText.TextBytes(20) + FactValueText.TextBytes(78) + FactValueText.ArrayBytes(5)));
        }
    }
}