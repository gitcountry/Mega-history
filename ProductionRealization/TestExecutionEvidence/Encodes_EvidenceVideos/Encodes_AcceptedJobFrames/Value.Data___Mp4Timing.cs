// ◆ MPEG-4 box structure and the sample timing Mp4Timing reads from it.
using System.Collections.Immutable;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    // [Constraint] one box found within its parent: its four-character type, body start and end offsets.
    internal sealed class Mp4Box
    {
        internal Mp4Box(bool found, string type, int body, int end) { Found = found; Type = type; Body = body; End = end; }
        internal bool Found { get; }
        internal string Type { get; }
        internal int Body { get; }
        internal int End { get; }
    }

    // [Constraint] the first video track's media timescale and, in order, each sample's presentation and
    //   duration in that timescale's units.
    internal sealed class Mp4Samples
    {
        internal Mp4Samples(bool found, long timescaleHz, ImmutableArray<long> presentations, ImmutableArray<long> durations) { Found = found; TimescaleHz = timescaleHz; Presentations = presentations; Durations = durations; }
        internal bool Found { get; }
        internal long TimescaleHz { get; }
        internal ImmutableArray<long> Presentations { get; }
        internal ImmutableArray<long> Durations { get; }
    }
}
