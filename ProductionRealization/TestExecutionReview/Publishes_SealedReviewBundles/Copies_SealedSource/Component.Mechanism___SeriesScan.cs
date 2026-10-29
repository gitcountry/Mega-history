// ◆ Original resource-series grammar with one complete frozen sample at a time.
using System;
using Mega.TestExecution.Observes_HostMachine;
using static Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource.ReviewBundleFormat;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed partial class PublicationStore
    {
        private enum SeriesPart { Header, Samples, Complete }

        // [Constraint] original sample values/ordinals survive, including own identities and raw dispositions/timing.
        //   No sample array or native reader is retained. A selected sample is not usable until complete SAME-byte
        //   grammar/digest qualification; a missing encoded array is not an observed series with zero samples.
        private sealed class SeriesScan
        {
            private SeriesPart _part;
            private int _version;
            private long? _count;
            private long _ordinal;
            private long? _frameLength;

            internal int Version { get { return _version; } }
            internal long? Count { get { return _count; } }
            internal bool Complete { get { return _part == SeriesPart.Complete; } }
            internal bool HasCurrent { get; private set; }
            internal MachineSample Current { get; private set; }
            internal long CurrentOrdinal { get; private set; }
            internal void ClearCurrent() { HasCurrent = false; Current = null; }

            internal void Advance(BundleValueReader reader)
            {
                ClearCurrent(); reader.CheckCut();
                switch (_part)
                {
                    case SeriesPart.Header:
                        _version = reader.ReadHeader(SeriesKind);
                        if (_version < 5)
                        { int count = reader.ArrayCount(); _count = count < 0 ? (long?)null : count; }
                        else _count = reader.NullableCount();
                        _part = SeriesPart.Samples; return;
                    case SeriesPart.Samples:
                        if (_ordinal >= (_count ?? 0))
                        { reader.End(); _part = SeriesPart.Complete; return; }
                        if (_version >= 5 && !_frameLength.HasValue)
                        { _frameLength = reader.FrameLength(); return; }
                        if (_frameLength.HasValue) reader.AdmitFrame(_frameLength.Value);
                        long from = reader.Position; Current = reader.Sample();
                        if (_frameLength.HasValue) { reader.FrameEnd(from, _frameLength.Value); _frameLength = null; }
                        HasCurrent = true; CurrentOrdinal = _ordinal++; return;
                    default:
                        throw new InvalidOperationException("The series scan is complete.");
                }
            }
        }
    }
}
