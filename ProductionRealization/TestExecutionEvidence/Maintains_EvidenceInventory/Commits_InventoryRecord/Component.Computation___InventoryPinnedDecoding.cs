// ◆ Allocation admission of pinned headers and single uses before any lossless typed scalar materialization.
using System;
using System.IO;
using System.Text;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal static partial class InventoryFormat
    {
        internal static InventoryScalarDecoding DecodeItemHeaderScalar(byte[] bytes, int offset, int available,
            long remaining, long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.ItemHeader, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    ItemSummary value = ReadItemHeader(stream, reader);
                    return stream.Position == stream.Length ? new InventoryScalarDecoding(shape, value) : new InventoryScalarDecoding(ScalarBroken());
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }
        internal static InventoryScalarDecoding DecodeUseAppendScalar(byte[] bytes, int offset, int available,
            long remaining, long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.UseAppend, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    InventoryUseAppend value = ReadUseAppend(stream, reader);
                    return stream.Position == stream.Length ? new InventoryScalarDecoding(shape, value) : new InventoryScalarDecoding(ScalarBroken());
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }
        internal static InventoryScalarDecoding DecodeHandoffBasisScalar(byte[] bytes, int offset, int available,
            long remaining, long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.HandoffBasis, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    InventoryHandoffBasis value = ReadHandoffBasis(stream, reader);
                    return stream.Position == stream.Length ? new InventoryScalarDecoding(shape, value) : new InventoryScalarDecoding(ScalarBroken());
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }
        internal static InventoryScalarDecoding DecodePinnedExecutionScalar(byte[] bytes, int offset, int available,
            long remaining, long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.PinnedExecution, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    SealedExecution value = ReadPinnedExecution(stream, reader);
                    return stream.Position == stream.Length ? new InventoryScalarDecoding(shape, value) : new InventoryScalarDecoding(ScalarBroken());
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }
        internal static InventoryScalarDecoding DecodePinnedEntryPrefixScalar(byte[] bytes, int offset, int available,
            long remaining, long limit, int version)
        {
            InventoryScalarShape shape = DescribeScalar(InventoryScalarKind.PinnedEntryPrefix, bytes, offset, available, remaining, limit, version);
            if (shape.Status != InventoryScalarStatus.Valid) return new InventoryScalarDecoding(shape);
            try
            {
                using (var stream = new MemoryStream(bytes, offset, shape.EncodedBytes, false))
                using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                {
                    InventoryParentPrefix value = ReadPinnedEntryPrefix(stream, reader);
                    return stream.Position == stream.Length ? new InventoryScalarDecoding(shape, value) : new InventoryScalarDecoding(ScalarBroken());
                }
            }
            catch (EndOfStreamException) { return new InventoryScalarDecoding(ScalarBroken()); }
            catch (ArgumentException) { return new InventoryScalarDecoding(ScalarBroken()); }
        }

        private sealed partial class InventoryRowMeasure
        {
            private InventoryDecodeState NullableLong(byte[] input, InventoryDecodeState state)
            { state = Flag(input, state); return state.Good && state.Value != 0 ? Take(state, 8) : state; }
            private InventoryDecodeState NullableFlag(byte[] input, InventoryDecodeState state)
            { state = Flag(input, state); return state.Good && state.Value != 0 ? Flag(input, state) : state; }
            private InventoryDecodeState UseSummary(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Enum(input, Reference(input, Charge(state, 96, 0)), (int)ItemUseSetStanding.Unknown);
                return NullableFlag(input, NullableFlag(input, NullableLong(input, state)));
            }
            private InventoryDecodeState ItemHeader(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Occurrence(input, Producer(input, Reference(input, Charge(state, 96, 0))));
                return Flag(input, Flag(input, UseSummary(input, state)));
            }
            private InventoryDecodeState UseAppend(byte[] input, InventoryDecodeState state)
            { return Use(input, Take(Reference(input, Charge(state, 80, 0)), 8)); }
            private InventoryDecodeState WidePrefix(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Int64(input, state);
                return state.Good && (state.Value < 0 || state.Value > (_remaining - state.Position) / 9)
                    ? state.Failed(InventoryScalarStatus.Corrupt) : state;
            }
            private InventoryDecodeState PinnedEntryPrefix(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Occurrence(input, Producer(input, Reference(input, Charge(state, 96, 0))));
                return WidePrefix(input, UseSummary(input, state));
            }
            private InventoryDecodeState HandoffBasis(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Take(Text(input, Charge(state, 256, 0)), 20);
                return Take(Flag(input, Text(input, state)), 16);
            }
            private InventoryDecodeState External(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                return Text(input, Text(input, Text(input, Charge(state, 64, 0))));
            }
            private InventoryDecodeState Activation(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = External(input, Text(input, Binding(input, Charge(state, 160, 0))));
                state = Flag(input, state);
                if (state.Good && state.Value != 0)
                    state = Flag(input, Take(Flag(input, Take(Charge(state, 64, 0), 8)), 4));
                state = Policy(input, state); state = Flag(input, state);
                if (state.Good && state.Value != 0) state = Take(Text(input, Take(Charge(state, 80, 0), 8)), 8);
                return Take(Text(input, Take(Time(input, state), 8)), 8);
            }
            private InventoryDecodeState Summary(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Terminal(input, Activation(input, Charge(state, 160, 0)));
                state = Flag(input, state);
                if (state.Good && state.Value != 0) state = Time(input, Take(Charge(state, 64, 0), 8));
                state = Take(NullableLong(input, state), 16); state = Flag(input, state);
                if (state.Good && state.Value != 0) state = Enum(input, state, (int)ObservedEffect.Unknown);
                return Flag(input, state);
            }
            private InventoryDecodeState PinnedExecution(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state); if (!state.Good || state.Value == 0) return state;
                state = Text(input, Take(Binding(input, Charge(state, 144, 0)), 16));
                return Summary(input, state);
            }
        }
    }
}
