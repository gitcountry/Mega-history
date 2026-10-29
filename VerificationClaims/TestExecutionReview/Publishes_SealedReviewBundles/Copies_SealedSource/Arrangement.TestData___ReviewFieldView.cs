// ◆ Closed field views of published foundations, payload identities and samples, independent of their byte codec.
//   Assertions compare these views locally; null, missing arrays, empty arrays, offsets and double bits stay distinct.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    // [Constraint] Every field enumerated here is observation data, never a codec-derived digest or expected verdict.
    //   New published fields must join this view and its field-fidelity cases before round trips can claim them.
    internal static class ReviewFieldView
    {
        internal static ImmutableArray<string> Of(ReviewRows value) { var view = new Snapshot(); Foundation(view, value); return view.Finish(); }
        internal static ImmutableArray<string> Of(MachineSample value) { var view = new Snapshot(); Sample(view, value); return view.Finish(); }
        internal static ImmutableArray<string> Of(EvidenceReference value) { var view = new Snapshot(); Reference(view, value); return view.Finish(); }

        internal static ImmutableArray<string> Of(TimelineEntry value) { var view = new Snapshot(); Timeline(view, value); return view.Finish(); }
        internal static ImmutableArray<string> Of(IndexEntry value) { var view = new Snapshot(); Index(view, value); return view.Finish(); }
        internal static ImmutableArray<string> Of(SealedJob value) { var view = new Snapshot(); Job(view, value); return view.Finish(); }
        internal static ImmutableArray<string> Of(TriggerFact value) { var view = new Snapshot(); Trigger(view, value); return view.Finish(); }
        internal static ImmutableArray<string> Of(EvidenceGap value) { var view = new Snapshot(); Gap(view, value); return view.Finish(); }
        internal static ImmutableArray<string> Of(ItemUse value) { var view = new Snapshot(); ItemUse(view, value); return view.Finish(); }
        private static void Foundation(Snapshot view, ReviewRows e)
        {
            view.Add("Foundation");
            if (view.Missing(e)) return;
            view.Add(e.Content);
            Spine(view, e.Spine);
            Each(view, e.Timeline, value => Timeline(view, value));
            Each(view, e.Index, value => Index(view, value));
            Each(view, e.Jobs, value => Job(view, value));
            Each(view, e.Triggers, value => Trigger(view, value));
            Each(view, e.Gaps, value => Gap(view, value));
            view.Add(e.SourceManifestDigest);
        }

        private static void Spine(Snapshot view, ExecutionSpine e)
        {
            view.Add("Spine");
            if (view.Missing(e)) return;
            view.Add(e.ExecutionId);
            if (!view.Missing(e.ExternalReferences))
            {
                view.Add(e.ExternalReferences.Run);
                view.Add(e.ExternalReferences.Test);
                view.Add(e.ExternalReferences.Attempt);
            }
            if (!view.Missing(e.Terminal))
            {
                view.Add(e.Terminal.Identity);
                view.Add(e.Terminal.Outcome);
                view.Add(e.Terminal.AdmittedThroughSequence);
                view.Add(e.Terminal.Revision);
                Time(view, e.Terminal.Observed);
                if (!view.Missing(e.Terminal.Basis))
                {
                    view.Add(e.Terminal.Basis.Kind);
                    view.Add(e.Terminal.Basis.FactId);
                }
            }
            if (!view.Missing(e.Series))
            {
                view.Add(e.Series.Count);
                view.Add(e.Series.Sha256);
                view.Add(e.Series.Revision);
            }
            Policy(view, e.Policy);
            view.Add(e.Completeness);
        }

        private static void Policy(Snapshot view, FrozenPolicyResolution e)
        {
            view.Add("Policy");
            if (view.Missing(e)) return;
            view.Add(e.Kind);
            view.Add(e.Digest);
            view.Add(e.InvalidReason);
            if (view.Missing(e.Terms)) return;
            view.Add(e.Terms.SchemaVersion);
            Each(view, e.Terms.Obligations, value => Obligation(view, value));
            CaptureTerms c = e.Terms.Capture;
            if (!view.Missing(c))
            {
                view.Add(c.FrameCadence, c.FrameWidth, c.FrameHeight, c.JpegQuality, c.MaxJpegBytes, c.LeadIn, c.ActiveProtectionMaximum, c.MaxFramesPerWindow, c.MaxWindows, c.MaxExecutionFrames, c.EvidenceByteBound, c.RequiredReserveBytes, c.SampleCadence, c.MaxOwedRecords);
            }
            VideoSpecification v = e.Terms.Video;
            if (!view.Missing(v))
            {
                view.Add(v.Width, v.Height, v.FramesPerSecond, v.TargetBitsPerSecond, v.MaxVideoBytes, v.QueueFrames, v.QueueBytes, v.MaxVideoJobs);
            }
            AdmissionTerms m = e.Terms.Admission;
            if (!view.Missing(m))
            {
                view.Add(m.StartBelowCpuPercent, m.PauseAtCpuPercent, m.ExclusionScope, m.WorkerIdleBound);
            }
        }

        private static void Obligation(Snapshot view, EvidenceObligation e)
        {
            view.Add("Obligation");
            if (view.Missing(e)) return;
            view.Add(e.Source);
            view.Add(e.Requirement);
            view.Add(e.TriggerClass);
        }

        private static void Timeline(Snapshot view, TimelineEntry e)
        {
            view.Add("Timeline");
            if (view.Missing(e)) return;
            view.Add(e.Kind);
            Command(view, e.Command);
            Lifecycle(view, e.Lifecycle);
        }

        private static void Command(Snapshot view, CommandFact e)
        {
            view.Add("Command");
            if (view.Missing(e)) return;
            if (!view.Missing(e.Admission))
            {
                CommandRef(view, e.Admission.Reference);
                ProtectedCommandMeaning m = e.Admission.Meaning;
                if (!view.Missing(m))
                {
                    view.Add(m.AuthoredId, m.Row, m.Intent, m.OriginalCommand, m.OriginalTarget, m.Group, m.SessionId, m.ProtectedInputDigest, m.WaitIntent, m.Page, m.CollectionRowKey, m.EffectiveTimeout, m.TimeoutSource);
                    if (!view.Missing(m.ReadSelection))
                    {
                        view.Add(m.ReadSelection.Kind);
                        view.Add(m.ReadSelection.KeyColumn);
                        view.Add(m.ReadSelection.RowKey);
                        Each(view, m.ReadSelection.Columns, value => view.Add(value));
                    }
                    Each(view, m.OriginalFields, x => view.Add(x));
                }
                view.Add(e.Admission.Classification);
                Time(view, e.Admission.Started);
                view.Add(e.Admission.Revision);
            }
            view.Add(e.Stage);
            if (!view.Missing(e.Issuance))
            {
                view.Add(e.Issuance.AttemptId, e.Issuance.Reason, e.Issuance.Justification, e.Issuance.IssuedRevision);
            }
            if (!view.Missing(e.Result))
            {
                view.Add(e.Result.Kind);
                Observations(view, e.Result.Observations);
            }
            view.Add(e.Uncertainty);
            Observations(view, e.Observations);
            view.Add(e.Continuation);
            view.Add(e.SoftFailureCount);
            view.Add(e.Revision);
        }

        private static void Observations(Snapshot view, CommandObservations e)
        {
            view.Add("Observations");
            if (view.Missing(e)) return;
            view.Add(e.ProviderCode);
            Each(view, e.Details, x =>
            {
                if (view.Missing(x)) return;
                view.Add(x.Identity, x.ParentIdentity, x.Stage, x.Observation);
                Time(view, x.Observed);
                Each(view, x.Cells, c =>
                {
                    if (view.Missing(c)) return;
                    view.Add(c.Row, c.Column, c.ProtectedExpected, c.Observation, c.ProtectedObserved, c.Matcher, c.Matched);
                });
            });
            Each(view, e.Diagnostics, x =>
            {
                if (view.Missing(x)) return;
                view.Add(x.Kind, x.Message, x.OmittedBytes);
                Time(view, x.Observed);
            });
            view.Add(e.DiagnosticsCollection);
            Each(view, e.Polls, x =>
            {
                if (view.Missing(x)) return;
                view.Add(x.Index, x.Satisfied);
                Time(view, x.Observed);
            });
            Session(view, e.Session);
            Time(view, e.EffectStarted);
            view.Add(e.EffectObserved);
            view.Add(e.CompletionObserved);
            view.Add(e.Elapsed);
            Time(view, e.Observed);
        }

        private static void Lifecycle(Snapshot view, LifecycleFact e)
        {
            view.Add("Lifecycle");
            if (view.Missing(e)) return;
            view.Add(e.Identity, e.Kind, e.Boundary, e.Observation, e.Effect, e.Delivery, e.ParticipantId, e.ClosureScope, e.Revision);
            if (!view.Missing(e.Participant))
            {
                view.Add(e.Participant.Pid, e.Participant.StartTime, e.Participant.StartTime.Offset, e.Participant.Role);
            }
            CommandRef(view, e.Command);
            Time(view, e.Observed);
            Time(view, e.Source);
            Time(view, e.OwnClosureBegan);
            Session(view, e.ClosureTarget);
            Session(view, e.Session);
            if (!view.Missing(e.AuthorityEnd))
            {
                view.Add(e.AuthorityEnd.OriginalEpoch);
                view.Add(e.AuthorityEnd.SupersedingEpoch);
            }
        }

        private static void Index(Snapshot view, IndexEntry e)
        {
            view.Add("Index");
            if (view.Missing(e)) return;
            Reference(view, e.Item);
            Producer(view, e.Producer);
            Occurrence(view, e.Occurrence);
            if (!view.Missing(e.UseSummary))
            {
                Reference(view, e.UseSummary.Item); view.Add(e.UseSummary.Standing); view.Add(e.UseSummary.Count);
                view.Add(e.UseSummary.HasAdmittedStill); view.Add(e.UseSummary.AllVideoInput);
            }
            view.Add(e.Payload); view.Add(e.ReviewCopy);
        }

        private static void ItemUse(Snapshot view, ItemUse value)
        {
            if (view.Missing(value)) return;
            view.Add(value.Role, value.Requirement, value.WindowId, value.TriggerClass); CommandRef(view, value.Command);
        }
        private static void Job(Snapshot view, SealedJob e)
        {
            view.Add("Job");
            if (view.Missing(e)) return;
            JobRef(view, e.Job);
            Producer(view, e.Producer);
            view.Add(e.TriggerClass);
            view.Add(e.Disposition);
            Reference(view, e.VerifiedOutput);
            if (!view.Missing(e.Failure))
            {
                view.Add(e.Failure.Reason);
                view.Add(e.Failure.OmittedBytes);
                Time(view, e.Failure.Observed);
            }
            Each(view, e.Windows, x =>
            {
                if (view.Missing(x)) return;
                view.Add(x.WindowId);
                Time(view, x.From);
                Time(view, x.To);
                view.Add(x.Clamped);
                Each(view, x.Frames, f =>
                {
                    if (view.Missing(f)) return;
                    Reference(view, f.Item);
                    Occurrence(view, f.Occurrence);
                });
                Each(view, x.Missing, value => Gap(view, value));
            });
            Attempts(view, e.Attempts);
        }

        // [Constraint] a null summary and a present one stay distinct, and each attempt's counts, identity, opening
        //   process pid and birth, state and both instants are recorded independently.
        private static void Attempts(Snapshot view, AttemptSummary e)
        {
            view.Add("Attempts");
            if (view.Missing(e)) return;
            view.Add(e.AttemptsOpened, e.FoundUnclosedCount, e.DeferralsBeforeFirstAttempt);
            Attempt(view, e.Latest);
            Attempt(view, e.LastFoundUnclosed);
        }

        private static void Attempt(Snapshot view, AttemptFact e)
        {
            view.Add("Attempt");
            if (view.Missing(e)) return;
            view.Add(e.Number, e.AttemptId, e.ProcessId, e.ProcessStart, e.State);
            Time(view, e.Opened);
            Time(view, e.FoundAt);
        }

        private static void Trigger(Snapshot view, TriggerFact e)
        {
            view.Add("Trigger");
            if (view.Missing(e)) return;
            view.Add(e.TriggerId, e.TriggerClass, e.Continuation, e.Terminal, e.Requirement, e.FootageGapId, e.CoverageGapId);
            if (!view.Missing(e.Source))
            {
                view.Add(e.Source.Kind);
                view.Add(e.Source.SourceId);
            }
            CommandRef(view, e.Command);
            Time(view, e.Observed);
            Each(view, e.Jobs, value => JobRef(view, value));
        }

        private static void Gap(Snapshot view, EvidenceGap e)
        {
            view.Add("Gap");
            if (view.Missing(e)) return;
            view.Add(e.GapId, e.Requirement, e.Kind, e.Stage, e.Diagnostics);
            Obligation(view, e.Obligation);
            Time(view, e.From);
            Time(view, e.To);
        }

        private static void Reference(Snapshot view, EvidenceReference e)
        {
            view.Add("Reference");
            if (view.Missing(e)) return;
            view.Add(e.ExecutionId, e.ItemId, e.InventoryRevision, e.Generation, e.Length, e.Sha256);
        }

        private static void Producer(Snapshot view, ProducerRef e)
        {
            view.Add("Producer");
            if (view.Missing(e)) return;
            view.Add(e.ExecutionId, e.ProducerId, e.Source, e.Generation);
        }

        private static void JobRef(Snapshot view, JobRef e)
        {
            view.Add("JobRef");
            if (view.Missing(e)) return;
            view.Add(e.ExecutionId, e.JobId, e.TriggerId, e.AcceptedRevision);
        }

        private static void Occurrence(Snapshot view, SourceOccurrence e)
        {
            view.Add("Occurrence");
            if (view.Missing(e)) return;
            view.Add(e.OccurrenceId);
            Session(view, e.Session);
            Time(view, e.Captured);
            view.Add(e.Held);
            if (!view.Missing(e.Binding))
            {
                view.Add(e.Binding.Length);
                view.Add(e.Binding.Sha256);
            }
        }

        private static void CommandRef(Snapshot view, CommandReference e)
        {
            view.Add("CommandRef");
            if (view.Missing(e)) return;
            view.Add(e.ExecutionId, e.AdmissionId, e.Sequence);
        }

        private static void Session(Snapshot view, ObservedSession e)
        {
            view.Add("Session");
            if (view.Missing(e)) return;
            view.Add(e.SessionId);
            view.Add(e.Occurrence);
        }

        private static void Sample(Snapshot view, MachineSample e)
        {
            view.Add("Sample");
            if (view.Missing(e)) return;
            Measured(view, e.CpuPercent);
            view.Add(e.CpuBusyTime.Disposition, e.CpuBusyTime.Value, e.CpuCapacityTime.Disposition, e.CpuCapacityTime.Value);
            view.Add(e.MemoryInUseBytes.Disposition, e.MemoryInUseBytes.Value, e.MemoryAvailableBytes.Disposition, e.MemoryAvailableBytes.Value, e.FreeDiskBytes.Disposition, e.FreeDiskBytes.Value);
            Each(view, e.Own, x =>
            {
                if (view.Missing(x)) return;
                if (!view.Missing(x.Process))
                {
                    view.Add(x.Process.Pid, x.Process.StartTime, x.Process.StartTime.Offset);
                    if (!view.Missing(x.Process.Scope))
                    {
                        view.Add(x.Process.Scope.ScopeId);
                        view.Add(x.Process.Scope.Kind);
                    }
                }
                Measured(view, x.CpuPercentOfMachine);
                view.Add(x.ProcessorTime.Disposition, x.ProcessorTime.Value, x.PrivateBytes.Disposition, x.PrivateBytes.Value, x.IoReadBytes.Disposition, x.IoReadBytes.Value, x.IoWriteBytes.Disposition, x.IoWriteBytes.Value);
            });
            Time(view, e.Observed);
        }

        private static void Measured(Snapshot view, Measured<double> e)
        {
            view.Add("Measured");
            view.Add(e.Disposition);
            view.Add(BitConverter.DoubleToInt64Bits(e.Value));
        }

        private static void Time(Snapshot view, ObservationTime e)
        {
            view.Add("Time");
            if (view.Missing(e)) return;
            view.Add(e.ClockDomain, e.SourceKnown, e.SourceTick, e.ReceiptTick, e.UtcDisposition, e.UtcBefore, e.UtcBefore.Offset, e.UtcAfter, e.UtcAfter.Offset, e.Shape, e.Precision);
        }

        private static void Each<T>(Snapshot view, ImmutableArray<T> values, Action<T> record)
        {
            view.Add(values.IsDefault);
            if (values.IsDefault) return;
            view.Add(values.Length);
            foreach (T value in values) record(value);
        }

        private sealed class Snapshot
        {
            private readonly List<string> _fields = new List<string>();

            internal ImmutableArray<string> Finish() { return ImmutableArray.Create(_fields.ToArray()); }

            internal bool Missing(object value)
            {
                bool missing = value == null;
                _fields.Add(missing ? "node:null" : "node:present");
                return missing;
            }

            internal void Add(params object[] fields)
            {
                foreach (object value in fields)
                {
                    if (value == null) _fields.Add("null");
                    else if (value is string)
                    {
                        var text = new StringBuilder("text:");
                        foreach (char unit in (string)value) text.Append(((int)unit).ToString("x4", CultureInfo.InvariantCulture));
                        _fields.Add(text.ToString());
                    }
                    else if (value is bool) _fields.Add((bool)value ? "bool:true" : "bool:false");
                    else if (value is Enum) _fields.Add("enum:" + Convert.ToInt64(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture));
                    else if (value is double) _fields.Add("double-bits:" + BitConverter.DoubleToInt64Bits((double)value).ToString("x16", CultureInfo.InvariantCulture));
                    else if (value is DateTimeOffset)
                    {
                        DateTimeOffset point = (DateTimeOffset)value;
                        _fields.Add("point:" + point.Ticks.ToString(CultureInfo.InvariantCulture) + ":" + point.Offset.Ticks.ToString(CultureInfo.InvariantCulture));
                    }
                    else if (value is TimeSpan) _fields.Add("duration:" + ((TimeSpan)value).Ticks.ToString(CultureInfo.InvariantCulture));
                    else if (value is int || value is long) _fields.Add("integer:" + ((IFormattable)value).ToString(null, CultureInfo.InvariantCulture));
                    else throw new InvalidOperationException("a review field is not a declared scalar");
                }
            }
        }
    }
}
