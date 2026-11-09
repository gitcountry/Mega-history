//◆ Scope:        The disclosures FrameDisclosure decides for one encoded sample.
namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Encodes_AcceptedJobFrames
{
    internal enum DisclosureCard { None, Gap, Between }

    internal enum DisclosureBoundary { None, Window, Unestablished }

    internal sealed class Disclosures
    {
        internal Disclosures(DisclosureCard card, bool heldBorder, bool missingBand, DisclosureBoundary boundary, bool unestablishedSelection = false) { Card = card; HeldBorder = heldBorder; MissingBand = missingBand; Boundary = boundary; UnestablishedSelection = unestablishedSelection; }
        internal DisclosureCard Card { get; }
        internal bool HeldBorder { get; }
        internal bool MissingBand { get; }
        internal DisclosureBoundary Boundary { get; }
        internal bool UnestablishedSelection { get; }
    }
}
