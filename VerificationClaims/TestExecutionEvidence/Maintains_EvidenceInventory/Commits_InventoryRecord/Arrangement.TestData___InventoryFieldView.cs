// ◆ Every field of an inventory record as ordered text, so two records compare field by field with presence kept.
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
    //   is compared exactly. Jobs, handoff and seal are shown only by presence and count (their codec is owed).
    internal static class InventoryFieldView
    {
        internal static List<string> Of(InventoryRecord r)
        {
            var f = new List<string>();
            Binding(f, "binding", r.Binding);
            f.Add("revision=" + N(r.Revision));
            Each(f, "producers", r.Producers, (p, x) => Producer(x, p));
            Each(f, "items", r.Items, (i, x) => Item(x, i));
            Each(f, "qualifications", r.Qualifications, (q, x) => { x.Add("q.item=" + T(q.ItemId)); x.Add("q.kind=" + q.Kind); x.Add("q.rule=" + T(q.RuleId)); });
            Each(f, "gaps", r.Gaps, (g, x) => Gap(x, g));
            f.Add("samples=" + N(r.Samples));
            f.Add("jobs=" + (r.Jobs.IsDefault ? "default" : N(r.Jobs.Length)));
            f.Add("handoff=" + (r.Handoff == null ? "null" : "present"));
            f.Add("seal=" + (r.Seal == null ? "null" : "present"));
            Each(f, "cleanup", r.Cleanup, (d, x) => { x.Add("d.id=" + T(d.DutyId)); x.Add("d.kind=" + d.Kind); Job(x, d.Job); x.Add("d.locator=" + T(d.Locator)); x.Add("d.done=" + d.Done); });
            return f;
        }

        private static void Each<V>(List<string> f, string name, ImmutableArray<V> values, System.Action<V, List<string>> add) where V : class
        {
            if (values.IsDefault) { f.Add(name + "=default"); return; }
            f.Add(name + ".count=" + N(values.Length));
            foreach (V v in values)
            {
                if (v == null) { f.Add(name + ".null"); continue; }
                add(v, f);
            }
        }

        private static void Binding(List<string> f, string name, ExecutionBinding b)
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

        private static void ProducerRef(List<string> f, ProducerRef p)
        {
            if (p == null) { f.Add("producer=null"); return; }
            f.Add("producer=" + T(p.ExecutionId) + "|" + T(p.ProducerId) + "|" + p.Source + "|" + N(p.Generation));
        }

        private static void Item(List<string> f, ItemSummary i)
        {
            EvidenceReference e = i.Item;
            f.Add(e == null ? "ref=null" : "ref=" + T(e.ExecutionId) + "|" + T(e.ItemId) + "|" + N(e.InventoryRevision) + "|" + T(e.Generation) + "|" + N(e.Length) + "|" + T(e.Sha256));
            ProducerRef(f, i.Producer);
            SourceOccurrence o = i.Occurrence;
            if (o == null) f.Add("occ=null");
            else
            {
                f.Add("occ.id=" + T(o.OccurrenceId));
                f.Add("occ.session=" + (o.Session == null ? "null" : T(o.Session.SessionId) + "|" + N(o.Session.Occurrence)));
                Time(f, "occ.captured", o.Captured);
                f.Add("occ.held=" + o.Held);
                f.Add("occ.binding=" + (o.Binding == null ? "null" : N(o.Binding.Length) + "|" + T(o.Binding.Sha256)));
            }
            Each(f, "uses", i.Uses, (u, x) =>
            {
                x.Add("u.role=" + u.Role);
                x.Add("u.req=" + u.Requirement);
                x.Add("u.cmd=" + (u.Command == null ? "null" : T(u.Command.ExecutionId) + "|" + T(u.Command.AdmissionId) + "|" + N(u.Command.Sequence)));
                x.Add("u.window=" + T(u.WindowId));
                x.Add("u.class=" + (u.TriggerClass.HasValue ? u.TriggerClass.Value.ToString() : "null"));
            });
            f.Add("marked=" + i.RetirementMarked);
            f.Add("deleted=" + i.DeletionEstablished);
        }

        private static void Gap(List<string> f, EvidenceGap g)
        {
            f.Add("g.id=" + T(g.GapId));
            EvidenceObligation o = g.Obligation;
            f.Add("g.obligation=" + (o == null ? "null" : o.Source + "|" + o.Requirement + "|" + (o.TriggerClass.HasValue ? o.TriggerClass.Value.ToString() : "null")));
            f.Add("g.req=" + g.Requirement);
            f.Add("g.kind=" + g.Kind);
            f.Add("g.stage=" + T(g.Stage));
            Time(f, "g.from", g.From);
            Time(f, "g.to", g.To);
            f.Add("g.diag=" + T(g.Diagnostics));
        }

        private static void Job(List<string> f, JobRef j)
        {
            f.Add("job=" + (j == null ? "null" : T(j.ExecutionId) + "|" + T(j.JobId) + "|" + T(j.TriggerId) + "|" + N(j.AcceptedRevision)));
        }

        private static void Time(List<string> f, string name, ObservationTime t)
        {
            if (t == null) { f.Add(name + "=null"); return; }
            f.Add(name + "=" + T(t.ClockDomain) + "|" + t.SourceKnown + "|" + N(t.SourceTick) + "|" + N(t.ReceiptTick) + "|" + t.UtcDisposition + "|"
                + N(t.UtcBefore.Ticks) + "@" + N(t.UtcBefore.Offset.Ticks) + "|" + N(t.UtcAfter.Ticks) + "@" + N(t.UtcAfter.Offset.Ticks) + "|" + t.Shape + "|" + N(t.Precision.Ticks));
        }

        private static string N(long value) { return value.ToString(CultureInfo.InvariantCulture); }

        private static string T(string value)
        {
            if (value == null) return "<null>";
            var units = new System.Text.StringBuilder("\"");
            foreach (char c in value) units.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture)).Append(' ');
            return units.Append('"').ToString();
        }
    }
}
