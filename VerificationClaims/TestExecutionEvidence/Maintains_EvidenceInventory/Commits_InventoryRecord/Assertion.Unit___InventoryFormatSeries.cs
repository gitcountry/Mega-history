// ◆ Unit cases for InventoryFormat's private resource series codec: lossless batch bodies, the record chain and its
//   refusals, the batch identity and chain genesis, and the series' own golden bytes.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] Expectations come from InventoryFormat's series Constraints; samples are SeriesSpecimen's.
    public sealed class InventoryFormatSeriesUnitTest
    {
        private const string Root = "D:\\owned-root";
        private static readonly ExecutionBinding Binding = InventorySpecimen.Binding(Root);

        [Fact]
        public void SeriesBody_RoundTripsEverySampleFieldExactly_AndItsProducerAndSequence()
        {
            ImmutableArray<MachineSample> samples = ImmutableArray.Create(SeriesSpecimen.Sample(5), SeriesSpecimen.Bare(), SeriesSpecimen.Sample(6));
            byte[] body = InventoryFormat.EncodeSeriesBody(SeriesSpecimen.Producer(), 7, samples);
            byte[] record = InventoryFormat.EncodeSeriesRecord(4, 0, 0, samples.Length, InventoryFormat.SeriesGenesis(Binding), body);

            SeriesRecord found = InventoryFormat.InspectSeriesRecord(record, 0, InventoryFormat.SeriesGenesis(Binding), 0, 0, 0);
            ImmutableArray<MachineSample> decoded = InventoryFormat.SeriesSamples(record, 0, found);

            Assert.Equal(record.Length, found.Length);
            Assert.Equal(4, found.Revision);
            Assert.Equal(3, found.Count);
            Assert.Equal(InventoryFormat.SeriesRecordDigest(record), found.Digest);
            Assert.Equal(InventoryFormat.SeriesIdentity(SeriesSpecimen.Producer(), 7), found.Identity);
            Assert.Equal(InventoryFormat.Sha256Hex(body), found.BodyDigest);
            Assert.Equal(samples.Length, decoded.Length);
            for (int i = 0; i < samples.Length; i++) Assert.Equal(SeriesSpecimen.Of(samples[i]), SeriesSpecimen.Of(decoded[i]));
        }

        [Fact]
        public void SeriesBody_IsNull_ForNoSamplesANegativeSequenceANullSampleOrAnUnrepresentableValue()
        {
            MachineSample outOfRange = new MachineSample(new Measured<double>((Disposition)7, 1), default(Measured<TimeSpan>), default(Measured<TimeSpan>), default(Measured<long>), default(Measured<long>),
                default(Measured<long>), default(ImmutableArray<OwnProcessSample>), null);

            Assert.Null(InventoryFormat.EncodeSeriesBody(SeriesSpecimen.Producer(), 0, ImmutableArray<MachineSample>.Empty));
            Assert.Null(InventoryFormat.EncodeSeriesBody(SeriesSpecimen.Producer(), 0, default(ImmutableArray<MachineSample>)));
            Assert.Null(InventoryFormat.EncodeSeriesBody(SeriesSpecimen.Producer(), -1, SeriesSpecimen.Batch(1, 1)));
            Assert.Null(InventoryFormat.EncodeSeriesBody(SeriesSpecimen.Producer(), 0, ImmutableArray.Create(SeriesSpecimen.Sample(1), null)));
            Assert.Null(InventoryFormat.EncodeSeriesBody(SeriesSpecimen.Producer(), 0, ImmutableArray.Create(outOfRange)));
            Assert.Null(InventoryFormat.EncodeSeriesBody(null, 0, SeriesSpecimen.Batch(1, 1)));
            Assert.NotNull(InventoryFormat.EncodeSeriesBody(SeriesSpecimen.Producer(), 0, SeriesSpecimen.Batch(1, 1)));
        }

        [Fact]
        public void InspectSeriesRecord_RefusesEveryBrokenFieldOrLink_AndAcceptsTheIntactChain()
        {
            string genesis = InventoryFormat.SeriesGenesis(Binding);
            byte[] body = InventoryFormat.EncodeSeriesBody(SeriesSpecimen.Producer(), 0, SeriesSpecimen.Batch(1, 2));
            byte[] first = InventoryFormat.EncodeSeriesRecord(3, 0, 0, 2, genesis, body);
            byte[] second = InventoryFormat.EncodeSeriesRecord(5, 1, 2, 2, InventoryFormat.SeriesRecordDigest(first), InventoryFormat.EncodeSeriesBody(SeriesSpecimen.Producer(), 1, SeriesSpecimen.Batch(3, 2)));
            byte[] both = new byte[first.Length + second.Length];
            Array.Copy(first, both, first.Length);
            Array.Copy(second, 0, both, first.Length, second.Length);
            var refused = new List<string>();
            for (int at = 0; at < first.Length; at++)
            {
                byte[] flipped = (byte[])first.Clone();
                flipped[at] ^= 0x10;
                if (InventoryFormat.InspectSeriesRecord(flipped, 0, genesis, 0, 0, 0) != null) refused.Add("flip@" + at);
            }

            Assert.Empty(refused);
            Assert.NotNull(InventoryFormat.InspectSeriesRecord(both, first.Length, InventoryFormat.SeriesRecordDigest(first), 1, 2, 3));
            Assert.Null(InventoryFormat.InspectSeriesRecord(both, first.Length, genesis, 1, 2, 3));
            Assert.Null(InventoryFormat.InspectSeriesRecord(both, first.Length, InventoryFormat.SeriesRecordDigest(first), 2, 2, 3));
            Assert.Null(InventoryFormat.InspectSeriesRecord(both, first.Length, InventoryFormat.SeriesRecordDigest(first), 1, 1, 3));
            Assert.Null(InventoryFormat.InspectSeriesRecord(both, first.Length, InventoryFormat.SeriesRecordDigest(first), 1, 2, 5));
            Assert.Null(InventoryFormat.InspectSeriesRecord(first, 0, InventoryFormat.SeriesGenesis(InventorySpecimen.Binding(Root, "exec-2")), 0, 0, 0));
            Assert.Null(InventoryFormat.InspectSeriesRecord(InventoryFormat.EncodeSeriesRecord(3, 0, 0, 0, genesis, body), 0, genesis, 0, 0, 0));
            Assert.Null(InventoryFormat.InspectSeriesRecord(InventoryFormat.EncodeSeriesRecord(3, 0, 0, 0, genesis, EmptyBody()), 0, genesis, 0, 0, 0));
            Assert.Null(InventoryFormat.InspectSeriesRecord(InventoryFormat.EncodeSeriesRecord(3, 0, 0, 3, genesis, body), 0, genesis, 0, 0, 0));
        }

        // [Constraint] a body of no samples, which EncodeSeriesBody never writes: a one-sample body cut to its prefix
        //   (producer, sequence) with a count of 0, where a sample's length is the difference of a two-sample body.
        private static byte[] EmptyBody()
        {
            byte[] one = InventoryFormat.EncodeSeriesBody(SeriesSpecimen.Producer(), 0, SeriesSpecimen.Batch(1, 1));
            byte[] two = InventoryFormat.EncodeSeriesBody(SeriesSpecimen.Producer(), 0, ImmutableArray.Create(SeriesSpecimen.Sample(1), SeriesSpecimen.Sample(1)));
            int prefix = one.Length - (two.Length - one.Length);
            byte[] empty = new byte[prefix];
            Array.Copy(one, empty, prefix);
            for (int i = 1; i <= 4; i++) empty[prefix - i] = 0;
            return empty;
        }

        // [Constraint] the series' own bytes written out: the genesis, one record's chain digest and one batch identity
        //   under SeriesVersion 1. They pin the series layout independently of the frame Version, so a layout change
        //   is a reviewed format change and a frame version change leaves them unchanged.
        [Fact]
        public void TheSeries_IsItsGoldenBytes_UnderSeriesVersion1()
        {
            string genesis = InventoryFormat.SeriesGenesis(Binding);
            byte[] record = InventoryFormat.EncodeSeriesRecord(3, 0, 0, 2, genesis, InventoryFormat.EncodeSeriesBody(SeriesSpecimen.Producer(), 7, SeriesSpecimen.Batch(1, 2)));

            Assert.Equal(1, InventoryFormat.SeriesVersion);
            Assert.Equal(1, BitConverter.ToInt32(record, 8));
            Assert.Equal("89df830d96dca491e2c3a7a4ac835ac568a246a53ee013916e14e3353138975c", genesis);
            Assert.Equal("973a265f761a03485088235c6373168eff3ae2ea1f9e753ba9855aaaa11a9cdf", InventoryFormat.SeriesRecordDigest(record));
            Assert.Equal("73f4a28b4298d4788d6774cb20c944dcdb1db60f4d98046db008ad3148bd8bcb", InventoryFormat.SeriesIdentity(SeriesSpecimen.Producer(), 7));
        }

        [Fact]
        public void ABodyWithABytePastItsLastSample_IsNoRecord()
        {
            byte[] body = InventoryFormat.EncodeSeriesBody(SeriesSpecimen.Producer(), 0, SeriesSpecimen.Batch(1, 2));
            byte[] longer = new byte[body.Length + 1];
            Array.Copy(body, longer, body.Length);
            string genesis = InventoryFormat.SeriesGenesis(Binding);

            Assert.NotNull(InventoryFormat.InspectSeriesRecord(InventoryFormat.EncodeSeriesRecord(1, 0, 0, 2, genesis, body), 0, genesis, 0, 0, 0));
            Assert.Null(InventoryFormat.InspectSeriesRecord(InventoryFormat.EncodeSeriesRecord(1, 0, 0, 2, genesis, longer), 0, genesis, 0, 0, 0));
        }

        [Fact]
        public void AHostileSampleCount_IsNoRecord_AndNothingIsAllocatedForIt()
        {
            byte[] one = InventoryFormat.EncodeSeriesBody(SeriesSpecimen.Producer(), 0, SeriesSpecimen.Batch(1, 1));
            byte[] two = InventoryFormat.EncodeSeriesBody(SeriesSpecimen.Producer(), 0, SeriesSpecimen.Batch(1, 2));
            int at = 0;
            while (one[at] == two[at]) at++;
            byte[] hostile = (byte[])one.Clone();
            Array.Copy(BitConverter.GetBytes(int.MaxValue), 0, hostile, at, 4);
            string genesis = InventoryFormat.SeriesGenesis(Binding);

            Assert.Null(InventoryFormat.InspectSeriesRecord(InventoryFormat.EncodeSeriesRecord(1, 0, 0, int.MaxValue, genesis, hostile), 0, genesis, 0, 0, 0));
        }

        [Fact]
        public void SeriesIdentityAndGenesis_FoldOnlyTheExecutionIdsCase()
        {
            string identity = InventoryFormat.SeriesIdentity(SeriesSpecimen.Producer(), 7);

            Assert.Equal(identity, InventoryFormat.SeriesIdentity(SeriesSpecimen.Producer(execution: "EXEC-1"), 7));
            Assert.NotEqual(identity, InventoryFormat.SeriesIdentity(SeriesSpecimen.Producer(), 8));
            Assert.NotEqual(identity, InventoryFormat.SeriesIdentity(SeriesSpecimen.Producer(generation: 2), 7));
            Assert.NotEqual(identity, InventoryFormat.SeriesIdentity(new ProducerRef("exec-1", "SAMPLER", EvidenceSourceKind.ResourceSeries, 1), 7));
            Assert.Equal(InventoryFormat.SeriesGenesis(Binding), InventoryFormat.SeriesGenesis(InventorySpecimen.Binding(Root, "EXEC-1")));
            Assert.NotEqual(InventoryFormat.SeriesGenesis(Binding), InventoryFormat.SeriesGenesis(InventorySpecimen.Binding(Root, "exec-1", "ACT-1")));
            Assert.NotEqual(InventoryFormat.SeriesGenesis(Binding), InventoryFormat.SeriesGenesis(InventorySpecimen.Binding("D:\\OWNED-ROOT")));
        }
    }
}
