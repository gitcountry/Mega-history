// ◆ Closed resource samples for the series codec and store cases: every field distinctive, with the lossless edges.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] samples exercise the lossless promises: a NaN with a payload and a negative zero, every
    //   Disposition, a null and a default Own, a null own entry, a null process and scope, a null Observed and an
    //   unpaired surrogate in a scope id.
    internal static class SeriesSpecimen
    {
        internal static ProducerRef Producer(long generation = 1, string execution = "exec-1") { return new ProducerRef(execution, "sampler", EvidenceSourceKind.ResourceSeries, generation); }

        internal static MachineSample Sample(long tick)
        {
            var own = ImmutableArray.Create(
                new OwnProcessSample(new ProcessRef(4242, new DateTimeOffset(2026, 10, 25, 1, 2, 3, TimeSpan.FromHours(2)), new OwnedScope("scope-\uDC01", OwnedScopeKind.SharedWorker)),
                    new Measured<double>(Disposition.Observed, -0.0), new Measured<TimeSpan>(Disposition.Absent, TimeSpan.FromTicks(tick)), new Measured<long>(Disposition.Unavailable, -tick),
                    new Measured<long>(Disposition.Observed, long.MaxValue), new Measured<long>(Disposition.Observed, long.MinValue)),
                new OwnProcessSample(null, default(Measured<double>), default(Measured<TimeSpan>), default(Measured<long>), default(Measured<long>), default(Measured<long>)),
                null);
            return new MachineSample(new Measured<double>(Disposition.Observed, BitConverter.Int64BitsToDouble(0x7FF8000000000123 + tick)), new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromTicks(tick * 10)),
                new Measured<TimeSpan>(Disposition.Unavailable, TimeSpan.MaxValue), new Measured<long>(Disposition.Observed, tick), new Measured<long>(Disposition.Absent, 0), new Measured<long>(Disposition.Observed, 1L << 40),
                own, InventorySpecimen.Time(tick));
        }

        internal static MachineSample Bare() { return new MachineSample(default(Measured<double>), default(Measured<TimeSpan>), default(Measured<TimeSpan>), default(Measured<long>), default(Measured<long>), default(Measured<long>), default(ImmutableArray<OwnProcessSample>), null); }

        internal static ImmutableArray<MachineSample> Batch(long firstTick, int count)
        {
            MachineSample[] samples = new MachineSample[count];
            for (int i = 0; i < count; i++) samples[i] = Sample(firstTick + i);
            return ImmutableArray.Create(samples);
        }

        // [Constraint] every field of a sample as text, doubles by their exact bits, for exact comparison.
        internal static List<string> Of(MachineSample s)
        {
            var f = new List<string>();
            if (s == null) { f.Add("sample=null"); return f; }
            f.Add(M(s.CpuPercent)); f.Add(M(s.CpuBusyTime)); f.Add(M(s.CpuCapacityTime)); f.Add(M(s.MemoryInUseBytes)); f.Add(M(s.MemoryAvailableBytes)); f.Add(M(s.FreeDiskBytes));
            if (s.Own.IsDefault) f.Add("own=default");
            else
            {
                f.Add("own.count=" + s.Own.Length.ToString(CultureInfo.InvariantCulture));
                foreach (OwnProcessSample o in s.Own)
                {
                    if (o == null) { f.Add("o=null"); continue; }
                    f.Add(o.Process == null ? "p=null" : "p=" + o.Process.Pid.ToString(CultureInfo.InvariantCulture) + "/" + o.Process.StartTime.Ticks.ToString(CultureInfo.InvariantCulture) + "/" + o.Process.StartTime.Offset.Ticks.ToString(CultureInfo.InvariantCulture)
                        + (o.Process.Scope == null ? "/scope=null" : "/" + Units(o.Process.Scope.ScopeId) + "/" + o.Process.Scope.Kind));
                    f.Add(M(o.CpuPercentOfMachine)); f.Add(M(o.ProcessorTime)); f.Add(M(o.PrivateBytes)); f.Add(M(o.IoReadBytes)); f.Add(M(o.IoWriteBytes));
                }
            }
            ObservationTime t = s.Observed;
            f.Add(t == null ? "observed=null" : "observed=" + Units(t.ClockDomain) + "/" + t.SourceKnown + "/" + t.SourceTick + "/" + t.ReceiptTick + "/" + t.UtcDisposition + "/" + t.UtcBefore.Ticks + "/" + t.UtcBefore.Offset.Ticks
                + "/" + t.UtcAfter.Ticks + "/" + t.Shape + "/" + t.Precision.Ticks);
            return f;
        }

        private static string M(Measured<double> m) { return m.Disposition + ":" + BitConverter.DoubleToInt64Bits(m.Value).ToString(CultureInfo.InvariantCulture); }
        private static string M(Measured<TimeSpan> m) { return m.Disposition + ":" + m.Value.Ticks.ToString(CultureInfo.InvariantCulture); }
        private static string M(Measured<long> m) { return m.Disposition + ":" + m.Value.ToString(CultureInfo.InvariantCulture); }

        private static string Units(string text)
        {
            if (text == null) return "null";
            var b = new System.Text.StringBuilder();
            foreach (char c in text) b.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
            return b.ToString();
        }
    }
}
