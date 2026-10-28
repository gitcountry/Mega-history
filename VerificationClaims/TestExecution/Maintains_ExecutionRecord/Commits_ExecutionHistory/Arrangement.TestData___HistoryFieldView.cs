// ◆ One line per field of a history record, written independently of the codec, so two records compare field by
//   field; text is shown as its UTF-16 code units.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord.Commits_ExecutionHistory
{
    // [Constraint] covers every public field of every shape the record holds; null, a missing array and an empty array
    //   each print differently. A field added to a shape must be added here too, or the round trip does not cover it.
    internal static class HistoryFieldView
    {
        internal static List<string> Of(HistoryRecord record)
        {
            var lines = new List<string>();
            if (Present(lines, "record", record))
            {
                Binding(lines, "record.binding", record.Binding);
                Add(lines, "record.revision", record.Revision);
                Activation(lines, "record.activation", record.Activation);
                Items(lines, "record.commands", record.Commands, Command);
                Add(lines, "record.highWater", record.CommandHighWater);
                Items(lines, "record.events", record.Events, Event);
                Terminal(lines, "record.terminal", record.Terminal);
                if (Present(lines, "record.closure", record.RecordingClosure))
                {
                    Add(lines, "record.closure.revision", record.RecordingClosure.Revision);
                    Time(lines, "record.closure.observed", record.RecordingClosure.Observed);
                }
            }
            return lines;
        }

        internal static List<string> Of(ActivationSnapshot activation)
        {
            var lines = new List<string>();
            Activation(lines, "activation", activation);
            return lines;
        }

        private static bool Present(List<string> lines, string path, object value)
        {
            lines.Add(path + (value == null ? " = null" : " = present"));
            return value != null;
        }

        private static void Add(List<string> lines, string path, long value) { lines.Add(path + " = " + value.ToString(CultureInfo.InvariantCulture)); }
        private static void Add(List<string> lines, string path, bool value) { lines.Add(path + " = " + (value ? "true" : "false")); }
        private static void Add(List<string> lines, string path, TimeSpan value) { lines.Add(path + " = ticks " + value.Ticks.ToString(CultureInfo.InvariantCulture)); }
        private static void Add(List<string> lines, string path, DateTimeOffset value) { lines.Add(path + " = ticks " + value.Ticks.ToString(CultureInfo.InvariantCulture) + " offset " + value.Offset.Ticks.ToString(CultureInfo.InvariantCulture)); }
        private static void Kind(List<string> lines, string path, Enum value) { lines.Add(path + " = kind " + Convert.ToInt64(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture)); }

        private static void Text(List<string> lines, string path, string value)
        {
            if (value == null) { lines.Add(path + " = null"); return; }
            var units = new StringBuilder();
            foreach (char unit in value) units.Append(' ').Append(((int)unit).ToString("x4", CultureInfo.InvariantCulture));
            lines.Add(path + " = text[" + value.Length.ToString(CultureInfo.InvariantCulture) + "]" + units);
        }

        private static void Items<T>(List<string> lines, string path, ImmutableArray<T> items, Action<List<string>, string, T> item)
        {
            if (items.IsDefault) { lines.Add(path + " = missing"); return; }
            lines.Add(path + " = count " + items.Length.ToString(CultureInfo.InvariantCulture));
            for (int i = 0; i < items.Length; i++) item(lines, path + "[" + i.ToString(CultureInfo.InvariantCulture) + "]", items[i]);
        }

        private static void Binding(List<string> lines, string path, ExecutionBinding value)
        {
            if (!Present(lines, path, value)) return;
            if (Present(lines, path + ".root", value.Root)) Text(lines, path + ".root.identity", value.Root.Identity);
            Text(lines, path + ".executionId", value.ExecutionId);
            Text(lines, path + ".activationId", value.ActivationId);
        }

        private static void Time(List<string> lines, string path, ObservationTime value)
        {
            if (!Present(lines, path, value)) return;
            Text(lines, path + ".clockDomain", value.ClockDomain);
            Add(lines, path + ".sourceKnown", value.SourceKnown);
            Add(lines, path + ".sourceTick", value.SourceTick);
            Add(lines, path + ".receiptTick", value.ReceiptTick);
            Kind(lines, path + ".utcDisposition", value.UtcDisposition);
            Add(lines, path + ".utcBefore", value.UtcBefore);
            Add(lines, path + ".utcAfter", value.UtcAfter);
            Kind(lines, path + ".shape", value.Shape);
            Add(lines, path + ".precision", value.Precision);
        }

        private static void Activation(List<string> lines, string path, ActivationSnapshot value)
        {
            if (!Present(lines, path, value)) return;
            Binding(lines, path + ".binding", value.Binding);
            Text(lines, path + ".invocationId", value.InvocationId);
            if (Present(lines, path + ".references", value.ExternalReferences))
            {
                Text(lines, path + ".references.run", value.ExternalReferences.Run);
                Text(lines, path + ".references.test", value.ExternalReferences.Test);
                Text(lines, path + ".references.attempt", value.ExternalReferences.Attempt);
            }
            if (Present(lines, path + ".settings", value.Settings))
            {
                Add(lines, path + ".settings.duration", value.Settings.ExecutionDuration);
                Add(lines, path + ".settings.durationOverridden", value.Settings.DurationOverridden);
                Add(lines, path + ".settings.softMaximum", value.Settings.SoftFailureMaximum);
                Add(lines, path + ".settings.softOverridden", value.Settings.SoftFailureOverridden);
            }
            if (Present(lines, path + ".policy", value.Policy))
            {
                Kind(lines, path + ".policy.kind", value.Policy.Kind);
                Text(lines, path + ".policy.digest", value.Policy.Digest);
                Terms(lines, path + ".policy.terms", value.Policy.Terms);
                Kind(lines, path + ".policy.invalidReason", value.Policy.InvalidReason);
            }
            if (Present(lines, path + ".deadline", value.Deadline))
            {
                Add(lines, path + ".deadline.tick", value.Deadline.ArmedMonotonicTick);
                Text(lines, path + ".deadline.clockDomain", value.Deadline.ClockDomain);
                Add(lines, path + ".deadline.duration", value.Deadline.Duration);
            }
            Time(lines, path + ".activated", value.Activated);
            Add(lines, path + ".revision", value.Revision);
            Text(lines, path + ".meaningDigest", value.MeaningDigest);
            Add(lines, path + ".liveEpoch", value.LiveEpoch);
        }

        private static void Terms(List<string> lines, string path, PolicyTerms value)
        {
            if (!Present(lines, path, value)) return;
            Text(lines, path + ".schema", value.SchemaVersion);
            Items(lines, path + ".obligations", value.Obligations, (l, p, o) =>
            {
                if (!Present(l, p, o)) return;
                Kind(l, p + ".source", o.Source);
                Kind(l, p + ".requirement", o.Requirement);
                l.Add(p + ".trigger = " + (o.TriggerClass.HasValue ? ((int)o.TriggerClass.Value).ToString(CultureInfo.InvariantCulture) : "none"));
            });
            CaptureTerms c = value.Capture;
            if (Present(lines, path + ".capture", c))
            {
                Add(lines, path + ".capture.frameCadence", c.FrameCadence);
                Add(lines, path + ".capture.frameWidth", c.FrameWidth);
                Add(lines, path + ".capture.frameHeight", c.FrameHeight);
                Add(lines, path + ".capture.jpegQuality", c.JpegQuality);
                Add(lines, path + ".capture.maxJpegBytes", c.MaxJpegBytes);
                Add(lines, path + ".capture.leadIn", c.LeadIn);
                Add(lines, path + ".capture.activeProtectionMaximum", c.ActiveProtectionMaximum);
                Add(lines, path + ".capture.maxFramesPerWindow", c.MaxFramesPerWindow);
                Add(lines, path + ".capture.maxWindows", c.MaxWindows);
                Add(lines, path + ".capture.maxExecutionFrames", c.MaxExecutionFrames);
                Add(lines, path + ".capture.evidenceByteBound", c.EvidenceByteBound);
                Add(lines, path + ".capture.requiredReserveBytes", c.RequiredReserveBytes);
                Add(lines, path + ".capture.sampleCadence", c.SampleCadence);
                Add(lines, path + ".capture.maxOwedRecords", c.MaxOwedRecords);
            }
            VideoSpecification v = value.Video;
            if (Present(lines, path + ".video", v))
            {
                Add(lines, path + ".video.width", v.Width);
                Add(lines, path + ".video.height", v.Height);
                Add(lines, path + ".video.fps", v.FramesPerSecond);
                Add(lines, path + ".video.bits", v.TargetBitsPerSecond);
                Add(lines, path + ".video.maxVideoBytes", v.MaxVideoBytes);
                Add(lines, path + ".video.queueFrames", v.QueueFrames);
                Add(lines, path + ".video.queueBytes", v.QueueBytes);
                Add(lines, path + ".video.maxVideoJobs", v.MaxVideoJobs);
            }
            AdmissionTerms a = value.Admission;
            if (Present(lines, path + ".admission", a))
            {
                Add(lines, path + ".admission.start", a.StartBelowCpuPercent);
                Add(lines, path + ".admission.pause", a.PauseAtCpuPercent);
                Text(lines, path + ".admission.scope", a.ExclusionScope);
                Add(lines, path + ".admission.idle", a.WorkerIdleBound);
            }
        }

        private static void Reference(List<string> lines, string path, CommandReference value)
        {
            if (!Present(lines, path, value)) return;
            Text(lines, path + ".executionId", value.ExecutionId);
            Text(lines, path + ".admissionId", value.AdmissionId);
            Add(lines, path + ".sequence", value.Sequence);
        }

        private static void Session(List<string> lines, string path, ObservedSession value)
        {
            if (!Present(lines, path, value)) return;
            Text(lines, path + ".id", value.SessionId);
            Add(lines, path + ".occurrence", value.Occurrence);
        }

        private static void Command(List<string> lines, string path, CommandFact value)
        {
            if (!Present(lines, path, value)) return;
            CommandAdmission a = value.Admission;
            if (Present(lines, path + ".admission", a))
            {
                Reference(lines, path + ".admission.reference", a.Reference);
                ProtectedCommandMeaning m = a.Meaning;
                if (Present(lines, path + ".admission.meaning", m))
                {
                    string p = path + ".admission.meaning";
                    Text(lines, p + ".authoredId", m.AuthoredId);
                    Add(lines, p + ".row", m.Row);
                    Kind(lines, p + ".intent", m.Intent);
                    Text(lines, p + ".command", m.OriginalCommand);
                    Text(lines, p + ".target", m.OriginalTarget);
                    Text(lines, p + ".group", m.Group);
                    Text(lines, p + ".session", m.SessionId);
                    Text(lines, p + ".inputDigest", m.ProtectedInputDigest);
                    Kind(lines, p + ".waitIntent", m.WaitIntent);
                    Text(lines, p + ".page", m.Page);
                    Items(lines, p + ".fields", m.OriginalFields, Text);
                    Text(lines, p + ".rowKey", m.CollectionRowKey);
                    Add(lines, p + ".timeout", m.EffectiveTimeout);
                    Text(lines, p + ".timeoutSource", m.TimeoutSource);
                    if (Present(lines, p + ".readSelection", m.ReadSelection))
                    {
                        Kind(lines, p + ".readSelection.kind", m.ReadSelection.Kind);
                        Text(lines, p + ".readSelection.keyColumn", m.ReadSelection.KeyColumn);
                        Text(lines, p + ".readSelection.rowKey", m.ReadSelection.RowKey);
                        Items(lines, p + ".readSelection.columns", m.ReadSelection.Columns, Text);
                    }
                }
                Kind(lines, path + ".admission.classification", a.Classification);
                Time(lines, path + ".admission.started", a.Started);
                Add(lines, path + ".admission.revision", a.Revision);
            }
            Kind(lines, path + ".stage", value.Stage);
            if (Present(lines, path + ".issuance", value.Issuance))
            {
                Text(lines, path + ".issuance.attempt", value.Issuance.AttemptId);
                Kind(lines, path + ".issuance.reason", value.Issuance.Reason);
                Text(lines, path + ".issuance.justification", value.Issuance.Justification);
                Add(lines, path + ".issuance.revision", value.Issuance.IssuedRevision);
            }
            Result(lines, path + ".result", value.Result);
            Kind(lines, path + ".uncertainty", value.Uncertainty);
            Observations(lines, path + ".observations", value.Observations);
            Kind(lines, path + ".continuation", value.Continuation);
            Add(lines, path + ".softFailures", value.SoftFailureCount);
            Add(lines, path + ".revision", value.Revision);
        }

        private static void Result(List<string> lines, string path, ObjectiveResult value)
        {
            if (!Present(lines, path, value)) return;
            Kind(lines, path + ".kind", value.Kind);
            Observations(lines, path + ".observations", value.Observations);
        }

        private static void Observations(List<string> lines, string path, CommandObservations value)
        {
            if (!Present(lines, path, value)) return;
            Add(lines, path + ".effectObserved", value.EffectObserved);
            Add(lines, path + ".completionObserved", value.CompletionObserved);
            Text(lines, path + ".providerCode", value.ProviderCode);
            Items(lines, path + ".details", value.Details, (l, p, d) =>
            {
                if (!Present(l, p, d)) return;
                Text(l, p + ".identity", d.Identity);
                Text(l, p + ".parent", d.ParentIdentity);
                Text(l, p + ".stage", d.Stage);
                Kind(l, p + ".observation", d.Observation);
                Time(l, p + ".observed", d.Observed);
                Items(l, p + ".cells", d.Cells, (l2, p2, c) =>
                {
                    if (!Present(l2, p2, c)) return;
                    Add(l2, p2 + ".row", c.Row);
                    Text(l2, p2 + ".column", c.Column);
                    Text(l2, p2 + ".expected", c.ProtectedExpected);
                    Kind(l2, p2 + ".observation", c.Observation);
                    Text(l2, p2 + ".observed", c.ProtectedObserved);
                    Text(l2, p2 + ".matcher", c.Matcher);
                    Add(l2, p2 + ".matched", c.Matched);
                });
            });
            Items(lines, path + ".diagnostics", value.Diagnostics, (l, p, d) =>
            {
                if (!Present(l, p, d)) return;
                Text(l, p + ".kind", d.Kind);
                Text(l, p + ".message", d.Message);
                Add(l, p + ".omitted", d.OmittedBytes);
                Time(l, p + ".observed", d.Observed);
            });
            Kind(lines, path + ".collection", value.DiagnosticsCollection);
            Items(lines, path + ".polls", value.Polls, (l, p, poll) =>
            {
                if (!Present(l, p, poll)) return;
                Add(l, p + ".index", poll.Index);
                Add(l, p + ".satisfied", poll.Satisfied);
                Time(l, p + ".observed", poll.Observed);
            });
            Session(lines, path + ".session", value.Session);
            Time(lines, path + ".effectStarted", value.EffectStarted);
            if (value.Elapsed.HasValue) Add(lines, path + ".elapsed", value.Elapsed.Value); else lines.Add(path + ".elapsed = absent");
            Time(lines, path + ".observed", value.Observed);
        }

        private static void Event(List<string> lines, string path, LifecycleFact value)
        {
            if (!Present(lines, path, value)) return;
            Text(lines, path + ".identity", value.Identity);
            Kind(lines, path + ".kind", value.Kind);
            Kind(lines, path + ".boundary", value.Boundary);
            Kind(lines, path + ".observation", value.Observation);
            Kind(lines, path + ".effect", value.Effect);
            Kind(lines, path + ".delivery", value.Delivery);
            Text(lines, path + ".participantId", value.ParticipantId);
            if (Present(lines, path + ".participant", value.Participant))
            {
                Add(lines, path + ".participant.pid", value.Participant.Pid);
                Add(lines, path + ".participant.start", value.Participant.StartTime);
                Text(lines, path + ".participant.role", value.Participant.Role);
            }
            Reference(lines, path + ".command", value.Command);
            Time(lines, path + ".observed", value.Observed);
            Time(lines, path + ".source", value.Source);
            Time(lines, path + ".closureBegan", value.OwnClosureBegan);
            Kind(lines, path + ".closureScope", value.ClosureScope);
            Session(lines, path + ".closureTarget", value.ClosureTarget);
            Session(lines, path + ".session", value.Session);
            if (Present(lines, path + ".authorityEnd", value.AuthorityEnd))
            {
                Add(lines, path + ".authorityEnd.original", value.AuthorityEnd.OriginalEpoch);
                Add(lines, path + ".authorityEnd.superseding", value.AuthorityEnd.SupersedingEpoch);
            }
            Add(lines, path + ".revision", value.Revision);
        }

        private static void Terminal(List<string> lines, string path, TerminalSnapshot value)
        {
            if (!Present(lines, path, value)) return;
            Text(lines, path + ".identity", value.Identity);
            Kind(lines, path + ".outcome", value.Outcome);
            Add(lines, path + ".admittedThroughSequence", value.AdmittedThroughSequence);
            Add(lines, path + ".revision", value.Revision);
            Time(lines, path + ".observed", value.Observed);
            if (Present(lines, path + ".basis", value.Basis))
            {
                Kind(lines, path + ".basis.kind", value.Basis.Kind);
                Text(lines, path + ".basis.factId", value.Basis.FactId);
            }
        }
    }
}
