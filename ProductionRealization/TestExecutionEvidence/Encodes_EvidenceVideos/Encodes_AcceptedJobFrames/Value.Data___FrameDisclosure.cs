// ◆ The disclosures FrameDisclosure decides for one encoded sample.
namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal enum DisclosureCard { None, Gap, Between }

    internal enum DisclosureBoundary { None, Window, Unestablished }

    internal sealed class Disclosures
    {
        internal Disclosures(DisclosureCard card, bool heldBorder, bool missingBand, DisclosureBoundary boundary) { Card = card; HeldBorder = heldBorder; MissingBand = missingBand; Boundary = boundary; }
        internal DisclosureCard Card { get; }
        internal bool HeldBorder { get; }
        internal bool MissingBand { get; }
        internal DisclosureBoundary Boundary { get; }
    }
}
