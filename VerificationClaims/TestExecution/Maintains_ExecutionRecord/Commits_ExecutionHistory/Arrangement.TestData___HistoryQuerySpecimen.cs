// ◆ Emitted multi-revision bytes and independently assembled expected values for selective history reads.
using System;
using System.Collections.Immutable;
using System.Security.Cryptography;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    internal sealed class HistoryQuerySpecimen
    {
        internal HistoryQuerySpecimen()
        {
            Binding = HistorySpecimen.Binding("C:\\history-query", "exec-query");
            HistoryRecord rich = HistorySpecimen.Full(Binding, 7);
            CommandFact first = At(rich.Commands[0], 7, 2);
            CommandFact other = At(rich.Commands[2], 42, 4);
            CommandFact replacement = At(rich.Commands[1], 7, 5);
            LifecycleFact firstEvent = HistorySpecimen.FactDelta("repeat", 3).Appended;
            LifecycleFact lastEvent = new LifecycleFact("repeat", LifecycleFactKind.Cleanup, BoundaryKind.None,
                BoundaryObservationKind.None, ObservedEffect.Failed, TerminalDeliveryStanding.None, null, null,
                null, HistorySpecimen.Time(41), null, null, OwnClosureScope.Execution, null, null, null, 6);
            Deltas = new[] {
                HistorySpecimen.ActivationDelta(Binding, "query"),
                new HistoryDelta(null, first, 9000, null, null, null),
                new HistoryDelta(null, null, 0, firstEvent, null, null),
                new HistoryDelta(null, other, 42, null, null, null),
                new HistoryDelta(null, replacement, 7, null, null, null),
                new HistoryDelta(null, null, 0, lastEvent, null, null),
                new HistoryDelta(null, null, 0, null, rich.Terminal, rich.RecordingClosure)
            };
            Log = HistorySpecimen.Chain(Binding, Deltas, out Head);
            Expected = new HistoryRecord(Binding, 7, Deltas[0].Activation, ImmutableArray.Create(replacement, other),
                9000, ImmutableArray.Create(firstEvent, lastEvent), rich.Terminal, rich.RecordingClosure);
        }

        internal readonly ExecutionBinding Binding;
        internal readonly HistoryDelta[] Deltas;
        internal readonly byte[] Log;
        internal readonly HistoryHead Head;
        internal readonly HistoryRecord Expected;

        internal byte[] Append(HistoryDelta delta, out HistoryHead head)
        {
            byte[] suffix = HistoryFormat.EncodeRevision(Binding, Head.Revision + 1, delta, Head.TailDigest);
            head = new HistoryHead(Head.Revision + 1, Log.Length + suffix.Length,
                HistoryFormat.InspectChunks(suffix, Head.Revision + 1, Head.TailDigest).TailDigest);
            return Join(Log, suffix);
        }

        // [Constraint] A validly hashed/chained final empty revision whose sole corruption is an invalid closure
        //   presence byte or an extra body byte. Private layout belongs to this own-unit negative fixture: payload
        //   length at 28, payload SHA256 in the final 32 header bytes. These are not public producer values.
        internal byte[] MalformedSuffix(bool trailing, out HistoryHead head)
        {
            byte[] suffix = HistoryFormat.EncodeRevision(Binding, Head.Revision + 1,
                new HistoryDelta(null, null, 0, null, null, null), Head.TailDigest);
            if (trailing)
            {
                var extended = new byte[suffix.Length + 1];
                Array.Copy(suffix, extended, suffix.Length);
                suffix = extended;
                Array.Copy(BitConverter.GetBytes(suffix.Length - HistoryFormat.ChunkHeaderBytes), 0, suffix, 28, 4);
            }
            else suffix[suffix.Length - 1] = 2;
            using (var sha = new SHA256Managed())
            {
                byte[] digest = sha.ComputeHash(suffix, HistoryFormat.ChunkHeaderBytes, suffix.Length - HistoryFormat.ChunkHeaderBytes);
                Array.Copy(digest, 0, suffix, HistoryFormat.ChunkHeaderBytes - 32, 32);
            }
            head = new HistoryHead(Head.Revision + 1, Log.Length + suffix.Length,
                HistoryFormat.InspectChunks(suffix, Head.Revision + 1, Head.TailDigest).TailDigest);
            return Join(Log, suffix);
        }

        internal static byte[] Join(byte[] first, byte[] second)
        {
            var all = new byte[first.Length + second.Length];
            Array.Copy(first, all, first.Length);
            Array.Copy(second, 0, all, first.Length, second.Length);
            return all;
        }

        private CommandFact At(CommandFact source, long sequence, long revision)
        {
            CommandAdmission a = source.Admission;
            var admission = new CommandAdmission(new CommandReference(Binding.ExecutionId, "adm-" + sequence, sequence),
                a.Meaning, a.Classification, a.Started, revision);
            return new CommandFact(admission, source.Stage, source.Issuance, source.Result, source.Uncertainty,
                source.Observations, source.Continuation, source.SoftFailureCount, revision);
        }
    }
}
