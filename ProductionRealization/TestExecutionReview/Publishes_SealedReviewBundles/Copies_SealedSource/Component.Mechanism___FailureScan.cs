// ◆ Original failure-record grammar with one reference at a time, retaining its original reason/digest/count.
using System;
using System.IO;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using static Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource.ReviewBundleFormat;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed partial class PublicationStore
    {
        private enum FailurePart { Header, Items, Digest, Complete }

        // [Constraint] no failure item ledger or native reader survives a call. The header/selected items remain
        //   unusable until complete SAME-byte grammar/digest qualification; legacy null items remain null, default
        //   enumeration remains unknown, and neither becomes zero nor an inferred payload loss.
        private sealed class FailureScan
        {
            private FailurePart _part;
            private int _version;
            private PublicationFailureReason _reason;
            private string _manifestDigest;
            private long? _count;
            private long _ordinal;
            private long? _frameLength;

            internal FailureScan() { }
            private FailureScan(FailureScan source)
            {
                _part = source._part; _version = source._version; _reason = source._reason;
                _manifestDigest = source._manifestDigest; _count = source._count;
                _ordinal = source._ordinal; _frameLength = source._frameLength;
            }
            internal FailureScan Trial() { return new FailureScan(this); }

            internal int Version { get { return _version; } }
            internal PublicationFailureReason Reason { get { return _reason; } }
            internal string ManifestDigest { get { return _manifestDigest; } }
            internal long? Count { get { return _count; } }
            internal bool Complete { get { return _part == FailurePart.Complete; } }
            internal bool HasCurrent { get; private set; }
            internal EvidenceReference Current { get; private set; }
            internal long CurrentOrdinal { get; private set; }
            internal void ClearCurrent() { HasCurrent = false; Current = null; }

            internal void Advance(BundleValueReader reader)
            {
                ClearCurrent(); reader.CheckCut();
                switch (_part)
                {
                    case FailurePart.Header:
                        _version = reader.ReadHeader(FailureKind);
                        if (!reader.Present()) throw new InvalidDataException("Missing failure record.");
                        _reason = (PublicationFailureReason)reader.Enum(PublicationFailureReasonMembers);
                        if (_version < 5)
                        {
                            int count = reader.ArrayCount(); _count = count < 0 ? (long?)null : count;
                        }
                        else { _manifestDigest = reader.Text(); _count = reader.NullableCount(); }
                        _part = FailurePart.Items; return;
                    case FailurePart.Items:
                        if (_ordinal >= (_count ?? 0)) { _part = FailurePart.Digest; Advance(reader); return; }
                        if (_version >= 5 && !_frameLength.HasValue)
                        { _frameLength = reader.FrameLength(); return; }
                        if (_frameLength.HasValue) reader.AdmitFrame(_frameLength.Value);
                        long from = reader.Position; Current = reader.Reference();
                        if (_frameLength.HasValue) { reader.FrameEnd(from, _frameLength.Value); _frameLength = null; }
                        HasCurrent = true; CurrentOrdinal = _ordinal++; return;
                    case FailurePart.Digest:
                        if (_version < 5) _manifestDigest = reader.Text();
                        reader.End(); _part = FailurePart.Complete; return;
                    default:
                        throw new InvalidOperationException("The failure scan is complete.");
                }
            }
        }
    }
}
