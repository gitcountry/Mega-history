// ◆ Every field of the job, handoff and sealed-manifest sections as ordered text, nested history facts included, so
//   two values compare field by field with presence kept.
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using static Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord.InventoryFieldView;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory.Commits_InventoryRecord
{
    // [Constraint] lists every constructor field of each value in constructor order, with InventoryFieldView's
    //   conventions: null, empty, default and present stay distinct and text is shown by code unit.
    internal static class SealFieldView
    {
        internal static List<string> Of(ImmutableArray<JobSummary> jobs) { var f = new List<string>(); Jobs(f, "jobs", jobs); return f; }
        internal static List<string> Of(Handoff handoff) { var f = new List<string>(); Handoff(f, "handoff", handoff); return f; }
        internal static List<string> Of(SourceManifest manifest) { var f = new List<string>(); Manifest(f, "seal", manifest); return f; }

        internal static void Jobs(List<string> f, string name, ImmutableArray<JobSummary> jobs)
        {
            Each(f, name, jobs, (j, x) =>
            {
                Job(x, j.Job);
                ProducerRef(x, j.Producer);
                x.Add("j.class=" + j.TriggerClass);
                x.Add("j.disposition=" + j.Disposition);
                x.Add("j.pending=" + j.Pending);
                Reference(x, j.VerifiedOutput);
                Failure(x, j.Failure);
                Windows(x, j.Windows);
                Specification(x, "j.spec", j.Specification);
                if (j.Attempts == null) { x.Add("j.attempts=null"); return; }
                x.Add("j.attempts=" + N(j.Attempts.AttemptsOpened) + "|" + N(j.Attempts.FoundUnclosedCount) + "|" + N(j.Attempts.DeferralsBeforeFirstAttempt));
                Attempt(x, "j.latest", j.Attempts.Latest);
                Attempt(x, "j.lastFoundUnclosed", j.Attempts.LastFoundUnclosed);
            });
        }

        private static void Failure(List<string> f, JobFailure x)
        {
            if (x == null) { f.Add("failure=null"); return; }
            f.Add("failure=" + T(x.Reason) + "|" + N(x.OmittedBytes));
            Time(f, "failure.observed", x.Observed);
        }

        private static void Windows(List<string> f, ImmutableArray<JobWindow> windows)
        {
            Each(f, "windows", windows, (w, x) =>
            {
                x.Add("w.id=" + T(w.WindowId));
                Time(x, "w.from", w.From);
                Time(x, "w.to", w.To);
                x.Add("w.clamped=" + w.Clamped);
                Each(x, "w.frames", w.Frames, (fr, y) => { Reference(y, fr.Item); Occurrence(y, fr.Occurrence); });
                Each(x, "w.missing", w.Missing, (g, y) => Gap(y, g));
            });
        }

        private static void Specification(List<string> f, string name, VideoSpecification v)
        {
            f.Add(name + "=" + (v == null ? "null" : N(v.Width) + "|" + N(v.Height) + "|" + N(v.FramesPerSecond) + "|" + N(v.TargetBitsPerSecond) + "|"
                + N(v.MaxVideoBytes) + "|" + N(v.QueueFrames) + "|" + N(v.QueueBytes) + "|" + N(v.MaxVideoJobs)));
        }

        private static void Attempt(List<string> f, string name, AttemptFact a)
        {
            if (a == null) { f.Add(name + "=null"); return; }
            f.Add(name + "=" + N(a.Number) + "|" + T(a.AttemptId) + "|" + N(a.ProcessId) + "|" + Moment(a.ProcessStart) + "|" + a.State);
            Time(f, name + ".opened", a.Opened);
            Time(f, name + ".foundAt", a.FoundAt);
        }

        internal static void Handoff(List<string> f, string name, Handoff h)
        {
            if (h == null) { f.Add(name + "=null"); return; }
            f.Add(name + "=" + T(h.TerminalIdentity) + "|" + N(h.FrozenJobCount) + "|" + N(h.Revision) + "|" + N(h.BoundEpoch));
            Each(f, name + ".work", h.Work, (o, x) =>
            {
                x.Add("o.kind=" + o.Kind);
                Job(x, o.Job);
                References(x, "o.pins", o.Pins);
            });
        }

        private static void References(List<string> f, string name, ImmutableArray<EvidenceReference> values)
        {
            if (values.IsDefault) { f.Add(name + "=default"); return; }
            f.Add(name + ".count=" + N(values.Length));
            foreach (EvidenceReference e in values) Reference(f, e);
        }

        internal static void Manifest(List<string> f, string name, SourceManifest m)
        {
            if (m == null) { f.Add(name + "=null"); return; }
            f.Add(name + "=" + T(m.ExecutionId) + "|" + T(m.ManifestDigest) + "|" + N(m.InventoryRevision) + "|" + m.Completeness);
            Each(f, name + ".entries", m.Entries, (e, x) =>
            {
                Reference(x, e.Item);
                ProducerRef(x, e.Producer);
                Occurrence(x, e.Occurrence);
                Uses(x, e.Uses);
                x.Add("e.payload=" + e.Payload);
                x.Add("e.reviewCopy=" + e.ReviewCopy);
            });
            Each(f, name + ".jobs", m.Jobs, (j, x) =>
            {
                Job(x, j.Job);
                ProducerRef(x, j.Producer);
                x.Add("s.class=" + j.TriggerClass);
                x.Add("s.disposition=" + j.Disposition);
                Reference(x, j.VerifiedOutput);
                Failure(x, j.Failure);
                Windows(x, j.Windows);
                if (j.Attempts == null) { x.Add("s.attempts=null"); return; }
                x.Add("s.attempts=" + N(j.Attempts.AttemptsOpened) + "|" + N(j.Attempts.FoundUnclosedCount) + "|" + N(j.Attempts.DeferralsBeforeFirstAttempt));
                Attempt(x, "s.latest", j.Attempts.Latest);
                Attempt(x, "s.lastFoundUnclosed", j.Attempts.LastFoundUnclosed);
            });
            Each(f, name + ".triggers", m.Triggers, (t, x) => Trigger(x, t));
            Policy(f, name + ".policy", m.Policy);
            f.Add(name + ".series=" + (m.Series == null ? "null" : N(m.Series.Count) + "|" + T(m.Series.Sha256) + "|" + N(m.Series.Revision)));
            Each(f, name + ".gaps", m.Gaps, (g, x) => Gap(x, g));
            Execution(f, name + ".execution", m.Execution);
        }

        private static void Trigger(List<string> f, TriggerFact t)
        {
            f.Add("t.id=" + T(t.TriggerId));
            f.Add("t.class=" + t.TriggerClass);
            f.Add("t.source=" + (t.Source == null ? "null" : t.Source.Kind + "|" + T(t.Source.SourceId)));
            Command(f, "t.command", t.Command);
            Time(f, "t.observed", t.Observed);
            f.Add("t.continuation=" + (t.Continuation.HasValue ? t.Continuation.Value.ToString() : "null"));
            f.Add("t.terminal=" + t.Terminal);
            f.Add("t.requirement=" + (t.Requirement.HasValue ? t.Requirement.Value.ToString() : "null"));
            Each(f, "t.jobs", t.Jobs, (j, x) => Job(x, j));
            f.Add("t.footage=" + T(t.FootageGapId));
            f.Add("t.coverage=" + T(t.CoverageGapId));
        }

        private static void Policy(List<string> f, string name, FrozenPolicyResolution p)
        {
            if (p == null) { f.Add(name + "=null"); return; }
            f.Add(name + "=" + p.Kind + "|" + T(p.Digest) + "|" + p.InvalidReason);
            PolicyTerms t = p.Terms;
            if (t == null) { f.Add(name + ".terms=null"); return; }
            f.Add(name + ".schema=" + T(t.SchemaVersion));
            Each(f, name + ".obligations", t.Obligations, (o, x) => Obligation(x, "o", o));
            CaptureTerms c = t.Capture;
            f.Add(name + ".capture=" + (c == null ? "null" : N(c.FrameCadence.Ticks) + "|" + N(c.FrameWidth) + "|" + N(c.FrameHeight) + "|" + N(c.JpegQuality) + "|"
                + N(c.MaxJpegBytes) + "|" + N(c.LeadIn.Ticks) + "|" + N(c.ActiveProtectionMaximum.Ticks) + "|" + N(c.MaxFramesPerWindow) + "|" + N(c.MaxWindows) + "|"
                + N(c.MaxExecutionFrames) + "|" + N(c.EvidenceByteBound) + "|" + N(c.RequiredReserveBytes) + "|" + N(c.SampleCadence.Ticks) + "|" + N(c.MaxOwedRecords)));
            Specification(f, name + ".video", t.Video);
            AdmissionTerms a = t.Admission;
            f.Add(name + ".admission=" + (a == null ? "null" : N(a.StartBelowCpuPercent) + "|" + N(a.PauseAtCpuPercent) + "|" + T(a.ExclusionScope) + "|" + N(a.WorkerIdleBound.Ticks)));
        }

        private static void Execution(List<string> f, string name, SealedExecution e)
        {
            if (e == null) { f.Add(name + "=null"); return; }
            f.Add(name + ".history=" + N(e.HistoryRevision));
            ExternalReferences r = e.ExternalReferences;
            f.Add(name + ".external=" + (r == null ? "null" : T(r.Run) + "|" + T(r.Test) + "|" + T(r.Attempt)));
            TerminalSnapshot t = e.Terminal;
            if (t == null) f.Add(name + ".terminal=null");
            else
            {
                f.Add(name + ".terminal=" + T(t.Identity) + "|" + t.Outcome + "|" + N(t.AdmittedThroughSequence) + "|" + N(t.Revision));
                Time(f, name + ".terminal.observed", t.Observed);
                f.Add(name + ".terminal.basis=" + (t.Basis == null ? "null" : t.Basis.Kind + "|" + T(t.Basis.FactId)));
            }
            Each(f, name + ".commands", e.Commands, (c, x) => CommandFact(x, c));
            Each(f, name + ".events", e.Events, (l, x) => Lifecycle(x, l));
        }

        private static void CommandFact(List<string> f, CommandFact c)
        {
            CommandAdmission a = c.Admission;
            if (a == null) f.Add("c.admission=null");
            else
            {
                Command(f, "c.reference", a.Reference);
                Meaning(f, a.Meaning);
                f.Add("c.classification=" + a.Classification + "|" + N(a.Revision));
                Time(f, "c.started", a.Started);
            }
            f.Add("c.stage=" + c.Stage);
            EffectIssuance i = c.Issuance;
            f.Add("c.issuance=" + (i == null ? "null" : T(i.AttemptId) + "|" + i.Reason + "|" + T(i.Justification) + "|" + N(i.IssuedRevision)));
            Result(f, c.Result);
            f.Add("c.tail=" + c.Uncertainty + "|" + c.Continuation + "|" + N(c.SoftFailureCount) + "|" + N(c.Revision));
            Observations(f, "c.o", c.Observations);
        }

        private static void Meaning(List<string> f, ProtectedCommandMeaning m)
        {
            if (m == null) { f.Add("m=null"); return; }
            f.Add("m=" + T(m.AuthoredId) + "|" + N(m.Row) + "|" + m.Intent + "|" + T(m.OriginalCommand) + "|" + T(m.OriginalTarget) + "|" + T(m.Group) + "|"
                + T(m.SessionId) + "|" + T(m.ProtectedInputDigest) + "|" + m.WaitIntent + "|" + T(m.Page) + "|" + T(m.CollectionRowKey) + "|"
                + N(m.EffectiveTimeout.Ticks) + "|" + T(m.TimeoutSource));
            BrowserReadSelection read = m.ReadSelection;
            if (read == null) f.Add("m.selection=UNESTABLISHED");
            else
            {
                f.Add("m.selection=" + read.Kind + "|" + T(read.KeyColumn) + "|" + T(read.RowKey));
                if (read.Columns.IsDefault) f.Add("m.selection.columns=default");
                else
                {
                    f.Add("m.selection.columns.count=" + N(read.Columns.Length));
                    foreach (string column in read.Columns) f.Add("m.selection.column=" + T(column));
                }
            }
            if (m.OriginalFields.IsDefault) { f.Add("m.fields=default"); return; }
            f.Add("m.fields.count=" + N(m.OriginalFields.Length));
            foreach (string field in m.OriginalFields) f.Add("m.field=" + T(field));
        }

        private static void Result(List<string> f, ObjectiveResult r)
        {
            if (r == null) { f.Add("r=null"); return; }
            f.Add("r.kind=" + r.Kind);
            Observations(f, "r", r.Observations);
        }

        private static void Observations(List<string> f, string name, CommandObservations o)
        {
            if (o == null) { f.Add(name + "=null"); return; }
            f.Add(name + "=" + o.EffectObserved + "|" + o.CompletionObserved + "|" + T(o.ProviderCode) + "|" + o.DiagnosticsCollection + "|" + (o.Elapsed.HasValue ? N(o.Elapsed.Value.Ticks) : "absent"));
            Each(f, name + ".details", o.Details, (d, x) =>
            {
                x.Add("d=" + T(d.Identity) + "|" + T(d.ParentIdentity) + "|" + T(d.Stage) + "|" + d.Observation);
                Time(x, "d.observed", d.Observed);
                Each(x, "d.cells", d.Cells, (c, y) => y.Add("cell=" + N(c.Row) + "|" + T(c.Column) + "|" + T(c.ProtectedExpected) + "|" + c.Observation + "|"
                    + T(c.ProtectedObserved) + "|" + T(c.Matcher) + "|" + c.Matched));
            });
            Each(f, name + ".diagnostics", o.Diagnostics, (d, x) => { x.Add("diag=" + T(d.Kind) + "|" + T(d.Message) + "|" + N(d.OmittedBytes)); Time(x, "diag.observed", d.Observed); });
            Each(f, name + ".polls", o.Polls, (p, x) => { x.Add("poll=" + N(p.Index) + "|" + p.Satisfied); Time(x, "poll.observed", p.Observed); });
            Session(f, name + ".session", o.Session);
            Time(f, name + ".effectStarted", o.EffectStarted);
            Time(f, name + ".observed", o.Observed);
        }

        private static void Lifecycle(List<string> f, LifecycleFact l)
        {
            f.Add("l=" + T(l.Identity) + "|" + l.Kind + "|" + l.Boundary + "|" + l.Observation + "|" + l.Effect + "|" + l.Delivery + "|" + T(l.ParticipantId) + "|"
                + l.ClosureScope + "|" + N(l.Revision));
            ParticipantIdentity p = l.Participant;
            f.Add("l.participant=" + (p == null ? "null" : N(p.Pid) + "|" + Moment(p.StartTime) + "|" + T(p.Role)));
            Command(f, "l.command", l.Command);
            Time(f, "l.observed", l.Observed);
            Time(f, "l.source", l.Source);
            Time(f, "l.ownClosureBegan", l.OwnClosureBegan);
            Session(f, "l.closureTarget", l.ClosureTarget);
            Session(f, "l.session", l.Session);
            f.Add("l.authorityEnd=" + (l.AuthorityEnd == null ? "null" : N(l.AuthorityEnd.OriginalEpoch) + "|" + N(l.AuthorityEnd.SupersedingEpoch)));
        }
    }
}
