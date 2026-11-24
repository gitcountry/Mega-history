//◆ Scope: Carry authenticated row locators and per-command slots in place of fact bodies.
namespace Mega.TestExecution.Keeps_ExecutionFacts.Appends_ExecutionRecord
{
    //◆ BoundInference:
    //◆   From:       A compact row locator.
    //◆   Warrants:   It carries accepted payload location, length, sequence and identity for convergence and bounded
    //◆               readback.
    //◆               It never carries the accepted fact body.
    internal sealed class RecordRow
    {
        internal RecordRow(long offset, int payloadLength, long sequence, string payloadDigest)
        {
            Offset = offset;
            PayloadLength = payloadLength;
            Sequence = sequence;
            PayloadDigest = payloadDigest;
        }
        internal long Offset { get; }
        internal int PayloadLength { get; }
        internal long Sequence { get; }
        internal string PayloadDigest { get; }
    }

    //◆ Invariant:    Each command stage has at most one accepted locator. Uncertainty and Result occupy distinct slots,
    //◆               so a late result can coexist with a retained unknown.
    internal sealed class CommandRows
    {
        internal CommandRows(RecordRow admission, RecordRow issuance, RecordRow uncertainty, RecordRow result)
        {
            Admission = admission;
            Issuance = issuance;
            Uncertainty = uncertainty;
            Result = result;
        }
        internal RecordRow Admission { get; }
        internal RecordRow Issuance { get; }
        internal RecordRow Uncertainty { get; }
        internal RecordRow Result { get; }
    }
}
