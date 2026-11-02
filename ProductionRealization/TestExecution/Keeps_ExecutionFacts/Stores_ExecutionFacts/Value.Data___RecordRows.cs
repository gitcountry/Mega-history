//◆ The compact authenticated row locators and per-command slots a course retains in place of accepted fact bodies.
namespace Mega.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts
{
    //◆ Where one accepted frame's payload lies, how long it is, which sequence it carries and the exact identity of
    //◆  its canonical bytes. This is everything needed to decide convergence against a retry and to read that one
    //◆  value back; it holds no field of the fact itself, so a course's memory does not grow with payload size.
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

    //◆ One command's accepted rows. Each slot holds at most one row, so a second issuance or result for the same
    //◆  command is an already occupied slot rather than a new key, and no historical body is kept.
    //◆ Uncertainty has its own slot beside Result. A retained unknown and a later observed result are two different
    //◆  accepted facts: neither occupies the other's slot, and neither can converge with the other's payload.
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
