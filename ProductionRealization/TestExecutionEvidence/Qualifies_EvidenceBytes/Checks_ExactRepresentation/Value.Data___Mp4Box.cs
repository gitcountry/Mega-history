// ◆ One MP4 box header as read within its container's limit.
namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    // [Constraint] Whole: the box lies within the limit. Short: the header or the box runs past the limit. Undersized:
    //   its size is smaller than its own header. ToEnd: size 0, the "extends to the end" form.
    internal enum Mp4BoxRead { Whole, Short, Undersized, ToEnd }

    // [Constraint] Type is the four header characters as a big-endian number; Payload and End are absolute offsets,
    //   meaningful only when Read is Whole.
    internal sealed class Mp4Box
    {
        internal Mp4Box(Mp4BoxRead read, uint type, long payload, long end) { Read = read; Type = type; Payload = payload; End = end; }
        internal Mp4BoxRead Read { get; }
        internal uint Type { get; }
        internal long Payload { get; }
        internal long End { get; }
    }
}
