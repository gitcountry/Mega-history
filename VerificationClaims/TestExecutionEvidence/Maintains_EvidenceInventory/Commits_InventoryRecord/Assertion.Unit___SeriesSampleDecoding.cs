// ◆ Actual codec preflight refuses nested allocation pressure and permits the same accepted lossless sample.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord;
using Xunit;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    public sealed class SeriesSampleDecodingUnitTest
    {
        [Fact]
        public void Decode_AdmitsTheWholeNestedOwnGraph_AndPreservesRawTextNullsAndMeasuredBits()
        {
            string opaque = "clock\uD800\0\uDC00";
            var process = new ProcessRef(19, new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(-4)),
                new OwnedScope(opaque, OwnedScopeKind.SharedWorker));
            var own = ImmutableArray.Create<OwnProcessSample>(null, Own(null), Own(process));
            MachineSample expected = Sample(own, Time(opaque));
            byte[] encoded = Encoded(expected);
            SeriesSampleDecoding actual = InventoryFormat.DecodeSeriesSample(encoded, 0, encoded.Length,
                encoded.Length, 1024 * 1024, true);
            Assert.Equal(SeriesSampleDecodingStatus.Valid, actual.Status);
            Assert.Equal(encoded.Length, actual.EncodedBytes);
            Assert.Equal(3, actual.Sample.Own.Length);
            Assert.Null(actual.Sample.Own[0]);
            Assert.Null(actual.Sample.Own[1].Process);
            Assert.Equal(19, actual.Sample.Own[2].Process.Pid);
            Assert.Equal(process.StartTime, actual.Sample.Own[2].Process.StartTime);
            Assert.Equal(opaque, actual.Sample.Own[2].Process.Scope.ScopeId);
            Assert.Equal(OwnedScopeKind.SharedWorker, actual.Sample.Own[2].Process.Scope.Kind);
            Assert.Equal(opaque, actual.Sample.Observed.ClockDomain);
            Assert.Equal(BitConverter.DoubleToInt64Bits(expected.CpuPercent.Value),
                BitConverter.DoubleToInt64Bits(actual.Sample.CpuPercent.Value));
            Assert.Equal(Disposition.Unavailable, actual.Sample.CpuPercent.Disposition);
            Assert.Equal(expected.Own[2].IoWriteBytes.Value, actual.Sample.Own[2].IoWriteBytes.Value);
            Assert.True(actual.DecodeBytes > actual.RetainedBytes);
        }

        [Fact]
        public void Decode_SameThreeMiCodeUnitShapeHasCapacityThenHealthyProgress_WithoutAnEncodedFourMiLimit()
        {
            string large = new string('\uD800', 3 * 1024 * 1024);
            MachineSample expected = Sample(ImmutableArray.Create(Own(new ProcessRef(21, DateTimeOffset.MinValue,
                new OwnedScope(large, OwnedScopeKind.Execution)))), Time(null));
            byte[] encoded = Encoded(expected);
            Assert.True(encoded.Length > 6 * 1024 * 1024);
            SeriesSampleDecoding small = InventoryFormat.DecodeSeriesSample(encoded, 0, encoded.Length,
                encoded.Length, 1024 * 1024, true);
            Assert.Equal(SeriesSampleDecodingStatus.Capacity, small.Status);
            Assert.Null(small.Sample);
            SeriesSampleDecoding shape = InventoryFormat.DecodeSeriesSample(encoded, 0, encoded.Length,
                encoded.Length, 32L * 1024 * 1024, false);
            Assert.Equal(SeriesSampleDecodingStatus.Valid, shape.Status);
            Assert.Null(shape.Sample);
            Assert.Equal(SeriesSampleDecodingStatus.Capacity, InventoryFormat.DecodeSeriesSample(encoded, 0,
                encoded.Length, encoded.Length, shape.DecodeBytes - 1, true).Status);
            SeriesSampleDecoding actual = InventoryFormat.DecodeSeriesSample(encoded, 0, encoded.Length,
                encoded.Length, shape.DecodeBytes, true);
            Assert.Equal(SeriesSampleDecodingStatus.Valid, actual.Status);
            Assert.Equal(large, actual.Sample.Own[0].Process.Scope.ScopeId);
            Assert.Null(actual.Sample.Observed.ClockDomain);
            Assert.Equal(shape.RetainedBytes, actual.RetainedBytes);
        }

        [Fact]
        public void Decode_FragmentsHaveOnlyProgress_AndMissingOwnIsDistinctFromPresentEmpty()
        {
            var cases = new[] { default(ImmutableArray<OwnProcessSample>), ImmutableArray<OwnProcessSample>.Empty };
            foreach (ImmutableArray<OwnProcessSample> own in cases)
            {
                byte[] encoded = Encoded(Sample(own, null));
                for (int length = 0; length < encoded.Length; length++)
                {
                    SeriesSampleDecoding partial = InventoryFormat.DecodeSeriesSample(encoded, 0, length,
                        encoded.Length, 10000, true);
                    Assert.Equal(SeriesSampleDecodingStatus.NeedMore, partial.Status);
                    Assert.Null(partial.Sample);
                    Assert.True(partial.NeededBytes > length);
                    Assert.True(partial.NeededBytes <= encoded.Length);
                }
                SeriesSampleDecoding full = InventoryFormat.DecodeSeriesSample(encoded, 0, encoded.Length,
                    encoded.Length, 10000, true);
                Assert.Equal(SeriesSampleDecodingStatus.Valid, full.Status);
                Assert.Equal(own.IsDefault, full.Sample.Own.IsDefault);
                if (!own.IsDefault) Assert.Empty(full.Sample.Own);
                Assert.Null(full.Sample.Observed);
            }
        }

        [Fact]
        public void Decode_RejectsMalformedNestedCountsEnumsAndMoments_EvenDuringNonmaterializingQualification()
        {
            byte[] encoded = Encoded(Sample(ImmutableArray<OwnProcessSample>.Empty, null));
            // [Constraint] six measured fields occupy 72 bytes; then the Own-present flag and its four-byte count.
            encoded[73] = 0xff; encoded[74] = 0xff; encoded[75] = 0xff; encoded[76] = 0x7f;
            Assert.Equal(SeriesSampleDecodingStatus.Corrupt, InventoryFormat.DecodeSeriesSample(encoded, 0,
                encoded.Length, encoded.Length, long.MaxValue, false).Status);
            Assert.Equal(SeriesSampleDecodingStatus.Capacity, InventoryFormat.DecodeSeriesSample(encoded, 0,
                encoded.Length, int.MaxValue + 100L, 10000, false).Status);
            byte[] invalidEnum = Encoded(Sample(default(ImmutableArray<OwnProcessSample>), null));
            invalidEnum[0] = 3;
            Assert.Equal(SeriesSampleDecodingStatus.Corrupt, InventoryFormat.DecodeSeriesSample(invalidEnum, 0,
                invalidEnum.Length, invalidEnum.Length, 10000, false).Status);
            byte[] invalidMoment = Encoded(Sample(ImmutableArray.Create(Own(new ProcessRef(5,
                DateTimeOffset.MinValue, null))), null));
            // [Constraint] Measured(72), Own flag/count(5), non-null own/process(2), pid(4), then the process
            //   moment's ticks.
            for (int i = 83; i < 91; i++) invalidMoment[i] = 0xff;
            Assert.Equal(SeriesSampleDecodingStatus.Corrupt, InventoryFormat.DecodeSeriesSample(invalidMoment, 0,
                invalidMoment.Length, invalidMoment.Length, 10000, false).Status);
            byte[] healthy = Encoded(Sample(ImmutableArray.Create(Own(null)), null));
            Assert.Equal(SeriesSampleDecodingStatus.Valid, InventoryFormat.DecodeSeriesSample(healthy, 0,
                healthy.Length, healthy.Length, 10000, true).Status);
        }

        private static byte[] Encoded(MachineSample sample)
        {
            byte[] body = InventoryFormat.EncodeSeriesBody(new ProducerRef(null, null, (EvidenceSourceKind)0, 0),
                0, ImmutableArray.Create(sample));
            // [Constraint] own codec fixture: producer flag, two null text flags, source enum, generation, batch
            //   sequence/count.
            const int prefix = 1 + 1 + 1 + 4 + 8 + 8 + 4;
            byte[] encoded = new byte[body.Length - prefix];
            Array.Copy(body, prefix, encoded, 0, encoded.Length);
            return encoded;
        }
        private static ObservationTime Time(string domain)
        { return new ObservationTime(domain, false, -1, 17, Disposition.Unavailable,
            DateTimeOffset.MinValue, DateTimeOffset.MaxValue, TimeShape.Interval, TimeSpan.FromTicks(-3)); }
        private static OwnProcessSample Own(ProcessRef process)
        { return new OwnProcessSample(process, new Measured<double>(Disposition.Absent, -0.0),
            new Measured<TimeSpan>(Disposition.Unavailable, TimeSpan.MinValue),
            new Measured<long>(Disposition.Observed, -1), new Measured<long>(Disposition.Absent, 7),
            new Measured<long>(Disposition.Unavailable, long.MaxValue)); }
        private static MachineSample Sample(ImmutableArray<OwnProcessSample> own, ObservationTime observed)
        { return new MachineSample(new Measured<double>(Disposition.Unavailable,
                BitConverter.Int64BitsToDouble(unchecked((long)0xfff8000000000171))),
            new Measured<TimeSpan>(Disposition.Observed, TimeSpan.MinValue),
            new Measured<TimeSpan>(Disposition.Absent, TimeSpan.MaxValue),
            new Measured<long>(Disposition.Unavailable, -1), new Measured<long>(Disposition.Absent, 0),
            new Measured<long>(Disposition.Observed, long.MaxValue), own, observed); }
    }
}
