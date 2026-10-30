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
        internal static List<string> Of(SealedExecution execution) { var f = new List<string>(); Execution(f, "execution", execution); return f; }
        internal static List<string> Of(FrozenPolicyResolution policy) { var f = new List<string>(); Policy(f, "policy", policy); return f; }
        internal static List<string> Of(CommandFact command) { var f = new List<string>(); if (command == null) f.Add("command=null"); else CommandFact(f, command); return f; }
        internal static List<string> Of(LifecycleFact lifecycle) { var f = new List<string>(); if (lifecycle == null) f.Add("lifecycle=null"); else Lifecycle(f, lifecycle); return f; }
        internal static List<string> Of(TriggerFact trigger) { var f = new List<string>(); if (trigger == null) f.Add("trigger=null"); else Trigger(f, trigger); return f; }
        internal static List<string> Of(ManifestEntry entry)
        {
            var fields = new List<string>();
            if (entry == null) { fields.Add("entry=null"); return fields; }
            Reference(fields, entry.Item); ProducerRef(fields, entry.Producer); Occurrence(fields, entry.Occurrence);
            UseSummary(fields, entry.UseSummary);
            fields.Add("e.payload=" + entry.Payload); fields.Add("e.reviewCopy=" + entry.ReviewCopy);
            return fields;
        }
        internal static List<string> Of(SealedJob job)
        {
            var fields = new List<string>();
            if (job == null) { fields.Add("job=null"); return fields; }
            Job(fields, job.Job); ProducerRef(fields, job.Producer);
            fields.Add("s.class=" + job.TriggerClass); fields.Add("s.disposition=" + job.Disposition);
            Reference(fields, job.VerifiedOutput); Failure(fields, job.Failure); Windows(fields, job.Windows);
            if (job.Attempts == null) fields.Add("s.attempts=null");
            else
            {
                fields.Add("s.attempts=" + N(job.Attempts.AttemptsOpened) + "|" + N(job.Attempts.FoundUnclosedCount) + "|" + N(job.Attempts.DeferralsBeforeFirstAttempt));
                Attempt(fields, "s.latest", job.Attempts.Latest); Attempt(fields, "s.lastFoundUnclosed", job.Attempts.LastFoundUnclosed);
            }
            return fields;
        }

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
            f.Add(name + ".completeness=" + m.Completeness);
            if (m.Reference == null) f.Add(name + ".reference=null");
            else
            {
                Binding(f, name + ".binding", m.Reference.Binding);
                f.Add(name + ".reference=" + T(m.Reference.ManifestDigest) + "|" + N(m.Reference.InventoryRevision) + "|" + N(m.Reference.ManifestEncoding));
            }
            SealedSourceCounts c = m.Counts;
            f.Add(name + ".counts=" + (c == null ? "null" : Optional(c.Commands) + "|" + Optional(c.Lifecycle) + "|" +
                Optional(c.Entries) + "|" + Optional(c.Jobs) + "|" + Optional(c.Triggers) + "|" + Optional(c.Gaps)));
            Policy(f, name + ".policy", m.Policy);
            f.Add(name + ".series=" + (m.Series == null ? "null" : N(m.Series.Count) + "|" + T(m.Series.Sha256) + "|" + N(m.Series.Revision)));
            Execution(f, name + ".execution", m.Execution);
        }

        private static string Optional(long? value) { return value.HasValue ? N(value.Value) : "null"; }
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
            f.Add(name + ".storage=" + e.Storage);
            if (e.Storage == SealedExecutionStorage.LegacyEmbedded)
            {
                if (e.Legacy == null) { f.Add(name + ".legacy=null"); return; }
                f.Add(name + ".history=" + N(e.Legacy.HistoryRevision));
                External(f, name + ".external", e.Legacy.ExternalReferences);
                Terminal(f, name, e.Legacy.Terminal);
                return;
            }
            if (e.Pin == null) f.Add(name + ".pin=null");
            else
            {
                Binding(f, name + ".binding", e.Pin.Binding);
                f.Add(name + ".pin=" + N(e.Pin.Revision) + "|" + N(e.Pin.CommittedEndOffset) + "|" + T(e.Pin.TailDigest));
            }
            ExecutionSummary s = e.Summary;
            if (s == null) { f.Add(name + ".summary=null"); return; }
            ActivationSnapshot a = s.Activation;
            if (a == null) f.Add(name + ".activation=null");
            else
            {
                Binding(f, name + ".activation.binding", a.Binding);
                f.Add(name + ".activation=" + T(a.InvocationId) + "|" + N(a.Revision) + "|" + T(a.MeaningDigest) + "|" + N(a.LiveEpoch));
                External(f, name + ".external", a.ExternalReferences);
                Time(f, name + ".activated", a.Activated);
                LifecycleSettings l = a.Settings;
                f.Add(name + ".settings=" + (l == null ? "null" : N(l.ExecutionDuration.Ticks) + "|" + l.DurationOverridden + "|" +
                    N(l.SoftFailureMaximum) + "|" + l.SoftFailureOverridden));
                Policy(f, name + ".activation.policy", a.Policy);
                DeadlineCoordinates d = a.Deadline;
                f.Add(name + ".deadline=" + (d == null ? "null" : N(d.ArmedMonotonicTick) + "|" + T(d.ClockDomain) + "|" + N(d.Duration.Ticks)));
            }
            Terminal(f, name, s.Terminal);
            f.Add(name + ".closure=" + (s.RecordingClosure == null ? "null" : N(s.RecordingClosure.Revision)));
            if (s.RecordingClosure != null) Time(f, name + ".closure.observed", s.RecordingClosure.Observed);
            f.Add(name + ".counts=" + Optional(s.DistinctCommandCount) + "|" + N(s.CommandHighWater) + "|" + N(s.LifecycleCount));
            f.Add(name + ".cleanup=" + (s.LatestCleanupEffect.HasValue ? s.LatestCleanupEffect.Value.ToString() : "null"));
            f.Add(name + ".terminalDelivery=" + s.TerminalDeliverySettled);
        }

        private static void External(List<string> f, string name, ExternalReferences r)
        { f.Add(name + "=" + (r == null ? "null" : T(r.Run) + "|" + T(r.Test) + "|" + T(r.Attempt))); }

        private static void Terminal(List<string> f, string name, TerminalSnapshot t)
        {
            if (t == null) { f.Add(name + ".terminal=null"); return; }
            f.Add(name + ".terminal=" + T(t.Identity) + "|" + t.Outcome + "|" + N(t.AdmittedThroughSequence) + "|" + N(t.Revision));
            Time(f, name + ".terminal.observed", t.Observed);
            f.Add(name + ".terminal.basis=" + (t.Basis == null ? "null" : t.Basis.Kind + "|" + T(t.Basis.FactId)));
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
