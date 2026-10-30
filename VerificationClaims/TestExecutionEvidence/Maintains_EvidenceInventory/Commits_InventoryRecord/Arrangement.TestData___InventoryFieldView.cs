// ◆ Every field of one original inventory row as ordered text, with default/null/unknown kept distinct.
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] null, empty, default and present stay distinct; text is shown by code unit so an unpaired surrogate
    //   is compared exactly. Jobs, handoff and seal are shown field by field by SealFieldView.
    internal static class InventoryFieldView
    {
        internal static List<string> Of(EvidenceReference item) { var fields = new List<string>(); Reference(fields, item); return fields; }
        internal static List<string> Of(EvidenceGap gap) { var fields = new List<string>(); if (gap == null) fields.Add("gap=null"); else Gap(fields, gap); return fields; }
        internal static List<string> Of(ItemSummary item)
        {
            var fields = new List<string>();
            Item(fields, item);
            return fields;
        }

        internal static void Each<V>(List<string> f, string name, ImmutableArray<V> values, System.Action<V, List<string>> add) where V : class
        {
            if (values.IsDefault) { f.Add(name + "=default"); return; }
            f.Add(name + ".count=" + N(values.Length));
            foreach (V v in values)
            {
                if (v == null) { f.Add(name + ".null"); continue; }
                add(v, f);
            }
        }

        internal static void Binding(List<string> f, string name, ExecutionBinding b)
        {
            if (b == null) { f.Add(name + "=null"); return; }
            f.Add(name + ".root=" + (b.Root == null ? "null" : T(b.Root.Identity)));
            f.Add(name + ".exec=" + T(b.ExecutionId));
            f.Add(name + ".act=" + T(b.ActivationId));
        }

        private static void Producer(List<string> f, ProducerSummary p)
        {
            ProducerRef(f, p.Producer);
            f.Add("p.standing=" + p.Standing);
            f.Add("p.retiredBy=" + (p.RetiredBy.HasValue ? p.RetiredBy.Value.ToString() : "null"));
        }

        internal static void ProducerRef(List<string> f, ProducerRef p)
        {
            if (p == null) { f.Add("producer=null"); return; }
            f.Add("producer=" + T(p.ExecutionId) + "|" + T(p.ProducerId) + "|" + p.Source + "|" + N(p.Generation));
        }

        private static void Item(List<string> f, ItemSummary i)
        {
            Reference(f, i.Item);
            ProducerRef(f, i.Producer);
            Occurrence(f, i.Occurrence);
            UseSummary(f, i.UseSummary);
            f.Add("marked=" + i.RetirementMarked);
            f.Add("deleted=" + i.DeletionEstablished);
        }

        internal static void UseSummary(List<string> fields, ItemUseSummary summary)
        {
            if (summary == null) { fields.Add("uses.summary=null"); return; }
            Reference(fields, summary.Item);
            fields.Add("uses.standing=" + summary.Standing);
            fields.Add("uses.count=" + (summary.Count.HasValue ? N(summary.Count.Value) : "null"));
            fields.Add("uses.still=" + (summary.HasAdmittedStill.HasValue ? summary.HasAdmittedStill.Value.ToString() : "null"));
            fields.Add("uses.input=" + (summary.AllVideoInput.HasValue ? summary.AllVideoInput.Value.ToString() : "null"));
        }

        internal static void Reference(List<string> f, EvidenceReference e)
        {
            f.Add(e == null ? "ref=null" : "ref=" + T(e.ExecutionId) + "|" + T(e.ItemId) + "|" + N(e.InventoryRevision) + "|" + T(e.Generation) + "|" + N(e.Length) + "|" + T(e.Sha256));
        }

        internal static void Occurrence(List<string> f, SourceOccurrence o)
        {
            if (o == null) { f.Add("occ=null"); return; }
            f.Add("occ.id=" + T(o.OccurrenceId));
            Session(f, "occ.session", o.Session);
            Time(f, "occ.captured", o.Captured);
            f.Add("occ.held=" + o.Held);
            f.Add("occ.binding=" + (o.Binding == null ? "null" : N(o.Binding.Length) + "|" + T(o.Binding.Sha256)));
        }

        internal static void Session(List<string> f, string name, ObservedSession s)
        {
            f.Add(name + "=" + (s == null ? "null" : T(s.SessionId) + "|" + N(s.Occurrence)));
        }

        internal static void Command(List<string> f, string name, CommandReference c)
        {
            f.Add(name + "=" + (c == null ? "null" : T(c.ExecutionId) + "|" + T(c.AdmissionId) + "|" + N(c.Sequence)));
        }

        internal static void Uses(List<string> f, ImmutableArray<ItemUse> uses)
        {
            Each(f, "uses", uses, (u, x) =>
            {
                x.Add("u.role=" + u.Role);
                x.Add("u.req=" + u.Requirement);
                Command(x, "u.cmd", u.Command);
                x.Add("u.window=" + T(u.WindowId));
                x.Add("u.class=" + Class(u.TriggerClass));
            });
        }

        internal static string Class(TriggerClass? value) { return value.HasValue ? value.Value.ToString() : "null"; }

        internal static void Obligation(List<string> f, string name, EvidenceObligation o)
        {
            f.Add(name + "=" + (o == null ? "null" : o.Source + "|" + o.Requirement + "|" + Class(o.TriggerClass)));
        }

        internal static void Gap(List<string> f, EvidenceGap g)
        {
            f.Add("g.id=" + T(g.GapId));
            Obligation(f, "g.obligation", g.Obligation);
            f.Add("g.req=" + g.Requirement);
            f.Add("g.kind=" + g.Kind);
            f.Add("g.stage=" + T(g.Stage));
            Time(f, "g.from", g.From);
            Time(f, "g.to", g.To);
            f.Add("g.diag=" + T(g.Diagnostics));
        }

        internal static void Job(List<string> f, JobRef j)
        {
            f.Add("job=" + (j == null ? "null" : T(j.ExecutionId) + "|" + T(j.JobId) + "|" + T(j.TriggerId) + "|" + N(j.AcceptedRevision)));
        }

        internal static void Time(List<string> f, string name, ObservationTime t)
        {
            if (t == null) { f.Add(name + "=null"); return; }
            f.Add(name + "=" + T(t.ClockDomain) + "|" + t.SourceKnown + "|" + N(t.SourceTick) + "|" + N(t.ReceiptTick) + "|" + t.UtcDisposition + "|"
                + Moment(t.UtcBefore) + "|" + Moment(t.UtcAfter) + "|" + t.Shape + "|" + N(t.Precision.Ticks));
        }

        internal static string Moment(System.DateTimeOffset value) { return N(value.Ticks) + "@" + N(value.Offset.Ticks); }

        internal static string N(long value) { return value.ToString(CultureInfo.InvariantCulture); }

        internal static string T(string value)
        {
            if (value == null) return "<null>";
            var units = new System.Text.StringBuilder("\"");
            foreach (char c in value) units.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture)).Append(' ');
            return units.Append('"').ToString();
        }
    }
}
