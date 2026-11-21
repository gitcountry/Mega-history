//◆ Scope: Orders retirement of retained recovery work and sweeps its unpromised frames.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    internal sealed partial class ExecutionRecovery
    {

        //◆ Duty:
        //◆   Actor:      Recovery retirement.
        //◆   Do:         Close admission, ask both media owners to retire, and retry owed cursor closes under the
        //◆               original cut. Ask owners to close outside the state gate. Release only on observed close.
        //◆ Duty:
        //◆   When:       Media retirement remains outstanding and neither owner reports Failed.
        //◆   Actor:      Recovery retirement.
        //◆   Do:         Keep record streams held while retrying owed cursor closes.
        //◆ Duty:
        //◆   When:       Both dependent media owners report Retired.
        //◆   Actor:      Recovery retirement.
        //◆   Do:         Run selective cleanup before closing each eligible record course.
        //◆ Duty:
        //◆   When:       Both dependent media owners report Retired and a released course still owes its frame sweep.
        //◆   Actor:      Recovery retirement.
        //◆   Do:         Reopen that course as the Recovery writer and require the activation host it was released
        //◆               under. Then run the same selective cleanup and close. A course not reached before the call's
        //◆               cut ended stays owed. A Busy or expired reopen is tried again on later retirement calls and
        //◆               is withheld only when it still does not open after the cut of its first such call has
        //◆               ended. Any other answer, or a different host, withholds cleanup and sweeps nothing.
        //◆ Duty:
        //◆   When:       A dependent media owner reports Failed.
        //◆   Actor:      Recovery retirement.
        //◆   Do:         Withhold cleanup and still ask each retained record course to close.
        //◆ BoundInference:
        //◆   From:       Pending with NativeCustodyOwed.
        //◆   Warrants:   At least one dependent owner, cursor or retained course still owes an observed close. Cut
        //◆               lapse or withdrawal cannot make it settled.
        //◆ BoundInference:
        //◆   From:       Pending with CleanupOwed and no NativeCustodyOwed.
        //◆   Warrants:   No handle of this process remains on that course. Its frame sweep is still owed and a later
        //◆               retirement call tries it again.
        //◆ BoundInference:
        //◆   From:       Unavailable with CleanupOwed.
        //◆   Warrants:   Record custody closed. This process could not establish cleanup and withheld it.
        //◆   LeavesOpen: Whether a later owner can establish cleanup.
        //◆ BoundInference:
        //◆   From:       Settled.
        //◆   Warrants:   No record course, owed cursor or frame sweep remains retained. A dependent owner may have
        //◆               answered Failed, so Settled alone does not establish successful native retirement.
        //◆   LeavesOpen: Native retirement behind a Failed answer, and unrelated native owners of the host.
        //◆ Invariant:    Request owned close even after the caller cut ends, passing the original cut to bound each
        //◆               wait. An unfinished cursor close keeps its course retained.
        public ReconcileAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            _custody.CloseAdmission();
            ImmutableArray<ExecutionBinding> retained = _custody.ReadBindings();
            bool owed = false;
            bool mediaFailed = false;
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Ask the encoder to retire before course close.
            //◇   Because:    Its native work still owns input reads and output writes. Job passes do not retire the
            //◇               global owner.
            VideoRetirement videoEnded = _videoRetirement.Retire(cut, cancellation);
            mediaFailed = videoEnded?.Status == VideoRetirementStatus.Failed;
            if (!mediaFailed && videoEnded?.Status != VideoRetirementStatus.Retired) owed = true;
            //◆ Invariant:    The qualifier's first retirement call closes admission to new decodes.
            QualificationRetirement qualificationEnded = _qualificationRetirement.Retire(cut, cancellation);
            if (qualificationEnded == QualificationRetirement.Failed) mediaFailed = true;
            else if (qualificationEnded != QualificationRetirement.Retired) owed = true;
            //◆ Precondition: Both dependent native owners must actually retire before selective frame cleanup.
            bool retiredOwners = !owed && !mediaFailed;
            ImmutableArray<ExecutionBinding> marked = _custody.ReadReleased();
            for (int i = 0; i < marked.Length; i++)
            {
                if (mediaFailed) _custody.ForgetReleased(marked[i], true);
                else if (retiredOwners) Reclaimed(marked[i], cut, cancellation);
            }
            if (marked.Length > 0) retained = _custody.ReadBindings();
            for (int i = 0; i < retained.Length; i++)
            {
                //◆ Invariant:    Closed admission prevents a new pass from reserving this course. A pass that
                //◆               already holds it still owns both its cursors and the course.
                if (_custody.CourseIsReserved(retained[i]))
                {
                    owed = true;
                    continue;
                }
                IRecordControl cursorControl;
                IEvidenceFactReader cursor;
                if (_custody.TryReadOwedCursor(retained[i], out cursorControl, out cursor))
                {
                    ReaderCloseAnswer released = cursor.Close(cut, cancellation);
                    _custody.ReleaseCursor(retained[i], cursorControl, cursor, released);
                }
                IRecordControl commandCursorControl;
                ICommandFactReader commandCursor;
                if (_custody.TryReadOwedCommandCursor(retained[i], out commandCursorControl, out commandCursor))
                {
                    ReaderCloseAnswer released = commandCursor.Close(cut, cancellation);
                    _custody.ReleaseCommandCursor(retained[i], commandCursorControl, commandCursor, released);
                }
                IRecordControl control;
                IRecordCommands commands;
                IRecordWork work;
                if (!_custody.TryRead(retained[i], out control, out commands, out work)) continue;
                if (!mediaFailed && !retiredOwners) continue;
                if (retiredOwners && !Cleaned(retained[i], cut, cancellation))
                {
                    owed = true;
                    continue;
                }
                if (mediaFailed) _custody.CleanupIsWithheld(retained[i], control, true);
                RecordCloseAnswer observed = control.Close(cut, cancellation);
                if (!_custody.ConfirmRetired(retained[i], control, observed)) owed = true;
            }
            if (owed)
                return new ReconcileAnswer(ReconcileStatus.Pending,
                    ImmutableArray.Create(ReconcilePending.NativeCustodyOwed), true,
                    "at least one retained record course still owes a read cursor or an observed stream close,"
                        + " or a dependent native owner has not retired");
            if (_custody.ReadReleased().Length > 0)
                return new ReconcileAnswer(ReconcileStatus.Pending,
                    ImmutableArray.Create(ReconcilePending.CleanupOwed), false,
                    "at least one released record course's frame sweep could not be started yet and is retried");
            if (_custody.CleanupWithheld)
                return new ReconcileAnswer(ReconcileStatus.Unavailable,
                    ImmutableArray.Create(ReconcilePending.CleanupOwed), false,
                    "record custody closed with frame cleanup withheld");
            return Answer(ReconcileStatus.Settled, false, "no record course or owed read cursor remains retained");
        }

        private void Reclaimed(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            if (!_custody.MarkerStandsUnheld(binding, out _, out MonotonicCut? first)) return;
            if (End(cut, cancellation) != CutEnd.None) return;
            RecordOpenStatus status = Reopened(binding, cut, cancellation);
            if (status == RecordOpenStatus.Opened) return;
            bool retried = status == RecordOpenStatus.Busy || status == RecordOpenStatus.Expired;
            if (retried && (!first.HasValue || End(first.Value, cancellation) == CutEnd.None))
                _custody.KeepReleased(binding, cut);
            else _custody.ForgetReleased(binding, true);
        }

        private RecordOpenStatus Reopened(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            _courses.Create(out IRecordControl made, out IRecordCommands commands, out _, out IRecordWork work);
            if (made == null || commands == null || work == null || !_custody.Reclaim(binding, made, commands, work))
                return RecordOpenStatus.Refused;
            RecordOpenAnswer opened = made.Open(binding, RecordOpenPurpose.Recovery, cut, cancellation);
            if (opened?.Status != RecordOpenStatus.Opened) return opened?.Status ?? RecordOpenStatus.Refused;
            _custody.AcceptOpen(binding, made, opened);
            if (!KeptMarkerNamingTheOpenedHost(binding, opened))
                _custody.CleanupIsWithheld(binding, made, true);
            return RecordOpenStatus.Opened;
        }

        //◆ Scope:
        //◆   Covers:     One extra forward Evidence walk in retirement to build and pass the exact promised frame set.
        //◆               Drop the set after use.
        //◆   Excludes:   A catalog, retained membership, or deleting the execution folder. The cleanup port owns
        //◆               individual deletions.
        //◆ Precondition: Both media owners retired; reserve this course with no pass, cursor or media attempt acting;
        //◆               require its accepted activation and usable frozen frame bound, an established Evidence source,
        //◆               accepted fold end and observed capture closure.
        //◆ BoundInference:
        //◆   From:       A prerequisite that may still be established.
        //◆   Warrants:   Keep cleanup Owed and retry. Examples are an owed cursor close, busy source, expired cut,
        //◆               active course or unfinished walk with no established unsafe standing.
        //◆ BoundInference:
        //◆   From:       A permanently unestablished prerequisite for this owner's opened course.
        //◆   Warrants:   Withhold deletion and disclose CleanupOwed, allowing the course itself to close. This includes
        //◆               unsafe accepted source or membership and an absent activation or usable frame bound.
        //◆ BoundInference:
        //◆   From:       No cleanup duty for this process.
        //◆   Warrants:   Close without a sweep or debt. This includes an unopened course, established Absent or
        //◆               NoActivation, Read with explicitly missing Evidence, or accepted end without CaptureClosed.
        //◆ Invariant:    The promised set includes every accepted window frame and every retained still frame. Hold the
        //◆               cleanup cursor through observed close and keep the original retirement cut unchanged.
        private bool Cleaned(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            IRecordControl control;
            IRecordCommands commands;
            IRecordWork work;
            if (!_custody.TryRead(binding, out control, out commands, out work)) return false;
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Reserve the course's cleanup slot even after closing admission.
            //◇   Because:    Closed admission does not join a pass already acting.
            if (_custody.CleanupIsWithheld(binding, control, false)) return true;
            if (!_custody.TryReserveCleanup(binding, control)) return false;
            try
            {
                RecordOpenAnswer opened;
                //◆ BoundInference:
                //◆   From:       No accepted open for this course.
                //◆   Warrants:   This process owns no activation, media or frame cleanup for it. Its Close can proceed
                //◆               without cleanup debt.
                if (!_custody.TryReadAcceptedOpen(binding, control, out opened))
                    return true;
                //◆ BoundInference:
                //◆   From:       Opened without an established activation.
                //◆   Warrants:   The exclusive owner owes cleanup, but cannot establish its frame bound or cleanup
                //◆               subject. Withhold removal and let the course close.
                //◇ CiteReliedOnFact:
                //◇   Source:     ExecutionFactRecord.Open and its accepted Commands scan.
                //◇   Fact:       It can open an accepted course with no activation row. The local course double
                //◇               supplies an activation on Opened, so this arm is not exercised there.
                if (opened.Activation == null)
                {
                    _custody.CleanupIsWithheld(binding, control, true);
                    return true;
                }
                if (End(cut, cancellation) != CutEnd.None) return false;
                RecordPrefix prefix = _custody.KeepCleanupPrefix(binding, control, null);
                if (prefix == null)
                {
                    SourceRead sources = _read.ReadSources(_root, binding, cut, cancellation);
                    if (sources == null) return false;
                    bool closeOwed = sources.Close != null && sources.Close.Status != ReaderCloseStatus.Retired;
                    bool unsafeSource = sources.Status == RecordReadStatus.Refused
                        || sources.Status == RecordReadStatus.Incomplete
                        || sources.Fault == RecordFault.Corrupt
                        || (sources.Status == RecordReadStatus.Unavailable && !closeOwed
                            && sources.Fault != RecordFault.Busy);
                    if (unsafeSource) _custody.CleanupIsWithheld(binding, control, true);
                    if (closeOwed) return false;
                    if (unsafeSource) return true;
                    if (sources.Status == RecordReadStatus.NoActivation || sources.Status == RecordReadStatus.Absent
                        || (sources.Status == RecordReadStatus.Read && sources.Fault == RecordFault.Missing
                            && sources.Evidence == null))
                        return true;
                    if (sources.Status != RecordReadStatus.Read || sources.Evidence == null) return false;
                    prefix = _custody.KeepCleanupPrefix(binding, control, sources.Evidence);
                    if (prefix == null) return false;
                }
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Bound promised membership by the immutable activation's frozen frame maximum.
                //◇   Because:    A single window may name many frames, so row count is not a safe membership bound.
                //◇               With no usable frozen bound, disclose withheld cleanup and close the course.
                CaptureTerms frozen = Capture(opened.Activation);
                if (frozen == null || frozen.MaxExecutionFrames < 1)
                {
                    _custody.CleanupIsWithheld(binding, control, true);
                    return true;
                }
                var promised = new FrameReference[frozen.MaxExecutionFrames];
                int held = 0;
                bool closed = false;
                bool overflowed = false;
                IEvidenceFactReader cursor;
                RecordReadStatus bound = _read.OpenEvidence(_root, prefix, out cursor,
                    out RecordFault bindFault, out ReaderCloseAnswer bindClose, cut, cancellation);
                if (cursor == null)
                {
                    bool closeOwed = bindClose != null && bindClose.Status != ReaderCloseStatus.Retired;
                    bool unsafePrefix = bindFault == RecordFault.Corrupt || bound == RecordReadStatus.Changed
                        || bound == RecordReadStatus.Absent || bound == RecordReadStatus.Refused
                        || bound == RecordReadStatus.Incomplete
                        || (bound == RecordReadStatus.Unavailable && !closeOwed && bindFault != RecordFault.Busy);
                    if (unsafePrefix) _custody.CleanupIsWithheld(binding, control, true);
                    return unsafePrefix && !closeOwed;
                }
                if (!_custody.TryHoldCursor(binding, control, cursor))
                {
                    ReaderCloseAnswer orphan = cursor.Close(cut, cancellation);
                    _custody.ReleaseCursor(binding, control, cursor, orphan);
                    return false;
                }
                bool cursorClosed = false;
                RecordReadStatus walked = RecordReadStatus.Unavailable;
                RecordFault walkFault = RecordFault.None;
                try
                {
                    while (true)
                    {
                        EvidencePage page = cursor.ReadNext(1, prefix.End, cut, cancellation);
                        if (page == null) break;
                        walkFault = page.Fault;
                        if (page.Facts.IsDefault)
                        {
                            walked = page.Status == RecordReadStatus.Read
                                ? RecordReadStatus.Unavailable : page.Status;
                            break;
                        }
                        for (int i = 0; i < page.Facts.Length; i++)
                        {
                            RecordedEvidence row = page.Facts[i];
                            if (row == null) continue;
                            if (row.Kind == EvidenceFactKind.CaptureClosed && row.CaptureClosed != null)
                            {
                                closed = true;
                            }
                            else if (row.Kind == EvidenceFactKind.Window && row.Window != null
                                && !row.Window.Frames.IsDefault)
                            {
                                for (int f = 0; f < row.Window.Frames.Length; f++)
                                {
                                    FrameReference frame = row.Window.Frames[f];
                                    if (!Promisable(frame) || AlreadyPromised(promised, held, frame)) continue;
                                    if (held >= promised.Length) { overflowed = true; continue; }
                                    promised[held] = frame;
                                    held++;
                                }
                            }
                            else if (row.Kind == EvidenceFactKind.Still && row.Still != null
                                && Promisable(row.Still.Frame)
                                && !AlreadyPromised(promised, held, row.Still.Frame))
                            {
                                if (held >= promised.Length) overflowed = true;
                                else
                                {
                                    promised[held] = row.Still.Frame;
                                    held++;
                                }
                            }
                        }
                        walked = page.Status;
                        if (page.Status != RecordReadStatus.Read) break;
                    }
                }
                finally
                {
                    ReaderCloseAnswer observed = cursor.Close(cut, cancellation);
                    cursorClosed = _custody.ReleaseCursor(binding, control, cursor, observed);
                }
                //◆ Invariant:    An unfinished walk, absent capture closure or overflowed membership cannot establish a
                //◆               set for deletion. An incomplete set must never be supplied to cleanup.
                if (overflowed || walkFault == RecordFault.Corrupt
                    || (walked == RecordReadStatus.Unavailable && walkFault != RecordFault.None
                        && walkFault != RecordFault.Busy)
                    || walked == RecordReadStatus.Changed || walked == RecordReadStatus.Absent
                    || walked == RecordReadStatus.Refused || walked == RecordReadStatus.Incomplete)
                    _custody.CleanupIsWithheld(binding, control, true);
                if (!cursorClosed) return false;
                if (_custody.CleanupIsWithheld(binding, control, false)) return true;
                if (walked != RecordReadStatus.End) return false;
                if (!closed) return true;
                if (End(cut, cancellation) != CutEnd.None) return false;
                CaptureAnswer swept = _cleanup.RemoveUnpromisedFrames(opened.Activation, Exact(promised, held),
                    cut, cancellation);
                return swept != null && swept.Standing == CaptureStanding.Retired;
            }
            finally
            {
                _custody.ReleasePass(binding, control);
            }
        }

        private static bool Promisable(FrameReference frame)
        {
            return frame != null && !string.IsNullOrEmpty(frame.Identity);
        }

        private static bool AlreadyPromised(FrameReference[] membership, int held, FrameReference frame)
        {
            for (int i = 0; i < held; i++) if (SameFrame(membership[i], frame)) return true;
            return false;
        }
    }
}
