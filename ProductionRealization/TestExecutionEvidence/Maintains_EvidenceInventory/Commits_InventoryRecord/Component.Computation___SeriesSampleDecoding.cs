// ◆ Allocation preflight of the existing series sample grammar, using only immutable local scan values.
using System;
using System.IO;
using System.Text;
using Mega.TestExecution.Observes_HostMachine;

namespace Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    internal static partial class InventoryFormat
    {
        // [Constraint] conservative Framework graph charges: MachineSample160, OwnProcessSample128, ProcessRef64,
        //   OwnedScope48, ObservationTime112; reference arrays32+8n, strings/char arrays32+2n. Decoder/control1024
        //   covers its immutable scan context, result, reader/encoding and fixed scratch. Input buffers are separate.
        internal static SeriesSampleDecoding DecodeSeriesSample(byte[] input, int offset, int availableBytes,
            long remainingRecordBytes, long maxDecodeBytes, bool materialize)
        {
            if (input == null || offset < 0 || availableBytes < 0 || availableBytes > input.Length - offset ||
                remainingRecordBytes < availableBytes || maxDecodeBytes < 0)
                return SampleAnswer(SeriesSampleDecodingStatus.Corrupt);
            var measure = new InventoryRowMeasure(offset, availableBytes, remainingRecordBytes, maxDecodeBytes);
            InventoryDecodeState state = measure.Sample(input);
            if (!state.Good) return new SeriesSampleDecoding(SampleStatus(state.Status), state.Needed, 0,
                state.Retained, state.Decode, null);
            MachineSample sample = null;
            try
            {
                if (materialize)
                {
                    using (var stream = new MemoryStream(input, offset, state.Position, false))
                    using (var reader = new BinaryReader(stream, new UTF8Encoding(false, true), true))
                    {
                        sample = ReadSample(stream, reader);
                        if (stream.Position != stream.Length) return SampleAnswer(SeriesSampleDecodingStatus.Corrupt);
                    }
                }
                return new SeriesSampleDecoding(SeriesSampleDecodingStatus.Valid, state.Position, state.Position,
                    state.Retained, state.Decode, sample);
            }
            catch (EndOfStreamException) { return SampleAnswer(SeriesSampleDecodingStatus.Corrupt); }
            catch (ArgumentException) { return SampleAnswer(SeriesSampleDecodingStatus.Corrupt); }
        }
        private static SeriesSampleDecodingStatus SampleStatus(InventoryScalarStatus status)
        {
            if (status == InventoryScalarStatus.NeedMore) return SeriesSampleDecodingStatus.NeedMore;
            if (status == InventoryScalarStatus.Capacity) return SeriesSampleDecodingStatus.Capacity;
            return SeriesSampleDecodingStatus.Corrupt;
        }
        private static SeriesSampleDecoding SampleAnswer(SeriesSampleDecodingStatus status)
        { return new SeriesSampleDecoding(status, 0, 0, 0, 0, null); }

        private sealed partial class InventoryRowMeasure
        {
            private readonly int _offset;
            private readonly int _available;
            private readonly long _remaining;
            private readonly long _limit;
            internal InventoryRowMeasure(int offset, int available, long remaining, long limit)
            { _offset = offset; _available = available; _remaining = remaining; _limit = limit; }

            private InventoryDecodeState Charge(InventoryDecodeState state, long retained, long temporary)
            {
                if (!state.Good) return state;
                if (retained < 0 || temporary < 0 || retained > long.MaxValue - state.Retained ||
                    temporary > long.MaxValue - state.Temporary) return state.Failed(InventoryScalarStatus.Capacity);
                state = state.Charged(state.Retained + retained, state.Temporary + temporary);
                return state.Retained > _limit || state.Temporary > _limit - state.Retained
                    ? state.Failed(InventoryScalarStatus.Capacity) : state;
            }
            private InventoryDecodeState Take(InventoryDecodeState state, long count)
            {
                if (!state.Good) return state;
                long next = state.Position + count;
                if (count < 0 || next > _remaining)
                    return state.Failed(InventoryScalarStatus.Corrupt);
                if (next > int.MaxValue) return state.Failed(InventoryScalarStatus.Capacity);
                if (next > _available) return state.Failed(InventoryScalarStatus.NeedMore, next);
                return state.At((int)next);
            }
            private InventoryDecodeState Int32(byte[] input, InventoryDecodeState state)
            {
                int at = _offset + state.Position;
                state = Take(state, 4);
                if (!state.Good) return state;
                int value = input[at] | input[at + 1] << 8 | input[at + 2] << 16 | input[at + 3] << 24;
                return state.Number(value);
            }
            private InventoryDecodeState Int64(byte[] input, InventoryDecodeState state)
            {
                int at = _offset + state.Position;
                state = Take(state, 8);
                if (!state.Good) return state;
                ulong value = 0;
                for (int i = 0; i < 8; i++) value |= (ulong)input[at + i] << (8 * i);
                return state.Number(unchecked((long)value));
            }
            private InventoryDecodeState Flag(byte[] input, InventoryDecodeState state)
            {
                int at = _offset + state.Position;
                state = Take(state, 1);
                if (!state.Good) return state;
                return input[at] > 1 ? state.Failed(InventoryScalarStatus.Corrupt) : state.Number(input[at]);
            }
            private InventoryDecodeState Enum(byte[] input, InventoryDecodeState state, int last)
            {
                state = Int32(input, state);
                return state.Good && (state.Value < 0 || state.Value > last)
                    ? state.Failed(InventoryScalarStatus.Corrupt) : state;
            }
            private InventoryDecodeState Moment(byte[] input, InventoryDecodeState state)
            {
                state = Int64(input, state); long ticks = state.Value;
                state = Int64(input, state); long offset = state.Value;
                if (!state.Good) return state;
                const long maximum = 14 * TimeSpan.TicksPerHour;
                if (ticks < 0 || ticks > MaxCalendarTicks || offset < -maximum || offset > maximum ||
                    offset % TimeSpan.TicksPerMinute != 0 || ticks - offset < 0 || ticks - offset > MaxCalendarTicks)
                    return state.Failed(InventoryScalarStatus.Corrupt);
                return state;
            }
            private InventoryDecodeState Measured(byte[] input, InventoryDecodeState state)
            { return Take(Enum(input, state, 2), 8); }
            private InventoryDecodeState Text(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state);
                if (!state.Good || state.Value == 0) return state;
                state = Int32(input, state);
                if (!state.Good) return state;
                if (state.Value < 0) return state.Failed(InventoryScalarStatus.Corrupt);
                long bytes = 2L * state.Value;
                if (bytes > _remaining - state.Position)
                    return state.Failed(InventoryScalarStatus.Corrupt);
                if (bytes > int.MaxValue - state.Position) return state.Failed(InventoryScalarStatus.Capacity);
                return Take(Charge(state, 32 + bytes, 32 + bytes), bytes);
            }
            private InventoryDecodeState Time(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state);
                if (!state.Good || state.Value == 0) return state;
                state = Charge(state, 112, 0); state = Text(input, state); state = Flag(input, state);
                state = Take(state, 16); state = Enum(input, state, 2);
                state = Moment(input, state); state = Moment(input, state);
                state = Enum(input, state, 1); return Take(state, 8);
            }
            private InventoryDecodeState Own(byte[] input, InventoryDecodeState state)
            {
                state = Flag(input, state);
                if (!state.Good || state.Value == 0) return state;
                state = Charge(state, 128, 0); state = Flag(input, state);
                if (state.Good && state.Value != 0)
                {
                    state = Charge(state, 64, 0); state = Take(state, 4); state = Moment(input, state);
                    state = Flag(input, state);
                    if (state.Good && state.Value != 0)
                    { state = Charge(state, 48, 0); state = Text(input, state); state = Enum(input, state, 1); }
                }
                for (int i = 0; i < 5; i++) state = Measured(input, state);
                return state;
            }
            internal InventoryDecodeState Sample(byte[] input)
            {
                var state = new InventoryDecodeState(InventoryScalarStatus.Valid, 0, 96, 1024, 0, 0);
                state = Charge(state, 160, 0);
                for (int i = 0; i < 6; i++) state = Measured(input, state);
                state = Flag(input, state);
                if (state.Good && state.Value != 0)
                {
                    state = Int32(input, state);
                    if (!state.Good) return state;
                    if (state.Value < 0 || state.Value > _remaining - state.Position)
                        return state.Failed(InventoryScalarStatus.Corrupt);
                    int count = (int)state.Value;
                    long array = 32 + 8L * count;
                    state = Charge(state, array, array);
                    for (int i = 0; i < count && state.Good; i++) state = Own(input, state);
                }
                return Time(input, state);
            }
        }
    }
}
