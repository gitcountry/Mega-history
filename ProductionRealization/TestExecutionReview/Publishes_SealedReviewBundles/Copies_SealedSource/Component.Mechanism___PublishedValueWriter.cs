// ◆ Direct bounded-buffer bundle-value writing; no whole foundation, series or failure-record byte array.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using static Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource.ReviewBundleFormat;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed partial class PublicationStore
    {
        // [Constraint] one operation-local writer over the caller-owned staged stream or sizing counter. Each
        //   submission uses the original cut; encoded position advances only after that submitted write returns.
        private sealed class BundleValueWriter
        {
            private readonly BinaryWriter _writer;
            private readonly TimeProvider _clock;
            private readonly MonotonicCut _cut;
            private readonly CancellationToken _cancellation;
            private readonly Func<bool> _permit;
            private long _position;

            internal BundleValueWriter(BinaryWriter writer, TimeProvider clock, MonotonicCut cut,
                CancellationToken cancellation, long position, Func<bool> permit = null)
            { _writer = writer; _clock = clock; _cut = cut; _cancellation = cancellation; _position = position; _permit = permit; }
            internal long Position { get { return _position; } }
            private bool Check()
            {
                if (_permit != null) return _permit();
                CutEnd end = _cut.End(_clock.GetElapsedTime(_cut.EntryTimestamp), _cancellation.IsCancellationRequested);
                if (end != CutEnd.None) throw new BundleReadEnded(end);
                return true;
            }
            internal void Write(byte value) { if (!Check()) return; _writer.Write(value); _position = checked(_position + 1); }
            internal void Write(ushort value) { if (!Check()) return; _writer.Write(value); _position = checked(_position + 2); }
            internal void Write(int value) { if (!Check()) return; _writer.Write(value); _position = checked(_position + 4); }
            internal void Write(long value) { if (!Check()) return; _writer.Write(value); _position = checked(_position + 8); }
            internal void Write(double value) { if (!Check()) return; _writer.Write(value); _position = checked(_position + 8); }
            internal void Flush() { if (Check()) _writer.Flush(); }
            internal void Header(byte kind)
            {
                Write((byte)'M'); Write((byte)'B'); Write((byte)'N'); Write((byte)'D');
                Write(kind); Write(PublishedReviewEncoding.PagedBundle);
            }
            internal void NullableCount(long? value)
            {
                if (!Present(value.HasValue)) return;
                if (value.Value < 0) throw new ArgumentException("Negative retained count.");
                Write(value.Value);
            }
            internal void NullableBool(bool? value) { if (Present(value.HasValue)) Bool(value.Value); }
            internal void Spine(ExecutionSpine spine)
            {
                if (!Present(spine != null)) return;
                Text(spine.ExecutionId); References(spine.ExternalReferences); Terminal(spine.Terminal);
                Series(spine.Series); Policy(spine.Policy); Enum((int)spine.Completeness, CompletenessMembers);
            }
            private long Size(Action<BundleValueWriter> encode)
            {
                using (var counter = new BundleSizingStream())
                using (var binary = new BinaryWriter(counter))
                {
                    var sizing = new BundleValueWriter(binary, _clock, _cut, _cancellation, 0, _permit);
                    encode(sizing); sizing.Flush(); return counter.Length;
                }
            }
            // [Constraint] fixed v5 whole-value frames. The same closed codec sizes then writes the original value;
            //   sizing retains no bytes and supplies no alternative field mapping or caller-defined wire operation.
            internal void FramedCoverage(string value) { Write(Size(w => w.Text(value))); Text(value); }
            internal void FramedTimeline(TimelineEntry value) { Write(Size(w => w.Timeline(value))); Timeline(value); }
            internal void FramedIndex(IndexEntry value) { Write(Size(w => w.IndexHeader(value))); IndexHeader(value); }
            internal void FramedUse(ItemUse value) { Write(Size(w => w.ItemUse(value))); ItemUse(value); }
            internal void FramedJob(SealedJob value) { Write(Size(w => w.Job(value))); Job(value); }
            internal void FramedTrigger(TriggerFact value) { Write(Size(w => w.Trigger(value))); Trigger(value); }
            internal void FramedGap(EvidenceGap value) { Write(Size(w => w.Gap(value))); Gap(value); }
            internal void FramedReference(EvidenceReference value) { Write(Size(w => w.Reference(value))); Reference(value); }
            internal void FramedSample(MachineSample value) { Write(Size(w => w.Sample(value))); Sample(value); }
            internal void Counts(PublishedReviewCounts counts)
            {
                if (!Present(counts != null)) return;
                NullableCount(counts.Timeline); NullableCount(counts.Index); NullableCount(counts.Jobs);
                NullableCount(counts.Triggers); NullableCount(counts.Gaps); NullableCount(counts.CoverageLimits);
            }
            internal void ItemUse(ItemUse value)
            {
                if (!Present(value != null)) return;
                Enum((int)value.Role, ItemRoleMembers); Enum((int)value.Requirement, EvidenceRequirementMembers);
                CommandRef(value.Command); Text(value.WindowId);
                if (Present(value.TriggerClass.HasValue)) Enum((int)value.TriggerClass.Value, TriggerClassMembers);
            }
            internal void IndexHeader(IndexEntry value)
            {
                if (!Present(value != null)) return;
                Reference(value.Item); Producer(value.Producer); Occurrence(value.Occurrence);
                ItemUseSummary summary = value.UseSummary;
                if (Present(summary != null))
                {
                    Reference(summary.Item); Enum((int)summary.Standing, 3); NullableCount(summary.Count);
                    NullableBool(summary.HasAdmittedStill); NullableBool(summary.AllVideoInput);
                }
                Enum((int)value.Payload, SealedPayloadMembers); Bool(value.ReviewCopy);
            }
            internal void Binding(ExecutionBinding value)
            {
                if (!Present(value != null)) return;
                if (Present(value.Root != null)) Text(value.Root.Identity);
                Text(value.ExecutionId); Text(value.ActivationId);
            }
            internal void References(ExternalReferences value)
            {
                if (!Present(value != null)) return;
                Text(value.Run); Text(value.Test); Text(value.Attempt);
            }
            internal void Source(SourceManifest source)
            {
                if (!Present(source != null)) return;
                SealedSourceReference reference = source.Reference;
                if (Present(reference != null))
                {
                    Binding(reference.Binding); Text(reference.ManifestDigest); Write(reference.InventoryRevision);
                    Write(reference.ManifestEncoding);
                }
                SealedSourceCounts counts = source.Counts;
                if (Present(counts != null))
                {
                    NullableCount(counts.Commands); NullableCount(counts.Lifecycle); NullableCount(counts.Entries);
                    NullableCount(counts.Jobs); NullableCount(counts.Triggers); NullableCount(counts.Gaps);
                }
                Policy(source.Policy); Series(source.Series); Enum((int)source.Completeness, CompletenessMembers);
                SealedExecution(source.Execution);
            }
            internal void SealedExecution(SealedExecution execution)
            {
                if (!Present(execution != null)) return;
                Enum((int)execution.Storage, 2);
                if (execution.Storage == SealedExecutionStorage.LegacyEmbedded)
                {
                    LegacySealedExecutionHeader legacy = execution.Legacy;
                    if (!Present(legacy != null)) return;
                    Write(legacy.HistoryRevision); References(legacy.ExternalReferences); Terminal(legacy.Terminal);
                    return;
                }
                ExecutionHistoryPin pin = execution.Pin;
                if (Present(pin != null))
                { Binding(pin.Binding); Write(pin.Revision); Write(pin.CommittedEndOffset); Text(pin.TailDigest); }
                ExecutionSummary summary = execution.Summary;
                if (!Present(summary != null)) return;
                Activation(summary.Activation); Terminal(summary.Terminal);
                if (Present(summary.RecordingClosure != null))
                { Write(summary.RecordingClosure.Revision); Time(summary.RecordingClosure.Observed); }
                NullableCount(summary.DistinctCommandCount); Write(summary.CommandHighWater); Write(summary.LifecycleCount);
                if (Present(summary.LatestCleanupEffect.HasValue)) Enum((int)summary.LatestCleanupEffect.Value, ObservedEffectMembers);
                Bool(summary.TerminalDeliverySettled);
            }
            private void Activation(ActivationSnapshot activation)
            {
                if (!Present(activation != null)) return;
                Binding(activation.Binding); Text(activation.InvocationId); References(activation.ExternalReferences);
                LifecycleSettings settings = activation.Settings;
                if (Present(settings != null))
                {
                    Write(settings.ExecutionDuration.Ticks); Bool(settings.DurationOverridden);
                    Write(settings.SoftFailureMaximum); Bool(settings.SoftFailureOverridden);
                }
                Policy(activation.Policy);
                DeadlineCoordinates deadline = activation.Deadline;
                if (Present(deadline != null))
                { Write(deadline.ArmedMonotonicTick); Text(deadline.ClockDomain); Write(deadline.Duration.Ticks); }
                Time(activation.Activated); Write(activation.Revision); Text(activation.MeaningDigest); Write(activation.LiveEpoch);
            }
        internal void Terminal(TerminalSnapshot v)
        {
            if (!Present(v != null)) return;
            Text(v.Identity);
            Enum((int)v.Outcome, TerminalOutcomeMembers);
            Write(v.AdmittedThroughSequence);
            Write(v.Revision);
            Time(v.Observed);
            if (Present(v.Basis != null))
            {
                Enum((int)v.Basis.Kind, BasisKindMembers);
                Text(v.Basis.FactId);
            }
        }

        internal void Series(SampleSeriesReference v)
        {
            if (!Present(v != null)) return;
            Write(v.Count);
            Text(v.Sha256);
            Write(v.Revision);
        }

        internal void Policy(FrozenPolicyResolution v)
        {
            if (!Present(v != null)) return;
            Enum((int)v.Kind, FrozenPolicyKindMembers);
            Text(v.Digest);
            PolicyTerms t = v.Terms;
            if (Present(t != null))
            {
                Text(t.SchemaVersion);
                Array(t.Obligations.IsDefault, t.Obligations.IsDefault ? 0 : t.Obligations.Length);
                if (!t.Obligations.IsDefault) foreach (EvidenceObligation o in t.Obligations) {
                    if (!Check()) return; if (!Check()) return; Obligation(o); }
                CaptureTerms c = t.Capture;
                if (Present(c != null))
                {
                    Write(c.FrameCadence.Ticks);
                    Write(c.FrameWidth);
                    Write(c.FrameHeight);
                    Write(c.JpegQuality);
                    Write(c.MaxJpegBytes);
                    Write(c.LeadIn.Ticks);
                    Write(c.ActiveProtectionMaximum.Ticks);
                    Write(c.MaxFramesPerWindow);
                    Write(c.MaxWindows);
                    Write(c.MaxExecutionFrames);
                    Write(c.EvidenceByteBound);
                    Write(c.RequiredReserveBytes);
                    Write(c.SampleCadence.Ticks);
                    Write(c.MaxOwedRecords);
                }
                VideoSpecification video = t.Video;
                if (Present(video != null)) Video(video);
                AdmissionTerms a = t.Admission;
                if (Present(a != null))
                {
                    Write(a.StartBelowCpuPercent);
                    Write(a.PauseAtCpuPercent);
                    Text(a.ExclusionScope);
                    Write(a.WorkerIdleBound.Ticks);
                }
            }
            Enum((int)v.InvalidReason, InvalidSettingsReasonMembers);
        }

        internal void Video(VideoSpecification v)
        {
            Write(v.Width);
            Write(v.Height);
            Write(v.FramesPerSecond);
            Write(v.TargetBitsPerSecond);
            Write(v.MaxVideoBytes);
            Write(v.QueueFrames);
            Write(v.QueueBytes);
            Write(v.MaxVideoJobs);
        }

        internal void Obligation(EvidenceObligation v)
        {
            if (!Present(v != null)) return;
            Enum((int)v.Source, EvidenceSourceKindMembers);
            Enum((int)v.Requirement, EvidenceRequirementMembers);
            if (Present(v.TriggerClass.HasValue)) Enum((int)v.TriggerClass.Value, TriggerClassMembers);
        }

        internal void Timeline(TimelineEntry v)
        {
            if (!Present(v != null)) return;
            Enum((int)v.Kind, TimelineEntryKindMembers);
            Command(v.Command);
            Lifecycle(v.Lifecycle);
        }

        internal void Command(CommandFact v)
        {
            if (!Present(v != null)) return;
            CommandAdmission a = v.Admission;
            if (Present(a != null))
            {
                CommandRef(a.Reference);
                Meaning(a.Meaning);
                Enum((int)a.Classification, EffectiveClassificationMembers);
                Time(a.Started);
                Write(a.Revision);
            }
            Enum((int)v.Stage, CommandStageMembers);
            EffectIssuance issuance = v.Issuance;
            if (Present(issuance != null))
            {
                Text(issuance.AttemptId);
                Enum((int)issuance.Reason, EffectReasonMembers);
                Text(issuance.Justification);
                Write(issuance.IssuedRevision);
            }
            if (Present(v.Result != null))
            {
                Enum((int)v.Result.Kind, ObjectiveResultKindMembers);
                Observations(v.Result.Observations);
            }
            Enum((int)v.Uncertainty, UncertaintyKindMembers);
            Observations(v.Observations);
            Enum((int)v.Continuation, ContinuationKindMembers);
            Write(v.SoftFailureCount);
            Write(v.Revision);
        }

        internal void Meaning(ProtectedCommandMeaning v)
        {
            if (!Present(v != null)) return;
            Text(v.AuthoredId);
            Write(v.Row);
            Enum((int)v.Intent, CommandIntentMembers);
            Text(v.OriginalCommand);
            Text(v.OriginalTarget);
            Text(v.Group);
            Text(v.SessionId);
            Text(v.ProtectedInputDigest);
            Enum((int)v.WaitIntent, WaitIntentMembers);
            Text(v.Page);
            Texts(v.OriginalFields);
            Text(v.CollectionRowKey);
            Write(v.EffectiveTimeout.Ticks);
            Text(v.TimeoutSource);
            Selection(v.ReadSelection);
        }

        internal void Selection(BrowserReadSelection value)
        {
            if (!Present(value != null)) return;
            Enum((int)value.Kind, BrowserReadKindMembers);
            Text(value.KeyColumn);
            Text(value.RowKey);
            Texts(value.Columns);
        }

        internal void Observations(CommandObservations v)
        {
            if (!Present(v != null)) return;
            Text(v.ProviderCode);
            Array(v.Details.IsDefault, v.Details.IsDefault ? 0 : v.Details.Length);
            if (!v.Details.IsDefault) foreach (CommandDetail d in v.Details) {
                    if (!Check()) return; if (!Check()) return; Detail(d); }
            Array(v.Diagnostics.IsDefault, v.Diagnostics.IsDefault ? 0 : v.Diagnostics.Length);
            if (!v.Diagnostics.IsDefault)
            {
                foreach (ResultDiagnostic d in v.Diagnostics)
                {
                    if (!Check()) return;
                    if (!Present(d != null)) continue;
                    Text(d.Kind);
                    Text(d.Message);
                    Write(d.OmittedBytes);
                    Time(d.Observed);
                }
            }
            Enum((int)v.DiagnosticsCollection, DiagnosticsCollectionMembers);
            Array(v.Polls.IsDefault, v.Polls.IsDefault ? 0 : v.Polls.Length);
            if (!v.Polls.IsDefault)
            {
                foreach (ResultPoll p in v.Polls)
                {
                    if (!Check()) return;
                    if (!Present(p != null)) continue;
                    Write(p.Index);
                    Bool(p.Satisfied);
                    Time(p.Observed);
                }
            }
            Session(v.Session);
            Time(v.EffectStarted);
            Bool(v.EffectObserved);
            Bool(v.CompletionObserved);
            if (Present(v.Elapsed.HasValue)) Write(v.Elapsed.Value.Ticks);
            Time(v.Observed);
        }

        internal void Detail(CommandDetail v)
        {
            if (!Present(v != null)) return;
            Text(v.Identity);
            Text(v.ParentIdentity);
            Text(v.Stage);
            Enum((int)v.Observation, DispositionMembers);
            Time(v.Observed);
            Array(v.Cells.IsDefault, v.Cells.IsDefault ? 0 : v.Cells.Length);
            if (v.Cells.IsDefault) return;
            foreach (ComparisonCell c in v.Cells)
            {
                    if (!Check()) return;
                if (!Present(c != null)) continue;
                Write(c.Row);
                Text(c.Column);
                Text(c.ProtectedExpected);
                Enum((int)c.Observation, DispositionMembers);
                Text(c.ProtectedObserved);
                Text(c.Matcher);
                Bool(c.Matched);
            }
        }

        internal void Lifecycle(LifecycleFact v)
        {
            if (!Present(v != null)) return;
            Text(v.Identity);
            Enum((int)v.Kind, LifecycleFactKindMembers);
            Enum((int)v.Boundary, BoundaryKindMembers);
            Enum((int)v.Observation, ObservationMembers(ReviewBundleFormat.Version));
            Enum((int)v.Effect, ObservedEffectMembers);
            Enum((int)v.Delivery, TerminalDeliveryStandingMembers);
            Text(v.ParticipantId);
            if (Present(v.Participant != null))
            {
                Write(v.Participant.Pid);
                Moment(v.Participant.StartTime);
                Text(v.Participant.Role);
            }
            CommandRef(v.Command);
            Time(v.Observed);
            Time(v.Source);
            Time(v.OwnClosureBegan);
            Enum((int)v.ClosureScope, OwnClosureScopeMembers);
            Session(v.ClosureTarget);
            Session(v.Session);
            if (Present(v.AuthorityEnd != null))
            {
                Write(v.AuthorityEnd.OriginalEpoch);
                Write(v.AuthorityEnd.SupersedingEpoch);
            }
            Write(v.Revision);
        }

        internal void Job(SealedJob v)
        {
            if (!Present(v != null)) return;
            JobReference(v.Job);
            Producer(v.Producer);
            Enum((int)v.TriggerClass, TriggerClassMembers);
            Enum((int)v.Disposition, JobDispositionMembers);
            Reference(v.VerifiedOutput);
            if (Present(v.Failure != null))
            {
                Text(v.Failure.Reason);
                Write(v.Failure.OmittedBytes);
                Time(v.Failure.Observed);
            }
            Array(v.Windows.IsDefault, v.Windows.IsDefault ? 0 : v.Windows.Length);
            // [Constraint] a missing (not set) or empty window array writes its count and no window, and every later
            //   field of the job is still written: this guards the loop and never returns, so the reader's own
            //   unconditional later reads stay aligned with the writer.
            if (!v.Windows.IsDefault)
            {
                foreach (JobWindow window in v.Windows)
                {
                    if (!Check()) return;
                    if (!Present(window != null)) continue;
                    Text(window.WindowId);
                    Time(window.From);
                    Time(window.To);
                    Bool(window.Clamped);
                    Array(window.Frames.IsDefault, window.Frames.IsDefault ? 0 : window.Frames.Length);
                    if (!window.Frames.IsDefault)
                    {
                        foreach (JobFrame frame in window.Frames)
                        {
                    if (!Check()) return;
                            if (!Present(frame != null)) continue;
                            Reference(frame.Item);
                            Occurrence(frame.Occurrence);
                        }
                    }
                    Gaps(window.Missing);
                }
            }
            Attempts(v.Attempts);
        }

        internal void Attempts(AttemptSummary v)
        {
            if (!Present(v != null)) return;
            Write(v.AttemptsOpened);
            Write(v.FoundUnclosedCount);
            Write(v.DeferralsBeforeFirstAttempt);
            Attempt(v.Latest);
            Attempt(v.LastFoundUnclosed);
        }

        internal void Attempt(AttemptFact v)
        {
            if (!Present(v != null)) return;
            Write(v.Number);
            Text(v.AttemptId);
            Write(v.ProcessId);
            Moment(v.ProcessStart);
            Time(v.Opened);
            Enum((int)v.State, AttemptStateMembers);
            Time(v.FoundAt);
        }

        internal void Trigger(TriggerFact v)
        {
            if (!Present(v != null)) return;
            Text(v.TriggerId);
            Enum((int)v.TriggerClass, TriggerClassMembers);
            if (Present(v.Source != null))
            {
                Enum((int)v.Source.Kind, TriggerSourceKindMembers);
                Text(v.Source.SourceId);
            }
            CommandRef(v.Command);
            Time(v.Observed);
            if (Present(v.Continuation.HasValue)) Enum((int)v.Continuation.Value, ContinuationKindMembers);
            Bool(v.Terminal);
            if (Present(v.Requirement.HasValue)) Enum((int)v.Requirement.Value, EvidenceRequirementMembers);
            Array(v.Jobs.IsDefault, v.Jobs.IsDefault ? 0 : v.Jobs.Length);
            if (!v.Jobs.IsDefault) foreach (JobRef job in v.Jobs) {
                    if (!Check()) return; if (!Check()) return; JobReference(job); }
            Text(v.FootageGapId);
            Text(v.CoverageGapId);
        }

        internal void Gaps(ImmutableArray<EvidenceGap> gaps)
        {
            Array(gaps.IsDefault, gaps.IsDefault ? 0 : gaps.Length);
            if (gaps.IsDefault) return;
            foreach (EvidenceGap gap in gaps) {
                    if (!Check()) return; if (!Check()) return; Gap(gap); }
        }

        internal void Gap(EvidenceGap value)
        {
            if (!Present(value != null)) return;
            Text(value.GapId); Obligation(value.Obligation);
            Enum((int)value.Requirement, EvidenceRequirementMembers); Enum((int)value.Kind, GapKindMembers);
            Text(value.Stage); Time(value.From); Time(value.To); Text(value.Diagnostics);
        }

        internal void Reference(EvidenceReference v)
        {
            if (!Present(v != null)) return;
            Text(v.ExecutionId);
            Text(v.ItemId);
            Write(v.InventoryRevision);
            Text(v.Generation);
            Write(v.Length);
            Text(v.Sha256);
        }

        internal void Producer(ProducerRef v)
        {
            if (!Present(v != null)) return;
            Text(v.ExecutionId);
            Text(v.ProducerId);
            Enum((int)v.Source, EvidenceSourceKindMembers);
            Write(v.Generation);
        }

        internal void JobReference(JobRef v)
        {
            if (!Present(v != null)) return;
            Text(v.ExecutionId);
            Text(v.JobId);
            Text(v.TriggerId);
            Write(v.AcceptedRevision);
        }

        internal void Occurrence(SourceOccurrence v)
        {
            if (!Present(v != null)) return;
            Text(v.OccurrenceId);
            Session(v.Session);
            Time(v.Captured);
            Bool(v.Held);
            if (Present(v.Binding != null))
            {
                Write(v.Binding.Length);
                Text(v.Binding.Sha256);
            }
        }

        internal void CommandRef(CommandReference v)
        {
            if (!Present(v != null)) return;
            Text(v.ExecutionId);
            Text(v.AdmissionId);
            Write(v.Sequence);
        }

        internal void Session(ObservedSession v)
        {
            if (!Present(v != null)) return;
            Text(v.SessionId);
            Write(v.Occurrence);
        }

        internal void Sample(MachineSample v)
        {
            if (!Present(v != null)) return;
            Ratio(v.CpuPercent);
            Span(v.CpuBusyTime);
            Span(v.CpuCapacityTime);
            Count(v.MemoryInUseBytes);
            Count(v.MemoryAvailableBytes);
            Count(v.FreeDiskBytes);
            Array(v.Own.IsDefault, v.Own.IsDefault ? 0 : v.Own.Length);
            if (!v.Own.IsDefault)
            {
                foreach (OwnProcessSample own in v.Own)
                {
                    if (!Check()) return;
                    if (!Present(own != null)) continue;
                    if (Present(own.Process != null))
                    {
                        Write(own.Process.Pid);
                        Moment(own.Process.StartTime);
                        if (Present(own.Process.Scope != null))
                        {
                            Text(own.Process.Scope.ScopeId);
                            Enum((int)own.Process.Scope.Kind, OwnedScopeKindMembers);
                        }
                    }
                    Ratio(own.CpuPercentOfMachine);
                    Span(own.ProcessorTime);
                    Count(own.PrivateBytes);
                    Count(own.IoReadBytes);
                    Count(own.IoWriteBytes);
                }
            }
            Time(v.Observed);
        }

        internal void Ratio(Measured<double> v)
        {
            Enum((int)v.Disposition, DispositionMembers);
            Write(v.Value);
        }

        internal void Span(Measured<TimeSpan> v)
        {
            Enum((int)v.Disposition, DispositionMembers);
            Write(v.Value.Ticks);
        }

        internal void Count(Measured<long> v)
        {
            Enum((int)v.Disposition, DispositionMembers);
            Write(v.Value);
        }

        internal void Time(ObservationTime v)
        {
            if (!Present(v != null)) return;
            Text(v.ClockDomain);
            Bool(v.SourceKnown);
            Write(v.SourceTick);
            Write(v.ReceiptTick);
            Enum((int)v.UtcDisposition, DispositionMembers);
            Moment(v.UtcBefore);
            Moment(v.UtcAfter);
            Enum((int)v.Shape, TimeShapeMembers);
            Write(v.Precision.Ticks);
        }

        internal void Moment(DateTimeOffset v)
        {
            Write(v.Ticks);
            Write(v.Offset.Ticks);
        }

        internal void Texts(ImmutableArray<string> values)
        {
            Array(values.IsDefault, values.IsDefault ? 0 : values.Length);
            if (!values.IsDefault) foreach (string value in values) {
                    if (!Check()) return; if (!Check()) return; Text(value); }
        }

        internal void Text(string value)
        {
            if (!Present(value != null)) return;
            Write(value.Length);
            for (int i = 0; i < value.Length; i++) { if (!Check()) return; Write((ushort)value[i]); }
        }

        internal void Array(bool missing, int count)
        {
            if (!Present(!missing)) return;
            Write(count);
        }

        internal void Enum(int value, int members)
        {
            if (value < 0 || value >= members) throw new ArgumentException("An enum value this format version does not define.");
            Write(value);
        }

        internal bool Present(bool present)
        {
            if (!Check()) return false;
            Write(present ? (byte)1 : (byte)0);
            return present;
        }

        internal void Bool(bool value)
        {
            Write(value ? (byte)1 : (byte)0);
        }
        }

        // [Constraint] exact sizing uses the same fixed codec with constant storage; no bytes are kept or native
        //   writes submitted. The qualified sizing pass reserves scratch before staging accepted source material.
        private sealed class BundleSizingStream : Stream
        {
            private long _length;
            public override bool CanRead { get { return false; } }
            public override bool CanSeek { get { return false; } }
            public override bool CanWrite { get { return true; } }
            public override long Length { get { return _length; } }
            public override long Position { get { return _length; } set { throw new NotSupportedException(); } }
            public override void Write(byte[] buffer, int offset, int count)
            {
                if (buffer == null || offset < 0 || count < 0 || offset > buffer.Length - count)
                    throw new ArgumentException("Invalid size range.");
                _length = checked(_length + count);
            }
            public override void WriteByte(byte value) { _length = checked(_length + 1); }
            public override void Flush() { }
            public override int Read(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
            public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
            public override void SetLength(long value) { throw new NotSupportedException(); }
        }
    }
}
