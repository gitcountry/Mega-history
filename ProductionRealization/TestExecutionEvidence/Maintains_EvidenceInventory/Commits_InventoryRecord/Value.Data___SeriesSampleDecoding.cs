// ◆ One sample's encoded extent and conservative decoded graph charges, before allocation of that graph.
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal enum SeriesSampleDecodingStatus { NeedMore, Valid, Corrupt, Capacity }

    // [Constraint] NeedMore carries the minimum input extent known so far, not a whole-record minimum. Valid
    //   describes exactly one sample, including every Own member and raw UTF-16 string. No chain or source fact.
    //   RetainedBytes includes the returned sample graph and its containing result; DecodeBytes additionally
    //   charges both Own arrays, temporary char arrays and the fixed decoder wrappers. Input bytes are separate.
    internal sealed class SeriesSampleDecoding
    {
        internal SeriesSampleDecoding(SeriesSampleDecodingStatus status, long neededBytes, int encodedBytes,
            long retainedBytes, long decodeBytes, MachineSample sample)
        { Status = status; NeededBytes = neededBytes; EncodedBytes = encodedBytes; RetainedBytes = retainedBytes;
            DecodeBytes = decodeBytes; Sample = sample; }
        internal SeriesSampleDecodingStatus Status { get; }
        internal long NeededBytes { get; }
        internal int EncodedBytes { get; }
        internal long RetainedBytes { get; }
        internal long DecodeBytes { get; }
        internal MachineSample Sample { get; }
    }
}
