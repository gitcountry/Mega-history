//◆ Scope: Recover the accepted course, hand over its ending, resume media, reclaim safely and finalize it.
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
    internal sealed class ExecutionRecovery : IRecovery
    {
        private readonly StorageRoot _root;
        private readonly IRecordCourseFactory _courses;
        private readonly IRecordRead _read;
        private readonly IExecutionOutcomeRules _outcomes;
        private readonly IWindowUnion _union;
        private readonly IEvidenceCompleteness _completeness;
        private readonly ITemporaryFrameCleanup _cleanup;
        private readonly IVideoProcessing _video;
        private readonly IVideoRetirement _videoRetirement;
        private readonly IRepresentationQualification _qualifier;
        private readonly IQualificationRetirement _qualificationRetirement;
        private readonly IOwnedProcessRead _processRead;
        private readonly IHostObservation _observation;
        private readonly IWorkFiles _files;
        private readonly string _destination;
        private readonly RecoveryCustody _custody;
        private readonly TimeProvider _time;

        //◆ Precondition:
        //◆   Requires:   Supply every shipping collaborator, including selective frame cleanup from
        //◆               CaptureBox.CreateCleanup.
        //◆   By:         The composing runtime.
        //◆ BoundInference:
        //◆   From:       No configured publication destination.
        //◆   Warrants:   The execution has no configured publication capability. This absence permits no other
        //◆               collaborator to be omitted.
        internal ExecutionRecovery(StorageRoot root,
            IRecordCourseFactory courses,
            IRecordRead read,
            IExecutionOutcomeRules outcomes,
            IWindowUnion union,
            ITemporaryFrameCleanup cleanup,
            IVideoProcessing video,
            IVideoRetirement videoRetirement,
            IRepresentationQualification qualifier, IQualificationRetirement qualificationRetirement,
            IEvidenceCompleteness completeness, IOwnedProcessRead processRead,
            IHostObservation observation, IWorkFiles files, RecoveryCustody custody,
            string publicationDestination, TimeProvider time)
        {
            if (root == null) throw new ArgumentNullException("root");
            if (courses == null) throw new ArgumentNullException("courses");
            if (read == null) throw new ArgumentNullException("read");
            if (outcomes == null) throw new ArgumentNullException("outcomes");
            if (union == null) throw new ArgumentNullException("union");
            if (cleanup == null) throw new ArgumentNullException("cleanup");
            if (video == null) throw new ArgumentNullException("video");
            if (videoRetirement == null) throw new ArgumentNullException("videoRetirement");
            if (qualifier == null) throw new ArgumentNullException("qualifier");
            if (qualificationRetirement == null) throw new ArgumentNullException("qualificationRetirement");
            if (completeness == null) throw new ArgumentNullException("completeness");
            if (processRead == null) throw new ArgumentNullException("processRead");
            if (observation == null) throw new ArgumentNullException("observation");
            if (files == null) throw new ArgumentNullException("files");
            if (custody == null) throw new ArgumentNullException("custody");
            if (time == null) throw new ArgumentNullException("time");
            _root = root;
            _courses = courses;
            _read = read;
            _outcomes = outcomes;
            _union = union;
            _completeness = completeness;
            _cleanup = cleanup;
            _video = video;
            _videoRetirement = videoRetirement;
            _qualifier = qualifier;
            _qualificationRetirement = qualificationRetirement;
            _processRead = processRead;
            _observation = observation;
            _files = files;
            _destination = publicationDestination;
            _custody = custody;
            _time = time;
        }

        //◆ Scope:
        //◆   Covers:     Take and open this execution's canonical record course as later writer, or answer a released
        //◆               execution from its marker without opening it.
        //◆   Excludes:   Inferring process death from a recovery request.
        //◆ Invariant:
        //◆   Holds:      Only the course's Commands exclusion establishes that no live owner still writes.
        //◆   While:      Native custody is owed from retention until both stream closes are observed, including failed
        //◆               Open.
        //◆ BoundInference:
        //◆   From:       Settled.
        //◆   Warrants:   This execution's facts are reconciled, finalized and published.
        //◆ BoundInference:
        //◆   From:       Pending with a named obligation.
        //◆   Warrants:   The named arm is still owed.
        //◆ BoundInference:
        //◆   From:       Unavailable with a named owed set.
        //◆   Warrants:   This pass cannot advance the arm. ROOT-HOST392/393 stay blocked until the producer supplies
        //◆               the prerequisite missing from the complete exclusive fold. Reason text supplies no permanent
        //◆               verdict or classification.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use bounded per-pass scans of accepted folds.
        //◇   Because:    The prefix row count bounds retained references; reclamation also scans jobs, windows and
        //◇               frames. Actual cost is measured on a real record.
        public ReconcileAnswer ReconcileExecution(ReconcileRequest request, CancellationToken cancellation)
        {
            if (request == null || request.Binding == null || request.Binding.Root == null
                || string.IsNullOrEmpty(request.Binding.ExecutionId) || string.IsNullOrEmpty(_root.Identity))
                return Answer(ReconcileStatus.Refused, false,
                    "this is not a complete reconcile request of one execution");
            if (!string.Equals(request.Binding.Root.Identity, _root.Identity, StringComparison.OrdinalIgnoreCase))
                return Answer(ReconcileStatus.Refused, false,
                    "the request names another storage root than the owned one");
            MonotonicCut cut = request.Cut;
            CutEnd before = End(cut, cancellation);
            if (before != CutEnd.None)
                return Answer(before == CutEnd.Expired ? ReconcileStatus.Expired : ReconcileStatus.Cancelled, false,
                    "no course was taken and nothing was opened: the cut ended first");
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Answer a released binding from its marker only when the request's discovered activation
            //◇               host is the host it was released under.
            //◇   Because:    An invocation label is the page author's and can be reused once the folder is gone, so the
            //◇               binding alone does not name one physical execution. A missing or different host opens the
            //◇               course like any other.
            if (_custody.TryReadReleased(request.Binding, out ParticipantIdentity released, out _)
                && Matched(released, request.ActivatedHost))
                return Answer(ReconcileStatus.Settled, false, "this worker concluded this execution and gave its"
                    + " course back; its frame sweep stays owed until this worker retires");
            IRecordControl control;
            IRecordCommands commands;
            IRecordWork work;
            bool contended;
            if (!TryTakeCourse(request.Binding, out control, out commands, out work, out contended))
                return contended
                    ? Answer(ReconcileStatus.Busy, true,
                        "another activation of this execution already holds its record course, or retirement"
                            + " closed admission before this one took custody")
                    : Answer(ReconcileStatus.Unavailable, false,
                        "no usable record course was constructed for this execution");
            //◆ Invariant:    Reserve the pass before native submission. A competing pass is refused; closed admission
            //◆               prevents new pass opens and cursors.
            //◆ BoundInference:
            //◆   From:       Unavailable naming owed native custody, from a course still holding a read cursor.
            //◆   Warrants:   That cursor's close is owed and only retirement asks it again, so no pass of this
            //◆               worker takes the course. The work is blocked, which lets the worker retire.
            bool cursorOwed;
            if (!_custody.TryReservePass(request.Binding, control, out cursorOwed))
                return cursorOwed
                    ? new ReconcileAnswer(ReconcileStatus.Unavailable,
                        ImmutableArray.Create(ReconcilePending.NativeCustodyOwed), true,
                        "this execution's course still holds a read cursor whose close only retirement observes")
                    : Answer(ReconcileStatus.Busy, true,
                        "a recovery pass of this execution's own course is already in flight, or retirement closed"
                            + " admission");
            var tenure = new PassTenure(control);
            try
            {
                ReconcileAnswer answer = Pass(request.Binding, control, work, cut, cancellation, tenure);
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Release inside this pass's own reservation and before its slot is released,
                //◇               not at process exit.
                //◇   Because:    No competing pass can then take the course between close and custody clear,
                //◇               and the gate witnessing the release needs that exclusion actually gone.
                answer = Relinquished(request.Binding, control, answer, tenure, cut, cancellation);
                return Submitted(request.Binding, tenure.Step, answer, cancellation);
            }
            finally
            {
                _custody.ReleasePass(request.Binding, tenure.Held);
            }
        }

        //◆ Invariant:    Reuse this course's accepted open. Never open the same course twice.
        private ReconcileAnswer Pass(ExecutionBinding binding, IRecordControl control, IRecordWork work,
            MonotonicCut cut, CancellationToken cancellation, PassTenure tenure)
        {
            RecordOpenAnswer opened;
            if (!_custody.TryReadAcceptedOpen(binding, control, out opened))
            {
                opened = control.Open(binding, RecordOpenPurpose.Recovery, cut, cancellation);
                if (opened == null)
                    return Answer(ReconcileStatus.Unavailable, true, "the record course gave no open answer");
                if (opened.Status != RecordOpenStatus.Opened)
                    return Answer(Reported(opened.Status), true,
                        "this execution's record course did not open; its own standing is this answer's status");
                _custody.AcceptOpen(binding, control, opened);
                Rehosted(binding, opened);
            }
            //◆ Precondition: Use only the activation supplied by this course's accepted open. An open without one
            //◆               authorizes no fold.
            if (opened.Activation == null || opened.Activation.Binding == null || opened.Commands == null)
                return Answer(ReconcileStatus.Unavailable, true,
                    "this execution's record course established no accepted activation and commands prefix");
            bool closeOwed;
            bool attemptHeld;
            _custody.Reproducible(binding, control, out closeOwed, out attemptHeld);
            if (closeOwed) return Relinquishing(binding, control, attemptHeld, tenure, cut, cancellation);
            return Classified(binding, control, work, opened, cut, cancellation, tenure);
        }

        private bool Rehosted(ExecutionBinding binding, RecordOpenAnswer opened)
        {
            _custody.TryReadReleased(binding, out ParticipantIdentity released, out _);
            if (released == null || Matched(released, opened.Activation?.Host)) return true;
            _custody.ForgetReleased(binding, false);
            return false;
        }

        //◆ Duty:
        //◆   Actor:      Recovery.
        //◆   Do:         Discover the exact source pair afresh. Fold an unfinalized source's Evidence before its
        //◆               Commands, and a finalized source's Commands first.
        private ReconcileAnswer Classified(ExecutionBinding binding, IRecordControl control, IRecordWork work,
            RecordOpenAnswer opened, MonotonicCut cut, CancellationToken cancellation, PassTenure tenure)
        {
            if (work == null)
                return Answer(ReconcileStatus.Unavailable, true,
                    "this execution's record course offered no recovered work surface");
            SourceRead sources = _read.ReadSources(_root, binding, cut, cancellation);
            if (sources == null)
                return Answer(ReconcileStatus.Unavailable, true,
                    "this execution's record gave no source read answer");
            if (sources.Status != RecordReadStatus.Read)
            {
                //◆ Duty:
                //◆   When:       Exact Commands stand beside a torn Evidence tail and the probe has closed.
                //◆   Actor:      Recovery.
                //◆   Do:         Ask the reserved course once to acquire existing Evidence. Reread on a later pass.
                if (sources.Status == RecordReadStatus.Incomplete && sources.Fault == RecordFault.IncompleteTail
                    && sources.Commands != null && sources.Commands.Stream == RecordStream.Commands
                    && ThisExecution(sources.Commands, binding, opened) && sources.Evidence == null
                    && sources.Close != null && sources.Close.Status == ReaderCloseStatus.Retired)
                {
                    RecordOpenStatus acquired = work.EstablishExistingEvidence(cut, cancellation, out _);
                    if (acquired == RecordOpenStatus.Opened)
                        return Owing("existing Evidence stands under this recovery writer; reread on a later pass");
                    return Answer(Reported(acquired), true,
                        "this execution's existing Evidence did not open; its own standing is this answer's status");
                }
                return Answer(ReportedRead(sources.Status), true,
                    "this execution's accepted source pair was not read; its own standing is this answer's"
                        + " status");
            }
            if (!ThisExecution(sources.Commands, binding, opened) || !ThisExecution(sources.Evidence, binding,
                    opened))
                return Answer(ReconcileStatus.Refused, true,
                    "the discovered source pair is not bound to this exact execution and activation");
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Leave a finalized source's Evidence unfolded until its Commands fold is read.
            //◇   Because:    Only that fold shows whether its configured publication already stands, and then the
            //◇               sealed Evidence has nothing left to decide.
            if (sources.Finalized != null)
                return RemainingRecovery(binding, control, work, opened, sources, null, cut, cancellation, tenure);
            FoldedEvidence evidence;
            ReconcileAnswer unfolded = Evidenced(binding, control, work, sources, cut, cancellation, out evidence);
            return unfolded ?? RemainingRecovery(binding, control, work, opened, sources, evidence, cut,
                cancellation, tenure);
        }

        //◆ Duty:
        //◆   Actor:      Recovery.
        //◆   Do:         Fold Evidence to accepted end, ask for the cursor close, then submit jobs absent from the
        //◆               durable set.
        //◆ Precondition: To form jobs require CaptureClosed with an established window set, every named window
        //◆               observed, and an established shared union.
        //◆ BoundInference:
        //◆   From:       Read with a missing Evidence prefix.
        //◆   Warrants:   Lazy absence supplies no facts or capture standing. It establishes no healthy empty capture.
        //◆ Scope:
        //◆   Covers:     A one-row-page forward fold bounded by the accepted prefix's row count.
        //◆   Excludes:   A whole-prefix page, second cache or invented quota.
        private ReconcileAnswer Evidenced(ExecutionBinding binding, IRecordControl control, IRecordWork work,
            SourceRead sources, MonotonicCut cut, CancellationToken cancellation, out FoldedEvidence evidence)
        {
            evidence = null;
            if (sources.Evidence == null)
            {
                evidence = Unestablished();
                return null;
            }
            long rows = sources.Evidence.LastSequence + 1;
            if (rows < 1 || rows > int.MaxValue)
                return Answer(ReconcileStatus.Unavailable, true,
                    "this execution's accepted evidence prefix declares more rows than one fold can hold");
            int capacity = (int)rows;
            var windows = new WindowFact[capacity];
            var durable = new VideoJob[capacity];
            var progress = new JobProgress[capacity];
            var artifacts = new QualifiedArtifact[capacity];
            var stills = new StillFact[capacity];
            var gaps = new GapFact[capacity];
            var absences = new InputAbsence[capacity];
            var diagnosed = new UnassignedDiagnosticCoverage[capacity];
            var identities = new string[capacity];
            int diagnosedHeld = 0;
            int held = 0;
            int durableHeld = 0;
            int progressHeld = 0;
            int artifactsHeld = 0;
            int stillsHeld = 0;
            int gapsHeld = 0;
            int absencesHeld = 0;
            long samples = 0;
            CaptureClosure closed = null;
            IEvidenceFactReader cursor;
            RecordReadStatus opening = _read.OpenEvidence(_root, sources.Evidence, out cursor, out _, out _, cut, cancellation);
            if (cursor == null)
                return Answer(ReportedRead(opening), true,
                    "this execution's accepted evidence prefix handed back no cursor");
            if (!_custody.TryHoldCursor(binding, control, cursor))
            {
                ReaderCloseAnswer orphan = cursor.Close(cut, cancellation);
                _custody.ReleaseCursor(binding, control, cursor, orphan);
                return Answer(ReconcileStatus.Unavailable, true,
                    "this execution's course did not take the cursor it opened");
            }
            RecordReadStatus walked = RecordReadStatus.Unavailable;
            try
            {
                while (true)
                {
                    EvidencePage page = cursor.ReadNext(1, sources.Evidence.End, cut, cancellation);
                    if (page == null) break;
                    //◆ Invariant:    An unestablished row set ends the fold with the page's own standing instead of
                    //◆               establishing emptiness.
                    if (page.Facts.IsDefault)
                    {
                        walked = page.Status == RecordReadStatus.Read ? RecordReadStatus.Unavailable : page.Status;
                        break;
                    }
                    for (int i = 0; i < page.Facts.Length; i++)
                    {
                        RecordedEvidence row = page.Facts[i];
                        if (row == null) continue;
                        if (row.Kind == EvidenceFactKind.Window && row.Window != null && held < capacity)
                        {
                            windows[held] = row.Window;
                            held++;
                        }
                        else if (row.Kind == EvidenceFactKind.CaptureClosed && row.CaptureClosed != null)
                        {
                            closed = row.CaptureClosed;
                        }
                        else if (row.Kind == EvidenceFactKind.Job && row.Job != null && durableHeld < capacity)
                        {
                            durable[durableHeld] = row.Job;
                            durableHeld++;
                        }
                        //◆ Invariant:    Each exact job's latest accepted progress replaces its earlier standing.
                        else if (row.Kind == EvidenceFactKind.JobProgress && row.JobProgress != null)
                        {
                            int at = IndexOfJob(progress, progressHeld, row.JobProgress.JobId);
                            if (at >= 0) progress[at] = row.JobProgress;
                            else if (progressHeld < capacity)
                            {
                                progress[progressHeld] = row.JobProgress;
                                progressHeld++;
                            }
                        }
                        else if (row.Kind == EvidenceFactKind.QualifiedArtifact && row.Artifact != null
                            && artifactsHeld < capacity)
                        {
                            artifacts[artifactsHeld] = row.Artifact;
                            artifactsHeld++;
                        }
                        else if (row.Kind == EvidenceFactKind.Still && row.Still != null && stillsHeld < capacity)
                        {
                            stills[stillsHeld] = row.Still;
                            stillsHeld++;
                        }
                        else if (row.Kind == EvidenceFactKind.Gap && row.Gap != null && gapsHeld < capacity)
                        {
                            gaps[gapsHeld] = row.Gap;
                            gapsHeld++;
                        }
                        else if (row.Kind == EvidenceFactKind.InputAbsence && row.InputAbsence != null
                            && absencesHeld < capacity)
                        {
                            absences[absencesHeld] = row.InputAbsence;
                            absencesHeld++;
                        }
                        //◇ JustifyNonobviousChoice:
                        //◇   Choice:     Count resource samples without retaining each row.
                        //◇   Because:    The assessor needs the accepted count, not a second materialization of the
                        //◇               series.
                        else if (row.Kind == EvidenceFactKind.ResourceSample && row.ResourceSample != null)
                        {
                            samples++;
                        }
                        //◆ Invariant:    Keep the latest coverage per diagnostic identity with its original session,
                        //◆               observation, standing, counts, exactness, callback gauge and Evidence
                        //◆               sequence. Never add revisions or invent a missing count.
                        else if (row.Kind == EvidenceFactKind.SessionDiagnostics && row.SessionDiagnostics != null
                            && !string.IsNullOrEmpty(row.SessionDiagnostics.Identity))
                        {
                            UnassignedDiagnostics seen = row.SessionDiagnostics;
                            var coverage = new UnassignedDiagnosticCoverage(seen.Session, seen.Observed,
                                seen.Collection,
                                seen.Diagnostics.IsDefault ? (long?)null : seen.Diagnostics.Length,
                                seen.Dropped, seen.DroppedBytes, seen.CountsExact, seen.CallbacksActing,
                                row.Sequence);
                            int at = IndexOfText(identities, diagnosedHeld, seen.Identity);
                            if (at >= 0)
                            {
                                diagnosed[at] = coverage;
                            }
                            else if (diagnosedHeld < capacity)
                            {
                                identities[diagnosedHeld] = seen.Identity;
                                diagnosed[diagnosedHeld] = coverage;
                                diagnosedHeld++;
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
                _custody.ReleaseCursor(binding, control, cursor, observed);
            }
            if (walked != RecordReadStatus.End)
                return Answer(ReportedRead(walked), true,
                    "this execution's evidence fold did not reach its accepted end");
            FoldedEvidence folded = new FoldedEvidence(Exact(windows, held), Exact(durable, durableHeld),
                Exact(progress, progressHeld), Exact(artifacts, artifactsHeld), Exact(stills, stillsHeld),
                Exact(gaps, gapsHeld), Exact(absences, absencesHeld), Exact(diagnosed, diagnosedHeld), samples,
                closed != null, default(ImmutableArray<VideoJob>), false);
            evidence = folded;
            if (closed == null || closed.WindowIds.IsDefault) return null;
            var selected = new WindowFact[held];
            int chose = 0;
            for (int i = 0; i < held; i++)
            {
                if (!Names(closed.WindowIds, windows[i].WindowId)) continue;
                selected[chose] = windows[i];
                chose++;
            }
            //◆ Invariant:    If the fold missed a window named by CaptureClosed, the job set remains unestablished
            //◆               rather than empty.
            if (chose != closed.WindowIds.Length) return null;
            var exact = new WindowFact[chose];
            for (int i = 0; i < chose; i++) exact[i] = selected[i];
            ImmutableArray<VideoJob> jobs = _union.Merge(ImmutableArray.Create(exact));
            if (jobs.IsDefault) return null;
            bool grew = false;
            for (int i = 0; i < jobs.Length; i++)
            {
                if (jobs[i] == null || AlreadyDurable(durable, durableHeld, jobs[i].JobId)) continue;
                CutEnd ending = End(cut, cancellation);
                if (ending != CutEnd.None)
                    return Answer(ending == CutEnd.Expired ? ReconcileStatus.Expired : ReconcileStatus.Cancelled,
                        true, "this execution's derived jobs were only partly appended: the cut ended first");
                FactWriteAnswer appended = work.DefineRecoveredJob(jobs[i], cut, cancellation);
                if (appended == null)
                    return Answer(ReconcileStatus.Unavailable, true,
                        "this execution's record gave no answer for a derived job");
                if (appended.Status != FactWriteStatus.Committed && appended.Status != FactWriteStatus.Existing)
                    return Answer(ReportedWrite(appended.Status), true,
                        "this execution's derived job was not accepted by its own record");
                if (appended.Status == FactWriteStatus.Committed) grew = true;
            }
            evidence = folded.Deriving(jobs, grew);
            return null;
        }

        private static FoldedEvidence Unestablished()
        {
            return new FoldedEvidence(default(ImmutableArray<WindowFact>), default(ImmutableArray<VideoJob>),
                default(ImmutableArray<JobProgress>), default(ImmutableArray<QualifiedArtifact>),
                default(ImmutableArray<StillFact>), default(ImmutableArray<GapFact>),
                default(ImmutableArray<InputAbsence>), default(ImmutableArray<UnassignedDiagnosticCoverage>),
                (long?)null, (bool?)null, default(ImmutableArray<VideoJob>), false);
        }

        private static int IndexOfJob(JobProgress[] rows, int count, string jobId)
        {
            for (int i = 0; i < count; i++)
                if (rows[i] != null && string.Equals(rows[i].JobId, jobId, StringComparison.Ordinal)) return i;
            return -1;
        }

        private static int IndexOfText(string[] seen, int count, string text)
        {
            for (int i = 0; i < count; i++)
                if (string.Equals(seen[i], text, StringComparison.Ordinal)) return i;
            return -1;
        }

        //◆ Duty:
        //◆   Actor:      Recovery.
        //◆   Do:         Fold accepted Commands once. Preserve any latched terminal. Otherwise supply exact recorded
        //◆               cause, command and session facts to the shared outcome policy.
        //◆ Invariant:    A named cause selects that exact command's latest revision and own session end. Without a
        //◆               named command use the admitted frontier and its matching succeeded session end.
        //◆ Precondition: Evidence is null only for a finalized source, whose Evidence this pass folds after Commands
        //◆               unless PublicationSettled holds.
        //◆ Scope:
        //◆   Covers:     Record-only outcome recovery.
        //◆   Excludes:   Browser replay, reissued effects or claims that media, completeness, finalization and
        //◆               publication settled beyond their own accepted facts.
        private ReconcileAnswer RemainingRecovery(ExecutionBinding binding, IRecordControl control,
            IRecordWork work, RecordOpenAnswer opened, SourceRead sources,
            FoldedEvidence evidence, MonotonicCut cut, CancellationToken cancellation, PassTenure tenure)
        {
            if (sources == null || sources.Commands == null)
                return Answer(ReconcileStatus.Unavailable, true,
                    "this execution's accepted commands prefix was not discovered");
            long rows = sources.Commands.LastSequence + 1;
            if (rows < 1 || rows > int.MaxValue)
                return Answer(ReconcileStatus.Unavailable, true,
                    "this execution's accepted commands prefix declares more rows than one fold can hold");
            int capacity = (int)rows;
            var references = new CommandReference[capacity];
            var latest = new OutcomeCommand[capacity];
            var admitted = new bool[capacity];
            var coverage = new CommandCoverage[capacity];
            var lifecycles = new LifecycleFact[capacity];
            int distinct = 0;
            int lifecyclesHeld = 0;
            CommandOutcomeSummary summary = new CommandOutcomeSummary(0, false, 0);
            TerminalSnapshot acceptedTerminal = null;
            PublicationFact localPublication = null;
            PublicationFact configuredPublication = null;
            RecordingClosure recordingClosed = null;
            HandoffFact handoff = null;
            ICommandFactReader cursor;
            RecordReadStatus opening = _read.OpenCommands(_root, sources.Commands, out cursor, cut, cancellation);
            if (cursor == null)
                return Answer(ReportedRead(opening), true,
                    "this execution's accepted commands prefix handed back no cursor");
            if (!_custody.TryHoldCommandCursor(binding, control, cursor))
            {
                ReaderCloseAnswer orphan = cursor.Close(cut, cancellation);
                _custody.ReleaseCommandCursor(binding, control, cursor, orphan);
                return Answer(ReconcileStatus.Unavailable, true,
                    "this execution's course did not take the commands cursor it opened");
            }
            RecordReadStatus walked = RecordReadStatus.Unavailable;
            try
            {
                while (true)
                {
                    CommandPage page = cursor.ReadNext(1, sources.Commands.End, cut, cancellation);
                    if (page == null) break;
                    if (page.Facts.IsDefault)
                    {
                        walked = page.Status == RecordReadStatus.Read ? RecordReadStatus.Unavailable : page.Status;
                        break;
                    }
                    for (int i = 0; i < page.Facts.Length; i++)
                    {
                        RecordedCommand row = page.Facts[i];
                        if (row == null) continue;
                        //◆ Invariant:    The first accepted terminal is preserved.
                        if (row.Terminal != null && acceptedTerminal == null) acceptedTerminal = row.Terminal;
                        //◆ Invariant:    Fold publication separately by scope for exact retries. Finalization and its
                        //◆               stable boundary come from the source read.
                        if (row.Publication != null && row.Publication.Scope == PublicationScope.Local)
                            localPublication = row.Publication;
                        if (row.Publication != null && row.Publication.Scope == PublicationScope.Configured)
                            configuredPublication = row.Publication;
                        //◆ Invariant:    Preserve the first accepted logical closure, including one whose earlier
                        //◆               recovery reply was lost.
                        if (row.RecordingClosed != null && recordingClosed == null)
                            recordingClosed = row.RecordingClosed;
                        if (row.Handoff != null && handoff == null) handoff = row.Handoff;
                        if (row.Lifecycle != null && lifecyclesHeld < capacity)
                        {
                            lifecycles[lifecyclesHeld] = row.Lifecycle;
                            lifecyclesHeld++;
                        }
                        if (row.Command == null || row.Command.Admission == null
                            || row.Command.Admission.Reference == null)
                            continue;
                        OutcomeCommand projected = _outcomes.ProjectAccepted(row.Command);
                        if (projected == null) continue;
                        CommandReference reference = row.Command.Admission.Reference;
                        int at = IndexOfCommand(references, distinct, reference);
                        if (at < 0)
                        {
                            if (distinct >= capacity) continue;
                            at = distinct;
                            references[at] = reference;
                            distinct++;
                        }
                        summary = _outcomes.ObserveAccepted(summary, latest[at], projected);
                        latest[at] = projected;
                        admitted[at] = true;
                        //◆ Invariant:    Retain one coverage per exact command; its latest accepted revision replaces
                        //◆               the earlier one.
                        coverage[at] = Coverage(row.Command);
                    }
                    walked = page.Status;
                    if (page.Status != RecordReadStatus.Read) break;
                }
            }
            finally
            {
                ReaderCloseAnswer observed = cursor.Close(cut, cancellation);
                _custody.ReleaseCommandCursor(binding, control, cursor, observed);
            }
            if (walked != RecordReadStatus.End)
                return Answer(ReportedRead(walked), true,
                    "this execution's commands fold did not reach its accepted end");
            FoldedCommands folded = new FoldedCommands(Exact(coverage, distinct), Exact(lifecycles, lifecyclesHeld),
                acceptedTerminal, localPublication, configuredPublication, recordingClosed, handoff);
            //◆ Invariant:    One pass clock observation stamps all its newly authored facts.
            ObservationTime stamp = Stamp();
            if (evidence == null)
            {
                if (PublicationSettled(opened.Activation, sources, folded))
                    return Resettled(binding, control, work, opened, sources, folded, stamp, cut, cancellation,
                        tenure);
                ReconcileAnswer unfolded = Evidenced(binding, control, work, sources, cut, cancellation,
                    out evidence);
                if (unfolded != null) return unfolded;
            }
            //◆ Invariant:    Preserve the accepted terminal while allowing remaining arms to advance.
            if (acceptedTerminal != null)
                return Settling(binding, control, work, opened, sources, evidence, folded, stamp, cut,
                    cancellation, tenure);
            OutcomeCommand frontier = FinalAdmitted(references, latest, admitted, distinct);
            //◆ Duty:
            //◆   Actor:      Recovery.
            //◆   Do:         Ask the shared policy about original accepted causes in append order and take the first
            //◆               eligible election. If nothing is elected, disclose a cause whose named command is absent
            //◆               from the complete prefix.
            //◆ Scope:
            //◆   Covers:     Supplying recorded causes and their exact command facts.
            //◆   Excludes:   Duplicating the outcome policy or letting a context-only event hide a later eligible
            //◆               cause.
            LifecycleFact elected = null;
            TerminalProposal proposed = null;
            string unestablished = null;
            for (int i = 0; i < lifecyclesHeld && proposed == null; i++)
            {
                LifecycleFact candidate = lifecycles[i];
                if (candidate == null) continue;
                OutcomeCommand prior;
                if (candidate.Command != null)
                {
                    prior = LatestOf(references, latest, distinct, candidate.Command);
                    if (prior == null)
                    {
                        unestablished = "this execution's recorded cause names a command its own accepted"
                            + " prefix does not hold";
                        continue;
                    }
                }
                else
                {
                    prior = frontier;
                }
                ExecutionDecision asked = _outcomes.Propose(
                    Stated(summary, prior, frontier, latest, distinct, opened), null, candidate);
                if (asked == null)
                    return Answer(ReconcileStatus.Unavailable, true,
                        "this execution's outcome policy proposed nothing for its accepted facts");
                if (asked.Terminal == null) continue;
                elected = candidate;
                proposed = asked.Terminal;
            }
            //◆ Duty:
            //◆   Actor:      Recovery.
            //◆   Do:         Present the accepted frontier to the shared outcome authority even when no cause was
            //◆               recorded.
            if (lifecyclesHeld == 0)
            {
                ExecutionDecision asked = _outcomes.Propose(
                    Stated(summary, frontier, frontier, latest, distinct, opened), null, null);
                if (asked == null)
                    return Answer(ReconcileStatus.Unavailable, true,
                        "this execution's outcome policy proposed nothing for its accepted facts");
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Disclose an election without an accepted cause without appending takeover.
                //◇   Because:    The takeover key and basis require an original recorded cause. Appending would invent
                //◇               it.
                if (asked.Terminal != null)
                    return Answer(ReconcileStatus.Unavailable, true,
                        "this execution's outcome policy elected a terminal from no recorded cause of its own");
            }
            //◆ Duty:
            //◆   Actor:      The later writer.
            //◆   Do:         Append one new ownership-end fact carrying the elected terminal and exact original cause
            //◆               reference. Preserve the original cause payload and time.
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Use the accepted terminal as the idempotence fence.
            //◇   Because:    Record latches it with the takeover, so a landed uncertain reply converges without
            //◇               re-election or re-stamping.
            LifecycleFact takeover = null;
            if (proposed == null && unestablished == null && recordingClosed == null)
            {
                LifecycleFact loss = LifecycleOf(folded, Identity("host-observed", binding));
                if (ExactHostLoss(opened.Activation.Host, loss))
                {
                    takeover = Takeover(binding, loss, stamp);
                    ExecutionDecision decision = _outcomes.Propose(
                        Stated(summary, frontier, frontier, latest, distinct, opened), null, takeover);
                    if (decision == null || decision.Terminal == null)
                        return Answer(ReconcileStatus.Unavailable, true,
                            "the outcome policy established no terminal for this execution's verified host loss");
                    proposed = decision.Terminal;
                }
            }
            if (proposed != null)
            {
                CutEnd ending = End(cut, cancellation);
                if (ending != CutEnd.None)
                    return Answer(ending == CutEnd.Expired ? ReconcileStatus.Expired : ReconcileStatus.Cancelled,
                        true, "this execution's proposed outcome was not appended: the cut ended first");
                FactWriteAnswer appended = work.RecordRecoveredLifecycle(takeover ?? Takeover(binding, elected, stamp),
                    proposed, cut, cancellation);
                if (appended == null)
                    return Answer(ReconcileStatus.Unavailable, true,
                        "this execution's record gave no answer for its recovered lifecycle");
                if (appended.Status != FactWriteStatus.Committed && appended.Status != FactWriteStatus.Existing)
                    return Answer(ReportedWrite(appended.Status), true,
                        "this execution's recovered lifecycle was not accepted by its own record: "
                            + appended.Status + "/" + appended.Fault);
                return Pending(ReconcilePending.FinalizationOwed,
                    "the recovered terminal was accepted; finalization uses the next commands fold");
            }
            //◆ BoundInference:
            //◆   From:       A complete fold missing the admission named by the recorded cause.
            //◆   Warrants:   That prerequisite cannot arrive in this exclusive tenure. Recovery appends no command and
            //◆               a live writer would be Busy.
            else if (unestablished != null)
            {
                return Blocked(ReconcilePending.FinalizationOwed, unestablished);
            }
            return Settling(binding, control, work, opened, sources, evidence, folded, stamp, cut, cancellation,
                tenure);
        }

        //◆ Invariant:    Record inert participant evidence after cause and terminal work and before recovery media
        //◆               submission. It cannot alter the original outcome.
        private ReconcileAnswer Settling(ExecutionBinding binding, IRecordControl control, IRecordWork work,
            RecordOpenAnswer opened, SourceRead sources, FoldedEvidence evidence, FoldedCommands folded,
            ObservationTime stamp, MonotonicCut cut, CancellationToken cancellation, PassTenure tenure)
        {
            string disclosed;
            LifecycleFact hostLoss;
            ReconcileAnswer unended = Ended(binding, control, work, opened, sources, folded, stamp, tenure,
                out disclosed, out hostLoss, cut, cancellation);
            if (unended != null) return unended;
            LifecycleFact loss = hostLoss ?? LifecycleOf(folded, Identity("host-observed", binding));
            ReconcileAnswer recovered = CloseLostCapture(binding, work, opened.Activation.Host, evidence, loss,
                tenure, cut, cancellation);
            if (recovered != null) return recovered;
            if (folded.AcceptedTerminal == null && ExactHostLoss(opened.Activation.Host, hostLoss))
                return Pending(ReconcilePending.FinalizationOwed,
                    "the host loss was accepted; outcome election uses the next commands fold");
            return Settle(binding, control, work, opened, sources, evidence, folded, stamp, disclosed, tenure,
                cut, cancellation);
        }

        //◆ Duty:
        //◆   Actor:      Recovery.
        //◆   Do:         Complete an accepted terminal's closure and then its handoff, and record inert participant
        //◆               evidence.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Complete the closure here even on an already finalized record.
        //◇   Because:    That record already holds its closure, so this is a read of the durable fact.
        private ReconcileAnswer Ended(ExecutionBinding binding, IRecordControl control, IRecordWork work,
            RecordOpenAnswer opened, SourceRead sources, FoldedCommands folded, ObservationTime stamp,
            PassTenure tenure, out string disclosed, out LifecycleFact hostLoss, MonotonicCut cut,
            CancellationToken cancellation)
        {
            disclosed = null;
            hostLoss = null;
            if (folded.AcceptedTerminal != null)
            {
                ReconcileAnswer unclosed = Closed(binding, control, work, folded,
                    folded.AcceptedTerminal.Basis, stamp, cut, cancellation);
                if (unclosed != null) return unclosed;
                ReconcileAnswer unhanded = Handed(binding, work, opened, folded, cut, cancellation);
                if (unhanded != null) return unhanded;
            }
            return Participants(binding, work, opened, sources, folded, stamp, out disclosed, out hostLoss, cut,
                cancellation);
        }

        //◆ Duty:
        //◆   Actor:      Recovery.
        //◆   Do:         Complete the ending of an execution whose configured publication already stands, then answer
        //◆               Settled. With that ending complete and a named activation host the pass is concluded. Its
        //◆               course is then released at the pass boundary with the frame sweep owed, unless an owed cursor
        //◆               or a remembered closure keeps it; a held attempt ends with the observed close. A close that
        //◆               is not yet observed keeps it held until a later pass confirms it.
        //◆ Scope:
        //◆   Covers:     The ending and participant disclosure that a finalized record owes until a pass concludes it.
        //◆   Excludes:   The Evidence fold, lost-capture closure, materialization, completeness assessment and
        //◆               publication that Finalize's caller obligation and the accepted publication already
        //◆               settled for this extent, a reliance PublicationSettled states.
        private ReconcileAnswer Resettled(ExecutionBinding binding, IRecordControl control, IRecordWork work,
            RecordOpenAnswer opened, SourceRead sources, FoldedCommands folded, ObservationTime stamp,
            MonotonicCut cut, CancellationToken cancellation, PassTenure tenure)
        {
            string disclosed;
            LifecycleFact hostLoss;
            ReconcileAnswer unended = Ended(binding, control, work, opened, sources, folded, stamp, tenure,
                out disclosed, out hostLoss, cut, cancellation);
            if (unended != null) return unended;
            //◆ Invariant:    An unnamed activation host leaves the pass unconcluded, since no released marker could
            //◆               name it; a give-back of its course then adds no marker.
            tenure.Concluded = Named(opened.Activation.Host);
            //◆ Invariant:    Participant notes change only the reason. Alive or unreadable participants do not reopen
            //◆               finalized or published work.
            return Noted(Answer(ReconcileStatus.Settled, true,
                "this execution's facts are reconciled, finalized and published"), disclosed);
        }

        //◆ BoundInference:
        //◆   From:       The source read's Finalized fact and final Commands boundary, a visible Evidence prefix
        //◆               equal in stream, source, end, sequence and chain digest to the extent that fact sealed, or
        //◆               both absent, and in this pass's complete Commands fold an accepted terminal basis and a
        //◆               configured Verified publication, with a frozen policy and a stage nameable under the
        //◆               configured destination.
        //◆   Warrants:   The Evidence bytes this pass's authenticated source read observed are the extent whose
        //◆               finalizer met IRecordWork.Finalize's caller obligation, and the Record then accepted a
        //◆               configured publication of that extent standing Verified, read as the Published arm reads it.
        //◆   LeavesOpen: A change to Evidence after that read within this pass, which equality cannot detect, and
        //◆               whether the configured copy and its payload files still hold. No pass reverifies them.
        //◆ Precondition: This pass holds the origin's Commands writer exclusion through its accepted Recovery open,
        //◆               and every finalizer met Finalize's caller obligation. A finalization by any other author
        //◆               is not covered.
        private bool PublicationSettled(ActivationSnapshot activation, SourceRead sources, FoldedCommands folded)
        {
            return activation != null && activation.Policy != null && sources.Finalized != null
                && SamePrefix(sources.Evidence, sources.Finalized.Evidence)
                && sources.FinalizedCommands != null && folded.AcceptedTerminal != null
                && folded.AcceptedTerminal.Basis != null && folded.ConfiguredPublication != null
                && folded.ConfiguredPublication.Standing == PublicationStanding.Verified
                && !string.IsNullOrEmpty(_destination) && _files.PublicationStage(activation, _destination) != null;
        }

        private static bool ExactHostLoss(ParticipantIdentity host, LifecycleFact loss)
        {
            return Named(host) && loss != null && loss.Kind == LifecycleFactKind.Participant
                && loss.Boundary == BoundaryKind.RuntimeHost
                && (loss.Observation == BoundaryObservationKind.ProcessExitObserved
                    || loss.Observation == BoundaryObservationKind.ProcessNotPresent)
                && Named(loss.Participant) && SameParticipant(loss.Participant, host);
        }

        //◆ Precondition: Close the complete accepted capture set only after observing exit or absence of its exact
        //◆               producer. Missing cutoff and admission mark remain unknown.
        private static ReconcileAnswer CloseLostCapture(ExecutionBinding binding, IRecordWork work,
            ParticipantIdentity host, FoldedEvidence evidence, LifecycleFact loss, PassTenure tenure,
            MonotonicCut cut, CancellationToken cancellation)
        {
            if (evidence.CaptureClosed != false || !ExactHostLoss(host, loss))
                return null;

            var windows = new string[evidence.Windows.Length];
            var stills = new string[evidence.Stills.Length];
            var gaps = new string[evidence.Gaps.Length];
            for (int i = 0; i < windows.Length; i++) windows[i] = evidence.Windows[i].WindowId;
            for (int i = 0; i < stills.Length; i++) stills[i] = evidence.Stills[i].StillId;
            for (int i = 0; i < gaps.Length; i++) gaps[i] = evidence.Gaps[i].Identity;
            var closure = new CaptureClosure("capture-closed-" + binding.ExecutionId, null, null,
                CaptureClosureReason.LostOwner, ImmutableArray.Create(windows), ImmutableArray.Create(stills),
                ImmutableArray.Create(gaps));
            FactWriteAnswer closed = work.CloseRecoveredCapture(closure, cut, cancellation);
            if (closed == null)
                return Answer(ReconcileStatus.Unavailable, true, "the record gave no recovered capture closure answer");
            if (closed.Status != FactWriteStatus.Committed && closed.Status != FactWriteStatus.Existing)
                return Answer(ReportedWrite(closed.Status), true, "the record did not accept the recovered capture closure");

            return Pending(ReconcilePending.JobsPending, "the recovered capture closed; jobs follow from its next read");
        }

        //◆ Duty:
        //◆   Actor:      Recovery.
        //◆   Do:         Take one bounded reading of the accepted activation's host and folded host or worker
        //◆               identities. Match PID and birth, and record only observed exit or nonpresence.
        //◆ Invariant:    Participant observations are inert. A BoundaryObservation could classify as original source
        //◆               loss and request footage.
        //◆ Invariant:    Use one deterministic observation key per accepted subject. Keep the first durable observation
        //◆               and submit nothing against a finalized source.
        //◆ Invariant:    Logical closure admits inert Participant observations. A finalized source admits none.
        //◆ Scope:
        //◆   Covers:     Participant identities already known by the fold.
        //◆   Excludes:   Image matching, guessed or adopted identity, in-process encoder identity, or another history
        //◆               read.
        private ReconcileAnswer Participants(ExecutionBinding binding, IRecordWork work, RecordOpenAnswer opened,
            SourceRead sources, FoldedCommands folded, ObservationTime stamp, out string disclosed,
            out LifecycleFact hostLoss, MonotonicCut cut, CancellationToken cancellation)
        {
            disclosed = null;
            hostLoss = null;
            //◆ Duty:
            //◆   Actor:      Recovery.
            //◆   Do:         Record this worker's own identity before observing predecessors or submitting recovery
            //◆               media work.
            ProcessRef self = Worker(binding);
            ParticipantIdentity own = Identified(self);
            ReconcileAnswer unrecorded = Produced(binding, work, sources, folded, self, own, stamp,
                out disclosed, cut, cancellation);
            if (unrecorded != null) return unrecorded;
            int rows = folded.Lifecycle.IsDefault ? 0 : folded.Lifecycle.Length;
            //◆ Invariant:    Select each eligible subject once per pass, even if several rows name it. An observation
            //◆               is not a new subject.
            var seen = new ParticipantIdentity[rows + 2];
            var subjects = new ParticipantIdentity[rows + 2];
            var keys = new string[rows + 2];
            var boundaries = new BoundaryKind[rows + 2];
            int known = 0;
            int held = 0;
            if (Named(own))
            {
                seen[known] = own;
                known++;
            }
            if (Named(opened.Activation.Host) && !SameSubject(seen, known, opened.Activation.Host))
            {
                seen[known] = opened.Activation.Host;
                known++;
                if (LifecycleOf(folded, Identity("host-observed", binding)) == null)
                {
                    subjects[held] = opened.Activation.Host;
                    keys[held] = Identity("host-observed", binding);
                    boundaries[held] = BoundaryKind.RuntimeHost;
                    held++;
                }
            }
            for (int i = 0; i < rows; i++)
            {
                LifecycleFact source = folded.Lifecycle[i];
                if (!Bearing(source)) continue;
                if (SameSubject(seen, known, source.Participant)) continue;
                seen[known] = source.Participant;
                known++;
                string key = Identity("participant-observed", binding) + "-" + source.Identity;
                if (LifecycleOf(folded, key) != null) continue;
                subjects[held] = source.Participant;
                keys[held] = key;
                boundaries[held] = source.Boundary;
                held++;
            }
            if (known == 0)
            {
                disclosed = Merged(disclosed, "no process participant of this execution is established in its"
                    + " own accepted prefix, so none was observed and none is named");
                return null;
            }
            if (held == 0) return null;
            if (sources.Finalized != null)
            {
                disclosed = Merged(disclosed, "this execution's own record is already finalized, so no"
                    + " participant observation was appended to it");
                return null;
            }
            CutEnd before = End(cut, cancellation);
            if (before != CutEnd.None)
                return Answer(before == CutEnd.Expired ? ReconcileStatus.Expired : ReconcileStatus.Cancelled, true,
                    "this execution's known process participants were not observed: the cut ended first");
            var asked = new ProcessRef[held];
            for (int i = 0; i < held; i++)
                asked[i] = new ProcessRef(subjects[i].Pid, subjects[i].StartTime,
                    new OwnedScope(binding.ExecutionId, OwnedScopeKind.Execution));
            ObserveProcessesResult observed = _observation.ObserveProcesses(
                new ObserveProcessesRequest(ImmutableArray.Create(asked), cut), cancellation);
            if (observed == null)
            {
                disclosed = Merged(disclosed, "this execution's host observation surface gave no answer for its"
                    + " known process participants");
                return null;
            }
            if (observed.Status == ReadingStatus.Expired || observed.Status == ReadingStatus.Cancelled)
                return Answer(observed.Status == ReadingStatus.Expired
                    ? ReconcileStatus.Expired : ReconcileStatus.Cancelled, true,
                    "this execution's known process participants were not observed: the cut ended first");
            //◆ Precondition: Require one reading per requested identity in request order. A mismatched set establishes
            //◆               no observation for any subject.
            if (observed.Status != ReadingStatus.Found || observed.Standings.IsDefault
                || observed.Standings.Length != held)
            {
                disclosed = Merged(disclosed, "this execution's known process participants were not established:"
                    + " its host observation answered " + observed.Status);
                return null;
            }
            for (int i = 0; i < held; i++)
            {
                ProcessStanding standing = observed.Standings[i];
                if (standing == null || !SameProcess(standing.Process, subjects[i]))
                {
                    disclosed = Merged(disclosed, "a host observation of this execution named another process"
                        + " identity than the known one it was asked for, so nothing was recorded from it");
                    continue;
                }
                BoundaryObservationKind kind = ObservedStanding(standing.State);
                if (kind == BoundaryObservationKind.None)
                {
                    disclosed = Merged(disclosed, "this execution's known process participant was observed "
                        + standing.State + ", which is neither an exit nor a nonpresence, so no observation of"
                        + " it was recorded");
                    continue;
                }
                CutEnd ending = End(cut, cancellation);
                if (ending != CutEnd.None)
                    return Answer(ending == CutEnd.Expired ? ReconcileStatus.Expired : ReconcileStatus.Cancelled,
                        true, "this execution's observed participants were only partly appended: the cut ended"
                            + " first");
                LifecycleFact observation = Participant(keys[i], boundaries[i], kind, subjects[i],
                    Occurrence(standing, kind), standing.Observed ?? stamp);
                ReconcileAnswer rejected = Append(work.RecordRecoveredLifecycle(observation, null, cut, cancellation),
                    "this execution's observed process participant");
                if (rejected != null) return rejected;
                if (keys[i] == Identity("host-observed", binding)) hostLoss = observation;
            }
            return null;
        }

        //◆ Invariant:    One stable identity record per worker and execution, independent of jobs. Reuse the accepted
        //◆               payload and time. Disclose missing self identity without inventing one.
        private ReconcileAnswer Produced(ExecutionBinding binding, IRecordWork work, SourceRead sources,
            FoldedCommands folded, ProcessRef self, ParticipantIdentity own, ObservationTime stamp,
            out string disclosed, MonotonicCut cut, CancellationToken cancellation)
        {
            disclosed = null;
            if (!Named(own))
            {
                disclosed = "this worker's own process identity is not established, so no producer identity of"
                    + " this execution is recorded by it";
                return null;
            }
            string identity = MediaIdentity.WorkerIdentity(binding, self);
            if (identity == null)
            {
                disclosed = "this execution's own worker identity key could not be derived, so none is recorded";
                return null;
            }
            if (LifecycleOf(folded, identity) != null) return null;
            if (sources.Finalized != null)
            {
                disclosed = "this execution's own record is already finalized, so this worker's own identity was"
                    + " not recorded into it";
                return null;
            }
            CutEnd ending = End(cut, cancellation);
            if (ending != CutEnd.None)
                return Answer(ending == CutEnd.Expired ? ReconcileStatus.Expired : ReconcileStatus.Cancelled,
                    true, "this worker's own process identity was not recorded: the cut ended first");
            return Append(work.RecordRecoveredLifecycle(Participant(identity, BoundaryKind.SharedVideoWorker,
                    BoundaryObservationKind.ProcessIdentityObserved, own, null, stamp), null, cut, cancellation),
                "this worker's own observed process identity");
        }

        //◆ Scope:
        //◆   Covers:     An inert Participant fact with exact role, PID, birth, finding time and established
        //◆               occurrence.
        //◆   Excludes:   An exit code, command, effect or closure assertion.
        private static LifecycleFact Participant(string identity, BoundaryKind boundary,
            BoundaryObservationKind kind, ParticipantIdentity subject, ObservationTime source,
            ObservationTime observed)
        {
            string role = SubjectOf(boundary);
            return new LifecycleFact(identity, LifecycleFactKind.Participant, boundary, kind, ObservedEffect.None,
                TerminalDeliveryStanding.None, role,
                new ParticipantIdentity(subject.Pid, subject.StartTime, role), null, observed, source, null,
                OwnClosureScope.None, null, null, 1L);
        }

        private static ParticipantIdentity Identified(ProcessRef self)
        {
            return self == null ? null : new ParticipantIdentity(self.Pid, self.StartTime,
                SubjectOf(BoundaryKind.SharedVideoWorker));
        }

        //◆ Scope:
        //◆   Covers:     Own-identity facts that name eligible process subjects.
        //◆   Excludes:   Prior exit or nonpresence observations, which are answers about a subject.
        private static bool Bearing(LifecycleFact source)
        {
            if (source == null || string.IsNullOrEmpty(source.Identity) || !Named(source.Participant))
                return false;
            if (source.Boundary != BoundaryKind.RuntimeHost
                && source.Boundary != BoundaryKind.SharedVideoWorker) return false;
            return source.Kind != LifecycleFactKind.Participant
                || source.Observation == BoundaryObservationKind.ProcessIdentityObserved;
        }

        //◆ BoundInference:
        //◆   From:       An actual exit occurrence established by the host reader.
        //◆   Warrants:   Preserve its observed UTC interval. ClockCoordinates.Exit supplies no source tick from UTC.
        //◆               Nonpresence and finding time do not establish an occurrence.
        private static ObservationTime Occurrence(ProcessStanding standing, BoundaryObservationKind kind)
        {
            if (kind != BoundaryObservationKind.ProcessExitObserved || standing.SourceTime == null) return null;
            return standing.SourceTime.SourceKnown
                || standing.SourceTime.UtcDisposition == Disposition.Observed ? standing.SourceTime : null;
        }

        //◆ BoundInference:
        //◆   From:       Alive or Unknown.
        //◆   Warrants:   No exit or nonpresence is established, so append no participant finding.
        private static BoundaryObservationKind ObservedStanding(ProcessState state)
        {
            if (state == ProcessState.Exited) return BoundaryObservationKind.ProcessExitObserved;
            if (state == ProcessState.NotPresent) return BoundaryObservationKind.ProcessNotPresent;
            return BoundaryObservationKind.None;
        }

        private static string SubjectOf(BoundaryKind boundary)
        {
            return boundary == BoundaryKind.SharedVideoWorker ? "shared-video-worker" : "runtime-host";
        }

        //◆ Invariant:    Zero PID or epoch birth is unestablished identity, never a participant subject.
        private static bool Named(ParticipantIdentity participant)
        {
            return participant != null && participant.Pid > 0 && participant.StartTime.UtcTicks > 0;
        }

        //◆ Invariant:    Process identity requires PID and birth, so a recycled PID does not match.
        private static bool SameParticipant(ParticipantIdentity held, ParticipantIdentity asked)
        {
            return held.Pid == asked.Pid && held.StartTime.UtcTicks == asked.StartTime.UtcTicks;
        }

        private static bool Matched(ParticipantIdentity released, ParticipantIdentity asked)
        {
            return released != null && Named(asked) && SameParticipant(released, asked);
        }

        private static bool SameProcess(ProcessRef observed, ParticipantIdentity asked)
        {
            return observed != null && observed.Pid == asked.Pid
                && observed.StartTime.UtcTicks == asked.StartTime.UtcTicks;
        }

        private static bool SameSubject(ParticipantIdentity[] subjects, int count, ParticipantIdentity asked)
        {
            for (int i = 0; i < count; i++)
                if (subjects[i] != null && SameParticipant(subjects[i], asked)) return true;
            return false;
        }

        //◆ Invariant:    The accepted observation key preserves the first durable finding without a newer observation.
        private static LifecycleFact LifecycleOf(FoldedCommands folded, string identity)
        {
            int rows = folded.Lifecycle.IsDefault ? 0 : folded.Lifecycle.Length;
            for (int i = 0; i < rows; i++)
            {
                if (folded.Lifecycle[i] == null) continue;
                if (string.Equals(folded.Lifecycle[i].Identity, identity, StringComparison.Ordinal))
                    return folded.Lifecycle[i];
            }
            return null;
        }

        //◆ Invariant:    Participant notes change only reason text. Preserve status, owed set and custody.
        private static ReconcileAnswer Noted(ReconcileAnswer answer, string disclosed)
        {
            if (answer == null || disclosed == null) return answer;
            return new ReconcileAnswer(answer.Status, answer.Pending, answer.NativeCustodyOwed,
                answer.Reason + "; participant notes: " + disclosed);
        }

        private static string Merged(string owed, string disclosed)
        {
            if (owed == null) return disclosed;
            return disclosed == null ? owed : owed + "; " + disclosed;
        }

        //◆ Invariant:    Both outcome consults use the exact command, matching session end, admitted frontier and
        //◆               frozen soft-failure bound.
        private OutcomeFacts Stated(CommandOutcomeSummary summary, OutcomeCommand prior, OutcomeCommand frontier,
            OutcomeCommand[] latest, int distinct, RecordOpenAnswer opened)
        {
            return new OutcomeFacts(summary, prior,
                prior != null ? SucceededSessionEnd(latest, distinct, prior.Session) : null, null,
                frontier != null ? frontier.Command.Sequence : 0L,
                opened.Activation != null && opened.Activation.Settings != null
                    ? opened.Activation.Settings.SoftFailureMaximum : 0);
        }

        //◆ BoundInference:
        //◆   From:       Acquired Commands exclusion and an eligible original cause.
        //◆   Warrants:   Author one ownership-end fact on a stable cause-bound key, using the original known command
        //◆               and this pass's observation.
        //◆ Scope:
        //◆   Covers:     The later writer's takeover event.
        //◆   Excludes:   A duplicate original event, process identity or death, fabricated exit time, native effect or
        //◆               footage trigger.
        private static LifecycleFact Takeover(ExecutionBinding binding, LifecycleFact cause,
            ObservationTime observed)
        {
            return new LifecycleFact(Identity("ownership-ended", binding) + "-" + cause.Identity,
                LifecycleFactKind.LiveOwnershipEnded, BoundaryKind.None, BoundaryObservationKind.None,
                ObservedEffect.None, TerminalDeliveryStanding.None, null, null, cause.Command, observed, null,
                null, OwnClosureScope.None, null, null, 1L);
        }

        //◆ Invariant:    Take coverage observation from the accepted result or its retained uncertainty. Otherwise keep
        //◆               it unestablished and diagnostics uncollected.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Do not use admission start as coverage observation.
        //◇   Because:    Admission establishes no command observation. ReviewRetrieval.CoverageOf returns null for the
        //◇               same shared assessor input.
        private static CommandCoverage Coverage(CommandFact fact)
        {
            CommandObservations observations = fact.Result != null ? fact.Result.Observations : fact.Observations;
            return new CommandCoverage(fact.Admission.Reference, fact.Admission.Meaning.Intent,
                fact.Admission.Meaning.WaitIntent, fact.Admission.Classification, fact.Stage, fact.Uncertainty,
                fact.Result != null ? fact.Result.Kind : (ObjectiveResultKind?)null, fact.Continuation,
                fact.SoftFailureCount,
                observations != null ? observations.DiagnosticsCollection : DiagnosticsCollection.NotCollected,
                observations == null ? null : observations.Observed);
        }

        //◆ Invariant:    Recover or encode media, reclaim eligible completed inputs, assess completeness, finalize the
        //◆               exact stable pair, then publish. Each arm uses this pass's one Commands and one Evidence fold.
        //◆ Invariant:    A pass that appends Evidence returns Pending before finalization. Only a later pass reading
        //◆               that newer accepted prefix can seal it.
        //◆ Invariant:    Configured publication and verified local publication are separate facts. A configured failure
        //◆               changes neither local standing nor foreign content.
        //◆ BoundInference:
        //◆   From:       Participant disclosure in the answer's reason.
        //◆   Warrants:   The pass could not establish the observation. This note elects no outcome, creates no owed arm
        //◆               and gives no retry instruction.
        private ReconcileAnswer Settle(ExecutionBinding binding, IRecordControl control, IRecordWork work,
            RecordOpenAnswer opened, SourceRead sources, FoldedEvidence evidence, FoldedCommands folded,
            ObservationTime stamp, string disclosed, PassTenure tenure, MonotonicCut cut,
            CancellationToken cancellation)
        {
            ActivationSnapshot activation = opened.Activation;
            //◆ Invariant:    An unestablished closed-job set authorizes no media, input removal or new finalization.
            bool jobSetKnown = !evidence.Rebuilt.IsDefault;
            //◆ Invariant:    Unestablished membership of an unfinalized execution, with capture closed or any job known,
            //◆               is answered as this named Pending obligation before any media, input removal or new
            //◆               finalization is decided. A later pass derives the membership again from its own fold.
            if (!jobSetKnown && sources.Finalized == null
                && (evidence.CaptureClosed == true || (!evidence.Jobs.IsDefault && evidence.Jobs.Length != 0)))
                return Pending(ReconcilePending.JobsPending,
                    Merged("this execution's closed video job membership is not established", disclosed));

            ImmutableArray<VideoJob> jobs = AllJobs(evidence);
            bool grew = evidence.Appended;
            string owed = null;
            //◆ Duty:
            //◆   Actor:      Recovery.
            //◆   Do:         Verify the exact existing output if already named. Otherwise encode and publish without
            //◆               replacement. Preserve an accepted Completed or Irrecoverable standing verbatim.
            for (int i = 0; i < jobs.Length; i++)
            {
                VideoJob job = jobs[i];
                if (job == null) continue;
                JobProgress standing = ProgressOf(evidence, job.JobId);
                if (standing != null && (standing.Standing == JobStanding.Completed
                    || standing.Standing == JobStanding.Irrecoverable))
                {
                    QualifiedArtifact pendingArtifact;
                    JobProgress pendingCompletion;
                    if (_custody.TryReadPending(binding, job.JobId, out pendingArtifact, out pendingCompletion)
                        && standing.Standing == pendingCompletion.Standing
                        && string.Equals(standing.AttemptId, pendingCompletion.AttemptId, StringComparison.Ordinal))
                    {
                        //◆ Invariant:    Record owns exact payload comparison of a retried terminal key.
                        FactWriteAnswer confirmed = work.RecordProgress(pendingCompletion, cut, cancellation);
                        if (confirmed == null || confirmed.Status != FactWriteStatus.Existing)
                            return Append(confirmed, "this execution's held job completion")
                                ?? Pending(ReconcilePending.JobsPending, "the held job completion was not read back");
                        _custody.ReleaseAttempt(binding, control, job.JobId);
                    }
                    continue;
                }
                QualifiedArtifact heldArtifact;
                JobProgress heldProgress;
                //◆ Invariant:    A retained terminal payload is written again before any media step for its job, so
                //◆               a lost acknowledgement asks for no second encode and no verification.
                if (_custody.TryReadPending(binding, job.JobId, out heldArtifact, out heldProgress))
                {
                    ReconcileAnswer rejected = heldProgress.Standing == JobStanding.Irrecoverable
                        ? SettleIrrecoverable(binding, control, work, heldProgress, cut, cancellation)
                        : Append(work.RecordArtifact(heldArtifact, cut, cancellation),
                                "this execution's retained artifact")
                            ?? Append(work.RecordProgress(heldProgress, cut, cancellation),
                                "this execution's retained job completion");
                    if (rejected != null) return rejected;
                    _custody.ReleaseAttempt(binding, control, job.JobId);
                    grew = true;
                    continue;
                }
                bool appended;
                string arm;
                ReconcileAnswer stopped;
                //◆ Invariant:    Outputless Pending reports a hold and does not hide an accepted artifact.
                //◆               Other progress without a usable output keeps its own encode arm.
                if (standing != null && standing.Output != null
                    && !string.IsNullOrEmpty(standing.Output.RelativePath)
                    && !string.IsNullOrEmpty(standing.AttemptId))
                    stopped = Resumed(binding, control, tenure, work, activation, evidence, job, standing.Output,
                        standing.AttemptId, standing.Worker, standing.Encoder, standing.Reason, stamp,
                        out appended, out arm, cut, cancellation);
                else if (standing == null || (standing.Standing == JobStanding.Pending && standing.Output == null))
                    stopped = Materialized(binding, control, tenure, work, activation, evidence, job, stamp,
                        out appended, out arm, cut, cancellation);
                else
                    stopped = Encoded(binding, control, tenure, work, activation, evidence, job, stamp, out appended,
                        out arm, cut, cancellation);
                if (stopped != null) return stopped;
                if (appended) grew = true;
                if (arm != null && owed == null) owed = arm;
            }
            //◆ Scope:
            //◆   Covers:     Qualify retained still candidates under their frozen bounds.
            //◆   Excludes:   Video input decoding, which belongs to the encoder.
            for (int i = 0; !evidence.Stills.IsDefault && i < evidence.Stills.Length; i++)
            {
                bool appended;
                string arm;
                ReconcileAnswer stopped = Qualified(binding, control, tenure, work, activation, evidence, evidence.Stills[i], stamp,
                    out appended, out arm, cut, cancellation);
                if (stopped != null) return stopped;
                if (appended) grew = true;
                if (arm != null && owed == null) owed = arm;
            }
            //◆ Precondition: Require a prior accepted completion with qualified output, no retained still or unfinished
            //◆               job needing the frame, and no accepted input disposition.
            //◆ Duty:
            //◆   Actor:      Recovery.
            //◆   Do:         Before sealing, check that the prior output is not disproved. Remove only eligible inputs.
            //◆               Keep failed removals owed while advancing other inputs.
            //◆ BoundInference:
            //◆   From:       Unestablished prior-output verification.
            //◆   Warrants:   The accepted completion keeps its authority. A change positively established by this pass
            //◆               withdraws it.
            //◆   LeavesOpen: Whether the accepted output still matches.
            string unreclaimed = null;
            string unverified = null;
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Track accepted absences within this pass.
            //◇   Because:    The folded prefix cannot see appends made after the fold.
            Dictionary<string, bool> reclaimedThisPass = null;
            for (int i = 0; jobSetKnown && i < jobs.Length && sources.Finalized == null; i++)
            {
                VideoJob job = jobs[i];
                if (job == null) continue;
                JobProgress completion = ProgressOf(evidence, job.JobId);
                if (completion == null || completion.Standing != JobStanding.Completed) continue;
                ImmutableArray<WindowFact> owned = WindowsOf(evidence, job);
                //◆ Invariant:    A job whose attempt carries a verification is visited even once no input is left to
                //◆               reclaim, so that verification is not dropped with the skip. Whether it is then
                //◆               collected is Disproved's to decide.
                if (!AnyReclaimable(evidence, jobs, owned) && (completion.Output == null
                    || !_custody.CarriesVerification(binding, job.JobId, completion.AttemptId,
                        completion.Output.RelativePath))) continue;
                CutEnd beforeConfirming = End(cut, cancellation);
                if (beforeConfirming != CutEnd.None)
                    return Answer(beforeConfirming == CutEnd.Expired
                        ? ReconcileStatus.Expired : ReconcileStatus.Cancelled, true,
                        "this execution's inputs were not reclaimed: the cut ended first");
                string disproved;
                bool verifying;
                if (Disproved(binding, control, tenure, activation, evidence, job, completion, out disproved,
                        out verifying, cut, cancellation) || verifying)
                {
                    if (owed == null) owed = disproved;
                    if (verifying && unverified == null) unverified = disproved;
                    continue;
                }
                for (int w = 0; w < owned.Length; w++)
                {
                    if (owned[w] == null || owned[w].Frames.IsDefault) continue;
                    for (int f = 0; f < owned[w].Frames.Length; f++)
                    {
                        FrameReference frame = owned[w].Frames[f];
                        if (frame == null || RetainedByStill(evidence, frame)
                            || (reclaimedThisPass != null && frame.Identity != null
                                && reclaimedThisPass.ContainsKey(frame.Identity))
                            || HasRecordedInputDisposition(evidence, frame)
                            || PendingJobNeeds(evidence, jobs, frame))
                            continue;
                        CutEnd beforeRemoval = End(cut, cancellation);
                        if (beforeRemoval != CutEnd.None)
                            return Answer(beforeRemoval == CutEnd.Expired
                                ? ReconcileStatus.Expired : ReconcileStatus.Cancelled, true,
                                "this execution's inputs were only partly reclaimed: the cut ended first");
                        InputAbsence absence = _files.RemoveCompletedInput(activation, frame, completion, cut,
                            cancellation);
                        if (absence == null || absence.Absence != Disposition.Absent)
                        {
                            if (unreclaimed == null)
                                unreclaimed = absence == null || string.IsNullOrEmpty(absence.Reason)
                                    ? "this execution's own file surface established no absence for an input its"
                                        + " completed output stands in for"
                                    : absence.Reason;
                            continue;
                        }
                        ReconcileAnswer recorded = Append(work.RecordAbsence(absence, cut, cancellation),
                            "this execution's established input absence");
                        if (recorded != null) return recorded;
                        if (reclaimedThisPass == null) reclaimedThisPass = new Dictionary<string, bool>();
                        reclaimedThisPass.Add(absence.FrameId, true);
                        grew = true;
                    }
                }
            }
            if (grew)
                return Pending(ReconcilePending.FinalizationOwed,
                    Merged("this pass appended new evidence for this execution, so the stable prefix its"
                        + " finalization binds is the one a later pass reads", disclosed));
            //◆ Invariant:    An unestablished participant identity is a reason disclosure, never an owed arm or retry
            //◆               request.
            string pending = Merged(owed, disclosed);
            if (activation.Policy == null)
                return Pending(ReconcilePending.FinalizationOwed,
                    Merged("this execution's accepted activation froze no evidence policy, so its own"
                        + " completeness cannot be assessed against one", disclosed));
            CompletenessAssessment assessed = _completeness.Assess(Facts(activation, evidence, folded, jobs));
            if (assessed == null || assessed.Established != true)
                return Pending(ReconcilePending.FinalizationOwed,
                    "this execution's evidence completeness is not established, so nothing is"
                    + " finalized on it" + (pending == null ? "" : "; " + pending));
            //◆ Invariant:    Accepted finalization irreversibly seals the Evidence extent against all later Evidence
            //◆               rows. Do not seal unfinished accepted materialization.
            //◆ BoundInference:
            //◆   From:       The assessor's Established.
            //◆   Warrants:   The assessor's own scan and probe facts were established. Accepted materialization needs
            //◆               its own check.
            //◆   LeavesOpen: Whether all accepted materialization finished.
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Check unfinished materialization against the actual fold.
            //◇   Because:    A reason string cannot gate sealing. An already-finalized source is past this gate and its
            //◇               exact publication can still converge.
            string materializing;
            if (sources.Finalized == null && Unfinished(binding, evidence, jobs, out materializing))
                return Pending(ReconcilePending.JobsPending,
                    materializing + (pending == null ? "" : "; " + pending));
            TerminalBasis basis = folded.AcceptedTerminal != null ? folded.AcceptedTerminal.Basis : null;
            if (basis == null)
                return Blocked(ReconcilePending.FinalizationOwed,
                    Merged("no terminal stands for this execution yet, so there is no boundary to"
                        + " finalize on until an eligible cause is established", disclosed));
            //◆ Invariant:    An outstanding verification of a completed output, or an owed input removal, blocks
            //◆               finalization so a later pass can still record its absence.
            if (unverified != null)
                return Pending(ReconcilePending.CleanupOwed, Merged(unverified, disclosed));
            if (unreclaimed != null)
                return Blocked(ReconcilePending.CleanupOwed,
                    Merged("this execution's own completed input was not reclaimed, so its prefix is not"
                        + " sealed over an absence nothing established: " + unreclaimed, disclosed));
            //◆ Invariant:    Publish from the already-finalized Commands boundary returned by the source read, or the
            //◆               new finalization's own post-append answer. Do not reread the just-written stream.
            RecordPrefix finalCommands = sources.FinalizedCommands;
            if (sources.Finalized == null)
            {
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Ask for no closure here.
                //◇   Because:    The ending at the entry to this settlement already made it durable.
                FactWriteAnswer bound = work.Finalize(new FinalizedFact(Identity("finalized", binding), basis,
                    sources.Evidence, assessed.Completeness, ObservedEffect.Unknown, stamp), cut, cancellation);
                ReconcileAnswer refused = Append(bound, "this execution's finalization");
                if (refused != null) return refused;
                finalCommands = bound.Prefix;
            }
            if (finalCommands == null)
                return Pending(ReconcilePending.PublicationOwed,
                    Merged("this execution's record established no final commands boundary for its own"
                        + " finalization, so nothing is published against one", disclosed));
            //◆ Invariant:    Participant notes change only the reason. Alive or unreadable participants do not reopen
            //◆               finalized or published work.
            return Noted(Published(binding, work, activation, sources, folded, evidence, finalCommands, stamp,
                owed, cut, cancellation), disclosed);
        }

        //◆ Duty:
        //◆   Actor:      Recovery.
        //◆   Do:         Stage exactly the qualified payloads named by the accepted Evidence prefix, with each full
        //◆               content binding and relative path. Report copied only if every payload was placed.
        //◆ Scope:
        //◆   Covers:     Exact streaming of accepted artifacts through the file port.
        //◆   Excludes:   Wildcard sweeps, unqualified frames, unnamed files, decoding, reconstructed inputs or
        //◆               rewritten paths.
        private ReconcileAnswer Payloads(ActivationSnapshot activation, FoldedEvidence evidence, StorageRoot stage,
            out bool copied, MonotonicCut cut, CancellationToken cancellation)
        {
            copied = true;
            ImmutableArray<QualifiedArtifact> retained = evidence.Artifacts;
            if (retained.IsDefault)
            {
                //◆ Invariant:    Unread artifact membership cannot establish a verified pair, even if no payload is
                //◆               available to stage.
                copied = false;
                return null;
            }
            for (int i = 0; i < retained.Length; i++)
            {
                QualifiedArtifact artifact = retained[i];
                if (artifact == null)
                {
                    copied = false;
                    continue;
                }
                OutputPublicationAnswer placed = _files.CopyRetainedArtifact(activation, artifact, stage, cut,
                    cancellation);
                if (placed == null)
                {
                    copied = false;
                    continue;
                }
                if (placed.Standing == OutputPublicationStanding.Expired
                    || placed.Standing == OutputPublicationStanding.Cancelled)
                    return Answer(placed.Standing == OutputPublicationStanding.Expired
                        ? ReconcileStatus.Expired : ReconcileStatus.Cancelled, true,
                        "this execution's retained payload was not copied into its own stage: the cut ended"
                            + " first");
                //◆ BoundInference:
                //◆   From:       AlreadyPresent while staging a payload.
                //◆   Warrants:   The occupied name was neither replaced nor verified. It establishes no publication.
                //◆   LeavesOpen: Whether its bytes match the accepted binding.
                //◆ Duty:
                //◆   Actor:      Recovery.
                //◆   Do:         Release this execution's own unverified stage before a retry.
                if (placed.Standing != OutputPublicationStanding.Published) copied = false;
            }
            return null;
        }

        //◆ Duty:
        //◆   Actor:      Recovery.
        //◆   Do:         Read the configured parent under the original cut. Require the original binding, exact
        //◆               Commands and Evidence prefixes, finalization bound to that extent, and every named payload's
        //◆               accepted bytes.
        //◆ Scope:
        //◆   Covers:     Read-only verification of an existing configured publication.
        //◆   Excludes:   Creating, writing, enumerating, removing, repairing or filling in the namespace.
        private bool Namespaced(ExecutionBinding binding, ActivationSnapshot activation, SourceRead sources,
            FoldedEvidence evidence, RecordPrefix finalCommands, out string unmatched, MonotonicCut cut,
            CancellationToken cancellation)
        {
            unmatched = null;
            SourceRead received = _read.ReadSources(new StorageRoot(_destination), binding, cut, cancellation);
            if (received == null || received.Status != RecordReadStatus.Read)
            {
                unmatched = "no readable record pair stands for it there";
                return false;
            }
            if (!SamePrefix(received.Commands, finalCommands) || !SamePrefix(received.Evidence, sources.Evidence))
            {
                unmatched = "the pair standing there is not the exact finalized prefixes this pass bound";
                return false;
            }
            if (received.Finalized == null || !SamePrefix(received.Finalized.Evidence, sources.Evidence))
            {
                unmatched = "the pair standing there carries no finalization of this exact evidence extent";
                return false;
            }
            //◆ BoundInference:
            //◆   From:       An empty established artifact set.
            //◆   Warrants:   The pair has no named payloads to verify.
            //◆ BoundInference:
            //◆   From:       Unread artifact membership.
            //◆   Warrants:   Configured verification stays unestablished. Earlier local verification cannot establish
            //◆               the unread set.
            if (evidence.Artifacts.IsDefault)
            {
                unmatched = "its own retained artifact membership was not read, so what that namespace must"
                    + " carry is unknown";
                return false;
            }
            for (int i = 0; i < evidence.Artifacts.Length; i++)
            {
                QualifiedArtifact artifact = evidence.Artifacts[i];
                if (artifact == null)
                {
                    unmatched = "one retained artifact of its own prefix could not be read";
                    return false;
                }
                Disposition held = _files.VerifyPublishedPayload(activation, artifact, _destination, cut,
                    cancellation);
                if (held == Disposition.Observed) continue;
                unmatched = held == Disposition.Absent
                    ? "the payload its own prefix names at " + artifact.RelativePath
                        + " is not there or is not those bytes"
                    : "the payload its own prefix names at " + artifact.RelativePath
                        + " could not be established";
                return false;
            }
            return true;
        }

        //◆ Duty:
        //◆   Actor:      The exclusive later writer.
        //◆   Do:         Complete the recording's logical closure on the exact accepted terminal basis before
        //◆               finalizing.
        //◆ Scope:
        //◆   Covers:     A recovery-authored recording closure.
        //◆   Excludes:   Physical stream release, a normal live end, a process death or an invented exit instant.
        private ReconcileAnswer Closed(ExecutionBinding binding, IRecordControl control, IRecordWork work,
            FoldedCommands folded, TerminalBasis basis, ObservationTime stamp, MonotonicCut cut,
            CancellationToken cancellation)
        {
            //◆ Invariant:    An accepted closure is reused verbatim from the folded prefix, writer, basis and
            //◆               observation included, which is also the restart path.
            if (folded.RecordingClosed != null)
            {
                //◆ Invariant:    Only the exact row under this writer's own key and observation discharges
                //◆               the remembered one; keeping it would veto this boundary for ever.
                ObservationTime remembered = _custody.TryReadClosure(binding);
                if (remembered != null && SameClosure(folded.RecordingClosed, remembered, binding))
                    _custody.ReleaseClosure(binding, control);
                return null;
            }
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Keep the original closure observation through same-tenure retries.
            //◇   Because:    A newer instant under this one fixed key is a different payload, which the
            //◇               record would conflict on for ever.
            ObservationTime observed = _custody.TryReadClosure(binding) ?? stamp;
            _custody.RememberClosure(binding, control, observed);
            FactWriteAnswer closed = work.CloseRecoveredRecording(
                new RecordingClosure(Identity("recording-closed", binding), basis, observed), cut, cancellation);
            ReconcileAnswer refused = Append(closed, "this execution's recovered recording closure");
            if (refused != null) return refused;
            _custody.ReleaseClosure(binding, control);
            return null;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Author a deterministic identity, and claim no Evidence prefix of this pass's own.
        //◇   Because:    An exact retry then answers Existing under that key, and claiming no prefix is
        //◇               what lets a restarted pass bind it on an already finalized record.
        private ReconcileAnswer Handed(ExecutionBinding binding, IRecordWork work, RecordOpenAnswer opened,
            FoldedCommands folded, MonotonicCut cut, CancellationToken cancellation)
        {
            if (folded.Handoff != null) return null;
            return Append(work.BindRecoveredHandoff(new HandoffFact(
                Identity("handoff", binding), folded.AcceptedTerminal.Basis, ObservedEffect.Unknown,
                TerminalDeliveryStanding.None, null, null, RecordFault.Unestablished, opened.Activation.Host,
                folded.AcceptedTerminal.Observed), cut, cancellation),
                "this execution's recovered handoff");
        }

        //◆ Invariant:    Give back every tenure whose custody is reproducible, on any answer, including a failed
        //◆               open. A reopen re-acquires the Commands exclusion and folds afresh, and custody carries only
        //◆               re-derivable keys, scratch and media answers that a later tenure applies after that fold.
        //◆ Invariant:    A concluded pass never carries a media attempt to a replacement course; its attempt ends
        //◆               with the observed close.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give the course back at every pass boundary rather than hold it across passes.
        //◇   Because:    A successor of the same runner can observe the release only while no pass holds the course
        //◇               (REQ-017). The price is one reopen and a fresh fold on each later pass.
        private ReconcileAnswer Relinquished(ExecutionBinding binding, IRecordControl control,
            ReconcileAnswer answer, PassTenure tenure, MonotonicCut cut, CancellationToken cancellation)
        {
            if (answer == null) return answer;
            bool concluded = tenure.Concluded && answer.Status == ReconcileStatus.Settled;
            bool closeOwed;
            bool attemptHeld;
            if (!_custody.Reproducible(binding, control, out closeOwed, out attemptHeld) || closeOwed) return answer;
            attemptHeld &= !concluded;
            IRecordControl made = null;
            IRecordCommands madeCommands = null;
            IRecordCapture madeCapture;
            IRecordWork madeWork = null;
            //◆ Invariant:    Construction acquires no native resource, so a replacement built before the
            //◆               close and dropped unopened on failure leaves this entry exactly as it was.
            if (attemptHeld)
            {
                _courses.Create(out made, out madeCommands, out madeCapture, out madeWork);
                if (made == null || madeCommands == null || madeWork == null) return answer;
            }
            RecordCloseAnswer observed = null;
            bool relinquished;
            try { observed = control.Close(cut, cancellation); }
            finally
            {
                relinquished = _custody.ConfirmRelinquished(binding, control, observed, made, madeCommands, madeWork,
                    concluded);
            }
            if (!relinquished) return answer;
            if (!attemptHeld) return Released(answer);
            tenure.Held = made;
            return answer;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Ask the close even once the cut has ended.
        //◇   Because:    Closing a handle this component already holds is its owned cleanup.
        private ReconcileAnswer Relinquishing(ExecutionBinding binding, IRecordControl control, bool attemptHeld,
            PassTenure tenure, MonotonicCut cut, CancellationToken cancellation)
        {
            IRecordControl made = null;
            IRecordCommands madeCommands = null;
            IRecordCapture madeCapture;
            IRecordWork madeWork = null;
            if (attemptHeld) _courses.Create(out made, out madeCommands, out madeCapture, out madeWork);
            if (attemptHeld && (made == null || madeCommands == null || madeWork == null))
                return Owing("this execution's own relinquished course still owes a close, and no replacement"
                    + " course was constructed for the media attempt it keeps");
            RecordCloseAnswer observed = control.Close(cut, cancellation);
            if (!_custody.ConfirmRelinquished(binding, control, observed, made, madeCommands, madeWork, false))
                return Owing("this execution's own relinquished course still owes a close that this pass did"
                    + " not observe as both streams closed");
            if (attemptHeld)
            {
                tenure.Held = made;
                return Owing("this execution's own relinquished course owed a close that is now observed; its"
                    + " retained media attempt keeps a fresh course this pass has not opened");
            }
            return new ReconcileAnswer(ReconcileStatus.Pending, ImmutableArray<ReconcilePending>.Empty, false,
                "this execution's own relinquished course's close is now observed, and a new course is still"
                    + " due for whatever it still owes");
        }

        //◆ Duty:
        //◆   Actor:      Recovery, after this pass gave its course back.
        //◆   Do:         Ask the one deferred media step only while no course of this worker may hold a Record
        //◆               writer and its exact attempt still stands, and keep its answer on that attempt for a later
        //◆               tenure. A step not asked stays owed by its attempt and the next pass defers it again.
        //◆ BoundInference:
        //◆   From:       A pending pass whose step was not asked while another course's read cursor close is owed.
        //◆   Warrants:   No pass of this worker can ask it, since only retirement asks that close again. The work
        //◆               is blocked, which lets the worker retire and a later worker take it.
        //◆ BoundInference:
        //◆   From:       A pending pass of a course whose attempt keeps a Refused answer to its marked verification.
        //◆   Warrants:   No ordinary pass collects it: the encoder refused that exact request and may still keep it,
        //◆               and only retirement ends custody it kept. The work is blocked and the step is not asked again.
        //◆ BoundInference:
        //◆   From:       A pending pass whose step was not asked, or was asked and answered Busy, while another
        //◆               course keeps such a refused verification.
        //◆   Warrants:   The work may wait on custody only retirement ends, so it is classed blocked. That Busy is not
        //◆               shown to come from the refused verification; this classification ends the worker only when a
        //◆               whole census finds nothing pending. Any other answer keeps the pass pending.
        private ReconcileAnswer Submitted(ExecutionBinding binding, MediaStep step, ReconcileAnswer answer,
            CancellationToken cancellation)
        {
            if (answer == null) return answer;
            if (answer.Status == ReconcileStatus.Pending && _custody.VerificationOwed(binding))
                return Parked(answer, true, "; its completed output's verification was refused, and only"
                    + " retirement ends any custody the encoder keeps of it");
            if (step == null) return answer;
            if (!_custody.MayAsk(binding, step.JobId, step.AttemptId))
                return answer.Status != ReconcileStatus.Pending ? answer : _custody.CursorOwed()
                    ? Parked(answer, answer.NativeCustodyOwed, "; its media step waits on a read cursor whose"
                        + " close only retirement observes")
                    : _custody.VerificationOwed() ? Parked(answer, answer.NativeCustodyOwed, Behind) : answer;
            VideoProcessingAnswer video = null;
            if (step.Qualify != null)
                _custody.KeepAnswer(binding, step.JobId, step.AttemptId, step.Path, null,
                    _qualifier.QualifyRepresentation(step.Qualify, cancellation));
            else
                _custody.KeepAnswer(binding, step.JobId, step.AttemptId, step.Path, video = step.Encode != null
                    ? _video.ProcessVideo(step.Encode, cancellation)
                    : _video.VerifyExisting(step.Verify, cancellation), null);
            return answer.Status == ReconcileStatus.Pending && video != null
                && video.Status == VideoProcessingStatus.Busy && _custody.VerificationOwed()
                ? Parked(answer, answer.NativeCustodyOwed, Behind) : answer;
        }

        private const string Behind = "; its media step waits on an encoder that may keep another execution's"
            + " refused verification, which only retirement ends";

        private static ReconcileAnswer Parked(ReconcileAnswer answer, bool custody, string why)
        {
            return new ReconcileAnswer(ReconcileStatus.Unavailable, answer.Pending.IsDefaultOrEmpty
                ? ImmutableArray.Create(ReconcilePending.JobsPending) : answer.Pending, custody, answer.Reason + why);
        }

        //◆ BoundInference:
        //◆   From:       A null answer.
        //◆   Warrants:   No answer is held yet for this exact attempt and path. The step is deferred and asked only
        //◆               after this pass gives its course back.
        //◆ Invariant:    An answer that settles nothing, anything but Irrecoverable or a Verified candidate with its
        //◆               binding, is returned as held and the same step is deferred again.
        private VideoProcessingAnswer Asked(ExecutionBinding binding, PassTenure tenure, string jobId,
            string attemptId, string path, ProcessVideoRequest encode, VideoVerificationRequest verify)
        {
            VideoProcessingAnswer held;
            _custody.TryReadAnswer(binding, jobId, attemptId, path, out held, out _);
            if (held != null && (held.Status == VideoProcessingStatus.Irrecoverable
                || (held.Status == VideoProcessingStatus.Verified && held.VerifiedOutput != null
                    && held.VerifiedOutput.Content != null
                    && !string.IsNullOrEmpty(held.VerifiedOutput.Content.Sha256))))
                return held;
            tenure.Defer(new MediaStep(jobId, attemptId, path, encode, verify, null));
            return held;
        }

        private bool Holds(ExecutionBinding binding, IRecordControl control, string jobId, string attemptId)
        {
            string held;
            return _custody.TryHoldAttempt(binding, control, jobId, attemptId, null)
                && _custody.TryReadAttempt(binding, jobId, out held, out _, out _, out _)
                && string.Equals(held, attemptId, StringComparison.Ordinal);
        }

        private static ReconcileAnswer Owing(string reason)
        {
            return new ReconcileAnswer(ReconcileStatus.Pending,
                ImmutableArray.Create(ReconcilePending.NativeCustodyOwed), true, reason);
        }

        private static ReconcileAnswer Released(ReconcileAnswer answer)
        {
            if (answer.Pending.IsDefault)
                return new ReconcileAnswer(answer.Status, answer.Pending, false, answer.Reason);
            var owed = new ReconcilePending[answer.Pending.Length];
            int kept = 0;
            for (int i = 0; i < answer.Pending.Length; i++)
                if (answer.Pending[i] != ReconcilePending.NativeCustodyOwed) owed[kept++] = answer.Pending[i];
            return new ReconcileAnswer(answer.Status, Exact(owed, kept), false, answer.Reason);
        }

        private static bool SameClosure(RecordingClosure accepted, ObservationTime remembered,
            ExecutionBinding binding)
        {
            return string.Equals(accepted.Identity, Identity("recording-closed", binding),
                    StringComparison.Ordinal)
                && accepted.Observed != null
                && string.Equals(accepted.Observed.ClockDomain, remembered.ClockDomain, StringComparison.Ordinal)
                && accepted.Observed.SourceTick == remembered.SourceTick
                && accepted.Observed.ReceiptTick == remembered.ReceiptTick;
        }

        //◆ Duty:
        //◆   Actor:      Recovery.
        //◆   Do:         Verify the exact stable pair in its own stage before optional configured publication.
        //◆ BoundInference:
        //◆   From:       Local Verified.
        //◆   Warrants:   This pass checked the staged prefix pair against the exact request. AlreadyPresent itself
        //◆               establishes no publication.
        //◆   LeavesOpen: Whether the configured publication verifies.
        private ReconcileAnswer Published(ExecutionBinding binding, IRecordWork work,
            ActivationSnapshot activation, SourceRead sources, FoldedCommands folded, FoldedEvidence evidence,
            RecordPrefix finalCommands, ObservationTime stamp, string owed, MonotonicCut cut,
            CancellationToken cancellation)
        {
            if (string.IsNullOrEmpty(_destination))
                return Pending(ReconcilePending.PublicationOwed,
                    "this execution's recovery was supplied no configured publication destination, so its"
                    + " finalized pair is not published");
            StorageRoot stage = _files.PublicationStage(activation, _destination);
            if (stage == null)
                return Pending(ReconcilePending.PublicationOwed,
                    "this execution's own publication stage could not be named under the configured"
                    + " destination, so nothing is copied into one");
            if (folded.ConfiguredPublication != null
                && folded.ConfiguredPublication.Standing == PublicationStanding.Verified)
                return Answer(ReconcileStatus.Settled, true,
                    "this execution's facts are reconciled, finalized and published"
                        + (owed == null ? "" : ", with one arm still owed: " + owed));
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Verify the existing configured publication before rebuilding a stage.
            //◇   Because:    A rename with a lost reply may already have published it and consumed the stage.
            string unmatched;
            if (Namespaced(binding, activation, sources, evidence, finalCommands, out unmatched, cut,
                    cancellation))
                return Sealed(binding, work, activation, sources, finalCommands, stage, stamp, owed,
                    "this execution's own finalized pair and every retained payload it names already stand in"
                        + " its configured namespace", cut, cancellation);
            //◆ BoundInference:
            //◆   From:       A durable local Verified fact.
            //◆   Warrants:   The pair was verified in an earlier pass.
            //◆   LeavesOpen: Whether its transient stage still exists.
            bool stood = folded.LocalPublication != null
                && folded.LocalPublication.Standing == PublicationStanding.Verified;
            if (!stood)
            {
                ReconcileAnswer built = Built(binding, work, activation, sources, evidence, finalCommands, stage,
                    false, stamp, cut, cancellation);
                if (built != null) return built;
            }
            OutputPublicationAnswer made = _files.PublishStagedNamespace(activation, stage, _destination, cut,
                cancellation);
            ReconcileAnswer unsubmitted = Submitted(made);
            if (unsubmitted != null) return unsubmitted;
            if (made.Standing == OutputPublicationStanding.Published)
                return Sealed(binding, work, activation, sources, finalCommands, stage, stamp, owed,
                    made.Reason ?? "this execution's own staged namespace was published no-replace", cut,
                    cancellation);
            //◆ Duty:
            //◆   When:       A seal answers AlreadyPresent or the expected stage is missing.
            //◆   Actor:      Recovery.
            //◆   Do:         Verify what actually stands in the configured namespace.
            if (Namespaced(binding, activation, sources, evidence, finalCommands, out unmatched, cut,
                    cancellation))
                return Sealed(binding, work, activation, sources, finalCommands, stage, stamp, owed,
                    "this execution's configured namespace already held its own exact finalized pair and"
                        + " payloads, so this publication converged on it", cut, cancellation);
            //◆ Duty:
            //◆   When:       The stage is missing and the configured namespace is not this execution's verified
            //◆               publication.
            //◆   Actor:      Recovery.
            //◆   Do:         Rebuild the stage once from the sealed origin and retry the seal without re-encoding.
            if (stood && made.Standing == OutputPublicationStanding.Refused)
            {
                ReconcileAnswer rebuilt = Built(binding, work, activation, sources, evidence, finalCommands,
                    stage, true, stamp, cut, cancellation);
                if (rebuilt != null) return rebuilt;
                made = _files.PublishStagedNamespace(activation, stage, _destination, cut, cancellation);
                unsubmitted = Submitted(made);
                if (unsubmitted != null) return unsubmitted;
                if (made.Standing == OutputPublicationStanding.Published)
                    return Sealed(binding, work, activation, sources, finalCommands, stage, stamp, owed,
                        made.Reason ?? "this execution's rebuilt staged namespace was published no-replace",
                        cut, cancellation);
                if (Namespaced(binding, activation, sources, evidence, finalCommands, out unmatched, cut,
                        cancellation))
                    return Sealed(binding, work, activation, sources, finalCommands, stage, stamp, owed,
                        "this execution's configured namespace already held its own exact finalized pair and"
                            + " payloads, so this publication converged on it", cut, cancellation);
            }
            //◆ Invariant:    Only established configured verification uses its fixed record key. Report missing,
            //◆               damaged or foreign content without overwriting, merging or repairing the target.
            return Pending(ReconcilePending.PublicationOwed,
                "this execution's configured namespace is not its own published work: "
                    + (unmatched ?? made.Reason));
        }

        private static ReconcileAnswer Submitted(OutputPublicationAnswer made)
        {
            if (made == null)
                return Pending(ReconcilePending.PublicationOwed,
                    "this execution's file surface gave no answer for its configured publication");
            if (made.Standing == OutputPublicationStanding.Expired
                || made.Standing == OutputPublicationStanding.Cancelled)
                return Answer(made.Standing == OutputPublicationStanding.Expired
                    ? ReconcileStatus.Expired : ReconcileStatus.Cancelled, true,
                    "this execution's configured publication was not submitted: the cut ended first");
            return null;
        }

        //◆ Duty:
        //◆   Actor:      Recovery.
        //◆   Do:         Stage the stable source pair and all named retained payloads. On failed verification release
        //◆               only this execution's partial stage, preserving any published namespace.
        //◆ Invariant:    A stage rebuild retains the durable local Verified fact instead of appending it again with a
        //◆               new observation.
        private ReconcileAnswer Built(ExecutionBinding binding, IRecordWork work, ActivationSnapshot activation,
            SourceRead sources, FoldedEvidence evidence, RecordPrefix finalCommands, StorageRoot stage,
            bool rebuilding, ObservationTime stamp, MonotonicCut cut, CancellationToken cancellation)
        {
            SourceRead copied = work.CopyStablePrefixes(finalCommands, sources.Evidence, stage, cut,
                cancellation);
            bool pair = copied != null && copied.Status == RecordReadStatus.Read
                && SamePrefix(copied.Commands, finalCommands) && SamePrefix(copied.Evidence, sources.Evidence);
            bool payloads;
            ReconcileAnswer ended = Payloads(activation, evidence, stage, out payloads, cut, cancellation);
            if (ended != null) return ended;
            if (!pair || !payloads)
            {
                Disposition released = _files.RemovePublicationStage(activation, stage, _destination, cut,
                    cancellation);
                return Pending(ReconcilePending.PublicationOwed,
                    (pair
                        ? "this execution's finalized pair was copied and re-validated, but a retained payload"
                            + " it names was not placed beside it"
                        : "this execution's finalized pair was not re-validated as the exact prefixes this call"
                            + " asked for")
                    + (released == Disposition.Absent
                        ? ", so its own partial stage was released and a later pass copies into an empty one"
                        : ", and its own partial stage was not observed released"));
            }
            if (rebuilding) return null;
            return Append(work.RecordPublication(new PublicationFact(
                Identity("published-local", binding), finalCommands, sources.Evidence, PublicationScope.Local,
                stage.Identity, PublicationStanding.Verified,
                "this call re-validated the copied pair against the exact prefixes it asked for, and every"
                    + " retained payload that pair names was copied beside it",
                stamp), cut, cancellation), "this execution's local publication");
        }

        //◆ Duty:
        //◆   Actor:      Recovery.
        //◆   Do:         Record the configured standing, then release its emptied stage shell. Report unobserved
        //◆               removal as such and preserve the published namespace.
        private ReconcileAnswer Sealed(ExecutionBinding binding, IRecordWork work, ActivationSnapshot activation,
            SourceRead sources, RecordPrefix finalCommands, StorageRoot stage, ObservationTime stamp,
            string owed, string reason, MonotonicCut cut, CancellationToken cancellation)
        {
            ReconcileAnswer rejected = Append(work.RecordPublication(new PublicationFact(
                Identity("published-configured", binding), finalCommands, sources.Evidence,
                PublicationScope.Configured, _destination, PublicationStanding.Verified, reason, stamp), cut,
                cancellation), "this execution's configured publication");
            if (rejected != null) return rejected;
            Disposition released = _files.RemovePublicationStage(activation, stage, _destination, cut,
                cancellation);
            return Answer(ReconcileStatus.Settled, true,
                "this execution's facts are reconciled, finalized and published"
                    + (released == Disposition.Absent ? "" : ", though its emptied publication stage was not"
                        + " observed removed")
                    + (owed == null ? "" : ", with one arm still owed: " + owed));
        }

        //◆ Duty:
        //◆   Actor:      Recovery.
        //◆   Do:         Materialize the output of a job whose accepted prefix carries no progress at all: resume
        //◆               the one usable video artifact already standing for it, or encode its first attempt.
        //◆ Invariant:    An ambiguous, inadmissible or wrongly bound candidate elects no payload, requests no encode
        //◆               beside it and leaves the job owed, with both rows exactly as they stand.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Verify under this successor's own attempt rather than the publisher's.
        //◇   Because:    The attempt key folds the publishing worker's PID and start ticks through a one-way digest,
        //◇               so a lost attempt is recoverable neither from the artifact nor from its published name, and
        //◇               no process may inherit a dead worker's key. The media surface uses the attempt for its own
        //◇               job exclusion and decode label, not to authenticate the file.
        private ReconcileAnswer Materialized(ExecutionBinding binding, IRecordControl control, PassTenure tenure,
            IRecordWork work,
            ActivationSnapshot activation, FoldedEvidence evidence, VideoJob job, ObservationTime stamp,
            out bool appended, out string owed, MonotonicCut cut, CancellationToken cancellation)
        {
            appended = false;
            string unusable;
            QualifiedArtifact stands = StandingVideo(evidence, job, out unusable);
            if (unusable != null)
            {
                owed = unusable;
                return null;
            }
            if (stands == null)
                return Encoded(binding, control, tenure, work, activation, evidence, job, stamp, out appended, out owed,
                    cut, cancellation);
            //◆ Precondition: Name this successor's own attempt before verifying. An unestablished worker identity
            //◆               verifies nothing under an invented one and encodes nothing beside what stands.
            string attemptId = MediaIdentity.Attempt(binding, job, Worker(binding));
            if (attemptId == null)
            {
                owed = "this worker's own process identity is not established, so the output already standing for"
                    + " this execution's job was neither verified under an invented attempt nor encoded again";
                return null;
            }
            //◆ Invariant:    A recovered terminal names the attempt that established completion and carries no
            //◆               worker or encoder identity, because the attempt that published these bytes recorded
            //◆               none and cannot be derived.
            return Resumed(binding, control, tenure, work, activation, evidence, job, stands, attemptId, null, null,
                RecoveredCompletion, stamp, out appended, out owed, cut, cancellation);
        }

        //◆ Precondition: Exactly one accepted artifact names this job, of the admitted video representation and
        //◆               rule, completely bound, and carrying this job's own selected source inputs.
        //◆ BoundInference:
        //◆   From:       No accepted artifact naming this job, over this pass's own established fold.
        //◆   Warrants:   No output of this job's media stands yet, so the caller's ordinary encode is unchanged.
        //◆               An empty read membership is established and distinct from an unread one: an unread Evidence
        //◆               prefix yields no job for this pass to settle, so absence here is absence in the record.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Count every artifact naming the job first, judge the single one after, and derive the job's
        //◇               source digest only once one stands.
        //◇   Because:    Filtering unadmitted rows out of the count could complete a job as though a row this owner
        //◇               does not understand were absent. Stills name no job, so they never enter the count. The
        //◇               digest is the only derivation here and the ordinary encode arm must not pay for it.
        private static QualifiedArtifact StandingVideo(FoldedEvidence evidence, VideoJob job, out string unusable)
        {
            unusable = null;
            QualifiedArtifact held = null;
            string why = null;
            int rows = evidence.Artifacts.IsDefault ? 0 : evidence.Artifacts.Length;
            for (int i = 0; i < rows; i++)
            {
                QualifiedArtifact row = evidence.Artifacts[i];
                if (row == null || string.IsNullOrEmpty(row.JobId)
                    || !string.Equals(row.JobId, job.JobId, StringComparison.Ordinal))
                    continue;
                if (held != null)
                {
                    why = "more than one already stands for it";
                    break;
                }
                held = row;
            }
            if (why == null && held == null) return null;
            if (why == null && (!string.Equals(held.Representation, VideoRepresentation, StringComparison.Ordinal)
                || !string.Equals(held.QualificationRule, VideoRules.Mp4V1RuleId, StringComparison.Ordinal)
                || string.IsNullOrEmpty(held.ArtifactId) || string.IsNullOrEmpty(held.RelativePath)
                || string.IsNullOrEmpty(held.SourceDigest)
                || held.Content == null || string.IsNullOrEmpty(held.Content.Sha256)))
                why = "the one that stands is not a completely bound output of the admitted representation and rule";
            if (why == null && !string.Equals(held.SourceDigest,
                    MediaIdentity.SourceInputs(WindowsOf(evidence, job)), StringComparison.Ordinal))
                why = "the one that stands does not carry this job's own currently selected source inputs";
            if (why == null) return held;
            unusable = "this execution's prefix names no usable accepted video output for one of its own jobs ("
                + why + "), so this pass completed that job on none and encoded nothing beside it";
            return null;
        }

        //◆ Duty:
        //◆   Actor:      Recovery.
        //◆   Do:         Verify the named existing output and require its exact accepted length and digest before
        //◆               appending the artifact and then completion.
        //◆ Invariant:    Changed or unestablished bytes do not rebind the artifact, complete its terminal slot or
        //◆               authorize removing the input in this path.
        //◆ Precondition: The caller names the output that already stands and the attempt this pass verifies it
        //◆               under: an output-bearing progress row supplies both with its worker, encoder and reason;
        //◆               an artifact standing alone supplies the artifact, this successor's attempt and no identity.
        private ReconcileAnswer Resumed(ExecutionBinding binding, IRecordControl control, PassTenure tenure,
            IRecordWork work,
            ActivationSnapshot activation, FoldedEvidence evidence, VideoJob job, QualifiedArtifact output,
            string attemptId, ParticipantIdentity worker, ParticipantIdentity encoder, string reason,
            ObservationTime stamp, out bool appended, out string owed, MonotonicCut cut,
            CancellationToken cancellation)
        {
            appended = false;
            owed = null;
            CutEnd before = End(cut, cancellation);
            if (before != CutEnd.None)
                return Answer(before == CutEnd.Expired ? ReconcileStatus.Expired : ReconcileStatus.Cancelled,
                    true, "this execution's media was not resumed: the cut ended first");
            //◆ Precondition: Own this job's one attempt slot under this exact attempt before asking about its output.
            if (!Holds(binding, control, job.JobId, attemptId))
            {
                owed = "an earlier media attempt of this execution may still be acting, so this job's own"
                    + " output was not verified beside it";
                return null;
            }
            VideoProcessingAnswer verified = Asked(binding, tenure, job.JobId, attemptId, output.RelativePath,
                null, new VideoVerificationRequest(binding, job, WindowsOf(evidence, job), Specification(activation),
                    Capture(activation), attemptId, output.RelativePath, cut));
            if (verified == null)
            {
                owed = "this execution's output that already stands has no verification answer yet; it is asked"
                    + " once this pass has given its course back";
                return null;
            }
            if (verified.Status == VideoProcessingStatus.Irrecoverable)
            {
                ReconcileAnswer rejected = Append(work.RecordProgress(new JobProgress(job.JobId,
                    attemptId, JobStanding.Irrecoverable, worker, encoder,
                    verified.IrrecoverableReason, output, stamp), cut, cancellation),
                    "this execution's irrecoverable job standing");
                if (rejected != null) return rejected;
                _custody.ReleaseAttempt(binding, control, job.JobId);
                appended = true;
                return null;
            }
            if (verified.Status != VideoProcessingStatus.Verified)
            {
                owed = "this execution's published output is not verified yet: its media surface answered "
                    + Named(verified);
                return null;
            }
            if (!SameBytes(verified.VerifiedOutput, output.Content))
            {
                _custody.ReleaseAttempt(binding, control, job.JobId);
                owed = "the bytes now at this execution's published output do not match the length and digest the"
                    + " accepted artifact standing for it names, so no completion is recorded, its inputs are"
                    + " retained, and that accepted artifact is not rebound to them";
                return null;
            }
            //◆ Invariant:    An existing artifact is retried verbatim. Retain the new completion with its original
            //◆               observation and terminal key until acknowledgement.
            //◆ Precondition: Own custody for the exact artifact and completion before authoring or submitting either.
            QualifiedArtifact pending;
            JobProgress completion;
            if (!_custody.TryReadPending(binding, job.JobId, out pending, out completion))
            {
                pending = output;
                completion = new JobProgress(job.JobId, attemptId, JobStanding.Completed,
                    worker, encoder, reason, output, stamp);
                _custody.RememberPending(binding, control, job.JobId, pending, completion);
            }
            ReconcileAnswer artifact = Append(work.RecordArtifact(pending, cut, cancellation),
                "this execution's verified artifact");
            if (artifact != null) return artifact;
            ReconcileAnswer completed = Append(work.RecordProgress(completion, cut, cancellation),
                "this execution's resumed job completion");
            if (completed != null) return completed;
            appended = true;
            _custody.ReleaseAttempt(binding, control, job.JobId);
            return null;
        }

        //◆ Duty:
        //◆   Actor:      Recovery.
        //◆   Do:         Claim one attempt slot before media submission. Send the job's exact accepted windows and
        //◆               frozen video, capture and admission terms. Reuse this worker's key and scratch while custody
        //◆               is owed.
        //◆ Invariant:    The attempt key comes from this worker's PID and start time, with scratch chosen in the owned
        //◆               file namespace. It is not an earlier worker's attempt.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Disclose deferral without appending progress.
        //◇   Because:    Repeating a nonterminal observation could add a new payload-keyed row on every pass. The
        //◇               worker's identity is already durable before media work.
        private ReconcileAnswer Encoded(ExecutionBinding binding, IRecordControl control, PassTenure tenure,
            IRecordWork work,
            ActivationSnapshot activation, FoldedEvidence evidence, VideoJob job, ObservationTime stamp,
            out bool appended, out string owed, MonotonicCut cut, CancellationToken cancellation)
        {
            appended = false;
            owed = null;
            if (activation.Policy == null || activation.Policy.Terms == null)
            {
                owed = "this execution's accepted activation froze no video, capture and admission terms, so no"
                    + " encode is requested against invented ones";
                return null;
            }
            string attemptId;
            string scratch;
            string publishedPath;
            ContentBinding expectedContent;
            if (!_custody.TryReadAttempt(binding, job.JobId, out attemptId, out scratch, out publishedPath,
                    out expectedContent))
            {
                ProcessRef worker = Worker(binding);
                if (worker == null)
                {
                    owed = "this worker's own process identity is not established, so no attempt of this"
                        + " execution's job is named or started by it";
                    return null;
                }
                attemptId = MediaIdentity.Attempt(binding, job, worker);
                if (attemptId == null)
                {
                    owed = "this execution's own attempt identity could not be derived, so nothing native was"
                        + " started for its job";
                    return null;
                }
                CutEnd beforeScratch = End(cut, cancellation);
                if (beforeScratch != CutEnd.None)
                    return Answer(beforeScratch == CutEnd.Expired
                        ? ReconcileStatus.Expired : ReconcileStatus.Cancelled, true,
                        "this execution's media was not started: the cut ended first");
                scratch = _files.VideoScratch(activation, job, attemptId, cut, cancellation);
                if (scratch == null)
                {
                    owed = "no attempt scratch destination was established for this execution's job, so nothing"
                        + " native was started for it";
                    return null;
                }
                if (!_custody.TryHoldAttempt(binding, control, job.JobId, attemptId, scratch))
                {
                    owed = "an earlier media attempt of this execution may still be acting, so no second"
                        + " attempt was started beside it";
                    return null;
                }
            }
            if (publishedPath != null)
                return VerifyPublished(binding, control, tenure, work, activation, evidence, job, attemptId, publishedPath,
                    expectedContent, stamp, out appended, out owed, cut, cancellation);
            VideoProcessingAnswer encoded = Asked(binding, tenure, job.JobId, attemptId, null,
                new ProcessVideoRequest(binding, job, WindowsOf(evidence, job), LossesOf(evidence),
                    activation.Policy.Terms.Video, activation.Policy.Terms.Capture,
                    activation.Policy.Terms.Admission, attemptId, scratch, cut), null);
            if (encoded == null)
            {
                owed = "this execution's job has no encode answer yet; it is asked once this pass has given its"
                    + " course back";
                return null;
            }
            if (encoded.Status == VideoProcessingStatus.Irrecoverable)
            {
                var verdict = new JobProgress(job.JobId, attemptId, JobStanding.Irrecoverable,
                    null, null, encoded.Scratch == CleanupOutcome.RemovalUnconfirmed
                        && !string.IsNullOrEmpty(encoded.IrrecoverableReason)
                        ? encoded.IrrecoverableReason + "; scratch removal unconfirmed"
                        : encoded.IrrecoverableReason, null, stamp);
                _custody.RememberPending(binding, control, job.JobId, null, verdict);
                ReconcileAnswer rejected = SettleIrrecoverable(binding, control, work, verdict, cut, cancellation);
                appended = rejected == null;
                return rejected;
            }
            if (encoded.Status != VideoProcessingStatus.Verified)
            {
                //◆ BoundInference:
                //◆   From:       Pending with AttemptEnded, without an unacknowledged terminal payload.
                //◆   Warrants:   This attempt's session and scratch custody ended. Another job of the execution can use
                //◆               the slot on this pass. This job stays Pending. Busy, uncertain removal, cut end and
                //◆               other pending reasons do not release it.
                //◆ Invariant:    An exact retained terminal payload outranks release. The slot must preserve the
                //◆               artifact and completion until their retry settles.
                if (encoded.Status == VideoProcessingStatus.Pending
                    && encoded.Pending == VideoPendingReason.AttemptEnded)
                {
                    QualifiedArtifact authored;
                    JobProgress unacknowledged;
                    if (!_custody.TryReadPending(binding, job.JobId, out authored, out unacknowledged)
                        && _custody.ReleaseAttempt(binding, control, job.JobId))
                        tenure.Withdraw(job.JobId);
                }
                owed = "this execution's job is not encoded yet: its media surface answered " + Named(encoded);
                //◆ Invariant:    Record the first observed CPU hold at most once for this job. A known refusal
                //◆               leaves the hold advisory, and an unknown write retains the record's safety stop.
                //◆ Invariant:    The hold leaves this job unfinished. It cannot authorize finalization or turn
                //◆               the materialization-pending pass into a retained writer pass.
                if (encoded.Status == VideoProcessingStatus.Pending && encoded.Pending == VideoPendingReason.Cpu
                    && ProgressOf(evidence, job.JobId) == null)
                {
                    ObservationTime observed = Stamp();
                    if (observed == null) return null;
                    FactWriteAnswer recorded = work.RecordProgress(new JobProgress(job.JobId, attemptId,
                        JobStanding.Pending, null, null, "Held for processor capacity", null, observed),
                        cut, cancellation);
                    ReconcileAnswer failed = Append(recorded, "this execution's first processor capacity observation");
                    if (failed != null)
                    {
                        if (recorded == null || recorded.Status != FactWriteStatus.Refused) return failed;
                        owed = Merged(owed, failed.Reason);
                    }
                }
                return null;
            }
            if (encoded.VerifiedOutput == null || encoded.VerifiedOutput.Content == null
                || string.IsNullOrEmpty(encoded.VerifiedOutput.Content.Sha256))
            {
                owed = "this execution's media surface answered Verified without the candidate binding a"
                    + " publication must carry, so nothing was published or recorded for it";
                return null;
            }
            return Delivered(binding, control, tenure, work, activation, evidence, job, attemptId,
                encoded.VerifiedOutput, stamp, out appended, out owed, cut, cancellation);
        }

        //◆ Duty:
        //◆   Actor:      Recovery.
        //◆   Do:         Retry the retained terminal verdict before further work on that job.
        private ReconcileAnswer SettleIrrecoverable(ExecutionBinding binding, IRecordControl control,
            IRecordWork work, JobProgress verdict, MonotonicCut cut, CancellationToken cancellation)
        {
            ReconcileAnswer rejected = Append(work.RecordProgress(verdict, cut, cancellation),
                "this execution's irrecoverable job standing");
            if (rejected == null) _custody.ReleaseAttempt(binding, control, verdict.JobId);
            return rejected;
        }

        //◆ Duty:
        //◆   Actor:      Recovery.
        //◆   Do:         Publish the verified candidate without replacement, then record its actual qualified artifact
        //◆               and only then its completion.
        //◆ Precondition: An already-present output must be independently verified for this exact job and attempt and
        //◆               equal the produced candidate's bytes before acceptance.
        private ReconcileAnswer Delivered(ExecutionBinding binding, IRecordControl control, PassTenure tenure,
            IRecordWork work,
            ActivationSnapshot activation, FoldedEvidence evidence, VideoJob job, string attemptId,
            VerifiedVideoCandidate candidate, ObservationTime stamp, out bool appended, out string owed,
            MonotonicCut cut, CancellationToken cancellation)
        {
            appended = false;
            owed = null;
            OutputPublicationAnswer published = _files.PublishNoReplace(activation, job, attemptId, candidate, cut,
                cancellation);
            if (published == null)
            {
                owed = "this execution's file surface gave no answer for the output it was asked to publish";
                return null;
            }
            if (published.Standing == OutputPublicationStanding.Expired
                || published.Standing == OutputPublicationStanding.Cancelled)
                return Answer(published.Standing == OutputPublicationStanding.Expired
                    ? ReconcileStatus.Expired : ReconcileStatus.Cancelled, true,
                    "this execution's encoded output was not published: the cut ended first");
            if (published.Standing == OutputPublicationStanding.AlreadyPresent)
            {
                if (string.IsNullOrEmpty(published.RelativePath))
                {
                    owed = "an output of this execution's job already stands under a name this call did not"
                        + " establish, so it was not verified and nothing was recorded for it";
                    return null;
                }
                if (!_custody.TrySetPublishedVerification(binding, control, job.JobId, attemptId, published.RelativePath,
                        candidate.Content))
                {
                    owed = "this execution's media attempt is not held, so no verification was submitted";
                    return null;
                }
                return VerifyPublished(binding, control, tenure, work, activation, evidence, job, attemptId,
                    published.RelativePath, candidate.Content, stamp, out appended, out owed, cut, cancellation);
            }
            if (published.Standing != OutputPublicationStanding.Published)
            {
                owed = "this execution's encoded output was not published: its file surface answered "
                    + published.Reason;
                return null;
            }
            //◆ Precondition: Establish a published relative path before recording an artifact or completion.
            if (string.IsNullOrEmpty(published.RelativePath))
            {
                owed = "this execution's output was published under a name its file surface did not establish,"
                    + " so no artifact or completion was recorded against one";
                return null;
            }
            return RecordDelivered(binding, control, work, evidence, job, attemptId, published.RelativePath,
                published.Content ?? candidate.Content, stamp, out appended, out owed, cut, cancellation);
        }

        //◆ Duty:
        //◆   Actor:      Recovery.
        //◆   Do:         Resume the held verification before asking for another encode. Only matching length and
        //◆               digest authorize recording the published output.
        private ReconcileAnswer VerifyPublished(ExecutionBinding binding, IRecordControl control, PassTenure tenure,
            IRecordWork work,
            ActivationSnapshot activation, FoldedEvidence evidence, VideoJob job, string attemptId, string relativePath,
            ContentBinding expectedContent, ObservationTime stamp, out bool appended, out string owed,
            MonotonicCut cut, CancellationToken cancellation)
        {
            appended = false;
            owed = null;
            VideoProcessingAnswer standing = Asked(binding, tenure, job.JobId, attemptId, relativePath, null,
                new VideoVerificationRequest(binding, job, WindowsOf(evidence, job), Specification(activation),
                    Capture(activation), attemptId, relativePath, cut));
            if (standing == null || (standing.Status != VideoProcessingStatus.Verified
                    && standing.Status != VideoProcessingStatus.Irrecoverable))
            {
                owed = standing == null
                    ? "this execution's held published verification has no answer yet; it is asked once this pass"
                        + " has given its course back"
                    : "this execution's published output is not verified yet: its media surface answered "
                        + Named(standing);
                return null;
            }

            _custody.TrySetPublishedVerification(binding, control, job.JobId, attemptId, null, null);
            if (standing.Status == VideoProcessingStatus.Irrecoverable
                || !SameBytes(standing.VerifiedOutput, expectedContent))
            {
                owed = "an output of this execution's job already stands at its published name and is not"
                    + " this attempt's own bytes, so nothing was overwritten and nothing was recorded";
                return null;
            }
            return RecordDelivered(binding, control, work, evidence, job, attemptId, relativePath, expectedContent,
                stamp, out appended, out owed, cut, cancellation);
        }

        //◆ Invariant:    Record the published relative name and established binding, never the scratch locator.
        private ReconcileAnswer RecordDelivered(ExecutionBinding binding, IRecordControl control, IRecordWork work,
            FoldedEvidence evidence, VideoJob job, string attemptId, string relativePath, ContentBinding delivered,
            ObservationTime stamp, out bool appended, out string owed, MonotonicCut cut, CancellationToken cancellation)
        {
            appended = false;
            owed = null;
            string artifactId = MediaIdentity.VideoArtifact(binding, job, attemptId, delivered);
            string inputs = MediaIdentity.SourceInputs(WindowsOf(evidence, job));
            if (artifactId == null || inputs == null)
            {
                owed = "this execution's published output or its own selected inputs are not fully bound, so no"
                    + " qualified artifact names them";
                return null;
            }
            //◆ Invariant:    Keep one exact authored artifact and completion, with their original observation, until
            //◆               both are acknowledged. An already-durable artifact of this job and binding supplies its
            //◆               own original observation after restart.
            QualifiedArtifact artifact;
            JobProgress completion;
            if (!_custody.TryReadPending(binding, job.JobId, out artifact, out completion))
            {
                QualifiedArtifact durable = ArtifactOf(evidence, artifactId);
                artifact = durable != null
                    ? durable
                    : new QualifiedArtifact(artifactId, job.JobId, null, VideoRepresentation,
                        VideoRules.Mp4V1RuleId, relativePath, delivered, inputs, stamp);
                completion = new JobProgress(job.JobId, attemptId, JobStanding.Completed, null, null, null,
                    artifact, durable != null ? durable.Observed : stamp);
                _custody.RememberPending(binding, control, job.JobId, artifact, completion);
            }
            ReconcileAnswer refused = Append(work.RecordArtifact(artifact, cut, cancellation),
                "this execution's published artifact");
            if (refused != null) return refused;
            ReconcileAnswer completed = Append(work.RecordProgress(completion, cut, cancellation),
                "this execution's job completion");
            if (completed != null) return completed;
            appended = true;
            _custody.ReleaseAttempt(binding, control, job.JobId);
            return null;
        }

        //◆ Duty:
        //◆   Actor:      Recovery.
        //◆   Do:         Qualify the exact retained still against its producer binding and frozen JPEG bounds. Record a
        //◆               qualified artifact or a typed refusal gap. Leave an unavailable or changed candidate for a
        //◆               later pass.
        //◆ Scope:
        //◆   Covers:     Still qualification through the received port.
        //◆   Excludes:   Process-shutdown retirement of the qualifier.
        private ReconcileAnswer Qualified(ExecutionBinding binding, IRecordControl control, PassTenure tenure,
            IRecordWork work,
            ActivationSnapshot activation, FoldedEvidence evidence, StillFact still, ObservationTime stamp,
            out bool appended, out string owed, MonotonicCut cut, CancellationToken cancellation)
        {
            appended = false;
            owed = null;
            if (still == null || still.Frame == null || string.IsNullOrEmpty(still.StillId)) return null;
            if (still.Frame.Content == null || string.IsNullOrEmpty(still.Frame.Content.Sha256)) return null;
            string artifactId = MediaIdentity.StillArtifact(binding, still.Frame);
            if (artifactId == null) return null;
            //◆ Invariant:    When a pass reaches this still, an artifact or gap it authored whose write the record has
            //◆               not settled is written again exactly, before any shortcut or new ask. Only the record's
            //◆               acceptance or definitive rejection releases its attempt to an ordinary pass.
            QualifiedArtifact heldArtifact;
            GapFact heldGap;
            if (_custody.TryReadStill(binding, artifactId, out heldArtifact, out heldGap))
                return Recorded(binding, control, work, artifactId, heldArtifact, heldGap, out appended, cut,
                    cancellation);
            //◆ Invariant:    This still is settled by an accepted artifact under its frame's identity and digest, or
            //◆               by an accepted gap under this still's own identity. Either terminal is never qualified
            //◆               again. A repeated refusal would re-author that one fixed gap identity with a later
            //◆               observation, and Record answers that key by whole payload: it refuses the conflicting
            //◆               write, which is no append at all and prevents this pass from sealing, or it answers
            //◆               Existing for an exact retry, which is an append that defers the seal to a later pass.
            if (AlreadyQualified(evidence, artifactId) || Gapped(evidence, still.StillId)) return null;
            CaptureTerms frozen = Capture(activation);
            if (frozen == null)
            {
                owed = "this execution's accepted activation froze no capture bounds, so no still is qualified"
                    + " against invented ones";
                return null;
            }
            string locator = _files.CandidateLocator(activation, still.Frame);
            if (locator == null)
            {
                owed = "this execution's own still candidate could not be named, so it was not qualified";
                return null;
            }
            CutEnd before = End(cut, cancellation);
            if (before != CutEnd.None)
                return Answer(before == CutEnd.Expired ? ReconcileStatus.Expired : ReconcileStatus.Cancelled,
                    true, "this execution's stills were not qualified: the cut ended first");
            //◆ Precondition: Own the course's one attempt slot under this still's artifact before qualifying it. A
            //◆               settling answer keeps the slot until the artifact or gap it authors is accepted or
            //◆               definitively rejected; any other is asked again with the receipt it carried.
            if (!Holds(binding, control, artifactId, artifactId))
            {
                owed = "a media attempt of this execution is still held, so this retained still was not qualified"
                    + " beside it";
                return null;
            }
            QualificationResult result;
            _custody.TryReadAnswer(binding, artifactId, artifactId, locator, out _, out result);
            if (result == null || (result.Status != QualificationStatus.Qualified
                && (result.Status != QualificationStatus.Refused || result.Refusal == QualificationRefusal.Changed)))
                tenure.Defer(new MediaStep(artifactId, artifactId, locator, null, null, new QualificationRequest(
                    locator, still.Frame.Content, new RepresentationBounds(frozen.MaxJpegBytes, frozen.FrameWidth,
                        frozen.FrameHeight), cut, result == null ? null : result.Receipt)));
            if (result == null)
            {
                owed = "this execution's retained still candidate has no qualification answer yet; it is asked once"
                    + " this pass has given its course back";
                return null;
            }
            if (result.Status == QualificationStatus.Qualified)
            {
                //◆ Invariant:    The still artifact names no video job. Its source digest binds the exact producer
                //◆               frame rather than its profile.
                string inputs = MediaIdentity.SourceInputs(still.Frame);
                if (inputs == null)
                {
                    _custody.ReleaseAttempt(binding, control, artifactId);
                    owed = "this execution's retained still candidate is not fully bound, so no qualified"
                        + " artifact names the input it was built from";
                    return null;
                }
                var artifact = new QualifiedArtifact(artifactId, null, still.Command, "Jpeg",
                    RepresentationRules.JpegV1RuleId, still.Frame.RelativePath, still.Frame.Content, inputs,
                    stamp);
                return Recorded(binding, control, work, artifactId, artifact, null, out appended, cut, cancellation);
            }
            //◆ BoundInference:
            //◆   From:       A Changed qualification answer.
            //◆   Warrants:   Stable exact bytes were unestablished and the candidate stays retryable. Changed does not
            //◆               establish a representation defect or authorize a gap append.
            if (result.Status != QualificationStatus.Refused
                || result.Refusal == QualificationRefusal.Changed)
            {
                owed = "this execution's retained still candidate is not qualified yet: its qualifier answered "
                    + Named(result);
                return null;
            }
            var gap = new GapFact(StillGap + still.StillId, "VerificationStills",
                EvidenceSourceKind.VerificationStills,
                result.Refusal == QualificationRefusal.Truncated ? GapKind.Truncated : GapKind.Unknown,
                Named(result), still.Command, null, null, still.Obligation, stamp);
            return Recorded(binding, control, work, artifactId, null, gap, out appended, cut, cancellation);
        }

        //◆ Invariant:    The still's authored artifact or gap rides on its attempt before its first write. The record's
        //◆               acceptance, Committed or Existing, releases that attempt, and so does its definitive
        //◆               rejection, which is answered as it came; any other answer keeps it, so the course is not given
        //◆               back, and a later pass that reaches this still writes the same payload again.
        //◆ BoundInference:
        //◆   From:       Conflict, or Refused for any fault but Busy, from the record for this exact payload.
        //◆   Warrants:   The record rejected that payload, so the attempt to write it ends and its course may be
        //◆               given back. Nothing is accepted in its place.
        private ReconcileAnswer Recorded(ExecutionBinding binding, IRecordControl control, IRecordWork work,
            string artifactId, QualifiedArtifact artifact, GapFact gap, out bool appended, MonotonicCut cut,
            CancellationToken cancellation)
        {
            appended = false;
            _custody.RememberPending(binding, control, artifactId, artifact, null, gap);
            FactWriteAnswer written = artifact != null ? work.RecordArtifact(artifact, cut, cancellation)
                : work.RecordGap(gap, cut, cancellation);
            ReconcileAnswer refused = Append(written, artifact != null ? "this execution's qualified still artifact"
                : "this execution's unqualifiable still gap");
            if (refused != null && (written == null || (written.Status != FactWriteStatus.Conflict
                && (written.Status != FactWriteStatus.Refused || written.Fault == RecordFault.Busy))))
                return refused;
            _custody.ReleaseAttempt(binding, control, artifactId);
            appended = refused == null;
            return refused;
        }

        //◆ Invariant:    Accepted media is terminal only at Completed or Irrecoverable for a job, or at a qualified
        //◆               artifact or recorded gap for a still. A terminal deficit is settled evidence, but unstarted,
        //◆               deferred, acting or unestablished work blocks the seal.
        //◆ Invariant:    The gate uses this pass's folded facts. Reason text supplies no authority.
        private bool Unfinished(ExecutionBinding binding, FoldedEvidence evidence, ImmutableArray<VideoJob> jobs,
            out string materializing)
        {
            for (int i = 0; i < jobs.Length; i++)
            {
                if (jobs[i] == null) continue;
                JobProgress standing = ProgressOf(evidence, jobs[i].JobId);
                if (standing != null && (standing.Standing == JobStanding.Completed
                    || standing.Standing == JobStanding.Irrecoverable))
                    continue;
                materializing = "this execution's own accepted video job has reached no terminal observation, so"
                    + " its evidence prefix is not sealed over work that still has to be materialized";
                return true;
            }
            for (int i = 0; !evidence.Stills.IsDefault && i < evidence.Stills.Length; i++)
            {
                StillFact still = evidence.Stills[i];
                if (still == null || still.Frame == null || string.IsNullOrEmpty(still.StillId)) continue;
                if (AlreadyQualified(evidence, MediaIdentity.StillArtifact(binding, still.Frame))) continue;
                if (Gapped(evidence, still.StillId)) continue;
                materializing = "this execution's own retained still candidate is neither qualified nor recorded"
                    + " as a gap, so its evidence prefix is not sealed over evidence still to be materialized";
                return true;
            }
            materializing = null;
            return false;
        }

        private static bool Gapped(FoldedEvidence evidence, string stillId)
        {
            int rows = evidence.Gaps.IsDefault ? 0 : evidence.Gaps.Length;
            for (int i = 0; i < rows; i++)
            {
                if (evidence.Gaps[i] == null) continue;
                if (string.Equals(evidence.Gaps[i].Identity, StillGap + stillId, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        private const string StillGap = "recovered-still-";

        private const string VideoRepresentation = "Mp4";

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Disclose a recovered completion in the progress row's existing reason.
        //◇   Because:    Such a terminal names the attempt that established completion, not the unrecoverable one
        //◇               that published the bytes. The row already carries a reason, so no new fact is persisted,
        //◇               and only this arm sets it: an ordinary completion still carries none.
        private const string RecoveredCompletion = "this completion was established by re-authenticating the exact"
            + " accepted output of an earlier attempt of this job that recorded no completion of its own";

        //◆ BoundInference:
        //◆   From:       Verified output with a mismatched binding, or an Irrecoverable verification of the exact
        //◆               published output.
        //◆   Warrants:   The accepted completion no longer authorizes removal. Absent, Pending, Busy, Refused,
        //◆               Unavailable and other unestablished answers leave that authority intact; an outstanding or
        //◆               Refused one only withholds the permission to remove now.
        //◆ Invariant:    At most one verification per pass for a job with an eligible removal or a verification its
        //◆               attempt carries. Its answer rides on the job's attempt slot, and reading does not take it; a
        //◆               verification not yet answered, still acting, Busy, Refused, Uncertain or cut short withholds
        //◆               that job's removal and keeps the slot, since the encoder may still keep it. A slot held by
        //◆               another attempt withholds the removal too, which is not a verification that failed to
        //◆               disprove.
        private bool Disproved(ExecutionBinding binding, IRecordControl control, PassTenure tenure,
            ActivationSnapshot activation, FoldedEvidence evidence, VideoJob job, JobProgress completion,
            out string refusal, out bool verifying, MonotonicCut cut, CancellationToken cancellation)
        {
            refusal = null;
            verifying = false;
            if (completion.Output == null
                || string.IsNullOrEmpty(completion.Output.RelativePath)
                || string.IsNullOrEmpty(completion.AttemptId))
                return false;
            if (!Holds(binding, control, job.JobId, completion.AttemptId))
            {
                verifying = true;
                refusal = "another media attempt of this execution holds its one slot, so the inputs this completed"
                    + " output was built from are not reclaimed against it yet";
                return false;
            }
            VideoProcessingAnswer standing = Asked(binding, tenure, job.JobId, completion.AttemptId,
                completion.Output.RelativePath, null, new VideoVerificationRequest(binding, job,
                    WindowsOf(evidence, job), Specification(activation), Capture(activation), completion.AttemptId,
                    completion.Output.RelativePath, cut));
            verifying = standing == null || standing.Status == VideoProcessingStatus.Expired
                || standing.Status == VideoProcessingStatus.Cancelled || standing.Status == VideoProcessingStatus.Busy
                || standing.Status == VideoProcessingStatus.Uncertain
                || standing.Status == VideoProcessingStatus.Refused
                || (standing.Status == VideoProcessingStatus.Pending && standing.Pending == VideoPendingReason.NativeTail);
            if (verifying)
            {
                _custody.MarkVerification(binding, control, job.JobId, completion.AttemptId,
                    completion.Output.RelativePath);
                refusal = "the verification of this execution's own completed output is still outstanding, so the"
                    + " inputs it was built from are not reclaimed against it yet";
                return false;
            }
            tenure.Withdraw(job.JobId);
            _custody.ReleaseAttempt(binding, control, job.JobId);
            if (standing.Status == VideoProcessingStatus.Irrecoverable)
            {
                refusal = "this execution's own completed output is irrecoverable where it stands, so the raw"
                    + " inputs it was built from are retained rather than reclaimed against it";
                return true;
            }
            if (standing.Status != VideoProcessingStatus.Verified) return false;
            if (SameBytes(standing.VerifiedOutput, completion.Output.Content)) return false;
            refusal = "the bytes now at this execution's completed output do not match the length and digest its"
                + " own accepted completion names, so no raw input is reclaimed against that completion";
            return true;
        }

        private static bool AnyReclaimable(FoldedEvidence evidence, ImmutableArray<VideoJob> jobs,
            ImmutableArray<WindowFact> owned)
        {
            for (int w = 0; w < owned.Length; w++)
            {
                if (owned[w] == null || owned[w].Frames.IsDefault) continue;
                for (int f = 0; f < owned[w].Frames.Length; f++)
                {
                    FrameReference frame = owned[w].Frames[f];
                    if (frame == null || RetainedByStill(evidence, frame)
                        || HasRecordedInputDisposition(evidence, frame)
                        || PendingJobNeeds(evidence, jobs, frame))
                        continue;
                    return true;
                }
            }
            return false;
        }

        //◆ Precondition: A verified candidate must have both the exact accepted length and digest to match the
        //◆               standing.
        private static bool SameBytes(VerifiedVideoCandidate candidate, ContentBinding accepted)
        {
            if (candidate == null || candidate.Content == null || accepted == null) return false;
            if (string.IsNullOrEmpty(candidate.Content.Sha256) || string.IsNullOrEmpty(accepted.Sha256))
                return false;
            return candidate.Content.Length == accepted.Length
                && string.Equals(candidate.Content.Sha256, accepted.Sha256, StringComparison.Ordinal);
        }

        private static bool AlreadyQualified(FoldedEvidence evidence, string artifactId)
        {
            return ArtifactOf(evidence, artifactId) != null;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Reuse the exact accepted artifact from the prefix.
        //◇   Because:    Its recorded observation supplies authority after restart without authoring it again.
        private static QualifiedArtifact ArtifactOf(FoldedEvidence evidence, string artifactId)
        {
            int rows = evidence.Artifacts.IsDefault ? 0 : evidence.Artifacts.Length;
            for (int i = 0; i < rows; i++)
            {
                if (evidence.Artifacts[i] == null) continue;
                if (string.Equals(evidence.Artifacts[i].ArtifactId, artifactId, StringComparison.Ordinal))
                    return evidence.Artifacts[i];
            }
            return null;
        }

        //◆ Invariant:    A frame remains unreclaimable while any job without accepted completion needs it.
        private static bool PendingJobNeeds(FoldedEvidence evidence, ImmutableArray<VideoJob> jobs,
            FrameReference frame)
        {
            for (int i = 0; i < jobs.Length; i++)
            {
                if (jobs[i] == null) continue;
                JobProgress standing = ProgressOf(evidence, jobs[i].JobId);
                if (standing != null && standing.Standing == JobStanding.Completed) continue;
                ImmutableArray<WindowFact> owned = WindowsOf(evidence, jobs[i]);
                for (int w = 0; w < owned.Length; w++)
                {
                    if (owned[w] == null || owned[w].Frames.IsDefault) continue;
                    for (int f = 0; f < owned[w].Frames.Length; f++)
                        if (owned[w].Frames[f] != null && SameFrame(owned[w].Frames[f], frame)) return true;
                }
            }
            return false;
        }

        //◆ BoundInference:
        //◆   From:       No observed process identity for this worker.
        //◆   Warrants:   The identity stays absent. Do not guess, match by name or adopt another process.
        private ProcessRef Worker(ExecutionBinding binding)
        {
            OwnedMembers members = _processRead.ReadMembers(new OwnedScope(binding.ExecutionId,
                OwnedScopeKind.Execution));
            return members == null ? null : members.Self;
        }

        private static string Named(VideoProcessingAnswer answer)
        {
            return answer.Status == VideoProcessingStatus.Pending
                ? PendingName(answer.Pending) : StatusName(answer.Status);
        }

        //◆ Invariant:    Report a qualifier's actual refusal detail, including Changed on Unavailable, so retryable
        //◆               uncertainty remains distinct from a defect.
        private static string Named(QualificationResult result)
        {
            return result.Refusal != QualificationRefusal.None
                ? RefusalName(result.Refusal) : QualificationName(result.Status);
        }

        //◆ Scope:        Completeness inputs from frozen policy, the accepted ends of the two folds, and the caller's
        //◆               finalization assessment context.
        //◆ Invariant:    Unestablished counts and closure remain null for the shared assessor rather than being
        //◆               inferred from absence.
        private static CompletenessFacts Facts(ActivationSnapshot activation, FoldedEvidence evidence,
            FoldedCommands folded, ImmutableArray<VideoJob> jobs)
        {
            var windows = new WindowCoverage[evidence.Windows.IsDefault ? 0 : evidence.Windows.Length];
            for (int i = 0; i < windows.Length; i++)
            {
                WindowFact window = evidence.Windows[i];
                windows[i] = new WindowCoverage(window.WindowId, window.Command, window.Obligation,
                    window.Frames.IsDefault ? (long?)null : window.Frames.Length,
                    window.From, window.To, JobsNaming(jobs, window.WindowId),
                    window.LifecycleFactIdentity);
            }
            //◆ Invariant:    Use one unassigned diagnostic coverage per accepted identity at its latest revision. An
            //◆               unread prefix does not supply an empty set.
            return new CompletenessFacts(activation.Policy, folded.Commands, folded.Lifecycle,
                evidence.Diagnostics, ImmutableArray.Create(windows),
                evidence.Stills, jobs,
                evidence.Progress, evidence.Artifacts, evidence.Gaps, evidence.ResourceSamples,
                evidence.CaptureClosed, true, ObservedEffect.Unknown,
                activation.Settings != null ? activation.Settings.SoftFailureMaximum : (int?)null, finalized: true);
        }

        //◆ Invariant:    The durable and newly derived job sets share one identity space.
        private static ImmutableArray<VideoJob> AllJobs(FoldedEvidence evidence)
        {
            int durable = evidence.Jobs.IsDefault ? 0 : evidence.Jobs.Length;
            int rebuilt = evidence.Rebuilt.IsDefault ? 0 : evidence.Rebuilt.Length;
            var all = new VideoJob[durable + rebuilt];
            int held = 0;
            for (int i = 0; i < durable; i++)
            {
                if (evidence.Jobs[i] == null) continue;
                all[held] = evidence.Jobs[i];
                held++;
            }
            for (int i = 0; i < rebuilt; i++)
            {
                if (evidence.Rebuilt[i] == null || AlreadyDurable(all, held, evidence.Rebuilt[i].JobId)) continue;
                all[held] = evidence.Rebuilt[i];
                held++;
            }
            return Exact(all, held);
        }

        private static ImmutableArray<string> JobsNaming(ImmutableArray<VideoJob> jobs, string windowId)
        {
            var named = new string[jobs.IsDefault ? 0 : jobs.Length];
            int held = 0;
            for (int i = 0; i < named.Length; i++)
            {
                if (jobs[i] == null || jobs[i].WindowIds.IsDefault
                    || !Names(jobs[i].WindowIds, windowId)) continue;
                named[held] = jobs[i].JobId;
                held++;
            }
            return Exact(named, held);
        }

        private static ImmutableArray<WindowFact> WindowsOf(FoldedEvidence evidence, VideoJob job)
        {
            int all = evidence.Windows.IsDefault ? 0 : evidence.Windows.Length;
            var owned = new WindowFact[all];
            int held = 0;
            for (int i = 0; i < all; i++)
            {
                if (evidence.Windows[i] == null || job.WindowIds.IsDefault
                    || !Names(job.WindowIds, evidence.Windows[i].WindowId)) continue;
                owned[held] = evidence.Windows[i];
                held++;
            }
            return Exact(owned, held);
        }

        //◆ Scope:
        //◆   Covers:     All Missing gap extents with established BrowserFrames origin in this Evidence prefix.
        //◆   Excludes:   Filtering by this job's windows, which belongs to encoder disclosure. Other origins or kinds
        //◆               stay with assessment.
        private static ImmutableArray<MissingExtent> LossesOf(FoldedEvidence evidence)
        {
            int all = evidence.Gaps.IsDefault ? 0 : evidence.Gaps.Length;
            var observed = new MissingExtent[all];
            int held = 0;
            for (int i = 0; i < all; i++)
            {
                GapFact gap = evidence.Gaps[i];
                if (gap == null || gap.Extent == null || gap.Kind != GapKind.Missing
                    || gap.Origin != EvidenceSourceKind.BrowserFrames) continue;
                observed[held] = gap.Extent;
                held++;
            }
            return Exact(observed, held);
        }

        private static JobProgress ProgressOf(FoldedEvidence evidence, string jobId)
        {
            int rows = evidence.Progress.IsDefault ? 0 : evidence.Progress.Length;
            for (int i = 0; i < rows; i++)
            {
                if (evidence.Progress[i] == null) continue;
                if (string.Equals(evidence.Progress[i].JobId, jobId, StringComparison.Ordinal))
                    return evidence.Progress[i];
            }
            return null;
        }

        //◆ Invariant:    A retained still protects its shared frame even after the video job completes.
        private static bool RetainedByStill(FoldedEvidence evidence, FrameReference frame)
        {
            int rows = evidence.Stills.IsDefault ? 0 : evidence.Stills.Length;
            for (int i = 0; i < rows; i++)
            {
                if (evidence.Stills[i] == null || evidence.Stills[i].Frame == null) continue;
                if (SameFrame(evidence.Stills[i].Frame, frame)) return true;
            }
            return false;
        }

        //◆ Invariant:    Any accepted input-disposition row occupies the frame key, including historical failed
        //◆               removal.
        private static bool HasRecordedInputDisposition(FoldedEvidence evidence, FrameReference frame)
        {
            int rows = evidence.Absences.IsDefault ? 0 : evidence.Absences.Length;
            for (int i = 0; i < rows; i++)
            {
                if (evidence.Absences[i] == null) continue;
                if (string.Equals(evidence.Absences[i].FrameId, frame.Identity, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        private static bool SameFrame(FrameReference held, FrameReference asked)
        {
            return string.Equals(held.Identity, asked.Identity, StringComparison.Ordinal)
                && string.Equals(held.RelativePath, asked.RelativePath, StringComparison.Ordinal);
        }

        //◆ Precondition: Compare stream, source, end, sequence and chain digest for exact copied-prefix binding. Only
        //◆               the read root may differ.
        private static bool SamePrefix(RecordPrefix copied, RecordPrefix asked)
        {
            if (asked == null) return copied == null;
            return copied != null && copied.Stream == asked.Stream && copied.End == asked.End
                && copied.LastSequence == asked.LastSequence
                && string.Equals(copied.SourceId, asked.SourceId, StringComparison.Ordinal)
                && string.Equals(copied.ChainDigest, asked.ChainDigest, StringComparison.Ordinal);
        }

        //◆ BoundInference:
        //◆   From:       Committed or exact Existing from the append.
        //◆   Warrants:   The record accepted the fact. Retry need not append it again.
        private ReconcileAnswer Append(FactWriteAnswer appended, string what)
        {
            if (appended == null)
                return Answer(ReconcileStatus.Unavailable, true, "this execution's record gave no answer for "
                    + what);
            if (appended.Status != FactWriteStatus.Committed && appended.Status != FactWriteStatus.Existing)
                return Answer(ReportedWrite(appended.Status), true,
                    what + " was not accepted by its own record: " + appended.Status + "/" + appended.Fault);
            return null;
        }

        //◆ BoundInference:
        //◆   From:       Pending with an exact named obligation.
        //◆   Warrants:   The course is retained and any remaining native custody is disclosed.
        private static ReconcileAnswer Pending(ReconcilePending owed, string reason)
        {
            return new ReconcileAnswer(ReconcileStatus.Pending,
                ImmutableArray.Create(owed, ReconcilePending.NativeCustodyOwed), true, reason);
        }

        //◆ BoundInference:
        //◆   From:       Unavailable with a named owed obligation.
        //◆   Warrants:   This pass cannot advance without an external fact or input holder. The course and owed custody
        //◆               remain retained. Reason text establishes neither a permanent terminal answer nor a
        //◆               classification.
        private static ReconcileAnswer Blocked(ReconcilePending owed, string reason)
        {
            return new ReconcileAnswer(ReconcileStatus.Unavailable,
                ImmutableArray.Create(owed, ReconcilePending.NativeCustodyOwed), true, reason);
        }

        private static string Identity(string what, ExecutionBinding binding)
        {
            return "recovered-" + what + "-" + binding.ExecutionId;
        }

        //◆ Invariant:    Use one actual worker-clock observation for all newly authored facts of a pass. Retain each
        //◆               recovered fact's original observation, and leave a missing reading null.
        private ObservationTime Stamp()
        {
            ClockReading reading = _observation.ReadClock();
            return reading == null ? null : reading.Observed;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Write the declared media status names explicitly.
        //◇   Because:    This component profile does not format enums generically; reasons must keep the surface's
        //◇               named standing.
        private static string StatusName(VideoProcessingStatus status)
        {
            if (status == VideoProcessingStatus.Busy) return "Busy";
            if (status == VideoProcessingStatus.Refused) return "Refused";
            if (status == VideoProcessingStatus.Uncertain) return "Uncertain";
            if (status == VideoProcessingStatus.Unavailable) return "Unavailable";
            if (status == VideoProcessingStatus.Expired) return "Expired";
            if (status == VideoProcessingStatus.Cancelled) return "Cancelled";
            if (status == VideoProcessingStatus.Irrecoverable) return "Irrecoverable";
            if (status == VideoProcessingStatus.Verified) return "Verified";
            return "Pending";
        }

        private static string PendingName(VideoPendingReason reason)
        {
            if (reason == VideoPendingReason.Cpu) return "Pending for processor capacity";
            if (reason == VideoPendingReason.Disk) return "Pending for disk capacity";
            if (reason == VideoPendingReason.EncoderBusy) return "Pending because its encoder is busy";
            if (reason == VideoPendingReason.Sharing) return "Pending on a sharing conflict";
            if (reason == VideoPendingReason.IoFailure) return "Pending after an input or output failure";
            if (reason == VideoPendingReason.NativeTail) return "Pending on its own retained native tail";
            if (reason == VideoPendingReason.Unknown) return "Pending for an unestablished reason";
            //◆ BoundInference:
            //◆   From:       AttemptEnded.
            //◆   Warrants:   This attempt no longer acts. The job stays Pending and has no terminal outcome from this
            //◆               answer.
            if (reason == VideoPendingReason.AttemptEnded)
                return "Pending with this attempt's own session ended and nothing of it retained";
            return "Pending";
        }

        private static string QualificationName(QualificationStatus status)
        {
            if (status == QualificationStatus.Qualified) return "Qualified";
            if (status == QualificationStatus.Unavailable) return "Unavailable";
            if (status == QualificationStatus.Expired) return "Expired";
            if (status == QualificationStatus.Cancelled) return "Cancelled";
            if (status == QualificationStatus.Pending) return "Pending";
            return "Refused";
        }

        private static string RefusalName(QualificationRefusal refusal)
        {
            if (refusal == QualificationRefusal.BindingMismatch)
                return "Refused: the bytes do not match the producer's own length and digest";
            if (refusal == QualificationRefusal.OverBound) return "Refused: over the frozen bounds";
            if (refusal == QualificationRefusal.Malformed) return "Refused: malformed layout";
            if (refusal == QualificationRefusal.Truncated) return "Refused: truncated bytes";
            if (refusal == QualificationRefusal.UnsupportedLayout) return "Refused: unsupported layout";
            if (refusal == QualificationRefusal.Changed) return "Changed while it was being read";
            return "Refused";
        }

        //◆ Invariant:    Media uses this activation's frozen video and capture terms, including honest absence when no
        //◆               terms were frozen.
        private static VideoSpecification Specification(ActivationSnapshot activation)
        {
            return activation.Policy != null && activation.Policy.Terms != null
                ? activation.Policy.Terms.Video : null;
        }

        private static CaptureTerms Capture(ActivationSnapshot activation)
        {
            return activation.Policy != null && activation.Policy.Terms != null
                ? activation.Policy.Terms.Capture : null;
        }

        private static int IndexOfCommand(CommandReference[] references, int count, CommandReference asked)
        {
            for (int i = 0; i < count; i++) if (SameCommand(references[i], asked)) return i;
            return -1;
        }

        //◆ Invariant:    Match a command only by its exact execution, admission and sequence.
        private static bool SameCommand(CommandReference held, CommandReference asked)
        {
            return held != null && asked != null && held.Sequence == asked.Sequence
                && string.Equals(held.AdmissionId, asked.AdmissionId, StringComparison.Ordinal)
                && string.Equals(held.ExecutionId, asked.ExecutionId, StringComparison.Ordinal);
        }

        private static OutcomeCommand LatestOf(CommandReference[] references, OutcomeCommand[] latest, int count,
            CommandReference asked)
        {
            int at = IndexOfCommand(references, count, asked);
            return at < 0 ? null : latest[at];
        }

        //◆ BoundInference:
        //◆   From:       The greatest admitted sequence in the accepted prefix.
        //◆   Warrants:   Use that exact command's latest state. Null after a complete fold means no admitted command.
        private static OutcomeCommand FinalAdmitted(CommandReference[] references, OutcomeCommand[] latest,
            bool[] admitted, int count)
        {
            int chosen = -1;
            for (int i = 0; i < count; i++)
            {
                if (!admitted[i] || references[i] == null) continue;
                if (chosen < 0 || references[i].Sequence > references[chosen].Sequence) chosen = i;
            }
            return chosen < 0 ? null : latest[chosen];
        }

        //◆ Precondition: Use a succeeded session end only when its session identity and occurrence match the selected
        //◆               command's own session.
        private static OutcomeCommand SucceededSessionEnd(OutcomeCommand[] latest, int count,
            ObservedSession session)
        {
            if (session == null) return null;
            for (int i = 0; i < count; i++)
            {
                OutcomeCommand command = latest[i];
                if (command == null || command.Intent != CommandIntent.EndSession) continue;
                if (command.Result != ObjectiveResultKind.Succeeded) continue;
                if (command.Session == null) continue;
                if (!string.Equals(command.Session.SessionId, session.SessionId, StringComparison.Ordinal))
                    continue;
                if (command.Session.Occurrence != session.Occurrence) continue;
                return command;
            }
            return null;
        }

        //◆ Precondition: An established source prefix must match the accepted root, execution and activation. A missing
        //◆               prefix follows its own lazy-absence path.
        private static bool ThisExecution(RecordPrefix prefix, ExecutionBinding binding, RecordOpenAnswer opened)
        {
            if (prefix == null) return true;
            if (prefix.Binding == null || prefix.Binding.Root == null || binding.Root == null) return false;
            if (!string.Equals(prefix.Binding.Root.Identity, binding.Root.Identity,
                    StringComparison.OrdinalIgnoreCase))
                return false;
            if (!string.Equals(prefix.Binding.ExecutionId, binding.ExecutionId, StringComparison.OrdinalIgnoreCase))
                return false;
            return string.Equals(prefix.Binding.ActivationId, opened.Activation.Binding.ActivationId,
                StringComparison.Ordinal);
        }

        private static bool Names(ImmutableArray<string> windowIds, string windowId)
        {
            for (int i = 0; i < windowIds.Length; i++)
                if (string.Equals(windowIds[i], windowId, StringComparison.Ordinal)) return true;
            return false;
        }

        private static bool AlreadyDurable(VideoJob[] jobs, int count, string jobId)
        {
            for (int i = 0; i < count; i++)
                if (jobs[i] != null && string.Equals(jobs[i].JobId, jobId, StringComparison.Ordinal)) return true;
            return false;
        }

        private static ImmutableArray<T> Exact<T>(T[] filled, int count)
        {
            var exact = new T[count];
            for (int i = 0; i < count; i++) exact[i] = filled[i];
            return ImmutableArray.Create(exact);
        }

        private static ReconcileStatus ReportedRead(RecordReadStatus status)
        {
            if (status == RecordReadStatus.Refused) return ReconcileStatus.Refused;
            if (status == RecordReadStatus.Expired) return ReconcileStatus.Expired;
            if (status == RecordReadStatus.Cancelled) return ReconcileStatus.Cancelled;
            return ReconcileStatus.Unavailable;
        }

        private static ReconcileStatus ReportedWrite(FactWriteStatus status)
        {
            if (status == FactWriteStatus.Refused || status == FactWriteStatus.Conflict)
                return ReconcileStatus.Refused;
            if (status == FactWriteStatus.Expired) return ReconcileStatus.Expired;
            if (status == FactWriteStatus.Cancelled) return ReconcileStatus.Cancelled;
            return ReconcileStatus.Unavailable;
        }

        //◆ Scope:        Bindings currently retained in custody, excluding only those with observed closure.
        public ImmutableArray<ExecutionBinding> ReadRetainedBindings()
        {
            return _custody.ReadBindings();
        }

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
        //◆   Warrants:   Both dependent owners retired and no retained course, owed cursor, held media attempt or owed
        //◆               frame sweep remains.
        //◆   LeavesOpen: Whether unrelated native owners of the host retired.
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
            if (!_custody.TryReadReleased(binding, out _, out MonotonicCut? first)) return;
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
            if (!Rehosted(binding, opened)) _custody.CleanupIsWithheld(binding, made, true);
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


        //◆ Invariant:    Retain the canonical course before Open and read its actual offers back from custody. A
        //◆               different activation or closed admission cannot adopt it; discard any losing construction
        //◆               unopened.
        private bool TryTakeCourse(ExecutionBinding binding, out IRecordControl control,
            out IRecordCommands commands, out IRecordWork work, out bool contended)
        {
            contended = false;
            if (_custody.TryRead(binding, out control, out commands, out work)) return true;
            IRecordControl made;
            IRecordCommands madeCommands;
            IRecordCapture madeCapture;
            IRecordWork madeWork;
            _courses.Create(out made, out madeCommands, out madeCapture, out madeWork);
            if (made == null || madeCommands == null || madeWork == null) return false;
            if (!_custody.Retain(binding, made, madeCommands, madeWork))
            {
                contended = true;
                return false;
            }
            if (_custody.TryRead(binding, out control, out commands, out work)) return true;
            contended = true;
            return false;
        }

        private static ReconcileStatus Reported(RecordOpenStatus status)
        {
            if (status == RecordOpenStatus.Busy) return ReconcileStatus.Busy;
            if (status == RecordOpenStatus.Refused) return ReconcileStatus.Refused;
            if (status == RecordOpenStatus.Expired) return ReconcileStatus.Expired;
            if (status == RecordOpenStatus.Cancelled) return ReconcileStatus.Cancelled;
            return ReconcileStatus.Unavailable;
        }

        private static ReconcileAnswer Answer(ReconcileStatus status, bool nativeCustodyOwed, string reason)
        {
            return new ReconcileAnswer(status, ImmutableArray<ReconcilePending>.Empty, nativeCustodyOwed, reason);
        }

        private CutEnd End(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Carry one per-pass record in, started claiming nothing.
        //◇   Because:    Every early return of every arm is then covered by construction rather than by
        //◇               threading out facts through six methods.
        private sealed class PassTenure
        {
            internal PassTenure(IRecordControl control) { Held = control; }

            internal IRecordControl Held { get; set; }
            internal bool Concluded { get; set; }
            //◆ Invariant:    The first media step this pass deferred. The course's one attempt slot admits at most
            //◆               one attempt, so a later deferral in the same pass can only repeat or follow it.
            internal MediaStep Step { get; private set; }

            internal void Defer(MediaStep step) { if (Step == null) Step = step; }

            internal void Withdraw(string jobId)
            {
                if (Step != null && string.Equals(Step.JobId, jobId, StringComparison.Ordinal)) Step = null;
            }
        }

        //◆ Scope:        One media request built inside the tenure and asked after it, for one attempt and path.
        private sealed class MediaStep
        {
            internal MediaStep(string jobId, string attemptId, string path, ProcessVideoRequest encode,
                VideoVerificationRequest verify, QualificationRequest qualify)
            {
                JobId = jobId;
                AttemptId = attemptId;
                Path = path;
                Encode = encode;
                Verify = verify;
                Qualify = qualify;
            }
            internal string JobId { get; }
            internal string AttemptId { get; }
            internal string Path { get; }
            internal ProcessVideoRequest Encode { get; }
            internal VideoVerificationRequest Verify { get; }
            internal QualificationRequest Qualify { get; }
        }

        //◆ Scope:
        //◆   Covers:     This pass's exact folded Evidence facts, counts and closure as one consistent input.
        //◆   Excludes:   A retained index, second fold or cross-pass cache.
        //◆ BoundInference:
        //◆   From:       CaptureClosed on the fold.
        //◆   Warrants:   Null means no Evidence prefix was established. False means accepted end with no closure.
        private sealed class FoldedEvidence
        {
            internal FoldedEvidence(ImmutableArray<WindowFact> windows, ImmutableArray<VideoJob> jobs,
                ImmutableArray<JobProgress> progress, ImmutableArray<QualifiedArtifact> artifacts,
                ImmutableArray<StillFact> stills, ImmutableArray<GapFact> gaps,
                ImmutableArray<InputAbsence> absences,
                ImmutableArray<UnassignedDiagnosticCoverage> diagnostics, long? resourceSamples,
                bool? captureClosed, ImmutableArray<VideoJob> rebuilt, bool appended)
            {
                Windows = windows;
                Jobs = jobs;
                Progress = progress;
                Artifacts = artifacts;
                Stills = stills;
                Gaps = gaps;
                Absences = absences;
                Diagnostics = diagnostics;
                ResourceSamples = resourceSamples;
                CaptureClosed = captureClosed;
                Rebuilt = rebuilt;
                Appended = appended;
            }
            internal ImmutableArray<WindowFact> Windows { get; }
            internal ImmutableArray<VideoJob> Jobs { get; }
            internal ImmutableArray<JobProgress> Progress { get; }
            internal ImmutableArray<QualifiedArtifact> Artifacts { get; }
            internal ImmutableArray<StillFact> Stills { get; }
            internal ImmutableArray<GapFact> Gaps { get; }
            internal ImmutableArray<InputAbsence> Absences { get; }
            internal ImmutableArray<UnassignedDiagnosticCoverage> Diagnostics { get; }
            internal long? ResourceSamples { get; }
            internal bool? CaptureClosed { get; }
            internal ImmutableArray<VideoJob> Rebuilt { get; }
            //◆ Invariant:    An append to Evidence in this pass prevents sealing the stale folded prefix.
            internal bool Appended { get; }

            internal FoldedEvidence Deriving(ImmutableArray<VideoJob> rebuilt, bool appended)
            {
                return new FoldedEvidence(Windows, Jobs, Progress, Artifacts, Stills, Gaps, Absences, Diagnostics,
                    ResourceSamples, CaptureClosed, rebuilt, appended);
            }
        }

        //◆ Scope:        One accepted Commands fold with exact per-command coverage, lifecycle facts and recorded
        //◆               outcome, closure and publication.
        private sealed class FoldedCommands
        {
            internal FoldedCommands(ImmutableArray<CommandCoverage> commands,
                ImmutableArray<LifecycleFact> lifecycle,
                TerminalSnapshot acceptedTerminal, PublicationFact localPublication,
                PublicationFact configuredPublication, RecordingClosure recordingClosed, HandoffFact handoff)
            {
                Handoff = handoff;
                Commands = commands;
                Lifecycle = lifecycle;
                AcceptedTerminal = acceptedTerminal;
                LocalPublication = localPublication;
                ConfiguredPublication = configuredPublication;
                RecordingClosed = recordingClosed;
            }
            internal ImmutableArray<CommandCoverage> Commands { get; }
            internal ImmutableArray<LifecycleFact> Lifecycle { get; }
            internal TerminalSnapshot AcceptedTerminal { get; }
            internal PublicationFact LocalPublication { get; }
            internal PublicationFact ConfiguredPublication { get; }
            internal RecordingClosure RecordingClosed { get; }
            internal HandoffFact Handoff { get; }
        }
    }
}

