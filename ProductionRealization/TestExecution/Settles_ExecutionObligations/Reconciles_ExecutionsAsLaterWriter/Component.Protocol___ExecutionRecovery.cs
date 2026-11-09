//◆ Recover the actual accepted course, hand over its ending, resume media, reclaim safely and finalize it.
//◆ Best-known arts: idempotent recovery; functional outcome/completeness; explicit native ownership.
//◇ Minimal sufficiency: no browser replay, duplicate union, second record read per pass or scheduler state.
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

        //◆ Precondition: every collaborator the single shipping composition actually supplies is required
        //◆  here, because no truthful answer exists without it and that composition never omits one. The frame
        //◆  cleanup is one of them: RuntimeHostComposition.CreateWorker always passes CaptureBox.CreateCleanup,
        //◆  no shipping route omits it, and test convenience is not a supported omission.
        //◆ The configured publication destination is retained but NOT required: an unconfigured destination
        //◆  is this execution's own real omitted capability, not a construction doubt, exactly as a mode that
        //◆  never publishes to a namespace never acquires one.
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

        //◆ Take this execution's one canonical record course, then open it as the later writer. Acquiring the
        //◆  course's own Commands exclusion is the only proof used that no live owner still writes: no process
        //◆  death is inferred, and the request carries no holder to trust.
        //◆ Outcomes:
        //◆   Refused rejected the request itself: incomplete, or a foreign storage root.
        //◆   Busy means another activation of this same execution already holds its course.
        //◆   Refused, Unavailable, Expired and Cancelled from the course's own Open are reported as themselves.
        //◆   Expired or Cancelled before the course was taken means nothing was taken and nothing opened.
        //◆   Unavailable carrying a NAMED owed set is that obligation still owed and NOT advanceable by any
        //◆    later pass of this worker: it waits on an input only a producer records (ROOT-HOST392/393).
        //◆ NativeCustodyOwed is true from the moment this execution's course is retained until a Close has
        //◆  actually observed both streams closed, so a failed Open still leaves its custody disclosed.
        //◆ A pass that ends its own record tenure at its own boundary answers the custody that REMAINS after
        //◆  that close: its own held media attempt where one is still held, and none where the entry went. It
        //◆  never restates custody the close ended.
        //◆ Settled means this execution's facts are reconciled, finalized and published. Pending names the one
        //◆  obligation still owed, so no caller reads an unfinished arm as a settled recovery.
        //◇ Cost: each arm rescans the rows this pass itself folded, by linear lookup over arrays bounded by the
        //◇ prefix's own declared row count. Reclamation is jobs by windows by frames against the stills and
        //◇ absences. Those are per-row rescans of in-memory folds, not record reads, and the actual cost is
        //◇ measured against a real record rather than claimed here.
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
            //◆ The pass is reserved before anything native is started, so a competing pass of the same course is
            //◆  refused and retirement's closed admission stops a new open as well as a new cursor.
            if (!_custody.TryReservePass(request.Binding, control))
                return Answer(ReconcileStatus.Busy, true,
                    "a recovery pass of this execution's own course is already in flight, or retirement closed"
                        + " admission");
            var tenure = new PassTenure(control);
            try
            {
                ReconcileAnswer answer = Pass(request.Binding, control, work, cut, cancellation, tenure);
                //◆ The ONE ordinary point this later writer gives its single-writer authority back [REQ-034]:
                //◆  this pass bound or found this execution's own recovered handoff, and the only thing it still
                //◆  owes is accepted materialization no holder of this writer advances. REQ-017 releases the
                //◆  originating runner on that handoff, and the gate that witnesses it needs the origin's Commands
                //◆  exclusion actually gone, which process exit is far too late to supply.
                //◆ It runs INSIDE this pass's own reservation, before the release below, so no competing pass can
                //◆  take this course between the close and the custody clear.
                return Relinquished(request.Binding, control, answer, tenure, cut, cancellation);
            }
            finally
            {
                //◆ The pass slot is released on the course this entry holds NOW: a boundary that gave this
                //◆  entry its next course moved that slot with it, and a boundary that cleared the entry leaves
                //◆  nothing to release.
                _custody.ReleasePass(request.Binding, tenure.Held);
            }
        }

        //◆ One recovery pass of this course: resume the open it already accepted or perform that one open, then
        //◆  discover its actual accepted prefix pair and fold the evidence.
        //◆ The record refuses a second open of an already opened course, so the accepted open standing is kept
        //◆  and reused; this never asks the record to open the same course twice. A tenure that ENDED at its
        //◆  own boundary holds no course to reuse, so the fresh one this entry was given opens once, here.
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
            }
            //◆ The accepted activation is the open's own: a course that opened without one is not this
            //◆  execution's established activation and nothing is folded from it.
            if (opened.Activation == null || opened.Activation.Binding == null || opened.Commands == null)
                return Answer(ReconcileStatus.Unavailable, true,
                    "this execution's record course established no accepted activation and commands prefix");
            bool closeOwed;
            bool attemptHeld;
            _custody.Reproducible(binding, control, out closeOwed, out attemptHeld);
            //◆ A boundary close of this same course was asked and not observed as both streams closed, so this
            //◆  course may already have lost one stream while the other stayed writable. Nothing ordinary runs
            //◆  on a half-closed course: the owed close is resumed first, idempotently, and this pass answers
            //◆  the custody it actually owes either way.
            if (closeOwed) return Relinquishing(binding, control, attemptHeld, tenure, cut, cancellation);
            return Classified(binding, control, work, opened, cut, cancellation, tenure);
        }

        //◆ Fold this course's actual accepted Evidence prefix forward once and form its closed jobs.
        //◆ The open answers a null Evidence prefix by design: that absence is lazy, never a claim that Evidence
        //◆  is empty and healthy. So the prefix pair is discovered from the record's own source read, freshly on
        //◆  each pass so it sees this course's own earlier appends rather than a stale opened standing.
        //◆ The pair must be this exact execution's: a commands or evidence prefix bound to another root,
        //◆  execution or activation is refused rather than folded.
        //◆ A source read that is not Read, and a damaged or unavailable Evidence, are answered as themselves and
        //◆  form no job. An established Read with no Evidence prefix is lazy absence: nothing exists to fold.
        //◆ Order: open the cursor, walk every page to the accepted end, close the cursor, then append the jobs
        //◆  that are not already durable, so no read is in flight while this course writes.
        //◆ No job is formed unless an observed CaptureClosure names an established window set and every window
        //◆  it names was actually read. Zero windows, an unclosed capture, a partial or conflicting window set
        //◆  and an unestablished union all form nothing: none of them is an empty healthy job set.
        //◇ One fact is requested per page, so no page allocates the whole prefix. The window and job references
        //◇ this fold keeps still grow with the accepted row count, bounded only by that prefix's own
        //◇ LastSequence; no quota, cache or row cap is invented to hide that.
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
                return Answer(ReportedRead(sources.Status), true,
                    "this execution's accepted source pair was not read; its own standing is this answer's"
                        + " status");
            if (!ThisExecution(sources.Commands, binding, opened) || !ThisExecution(sources.Evidence, binding,
                    opened))
                return Answer(ReconcileStatus.Refused, true,
                    "the discovered source pair is not bound to this exact execution and activation");
            //◆ Lazy absence: the pair is established and holds no Evidence yet, so there is nothing to fold and
            //◆  no job to form. It is not an empty healthy capture.
            if (sources.Evidence == null)
                return RemainingRecovery(binding, control, work, opened, sources, Unestablished(), cut,
                    cancellation, tenure);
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
                    //◆ An unestablished page row set is not an empty page: it carries no readable facts, so the
                    //◆  walk stops on that page's own standing rather than treating it as read.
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
                        //◆ The later progress row of one job replaces the earlier one in place, so a job's own
                        //◆  standing is its latest accepted one and no attempt is counted twice.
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
                        //◆ The resource series is counted, not kept: completeness asks how many samples this
                        //◆  prefix holds, and holding every sample would materialize the whole series.
                        else if (row.Kind == EvidenceFactKind.ResourceSample && row.ResourceSample != null)
                        {
                            samples++;
                        }
                        //◆ One coverage per diagnostics identity, the LATEST row for it replacing the earlier one
                        //◆  in place, exactly as this family's own reader keys it, so nothing is added across
                        //◆  rows.
                        //◆ The coverage carries this observer's own reading verbatim: its session, observation
                        //◆  and collection standing, the count of diagnostics this row actually held, its own
                        //◆  Dropped and DroppedBytes totals, whether those totals are exact, its acting callback
                        //◆  gauge, and the Evidence sequence this row occupies.
                        //◆ Every value comes from the row this walk already read. None is defaulted: an
                        //◆  inexact total stays inexact by its own flag rather than being rounded to a false
                        //◆  zero, and a count this row did not establish stays null rather than becoming one.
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
            if (closed == null || closed.WindowIds.IsDefault)
                return RemainingRecovery(binding, control, work, opened, sources, folded, cut, cancellation,
                    tenure);
            var selected = new WindowFact[held];
            int chose = 0;
            for (int i = 0; i < held; i++)
            {
                if (!Names(closed.WindowIds, windows[i].WindowId)) continue;
                selected[chose] = windows[i];
                chose++;
            }
            //◆ Every window the closed capture names must have been read, or this is a partial capture whose
            //◆  job set is unknown rather than empty.
            if (chose != closed.WindowIds.Length)
                return RemainingRecovery(binding, control, work, opened, sources, folded, cut, cancellation,
                    tenure);
            var exact = new WindowFact[chose];
            for (int i = 0; i < chose; i++) exact[i] = selected[i];
            ImmutableArray<VideoJob> jobs = _union.Merge(ImmutableArray.Create(exact));
            if (jobs.IsDefault)
                return RemainingRecovery(binding, control, work, opened, sources, folded, cut, cancellation,
                    tenure);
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
            return RemainingRecovery(binding, control, work, opened, sources,
                folded.Deriving(jobs, grew), cut, cancellation, tenure);
        }

        //◆ Nothing was folded because this execution's record holds no Evidence prefix at all. Its capture
        //◆  closure is unknown rather than false, so no completeness is assessed from an absence.
        private static FoldedEvidence Unestablished()
        {
            return new FoldedEvidence(default(ImmutableArray<WindowFact>), default(ImmutableArray<VideoJob>),
                default(ImmutableArray<JobProgress>), default(ImmutableArray<QualifiedArtifact>),
                default(ImmutableArray<StillFact>), default(ImmutableArray<GapFact>),
                default(ImmutableArray<InputAbsence>), default(ImmutableArray<UnassignedDiagnosticCoverage>),
                (long?)null, (bool?)null, default(ImmutableArray<VideoJob>), false);
        }

        //◆ The position of that exact job among the progress rows this walk has seen, or -1.
        private static int IndexOfJob(JobProgress[] rows, int count, string jobId)
        {
            for (int i = 0; i < count; i++)
                if (rows[i] != null && string.Equals(rows[i].JobId, jobId, StringComparison.Ordinal)) return i;
            return -1;
        }

        //◆ The position of that exact text among the ones this walk has seen, or -1.
        private static int IndexOfText(string[] seen, int count, string text)
        {
            for (int i = 0; i < count; i++)
                if (string.Equals(seen[i], text, StringComparison.Ordinal)) return i;
            return -1;
        }

        //◆ Fold this course's accepted Commands prefix forward once and settle the outcome it establishes.
        //◆ A durable terminal already latched in that prefix is preserved exactly: nothing is proposed over it,
        //◆  and no original failed or unknown attempt is restated, replaced or deferred.
        //◆ With no latched terminal, the facts are assembled from this one fixed prefix under the live owner's
        //◆  own documented selection, not a second elector: the shared pure Propose remains the only policy.
        //◆   A cause that positively names a command selects that EXACT reference's latest accepted revision and
        //◆    that command's own session-end context. Its absence from a fully read prefix stays genuinely
        //◆    unestablished, never a normal success.
        //◆   Otherwise the final ADMITTED command is the frontier, and the latest accepted state of that exact
        //◆    reference is the probe, with a succeeded session end matching that probe's own session identity and
        //◆    occurrence. No nearest, newest or older command is ever substituted.
        //◆ No command is replayed and no browser effect is reissued: only the record is appended to.
        //◆ Owed: evidence completeness, finalization, publication and media resume. Those arms are not answered
        //◆  here, so a caller never reads this pass as a settled or fully reconciled execution.
        //◇ Per-command state is the compact selected values this one walk needs, matched by exact reference, so
        //◇ each revision folds once. It is not an inventory of history and no key is rescanned from genesis.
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
                        //◆ The first durable terminal wins and is never replaced by a later row.
                        if (row.Terminal != null && acceptedTerminal == null) acceptedTerminal = row.Terminal;
                        //◆ Each scope's own publication already standing in this prefix: they are what makes an
                        //◆  exact retry converge instead of publishing again. The finalization itself is not
                        //◆  folded here, because the source read states it and its own stable boundary directly.
                        if (row.Publication != null && row.Publication.Scope == PublicationScope.Local)
                            localPublication = row.Publication;
                        if (row.Publication != null && row.Publication.Scope == PublicationScope.Configured)
                            configuredPublication = row.Publication;
                        //◆ The logical closure of this recording, whoever established it: its own producer, or
                        //◆  an earlier recovery tenure whose acknowledgement was lost. The first accepted one
                        //◆  stands, so a closure already durable is preserved and never authored a second time.
                        if (row.RecordingClosed != null && recordingClosed == null)
                            recordingClosed = row.RecordingClosed;
                        //◆ The handoff this prefix already holds, from whichever writer bound it: the live
                        //◆  owner's own, or an earlier recovery tenure's. The first accepted one stands, so a
                        //◆  handoff already durable is preserved and never authored a second time under the
                        //◆  other writer's key.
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
                        //◆ The previous state handed to the fold is this same exact command's own, so one
                        //◆  command's successive revisions each count once and never against another command.
                        summary = _outcomes.ObserveAccepted(summary, latest[at], projected);
                        latest[at] = projected;
                        admitted[at] = true;
                        //◆ The same slot carries this command's completeness coverage, so the later revision
                        //◆  replaces the earlier one and the shared assessor reads each command exactly once.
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
            //◆ ONE reading of this worker's own clock for the whole pass, taken here so the observation a
            //◆  takeover row carries and the observations the arms above it stamp are the same reading.
            ObservationTime stamp = Stamp();
            //◆ An accepted terminal already stands: it is preserved and this pass proposes nothing over it. The
            //◆  arms above it still run, because a latched terminal does not finalize or publish by itself.
            if (acceptedTerminal != null)
                return Settling(binding, control, work, opened, sources, evidence, folded, stamp, cut,
                    cancellation, tenure);
            OutcomeCommand frontier = FinalAdmitted(references, latest, admitted, distinct);
            //◆ Election asks the ONE shared outcome authority about each ORIGINAL recorded cause this walk
            //◆  folded, in their own appended order, and takes the first it actually elects a terminal for.
            //◆  So an earlier context-only event cannot hide a later eligible end: eligibility is that
            //◆  authority's own answer and no kind-to-outcome rule is restated here.
            //◆ A cause positively naming a command its own accepted prefix does not hold is unestablished and
            //◆  is never elected from. If nothing at all is elected it is reported, so such a cause is
            //◆  disclosed rather than silently passed over.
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
            //◆ A pass that folded NO cause at all still states this execution's own accepted facts to that same
            //◆  one authority, on its final admitted command, exactly as every pass did before any cause was
            //◆  elected from: the authority that decides an outcome is told the accepted state whether or not a
            //◆  cause happens to stand, and a cause this prefix leaves unestablished is reported below instead.
            if (lifecyclesHeld == 0)
            {
                ExecutionDecision asked = _outcomes.Propose(
                    Stated(summary, frontier, frontier, latest, distinct, opened), null, null);
                if (asked == null)
                    return Answer(ReconcileStatus.Unavailable, true,
                        "this execution's outcome policy proposed nothing for its accepted facts");
                //◇ A terminal elected from no recorded cause is disclosed, never acted on: a takeover row must
                //◇ name an original fact, and with no cause folded there is none to name, so appending one
                //◇ would have to invent the cause its own identity and basis are built from.
                if (asked.Terminal != null)
                    return Answer(ReconcileStatus.Unavailable, true,
                        "this execution's outcome policy elected a terminal from no recorded cause of its own");
            }
            //◆ Append ONE genuinely new observation of this later writer's own tenure ending the live
            //◆  ownership, carrying that elected terminal. The ORIGINAL cause row is never rewritten: its
            //◆  payload and time stay unchanged. The basis names the fact the policy used.
            //◆ Nothing is appended without an elected terminal. A context-only event latches nothing, so a row
            //◆  carrying no terminal would be re-elected and re-stamped under its own identity by every later
            //◆  pass and conflict for ever.
            //◇ The accepted terminal is the idempotence fence: the record latches it atomically with this row,
            //◇ so the next pass returns above before re-electing or re-authoring anything, and an uncertain
            //◇ answer whose row did land converges on that same identity. No memory of it is kept here.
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
            //◆ Durably blocked, not a transient read: this walk reached its ACCEPTED END, so the prefix is
            //◆  complete, and only this exclusive later writer may append to it while a live producer is held
            //◆  off as Busy. No command is ever appended here, so that named admission cannot arrive.
            else if (unestablished != null)
            {
                return Blocked(ReconcilePending.FinalizationOwed, unestablished);
            }
            return Settling(binding, control, work, opened, sources, evidence, folded, stamp, cut, cancellation,
                tenure);
        }

        //◆ Operational participant evidence is recorded AFTER this execution's own cause and terminal work and
        //◆  before anything native, so a metadata write can never delay or alter the original outcome.
        private ReconcileAnswer Settling(ExecutionBinding binding, IRecordControl control, IRecordWork work,
            RecordOpenAnswer opened, SourceRead sources, FoldedEvidence evidence, FoldedCommands folded,
            ObservationTime stamp, MonotonicCut cut, CancellationToken cancellation, PassTenure tenure)
        {
            //◆ The ENDING FIRST, before every arm that may defer. A finalization stands on a recording that
            //◆  is logically CLOSED, which is this record's own stated prerequisite, and the producer that
            //◆  stopped never closed it - releasing its physical streams is not that fact - so the order it
            //◆  left incomplete is completed here. A record already finalized is past that seal and already
            //◆  holds its closure, so this is a read of that durable fact rather than a second one.
            //◆ REQ-017 makes the originating runner's release conditional on a durably committed handoff and
            //◆  explicitly does NOT make it wait for materialization or finalization. So the one fact that
            //◆  frees that runner is bound here, where only the durable terminal and the durable activation
            //◆  this pass already folded are needed, and is never withheld because this execution's own video,
            //◆  completeness, reclamation or publication arm is still owed below.
            //◆ Nothing is released by it: the course, its frames and its attempts stay in this worker's
            //◆  custody, and the answer this pass gives still names whatever it still owes.
            if (folded.AcceptedTerminal != null)
            {
                ReconcileAnswer unclosed = Closed(binding, control, work, folded,
                    folded.AcceptedTerminal.Basis, stamp, cut, cancellation);
                if (unclosed != null) return unclosed;
                bool recoveredHandoff;
                ReconcileAnswer unhanded = Handed(binding, work, opened, folded, cut, cancellation,
                    out recoveredHandoff);
                if (unhanded != null) return unhanded;
                //◆ A durable handoff of THIS writer's own now stands in this prefix - this pass either found
                //◆  it folded or had its own accepted. Only that makes the boundary below a release.
                tenure.RecoveredHandoff = recoveredHandoff;
            }
            string disclosed;
            LifecycleFact hostLoss;
            ReconcileAnswer unobserved = Participants(binding, work, opened, sources, folded, stamp,
                out disclosed, out hostLoss, cut, cancellation);
            if (unobserved != null) return unobserved;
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

        private static bool ExactHostLoss(ParticipantIdentity host, LifecycleFact loss)
        {
            return Named(host) && loss != null && loss.Kind == LifecycleFactKind.Participant
                && loss.Boundary == BoundaryKind.RuntimeHost
                && (loss.Observation == BoundaryObservationKind.ProcessExitObserved
                    || loss.Observation == BoundaryObservationKind.ProcessNotPresent)
                && Named(loss.Participant) && SameParticipant(loss.Participant, host);
        }

        //◆ Close the complete accepted set only after observing the exact producer's exit or absence.
        //◆ The producer's missing cutoff and admission mark stay unknown.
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

            //◆ This pass's own accepted append over membership the Evidence fold had already closed, so the
            //◆  work that follows it is finite and attributable and this is a branch a tenure may end on. A
            //◆  refused or uncertain closure never reaches here, so none of them names it.
            tenure.Arm = ReleasableArm.CapturedClosure;
            return Pending(ReconcilePending.JobsPending, "the recovered capture closed; jobs follow from its next read");
        }

        //◆ Record what this execution's own prefix already knows about its process participants, as actually
        //◆  observed now: its accepted activation's host and every host or shared-worker participant an
        //◆  already-folded lifecycle fact names. Nothing is matched by image, adopted, or reconstructed from a
        //◆  closed writer or a bare pid, and no encoder identity exists to observe: the encoder is in-process.
        //◆ One bounded reading for all subjects, no loop or monitor. Only a positive standing is recorded:
        //◆  Exited is ProcessExitObserved and keeps the exit occurrence only where the reading established one;
        //◆  NotPresent is ProcessNotPresent with no occurrence, because nonpresence is not an exit, a death or
        //◆  a cause; Alive records nothing and Unknown stays Unknown.
        //◆ Kind Participant, NOT BoundaryObservation: the shared classification reads a boundary observation of
        //◆  a host exit or nonpresence as an original source loss and would expect failure footage for it. This
        //◆  fact elects no terminal, names no command and changes no recorded cause.
        //◆ Identity is deterministic from this execution and the subject's own already-recorded name, so any
        //◆  later recovery process rebuilds the same bytes; a subject whose observation this prefix already
        //◆  holds is not observed again, and its first finding time is never restamped.
        //◆ A closed recording still admits these inert observations by the record's own fourth exception; a
        //◆  FINALIZED source is immutable, so nothing is submitted there and the gap is disclosed instead.
        //◇ Bounded by the folded lifecycle rows, which cannot exceed this prefix's Commands row count. No
        //◇ history pass, index, catalog or second record read.
        private ReconcileAnswer Participants(ExecutionBinding binding, IRecordWork work, RecordOpenAnswer opened,
            SourceRead sources, FoldedCommands folded, ObservationTime stamp, out string disclosed,
            out LifecycleFact hostLoss, MonotonicCut cut, CancellationToken cancellation)
        {
            disclosed = null;
            hostLoss = null;
            //◆ This worker's own identity is recorded BEFORE any observation of a predecessor and before this
            //◆  pass reaches media, so an attempt observed later has a durable producer in the record itself.
            ProcessRef self = Worker(binding);
            ParticipantIdentity own = Identified(self);
            ReconcileAnswer unrecorded = Produced(binding, work, sources, folded, self, own, stamp,
                out disclosed, cut, cancellation);
            if (unrecorded != null) return unrecorded;
            int rows = folded.Lifecycle.IsDefault ? 0 : folded.Lifecycle.Length;
            //◆ Every identity this prefix makes known, pending or already observed, so one identity is asked
            //◆  about once however many rows name it and no observation is ever made of an observation.
            var seen = new ParticipantIdentity[rows + 2];
            var subjects = new ParticipantIdentity[rows + 2];
            var keys = new string[rows + 2];
            var boundaries = new BoundaryKind[rows + 2];
            int known = 0;
            int held = 0;
            //◆ This worker is the one running: its own liveness is not a prior loss to observe, and asking
            //◆  about it could only answer Alive.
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
            //◆ Every known subject's observation already stands durably, so nothing is observed or owed.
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
            //◆ One row per requested identity in request order is this reading's own promise; a set of another
            //◆  length cannot be paired with its subjects, so nothing is recorded rather than one standing
            //◆  being attributed to the wrong process.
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

        //◆ Record this worker's own identity once per execution, under one key independent of any job or
        //◆  attempt, so several jobs and later passes of the SAME worker converge on that one row.
        //◆ An already accepted row is reused exactly: its own first payload and time stand, never restamped.
        //◆ An unestablished self records nothing and is disclosed; no zero pid or epoch birth is invented and
        //◆  no retry of its own is started.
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

        //◆ One inert participant fact: that exact pid and birth in its boundary's own role, the finding time
        //◆  given, and an occurrence only where one was established, so the record's own inert-shape exception
        //◆  admits it after a closure.
        //◆ An exit code has no field here, so it is not recorded rather than written into a role or a reason.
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

        //◆ This worker's own observed identity as a participant of its own boundary, or null where the process
        //◆  reader established none.
        private static ParticipantIdentity Identified(ProcessRef self)
        {
            return self == null ? null : new ParticipantIdentity(self.Pid, self.StartTime,
                SubjectOf(BoundaryKind.SharedVideoWorker));
        }

        //◆ A folded fact that NAMES a known process identity to observe: any producer's own identity record,
        //◆  including an identity row this component itself wrote. An exit or absence row is an answer about an
        //◆  identity, not a subject, so observing it would observe an observation.
        private static bool Bearing(LifecycleFact source)
        {
            if (source == null || string.IsNullOrEmpty(source.Identity) || !Named(source.Participant))
                return false;
            if (source.Boundary != BoundaryKind.RuntimeHost
                && source.Boundary != BoundaryKind.SharedVideoWorker) return false;
            return source.Kind != LifecycleFactKind.Participant
                || source.Observation == BoundaryObservationKind.ProcessIdentityObserved;
        }

        //◆ An observed exit keeps the occurrence the reading actually established, which the host reader states
        //◆  as an Observed UTC interval carrying NO source tick (ClockCoordinates.Exit derives none from UTC);
        //◆  an Unavailable source is no established occurrence and drops, as does every other kind, so a
        //◆  nonpresence still carries none and no finding is reinterpreted as the moment a process ended.
        private static ObservationTime Occurrence(ProcessStanding standing, BoundaryObservationKind kind)
        {
            if (kind != BoundaryObservationKind.ProcessExitObserved || standing.SourceTime == null) return null;
            return standing.SourceTime.SourceKnown
                || standing.SourceTime.UtcDisposition == Disposition.Observed ? standing.SourceTime : null;
        }

        //◆ Alive and Unknown establish neither an exit nor a nonpresence, so nothing is recorded for them.
        private static BoundaryObservationKind ObservedStanding(ProcessState state)
        {
            if (state == ProcessState.Exited) return BoundaryObservationKind.ProcessExitObserved;
            if (state == ProcessState.NotPresent) return BoundaryObservationKind.ProcessNotPresent;
            return BoundaryObservationKind.None;
        }

        //◆ The same role text the live owner's own lifecycle facts name, so one participant's role reads the
        //◆  same whoever recorded it. Only the two boundaries this component observes reach here.
        private static string SubjectOf(BoundaryKind boundary)
        {
            return boundary == BoundaryKind.SharedVideoWorker ? "shared-video-worker" : "runtime-host";
        }

        //◆ A pid of zero or an epoch birth is the unestablished identity this family writes where none was
        //◆  observed, never a process to name or to observe. The record refuses either as a participant.
        private static bool Named(ParticipantIdentity participant)
        {
            return participant != null && participant.Pid > 0 && participant.StartTime.UtcTicks > 0;
        }

        //◆ Birth as well as pid, so a recycled pid is a different process.
        private static bool SameParticipant(ParticipantIdentity held, ParticipantIdentity asked)
        {
            return held.Pid == asked.Pid && held.StartTime.UtcTicks == asked.StartTime.UtcTicks;
        }

        //◆ Birth as well as pid, so a reading about a recycled pid is never paired with the subject asked for.
        private static bool SameProcess(ProcessRef observed, ParticipantIdentity asked)
        {
            return observed != null && observed.Pid == asked.Pid
                && observed.StartTime.UtcTicks == asked.StartTime.UtcTicks;
        }

        //◆ Whether that exact identity is already among the subjects this pass selected.
        private static bool SameSubject(ParticipantIdentity[] subjects, int count, ParticipantIdentity asked)
        {
            for (int i = 0; i < count; i++)
                if (subjects[i] != null && SameParticipant(subjects[i], asked)) return true;
            return false;
        }

        //◆ The accepted fact under that exact identity is the authority for a worker with no memory of
        //◆  authoring it, so its own first observation is reused instead of a newer instant.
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

        //◆ The same answer with its participant notes appended to the reason. Status, owed set and custody
        //◆  standing are carried over exactly, so a note can never change what this pass claims.
        private static ReconcileAnswer Noted(ReconcileAnswer answer, string disclosed)
        {
            if (answer == null || disclosed == null) return answer;
            return new ReconcileAnswer(answer.Status, answer.Pending, answer.NativeCustodyOwed,
                answer.Reason + "; participant notes: " + disclosed);
        }

        //◆ Two owed reasons as one, so a disclosure never silently replaces or hides another arm's own reason.
        private static string Merged(string owed, string disclosed)
        {
            if (owed == null) return disclosed;
            return disclosed == null ? owed : owed + "; " + disclosed;
        }

        //◆ The one facts value this pass states about its own accepted prefix: the selected command's own
        //◆  succeeded session end, the sequence the frontier was admitted through, and this activation's own
        //◆  frozen soft failure bound. Both consults state it the same way, so neither can drift from the other.
        private OutcomeFacts Stated(CommandOutcomeSummary summary, OutcomeCommand prior, OutcomeCommand frontier,
            OutcomeCommand[] latest, int distinct, RecordOpenAnswer opened)
        {
            return new OutcomeFacts(summary, prior,
                prior != null ? SucceededSessionEnd(latest, distinct, prior.Session) : null, null,
                frontier != null ? frontier.Command.Sequence : 0L,
                opened.Activation != null && opened.Activation.Settings != null
                    ? opened.Activation.Settings.SoftFailureMaximum : 0);
        }

        //◆ One genuinely new observation: this later writer's positively exclusive tenure has ended the live
        //◆  ownership of this execution. It is NOT another copy of the original event and NOT a claim about a
        //◆  process: no death, exit, identity or native effect is inferred from holding the writer exclusion,
        //◆  so its boundary, observation and effect are each None and it names no participant or closure
        //◆  target of its own.
        //◆ Its command is the ORIGINAL cause's own known command, or none. A command this course's prefix did
        //◆  not admit would be refused by the record, and inventing one would attribute the end to work that
        //◆  did not cause it.
        //◆ Its identity is deterministic from this execution and that original cause under one fixed recovery
        //◆  purpose. The accepted terminal prevents a later pass from restamping that row.
        //◆ Its observation is this new worker's own single reading of its own clock, or none where that clock
        //◆  established nothing. It is never a fabricated exit instant and never the original cause's time.
        //◇ It requests no footage. For exact host loss the shared policy elects from this ownership end.
        private static LifecycleFact Takeover(ExecutionBinding binding, LifecycleFact cause,
            ObservationTime observed)
        {
            return new LifecycleFact(Identity("ownership-ended", binding) + "-" + cause.Identity,
                LifecycleFactKind.LiveOwnershipEnded, BoundaryKind.None, BoundaryObservationKind.None,
                ObservedEffect.None, TerminalDeliveryStanding.None, null, null, cause.Command, observed, null,
                null, OwnClosureScope.None, null, null, 1L);
        }

        //◆ This command's own completeness coverage, taken from the exact accepted fact: a completed command's
        //◆  observations come with its result, and an uncertain one's from its own retained observations. A
        //◆  fact holding neither leaves its observation UNESTABLISHED, with its diagnostics not collected.
        //◆ The admission's own start is NOT that command's observation: timing an unobserved command's
        //◆  coverage from it would state one observed at the instant it was admitted, which no observer
        //◆  recorded and which a consumer comparing an interval against cannot tell from a real reading.
        //◇ Review's own read of this same carrier answers null for exactly this input (ReviewRetrieval's
        //◇ CoverageOf), so the two producers of one assessed value state it the same way.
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

        //◆ Settle what this execution's own two accepted prefixes still owe, in the only order their contracts
        //◆  allow: resume the media of a job that already published an output, reclaim the inputs an accepted
        //◆  completion stands in for, assess completeness through the shared pure assessor, finalize on that
        //◆  assessment, then publish the exact final pair.
        //◆ Every arm reads only what the one Commands and the one Evidence walk folded (see this operation's
        //◆  own header for the cost of those per-row rescans).
        //◆ A pass that appended anything to Evidence does NOT finalize: Finalized binds the stable Evidence
        //◆  prefix, and the prefix this pass read no longer describes the stream it just grew. It answers
        //◆  Pending and the next pass binds the prefix it actually reads. Each pass therefore makes one bounded
        //◆  step of real progress and a later pass settles; nothing is deferred forever and nothing is faked.
        //◆ The configured publication's own failure never changes the verified local standing: the two scopes
        //◆  are separate recorded facts, and a foreign target is never overwritten or repaired.
        //◆ `disclosed` is what the participant identity evidence could not establish. It travels in this
        //◆  answer's reason only: it elects nothing, blocks nothing and retries nothing.
        private ReconcileAnswer Settle(ExecutionBinding binding, IRecordControl control, IRecordWork work,
            RecordOpenAnswer opened, SourceRead sources, FoldedEvidence evidence, FoldedCommands folded,
            ObservationTime stamp, string disclosed, PassTenure tenure, MonotonicCut cut,
            CancellationToken cancellation)
        {
            ActivationSnapshot activation = opened.Activation;
            //◆ An unresolved closed job set cannot authorize media work, input removal or a new finalization.
            bool jobSetKnown = !evidence.Rebuilt.IsDefault;
            //◆ Membership that is NOT established is named separately and is NOT a branch a tenure may end
            //◆  on: a later pass of this same tenure could still establish it, so giving the course back here
            //◆  would close and replay a prefix on every pass with no durable step between them.
            if (!jobSetKnown && sources.Finalized == null
                && (evidence.CaptureClosed == true || (!evidence.Jobs.IsDefault && evidence.Jobs.Length != 0)))
                return Pending(ReconcilePending.JobsPending,
                    Merged("this execution's closed video job membership is not established", disclosed));

            ImmutableArray<VideoJob> jobs = AllJobs(evidence);
            bool grew = evidence.Appended;
            //◆ What this pass could not finish for a job, named exactly, so an unchanged deferral is visible in
            //◆  the answer instead of being appended to the record over and over.
            string owed = null;
            //◆ Media, before anything binds the Evidence prefix. A job whose own output already stands is
            //◆  verified against the exact bytes that standing names; a job with no output at all is encoded
            //◆  and published no-replace. An accepted completion and an original failed or irrecoverable attempt
            //◆  are left verbatim: neither is restated, replaced or deferred by this pass.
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
                        //◆ Record owns exact payload comparison for the terminal key.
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
                if (_custody.TryReadPending(binding, job.JobId, out heldArtifact, out heldProgress)
                    && heldProgress.Standing == JobStanding.Irrecoverable)
                {
                    ReconcileAnswer rejected = SettleIrrecoverable(binding, control, work, heldProgress,
                        cut, cancellation);
                    if (rejected != null) return rejected;
                    grew = true;
                    continue;
                }
                bool appended;
                string arm;
                ReconcileAnswer stopped = standing != null && standing.Output != null
                        && !string.IsNullOrEmpty(standing.Output.RelativePath)
                        && !string.IsNullOrEmpty(standing.AttemptId)
                    ? Resumed(binding, control, work, activation, evidence, job, standing, stamp, out appended,
                        out arm, cut, cancellation)
                    : Encoded(binding, control, work, activation, evidence, job, stamp, out appended, out arm,
                        cut, cancellation);
                if (stopped != null) return stopped;
                if (appended) grew = true;
                if (arm != null && owed == null) owed = arm;
            }
            //◆ Retained still candidates, qualified through the passed qualifier against the frozen bounds this
            //◆  execution's own policy froze. Only stills: the video frames of a job are the encoder's inputs and
            //◆  are never decoded again here.
            for (int i = 0; !evidence.Stills.IsDefault && i < evidence.Stills.Length; i++)
            {
                bool appended;
                string arm;
                ReconcileAnswer stopped = Qualified(binding, work, activation, evidence, evidence.Stills[i], stamp,
                    out appended, out arm, cut, cancellation);
                if (stopped != null) return stopped;
                if (appended) grew = true;
                if (arm != null && owed == null) owed = arm;
            }
            //◆ Reclamation, strictly after the completion that permits it. An input frame is removed only where
            //◆  an accepted Completed job with its own qualified output stands in for it, no retained still and
            //◆  no job that has not completed still references it, and this prefix does not already record a
            //◆  row for it. Nothing a pass merely proposed permits a deletion.
            //◆ An accepted completion is a prior pass's observation, so this pass confirms the output STILL
            //◆  binds the bytes that completion names before deleting the only other copy of them. A binding
            //◆  this pass positively disproved never authorizes a deletion, however old the row that stands on
            //◆  it; an unestablished answer leaves that accepted row's own authority exactly as it was.
            //◆ Reclaim only before sealing. Failed removals stay owed while the pass advances other inputs.
            string unreclaimed = null;
            //◇ The folded prefix cannot see absences accepted earlier in this pass.
            Dictionary<string, bool> reclaimedThisPass = null;
            for (int i = 0; jobSetKnown && i < jobs.Length && sources.Finalized == null; i++)
            {
                VideoJob job = jobs[i];
                if (job == null) continue;
                JobProgress completion = ProgressOf(evidence, job.JobId);
                if (completion == null || completion.Standing != JobStanding.Completed) continue;
                ImmutableArray<WindowFact> owned = WindowsOf(evidence, job);
                //◆ Nothing of this job's own is eligible, so there is nothing to confirm and nothing to delete.
                if (!AnyReclaimable(evidence, jobs, owned)) continue;
                CutEnd beforeConfirming = End(cut, cancellation);
                if (beforeConfirming != CutEnd.None)
                    return Answer(beforeConfirming == CutEnd.Expired
                        ? ReconcileStatus.Expired : ReconcileStatus.Cancelled, true,
                        "this execution's inputs were not reclaimed: the cut ended first");
                string disproved;
                if (Disproved(binding, activation, evidence, job, completion, out disproved, cut, cancellation))
                {
                    if (owed == null) owed = disproved;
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
                        //◇ Retain the first obstruction for the blocked answer.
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
            //◆ An unestablished identity rides this pass's PENDING reasons only. It is not an arm Settled would
            //◆  then have to call owed, because nothing is waiting on it and no retry of it is proposed.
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
            //◆ Finalization is IRREVERSIBLE: an accepted finalized fact seals this execution's Evidence extent,
            //◆  and the record then refuses every later Evidence row of every family. So a prefix is never
            //◆  sealed over accepted work that has not reached a terminal fact — a job with no terminal
            //◆  observation, or a still neither qualified nor recorded as a gap — because that work could then
            //◆  never be recorded at all and this execution's premature deficit would stand for ever.
            //◆ The assessor's Established says its own scan and probe facts were established; it does not say
            //◆  this execution's accepted materialization is finished, so it is not that question's answer.
            //◇ Read from this pass's own folded rows, not from the owed reason text: a prose flag is not a gate.
            //◇ A record already finalized is past this gate, so its publication still converges.
            string materializing;
            if (sources.Finalized == null && Unfinished(binding, evidence, jobs, out materializing))
            {
                //◆ Established membership whose accepted materialization no holder of this record writer
                //◆  advances: this execution's own job set is known and what it waits on is the media surface,
                //◆  so the arm may stay pending across passes with nothing new appended and this pass's end is
                //◆  a branch a tenure may end on.
                tenure.Arm = ReleasableArm.MaterializationPending;
                return Pending(ReconcilePending.JobsPending,
                    materializing + (pending == null ? "" : "; " + pending));
            }
            //◆ No accepted terminal stands in this fold, so there is no boundary to finalize.
            TerminalBasis basis = folded.AcceptedTerminal != null ? folded.AcceptedTerminal.Basis : null;
            if (basis == null)
                return Blocked(ReconcilePending.FinalizationOwed,
                    Merged("no terminal stands for this execution yet, so there is no boundary to"
                        + " finalize on until an eligible cause is established", disclosed));
            //◆ An owed removal blocks the seal. A later authorized pass can still record its absence.
            if (unreclaimed != null)
                return Blocked(ReconcilePending.CleanupOwed,
                    Merged("this execution's own completed input was not reclaimed, so its prefix is not"
                        + " sealed over an absence nothing established: " + unreclaimed, disclosed));
            //◆ A finalization this record already accepted names its own stable Commands boundary in the source
            //◆  read itself, so a converging retry publishes against that exact boundary and finalizes nothing
            //◆  again. Otherwise the boundary is this finalization's own post-append answer. Neither is a second
            //◆  read of a stream this pass just wrote.
            RecordPrefix finalCommands = sources.FinalizedCommands;
            if (sources.Finalized == null)
            {
                //◇ The closure this seal stands on was completed by the ending pair at the entry to this
                //◇ settlement, so it is already durable here and is not asked for again.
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
            //◆ Participant notes ride the published answer's reason only. They are NOT an owed arm: an Alive or
            //◆  unreadable participant must never make a finalized, published execution read as unfinished.
            return Noted(Published(binding, work, activation, sources, folded, evidence, finalCommands, stamp,
                owed, cut, cancellation), disclosed);
        }

        //◆ Stream every retained qualified payload the accepted Evidence prefix NAMES into this execution's
        //◆  own stage, so the sealed namespace holds the actual bytes beside the record pair that names them.
        //◆ The selection is exactly that prefix's own recorded artifacts — never a wildcard sweep of the
        //◆  execution folder, never an unqualified temporary frame, and never an orphan no fact names. The
        //◆  file surface refuses any rule that is not an admitted Jpeg or Mp4, so an unqualified payload
        //◆  cannot be staged even if one were offered here.
        //◆ `copied` is false unless EVERY named payload was actually placed. A cut that ended is answered as
        //◆  itself, because nothing further was submitted.
        //◇ Each artifact is handed to the existing copy, which streams it and binds its own whole content and
        //◇ relative path. Nothing here decodes a frame, reconstructs a deleted input or rewrites a path.
        private ReconcileAnswer Payloads(ActivationSnapshot activation, FoldedEvidence evidence, StorageRoot stage,
            out bool copied, MonotonicCut cut, CancellationToken cancellation)
        {
            copied = true;
            ImmutableArray<QualifiedArtifact> retained = evidence.Artifacts;
            if (retained.IsDefault)
            {
                //◇ No folded artifact membership at all is not "nothing to copy": it is an unread set, so the
                //◇ pair must not be called verified over it.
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
                //◆ ONLY Published counts. AlreadyPresent says a stage name was taken and its bytes were
                //◆  neither replaced NOR verified, so accepting it would publish a payload nothing has
                //◆  checked against the accepted content binding — the retry that turns an unverified file
                //◆  green. The stage is this execution's own, so its removal is the honest way back.
                if (placed.Standing != OutputPublicationStanding.Published) copied = false;
            }
            return null;
        }

        //◆ Whether this execution's configured namespace ALREADY holds its own finished publication, decided
        //◆  read-only and from known expectations alone: the public read of the configured PARENT with this
        //◆  execution's own original binding must answer the exact Commands and Evidence prefixes this pass
        //◆  finalized, carry a finalization bound to that same Evidence extent, and every retained artifact
        //◆  that prefix names must stand there as exactly its own accepted bytes.
        //◆ That is what makes a lost rename reply converge instead of looping: the namespace is established as
        //◆  this execution's own work, or it is reported as not being it.
        //◇ Nothing is written, created, removed, enumerated or repaired on any path. Each payload is asked for
        //◇ by the one path its own recorded relative path names, so a missing payload can never be filled in
        //◇ and a foreign namespace can never be turned into a success. The retained copy operation is never
        //◇ used here, precisely because it would write.
        //◇ Both reads take this pass's own original cut, so no obligation outlives the budget it was given.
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
            //◆ An UNREAD artifact set is not an empty one, and this answer gates an IRREVERSIBLE Verified
            //◆  standing. A missing membership means what the namespace must carry is unknown, so it is
            //◆  unestablished here exactly as it is where payloads are staged; a genuinely EMPTY membership is
            //◆  the known fact that there is nothing to verify beside the pair.
            //◇ An earlier local Verified fact cannot supply this knowledge: it speaks for the set some past
            //◇ pass read, never for the one this pass did not.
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

        //◆ Complete the producer order a stopped writer left open: this recording's own LOGICAL closure, which
        //◆  is the prerequisite its record states a finalization stands on. Releasing physical streams is not
        //◆  that fact, so a producer that merely stopped leaves it owed.
        //◆ Nothing is invented. No live normal end is claimed, no process death and no exit instant: this is
        //◆  one closure fact carrying the EXACT accepted terminal basis the facts already elected, authored by
        //◆  a positively exclusive later writer, and the record's own guard is untouched.
        private ReconcileAnswer Closed(ExecutionBinding binding, IRecordControl control, IRecordWork work,
            FoldedCommands folded, TerminalBasis basis, ObservationTime stamp, MonotonicCut cut,
            CancellationToken cancellation)
        {
            //◆ A closure this record already holds is PRESERVED exactly as its own writer recorded it: its
            //◆  payload, its basis and its time stay that writer's and nothing is authored over them. This is
            //◆  also the restart path, because an accepted closure is read back from the Commands prefix this
            //◆  pass already folded rather than from any memory of this process.
            if (folded.RecordingClosed != null)
            {
                //◆ And a closure this pass's own earlier tenure authored but never had acknowledged is
                //◆  DISCHARGED here, by the fold that proves it: the exact row under this writer's own fixed
                //◆  key carrying that same remembered observation. The uncertainty the slot exists for is over,
                //◆  so it is dropped rather than left to veto this course's own boundary for ever. A closure
                //◆  under any other key, or carrying another observation, discharges nothing.
                ObservationTime remembered = _custody.TryReadClosure(binding);
                if (remembered != null && SameClosure(folded.RecordingClosed, remembered, binding))
                    _custody.ReleaseClosure(binding, control);
                return null;
            }
            //◆ The SAME observation on every same-tenure retry. The first authoring takes this pass's one
            //◆  clock reading; a later pass whose acknowledgement was lost submits that same reading again,
            //◆  because a newer instant under this one fixed identity is a different payload for the same key
            //◆  and the record would conflict on it for ever.
            ObservationTime observed = _custody.TryReadClosure(binding) ?? stamp;
            _custody.RememberClosure(binding, control, observed);
            FactWriteAnswer closed = work.CloseRecoveredRecording(
                new RecordingClosure(Identity("recording-closed", binding), basis, observed), cut, cancellation);
            ReconcileAnswer refused = Append(closed, "this execution's recovered recording closure");
            if (refused != null) return refused;
            //◇ Accepted, so the uncertainty that slot exists for is over and it is dropped. A later pass finds
            //◇ the closure in the record itself.
            _custody.ReleaseClosure(binding, control);
            return null;
        }

        //◆ Hand over a recording whose own owner died before binding its handoff. REQ-034 gives this later
        //◆  writer the same authority, and REQ-017 makes the originating runner's release conditional on a
        //◆  durably committed handoff, so leaving it unbound strands that runner for the life of its process.
        //◆ Nothing is invented and nothing of this pass is stamped on it. The terminal basis is the exact one
        //◆  these facts already elected, the host is the durable activation row's, and the observation is that
        //◆  same durable terminal row's own — the one this handoff hands over, and the one the live writer
        //◆  itself falls back to. What this writer did NOT observe is left UNCLAIMED rather than guessed: the
        //◆  dead host's foreground cleanup stays Unknown and its terminal delivery stays None, because no
        //◆  durable fact of this execution records either. The capture closure is not restated; it stands as
        //◆  its own accepted Evidence row. The Evidence extent is not claimed either: this course accepted no
        //◆  Evidence prefix of its own, which is what an absent one with that declared fault states, and the
        //◆  sealed extent is named durably by the finalization itself.
        //◆ A handoff this prefix already holds is PRESERVED, whichever writer bound it: this authors nothing
        //◆  over another writer's row and never adds a second key for the same fact.
        //◇ Its identity is deterministic from this execution under one fixed purpose and EVERY field is a
        //◇ durable row's or a fixed unclaimed value, so an exact retry answers Existing and a changed payload
        //◇ under this key cannot arise. No clock of this pass enters it, which is why it needs no remembered
        //◇ observation. Claiming no Evidence prefix is also what lets a restarted pass bind it on an ALREADY
        //◇ finalized record, whose own prefix is reachable only through a seal that already ran.
        private ReconcileAnswer Handed(ExecutionBinding binding, IRecordWork work, RecordOpenAnswer opened,
            FoldedCommands folded, MonotonicCut cut, CancellationToken cancellation, out bool recovered)
        {
            recovered = false;
            //◆ A handoff already stands. Only THIS writer's own recovered row, under its own fixed key and
            //◆  naming this exact terminal and this exact activation's host, is a tenure this pass may end: an
            //◆  ordinary live handoff belongs to a tenure this pass never had and keeps its own course.
            if (folded.Handoff != null)
            {
                recovered = Recovered(binding, opened, folded);
                return null;
            }
            ReconcileAnswer refused = Append(work.BindRecoveredHandoff(new HandoffFact(
                Identity("handoff", binding), folded.AcceptedTerminal.Basis, ObservedEffect.Unknown,
                TerminalDeliveryStanding.None, null, null, RecordFault.Unestablished, opened.Activation.Host,
                folded.AcceptedTerminal.Observed), cut, cancellation),
                "this execution's recovered handoff");
            if (refused != null) return refused;
            recovered = true;
            return null;
        }

        //◆ Whether the handoff standing in this prefix is the one THIS recovery authors: its own deterministic
        //◆  identity, the exact terminal fact these facts elected, and the accepted activation's own host. Any
        //◆  other row — above all the live writer's, whose identity is a digest of its activation and purpose —
        //◆  is another writer's fact and is left exactly as it is.
        private static bool Recovered(ExecutionBinding binding, RecordOpenAnswer opened, FoldedCommands folded)
        {
            HandoffFact handoff = folded.Handoff;
            return string.Equals(handoff.Identity, Identity("handoff", binding), StringComparison.Ordinal)
                && handoff.Terminal != null && folded.AcceptedTerminal != null
                && string.Equals(handoff.Terminal.FactId, folded.AcceptedTerminal.Basis.FactId,
                    StringComparison.Ordinal)
                && SameParticipant(handoff.Host, opened.Activation.Host);
        }

        //◆ End this course's tenure where the ending is durable and the rest is background materialization.
        //◆ Only the two arms whose OWN facts make this pass's end a lawful boundary qualify, selected by the
        //◆  branch this pass actually took and never by the owed enum those arms share with others: the
        //◆  recovered capture closure this pass itself appended over membership it had already folded, and
        //◆  established job membership whose accepted materialization no holder of this record writer advances.
        //◆  Membership that is NOT established is neither, and releases nothing. FinalizationOwed,
        //◆  PublicationOwed and CleanupOwed are this pass's own unfinished work and keep their course, and a
        //◆  Settled execution keeps it so retirement can still sweep its unpromised frames.
        //◆ Only this writer's OWN recovered handoff makes it a release rather than an abandonment: an ordinary
        //◆  live handoff belongs to a tenure this pass never had.
        //◆ Custody decides what may be given up: a cursor whose close is owed, an unacknowledged closure
        //◆  observation or an authored-but-unacknowledged job completion are the state a later tenure could not
        //◆  reproduce, and any of them refuses this. Everything else is re-derived — the open from the record's
        //◆  own replay, the attempt key and scratch from this same worker's pid and birth, which travel with
        //◆  the entry rather than being named again.
        //◆ The course is only given up on a close that actually observed BOTH streams closed. Any other answer
        //◆  leaves it open and retained, owing that close, and the next pass resumes it before anything else.
        private ReconcileAnswer Relinquished(ExecutionBinding binding, IRecordControl control,
            ReconcileAnswer answer, PassTenure tenure, MonotonicCut cut, CancellationToken cancellation)
        {
            if (!tenure.RecoveredHandoff || tenure.Arm == ReleasableArm.None) return answer;
            if (answer == null || answer.Status != ReconcileStatus.Pending) return answer;
            bool closeOwed;
            bool attemptHeld;
            if (!_custody.Reproducible(binding, control, out closeOwed, out attemptHeld)) return answer;
            IRecordControl made = null;
            IRecordCommands madeCommands = null;
            IRecordCapture madeCapture;
            IRecordWork madeWork = null;
            //◆ The usable replacement is established BEFORE the old course is closed, and only where there is a
            //◆  retained attempt to carry across. Construction itself acquires no native resource, and a course
            //◆  custody does not take is dropped unopened. A factory that hands nothing back therefore leaves
            //◆  this entry exactly as it was: the retained attempt is never swapped for null and never lost.
            if (attemptHeld)
            {
                _courses.Create(out made, out madeCommands, out madeCapture, out madeWork);
                if (made == null || madeCommands == null || madeWork == null) return answer;
            }
            RecordCloseAnswer observed = control.Close(cut, cancellation);
            if (!_custody.ConfirmRelinquished(binding, control, observed, made, madeCommands, madeWork))
                return answer;
            if (!attemptHeld) return Released(answer);
            tenure.Held = made;
            return answer;
        }

        //◆ Resume this entry's own owed boundary close before any ordinary work on that course, idempotently:
        //◆  the record's Close re-drains and answers at once for a stream already closed, so a second ask ends
        //◆  the one that was left half done. Nothing of this course is read or appended on the way.
        //◆ A retained media attempt still needs a course to travel to, so one is constructed first and the
        //◆  entry keeps its attempt; with no replacement there is nothing to rebind onto and the close is not
        //◆  even asked, which leaves that attempt exactly where it is.
        //◆ Pending either way, so the dispatcher keeps sweeping this execution rather than counting it blocked,
        //◆  and the custody it ACTUALLY still owes is what it discloses. A close that really ended the last
        //◆  native custody of this execution leaves nothing owed and nothing to disclose; only a new course is
        //◆  still due, and the reason says exactly that.
        //◇ Closing a handle this component already holds is its owned cleanup, so it is not skipped once the
        //◇ cut has ended; the cut is handed to the course, which bounds its own waits with it.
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
            if (!_custody.ConfirmRelinquished(binding, control, observed, made, madeCommands, madeWork))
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

        //◆ This execution's native custody, named as the one thing this answer is about and disclosed beside
        //◆  it. It is no arm of recovery's own work: nothing of the record was read or appended for it.
        private static ReconcileAnswer Owing(string reason)
        {
            return new ReconcileAnswer(ReconcileStatus.Pending,
                ImmutableArray.Create(ReconcilePending.NativeCustodyOwed), true, reason);
        }

        //◆ The same answer with its custody disclosure dropped, because this pass's own close ended the only
        //◆  native custody this execution held: both streams closed, no cursor could be held, no closure or
        //◆  completion was held, and no attempt remained. The owed arm, its order and the reason are the pass's
        //◆  own and are not touched.
        private static ReconcileAnswer Released(ReconcileAnswer answer)
        {
            if (answer.Pending.IsDefault)
                return new ReconcileAnswer(answer.Status, answer.Pending, false, answer.Reason);
            var owed = new ReconcilePending[answer.Pending.Length];
            int kept = 0;
            for (int i = 0; i < answer.Pending.Length; i++)
                if (answer.Pending[i] != ReconcilePending.NativeCustodyOwed) owed[kept++] = answer.Pending[i];
            return new ReconcileAnswer(answer.Status, ImmutableArray.Create(owed, 0, kept), false, answer.Reason);
        }

        //◆ The exact closure this recovery authors: its own deterministic identity and the same observation
        //◆  instant in the same clock domain. The record keys this row under that one identity and conflicts on
        //◆  any difference, so an equal identity and instant is proof that THIS remembered observation is the
        //◆  one the record accepted.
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

        //◆ Publish the exact final pair: the record's own stable copy into this execution's stage, verified
        //◆  independently of any configured target, then the optional configured namespace.
        //◆ Local Verified means this call itself re-validated the copy's own prefixes against the exact pair it
        //◆  asked for. The configured scope is a separate fact whose failure leaves that verified local
        //◆  standing untouched, and AlreadyPresent is NOT a verified configured publication.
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
            //◆ A rename whose reply was lost has ALREADY moved the execution directory out of the stage, so a
            //◆  retry finds the namespace standing and no stage to seal. What actually stands is therefore
            //◆  established FIRST, read-only: a converged publication needs neither a stage nor a second copy.
            string unmatched;
            if (Namespaced(binding, activation, sources, evidence, finalCommands, out unmatched, cut,
                    cancellation))
                return Sealed(binding, work, activation, sources, finalCommands, stage, stamp, owed,
                    "this execution's own finalized pair and every retained payload it names already stand in"
                        + " its configured namespace", cut, cancellation);
            //◆ A local Verified fact already standing says that copy WAS verified once. It is not a cache
            //◆  proving the transient stage still holds it, so it licenses skipping the copy only until the
            //◆  seal proves there is nothing there to seal.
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
            //◆ AlreadyPresent, or a refusal because the stage this pass expected is gone: either way the
            //◆  question is what the namespace ACTUALLY holds, so it is established the same read-only way
            //◆  rather than assumed from the refusal's own kind.
            if (Namespaced(binding, activation, sources, evidence, finalCommands, out unmatched, cut,
                    cancellation))
                return Sealed(binding, work, activation, sources, finalCommands, stage, stamp, owed,
                    "this execution's configured namespace already held its own exact finalized pair and"
                        + " payloads, so this publication converged on it", cut, cancellation);
            //◆ The stage a past local fact spoke for is gone, and the namespace is not this execution's own
            //◆  work either. So the stage is rebuilt ONCE from the already sealed origin — the same stable
            //◆  prefixes and the same recorded artifacts, so nothing is re-encoded and no identity changes —
            //◆  and sealed once more. Without this a durable local fact would skip the copy for ever.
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
            //◆ An unresolved configured standing is NOT recorded: this fact's identity is fixed, so a Failed
            //◆  or Unknown payload under it would conflict with the Verified one for ever. A foreign, missing
            //◆  or damaged namespace is reported and left EXACTLY as it stands — never overwritten, merged,
            //◆  repaired or filled in.
            return Pending(ReconcilePending.PublicationOwed,
                "this execution's configured namespace is not its own published work: "
                    + (unmatched ?? made.Reason));
        }

        //◆ A configured submission that was never made, answered as itself; null means it was submitted.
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

        //◆ Put this execution's own stage into the exact state a seal needs: the record's stable prefix pair,
        //◆  and every retained payload that pair NAMES copied beside it, because a pair published without its
        //◆  payloads is a namespace of names pointing at bytes that are not there. Null means it holds them.
        //◆ A copy that did not verify RELEASES this execution's own partial stage before answering, because
        //◆  the record refuses to extend or overwrite a partial stage, so a later pass would otherwise meet
        //◆  that same partial stage for ever. Only this execution's own stage is released; no published
        //◆  namespace is ever removed or repaired.
        //◇ Rebuilding means a local Verified fact already stands, so it is NOT appended again: a second
        //◇ observation under that fixed identity is a different payload for the same key.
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

        //◆ Record this execution's own configured standing, then release the emptied stage shell this caller
        //◆  owns. A removal this pass did not observe is disclosed rather than claimed, and the published
        //◆  namespace itself is never removed or repaired.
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

        //◆ Resume one job whose own output already stands: verify THOSE bytes, then record the artifact and the
        //◆  completion that stands on it, in that order.
        //◆ A Verified answer is accepted only with its own verified candidate whose length and digest equal the
        //◆  accepted standing's output binding exactly. Any other Verified answer is a changed output: nothing is
        //◆  recorded, no completion is proposed, the inputs stay, and the exact reason is named. The accepted
        //◆  artifact is never rebound to whatever bytes now sit at that path, and the new bytes are never
        //◆  recorded under the old binding.
        //◇ The record keeps one terminal slot per job and conflicts on a differing terminal, so a completion
        //◇ this pass did not actually observe would permanently close that job on a false binding.
        private ReconcileAnswer Resumed(ExecutionBinding binding, IRecordControl control, IRecordWork work,
            ActivationSnapshot activation, FoldedEvidence evidence, VideoJob job, JobProgress standing,
            ObservationTime stamp, out bool appended, out string owed, MonotonicCut cut,
            CancellationToken cancellation)
        {
            appended = false;
            owed = null;
            CutEnd before = End(cut, cancellation);
            if (before != CutEnd.None)
                return Answer(before == CutEnd.Expired ? ReconcileStatus.Expired : ReconcileStatus.Cancelled,
                    true, "this execution's media was not resumed: the cut ended first");
            VideoProcessingAnswer verified = _video.VerifyExisting(new VideoVerificationRequest(binding, job,
                WindowsOf(evidence, job), Specification(activation), Capture(activation), standing.AttemptId,
                standing.Output.RelativePath, cut), cancellation);
            if (verified == null)
            {
                owed = "this execution's media surface gave no answer for an output that already stands";
                return null;
            }
            if (verified.Status == VideoProcessingStatus.Irrecoverable)
            {
                ReconcileAnswer rejected = Append(work.RecordProgress(new JobProgress(job.JobId,
                    standing.AttemptId, JobStanding.Irrecoverable, standing.Worker, standing.Encoder,
                    verified.IrrecoverableReason, standing.Output, stamp), cut, cancellation),
                    "this execution's irrecoverable job standing");
                if (rejected != null) return rejected;
                appended = true;
                return null;
            }
            if (verified.Status != VideoProcessingStatus.Verified)
            {
                owed = "this execution's published output is not verified yet: its media surface answered "
                    + Named(verified);
                return null;
            }
            if (!SameBytes(verified.VerifiedOutput, standing.Output.Content))
            {
                owed = "the bytes now at this execution's published output do not match the length and digest its"
                    + " own accepted standing names, so no completion is recorded, its inputs are retained, and"
                    + " that accepted artifact is not rebound to them";
                return null;
            }
            //◆ The artifact is the recorded value this standing already names, so submitting it is byte
            //◆  identical however often it is submitted. The completion is a NEW fact of this pass: it is
            //◆  authored once with one fresh observation and kept as authored until the record acknowledges
            //◆  it, so a retry submits the same payload under the one terminal key rather than a newer
            //◆  instant that would conflict with it for ever.
            //◇ Where this course cannot hold that pair — another job's attempt may still be acting — nothing is
            //◇ authored at all, because a fact this pass could not reproduce must not be submitted once.
            QualifiedArtifact pending;
            JobProgress completion;
            if (!_custody.TryReadPending(binding, job.JobId, out pending, out completion))
            {
                if (!_custody.TryHoldAttempt(binding, control, job.JobId, standing.AttemptId, null))
                {
                    owed = "an earlier media attempt of this execution may still be acting, so this job's own"
                        + " completion was not authored beside it";
                    return null;
                }
                pending = standing.Output;
                completion = new JobProgress(job.JobId, standing.AttemptId, JobStanding.Completed,
                    standing.Worker, standing.Encoder, standing.Reason, standing.Output, stamp);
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

        //◆ Encode one job this execution never produced an output for, then publish that output no-replace.
        //◆ The attempt is THIS worker's own: its key is derived from this worker's exact pid and start time, and
        //◆  its scratch is a destination this worker chooses under the file surface's own data namespace. Neither
        //◆  is a historical fact recovered from the record, and neither describes an earlier dead attempt.
        //◆ The slot is claimed before anything native starts and kept while an attempt may still be acting, so a
        //◆  repeated pass hands the encoder the SAME key and scratch and it resumes that one attempt. No second
        //◆  attempt of the same job, and no attempt of another job, starts while one is held.
        //◆ Only the accepted windows this job's own set names are sent, with this activation's own frozen video,
        //◆  capture and admission terms. A deferral appends nothing at all: it is named in the answer, because
        //◆  the record keys every nonterminal observation by its own payload and would otherwise take a new row
        //◆  from every pass forever.
        //◆ This worker's producer identity is already durable before this arm runs: the pass records it once,
        //◆  independent of any job or attempt, so no attempt key or progress row carries it here.
        private ReconcileAnswer Encoded(ExecutionBinding binding, IRecordControl control, IRecordWork work,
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
            if (!_custody.TryReadAttempt(binding, job.JobId, out attemptId, out scratch))
            {
                //◇ Never inherited from the dead owner whose attempt this record may still name (see Worker).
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
            VideoProcessingAnswer encoded = _video.ProcessVideo(new ProcessVideoRequest(binding, job,
                WindowsOf(evidence, job), LossesOf(evidence), activation.Policy.Terms.Video,
                activation.Policy.Terms.Capture,
                activation.Policy.Terms.Admission, attemptId, scratch, cut), cancellation);
            if (encoded == null)
            {
                owed = "this execution's media surface gave no answer for the job it was asked to encode";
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
                //◆ An attempt whose own session ENDED with nothing of it retained no longer needs this course's
                //◆  one attempt slot: there is no session to resume and no scratch to resume onto, so the
                //◆  reservation is dropped and the next job of this same execution may take it on this very
                //◆  pass. The key and the locator are not lost with it - both are pure derivations this arm
                //◆  reproduces from inputs that have not changed (MediaIdentity.Attempt, WorkFiles.VideoScratch)
                //◆  - and nothing terminal is recorded, claimed or implied for the job, which stays Pending.
                //◆ BOTH halves of the answer are read. An answer that is not Pending releases nothing even
                //◆  where it carries a pending reason, as a Busy answer does: the shape this arm acts on is
                //◆  exactly Pending with that one reason.
                //◆ Only that one reason releases. Every other pending reason, Busy, Uncertain, Unavailable and
                //◆  every cut end leaves this slot exactly where it is: an owed native tail, an unconfirmed
                //◆  scratch removal and a deferral all keep the attempt that may still be acting.
                //◆ An unacknowledged terminal payload this course is holding for that job outranks it: dropping
                //◆  the slot would drop the exact artifact and completion a retry must submit unchanged.
                if (encoded.Status == VideoProcessingStatus.Pending
                    && encoded.Pending == VideoPendingReason.AttemptEnded)
                {
                    QualifiedArtifact authored;
                    JobProgress unacknowledged;
                    if (!_custody.TryReadPending(binding, job.JobId, out authored, out unacknowledged))
                        _custody.ReleaseAttempt(binding, control, job.JobId);
                }
                owed = "this execution's job is not encoded yet: its media surface answered " + Named(encoded);
                return null;
            }
            if (encoded.VerifiedOutput == null || encoded.VerifiedOutput.Content == null
                || string.IsNullOrEmpty(encoded.VerifiedOutput.Content.Sha256))
            {
                owed = "this execution's media surface answered Verified without the candidate binding a"
                    + " publication must carry, so nothing was published or recorded for it";
                return null;
            }
            return Delivered(binding, control, work, activation, evidence, job, attemptId,
                encoded.VerifiedOutput, stamp, out appended, out owed, cut, cancellation);
        }

        //◆ Retry the exact terminal verdict before doing any further work for this job.
        private ReconcileAnswer SettleIrrecoverable(ExecutionBinding binding, IRecordControl control,
            IRecordWork work, JobProgress verdict, MonotonicCut cut, CancellationToken cancellation)
        {
            ReconcileAnswer rejected = Append(work.RecordProgress(verdict, cut, cancellation),
                "this execution's irrecoverable job standing");
            if (rejected == null) _custody.ReleaseAttempt(binding, control, verdict.JobId);
            return rejected;
        }

        //◆ Publish this attempt's own verified candidate no-replace, then record the qualified artifact of the
        //◆  bytes actually published and only then the completion that stands on it.
        //◆ AlreadyPresent is NOT a publication: a name that already exists is verified by asking this exact job
        //◆  and attempt's own verify-existing, and is accepted only when those bytes equal the candidate this
        //◆  attempt produced. Nothing is overwritten and no saved digest is assumed.
        private ReconcileAnswer Delivered(ExecutionBinding binding, IRecordControl control, IRecordWork work,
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
                VideoProcessingAnswer standing = _video.VerifyExisting(new VideoVerificationRequest(binding, job,
                    WindowsOf(evidence, job), Specification(activation), Capture(activation), attemptId,
                    published.RelativePath, cut), cancellation);
                if (standing == null || standing.Status != VideoProcessingStatus.Verified
                    || !SameBytes(standing.VerifiedOutput, candidate.Content))
                {
                    owed = "an output of this execution's job already stands at its published name and is not"
                        + " this attempt's own bytes, so nothing was overwritten and nothing was recorded";
                    return null;
                }
            }
            else if (published.Standing != OutputPublicationStanding.Published)
            {
                owed = "this execution's encoded output was not published: its file surface answered "
                    + published.Reason;
                return null;
            }
            //◆ A published name is what the artifact and the completion are both written against, so an answer
            //◆  that establishes no relative path records nothing, on the same terms as an already-present one.
            if (string.IsNullOrEmpty(published.RelativePath))
            {
                owed = "this execution's output was published under a name its file surface did not establish,"
                    + " so no artifact or completion was recorded against one";
                return null;
            }
            //◆ Exactly what now stands published: the file surface's own relative name and binding, never the
            //◆  candidate's scratch locator and never a digest this pass did not see.
            ContentBinding delivered = published.Content != null ? published.Content : candidate.Content;
            string artifactId = MediaIdentity.VideoArtifact(binding, job, attemptId, delivered);
            string inputs = MediaIdentity.SourceInputs(WindowsOf(evidence, job));
            if (artifactId == null || inputs == null)
            {
                owed = "this execution's published output or its own selected inputs are not fully bound, so no"
                    + " qualified artifact names them";
                return null;
            }
            //◆ Author this attempt's two facts ONCE, with one fresh observation, and keep them as authored
            //◆  until the record acknowledges both. A retry then submits the same payload under the same
            //◆  identity and converges; a newer instant under that identity would conflict for ever.
            //◆ A worker with no memory of them still has an authority: an artifact of this exact job and
            //◆  content already standing durably in the prefix. That recorded artifact and ITS OWN observation
            //◆  are reused to finish the completion, rather than the same fact being authored a second time.
            QualifiedArtifact artifact;
            JobProgress completion;
            if (!_custody.TryReadPending(binding, job.JobId, out artifact, out completion))
            {
                QualifiedArtifact durable = ArtifactOf(evidence, artifactId);
                artifact = durable != null
                    ? durable
                    : new QualifiedArtifact(artifactId, job.JobId, null, "Mp4",
                        VideoRules.Mp4V1RuleId, published.RelativePath, delivered, inputs, stamp);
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

        //◆ Qualify one retained still candidate through the passed qualifier, against the exact frame binding its
        //◆  own producer reported and the JPEG bounds this execution's policy froze.
        //◆ A Qualified answer records that still's own artifact, whose source digest binds that exact frame. A
        //◆  refusal is a typed gap naming the refusal, never a healthy default and never a qualified row. An
        //◆  unavailable or changed candidate stays owned for a later pass on a fresh cut.
        //◇ Retirement of the qualifier belongs to process shutdown, so no still retires it here.
        private ReconcileAnswer Qualified(ExecutionBinding binding, IRecordWork work,
            ActivationSnapshot activation, FoldedEvidence evidence, StillFact still, ObservationTime stamp,
            out bool appended, out string owed, MonotonicCut cut, CancellationToken cancellation)
        {
            appended = false;
            owed = null;
            if (still == null || still.Frame == null || string.IsNullOrEmpty(still.StillId)) return null;
            if (still.Frame.Content == null || string.IsNullOrEmpty(still.Frame.Content.Sha256)) return null;
            string artifactId = MediaIdentity.StillArtifact(binding, still.Frame);
            if (artifactId == null) return null;
            //◆ A still this prefix already holds a qualified artifact for is converged, not qualified again.
            if (AlreadyQualified(evidence, artifactId)) return null;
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
            QualificationResult result = _qualifier.QualifyRepresentation(new QualificationRequest(
                locator, still.Frame.Content, new RepresentationBounds(frozen.MaxJpegBytes, frozen.FrameWidth,
                    frozen.FrameHeight), cut), cancellation);
            if (result == null)
            {
                owed = "this execution's qualifier gave no answer for a retained still candidate";
                return null;
            }
            if (result.Status == QualificationStatus.Qualified)
            {
                //◆ A still belongs to no video job, so none is named. Its source digest binds that exact frame's
                //◆  own producer identity and digest, not a profile.
                string inputs = MediaIdentity.SourceInputs(still.Frame);
                if (inputs == null)
                {
                    owed = "this execution's retained still candidate is not fully bound, so no qualified"
                        + " artifact names the input it was built from";
                    return null;
                }
                var artifact = new QualifiedArtifact(artifactId, null, still.Command, "Jpeg",
                    RepresentationRules.JpegV1RuleId, still.Frame.RelativePath, still.Frame.Content, inputs,
                    stamp);
                ReconcileAnswer refused = Append(work.RecordArtifact(artifact, cut, cancellation),
                    "this execution's qualified still artifact");
                if (refused != null) return refused;
                appended = true;
                return null;
            }
            //◆ Changed is a writer or an exclusive opener holding the candidate: retryable, and never a defect
            //◆  of these bytes, so no gap is recorded for it.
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
            ReconcileAnswer rejected = Append(work.RecordGap(gap, cut, cancellation),
                "this execution's unqualifiable still gap");
            if (rejected != null) return rejected;
            appended = true;
            return null;
        }

        //◆ Whether this execution still holds accepted materialization that has reached no terminal fact.
        //◆ A job is finished by its own terminal observation, Completed or Irrecoverable. A still is finished by
        //◆  its own qualified artifact or by a recorded gap for it. Those ARE terminal, including the deficits:
        //◆  an irrecoverable job and a recorded gap are settled facts the assessor discloses, and finalizing
        //◆  over them seals nothing that could still be written.
        //◆ Anything else is work in flight or work never started — a deferred encode, an attempt that may still
        //◆  be acting, an unestablished verification, a candidate that changed while it was read, or a missing
        //◆  collaborator. None of it may be sealed.
        //◇ Read from this pass's own folded rows only. The owed reason text is a disclosure, never the gate.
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

        //◆ Whether this prefix already records this recovery's own gap for that exact still, which is the
        //◆  terminal disclosure of a candidate it could not qualify.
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

        //◆ The one identity this recovery gives a gap it records for a still it could not qualify.
        private const string StillGap = "recovered-still-";

        //◆ Whether this pass positively DISPROVED the output an accepted completion names, which is the one
        //◆  thing that must stop that completion authorizing a deletion.
        //◆ True only on an answer that establishes the published bytes are not the accepted ones: a Verified
        //◆  candidate whose length or digest differs, or an Irrecoverable verification of that exact output.
        //◆ False for every unestablished answer — no media surface, no answer, Pending, Busy, Unavailable — so
        //◆  an absent or merely busy encoder leaves the accepted completion's own authority untouched and does
        //◆  not halt this execution's reclamation. Only knowledge, never doubt, withdraws that authority.
        //◇ One verification per job per pass, and only for a job something is actually eligible to be removed
        //◇ from; it is a fact of this pass, kept nowhere and asked again next pass.
        private bool Disproved(ExecutionBinding binding, ActivationSnapshot activation, FoldedEvidence evidence,
            VideoJob job, JobProgress completion, out string refusal, MonotonicCut cut,
            CancellationToken cancellation)
        {
            refusal = null;
            if (completion.Output == null
                || string.IsNullOrEmpty(completion.Output.RelativePath)
                || string.IsNullOrEmpty(completion.AttemptId))
                return false;
            VideoProcessingAnswer standing = _video.VerifyExisting(new VideoVerificationRequest(binding, job,
                WindowsOf(evidence, job), Specification(activation), Capture(activation), completion.AttemptId,
                completion.Output.RelativePath, cut), cancellation);
            if (standing == null) return false;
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

        //◆ Whether any frame of these windows is actually eligible to be removed now, so a job with nothing to
        //◆  reclaim neither confirms its output nor touches anything.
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

        //◆ Whether a verified candidate actually binds the exact bytes an accepted standing names: its own
        //◆  length and digest, both present and both equal. A missing candidate or binding is never equality.
        private static bool SameBytes(VerifiedVideoCandidate candidate, ContentBinding accepted)
        {
            if (candidate == null || candidate.Content == null || accepted == null) return false;
            if (string.IsNullOrEmpty(candidate.Content.Sha256) || string.IsNullOrEmpty(accepted.Sha256))
                return false;
            return candidate.Content.Length == accepted.Length
                && string.Equals(candidate.Content.Sha256, accepted.Sha256, StringComparison.Ordinal);
        }

        //◆ Whether this prefix already holds that exact artifact id, so an exact retry records it once.
        private static bool AlreadyQualified(FoldedEvidence evidence, string artifactId)
        {
            return ArtifactOf(evidence, artifactId) != null;
        }

        //◆ The artifact this execution's own prefix durably holds under that exact identity, or null. It is the
        //◆  authority for a worker that has no memory of authoring it: the recorded fact, with its own
        //◆  observation, rather than the same fact authored a second time under a newer instant.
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

        //◆ Whether a job that has not reached an accepted completion still names that exact frame, so one
        //◆  completed job never reclaims an input another job still needs.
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

        //◆ This worker's own exact process identity for this execution's scope, as the process reader observes
        //◆  it. Null is honest absence: no identity is guessed, matched by name or adopted.
        private ProcessRef Worker(ExecutionBinding binding)
        {
            OwnedMembers members = _processRead.ReadMembers(new OwnedScope(binding.ExecutionId,
                OwnedScopeKind.Execution));
            return members == null ? null : members.Self;
        }

        //◆ A media answer's own standing, with the pending reason it actually carries, so a deferral names what
        //◆  deferred it instead of a generic wait.
        private static string Named(VideoProcessingAnswer answer)
        {
            return answer.Status == VideoProcessingStatus.Pending
                ? PendingName(answer.Pending) : StatusName(answer.Status);
        }

        //◆ A qualification answer's own standing and refusal, in the same shape. The refusal is reported
        //◆  whenever the qualifier established one, because Unavailable also carries Changed, and that detail
        //◆  is what makes the difference between a retryable candidate and a defective one.
        private static string Named(QualificationResult result)
        {
            return result.Refusal != QualificationRefusal.None
                ? RefusalName(result.Refusal) : QualificationName(result.Status);
        }

        //◆ The completeness inputs: every row from this execution's own frozen activation policy and the two
        //◆  folds this pass performed, plus two facts THIS caller states — sources complete and finalized —
        //◆  because both walks reached their accepted end and this assessment is only ever taken to decide a
        //◆  finalization. Nothing is inferred from an absence: an unestablished count or closure stays null so
        //◆  the shared assessor decides it.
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
            //◆ The unassigned diagnostics are the real SessionDiagnostics rows this execution's own Evidence
            //◆  prefix holds, one coverage per identity from its own latest row. Where the prefix itself was
            //◆  never established the set stays unestablished rather than becoming a false healthy empty one.
            return new CompletenessFacts(activation.Policy, folded.Commands, folded.Lifecycle,
                evidence.Diagnostics, ImmutableArray.Create(windows),
                evidence.Stills, jobs,
                evidence.Progress, evidence.Artifacts, evidence.Gaps, evidence.ResourceSamples,
                evidence.CaptureClosed, true, ObservedEffect.Unknown,
                activation.Settings != null ? activation.Settings.SoftFailureMaximum : (int?)null, finalized: true);
        }

        //◆ The jobs of this execution: the ones its prefix already holds durably, plus the ones this pass
        //◆  rebuilt from the closed capture. A job is named once however many ways it was established.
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

        //◆ The job ids whose own window set names that exact window.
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

        //◆ The accepted windows this job's own window set names, for the media request that rebuilds it.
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

        //◆ This prefix's own BrowserFrames-origin, Missing-kind gap extents, which is exactly what
        //◆  ProcessVideoRequest.Losses means and no more: no window filter is applied here, and an unestablished
        //◆  origin or a non-Missing kind is left in the gap rows for assessment rather than passed as loss.
        //◇ The window interval judgment belongs to the frame disclosure, under its existing domain and tick rule;
        //◇ selecting twice would put that one rule in two owners.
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

        //◆ The latest accepted progress of that exact job, or null where this prefix holds none.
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

        //◆ Whether a retained still names that exact frame. A still is a shared consumer of the same bytes, so
        //◆  its frame is never reclaimed however complete the video job that also used it is.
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

        //◆ Any accepted row occupies the frame key, including a historical failed-removal observation.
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

        //◆ One frame is the same as another only by its own identity and relative path.
        private static bool SameFrame(FrameReference held, FrameReference asked)
        {
            return string.Equals(held.Identity, asked.Identity, StringComparison.Ordinal)
                && string.Equals(held.RelativePath, asked.RelativePath, StringComparison.Ordinal);
        }

        //◆ Whether the copy's own prefix is the exact one this call asked for: the same stream, source, end,
        //◆  last sequence and chain digest. Only the read root may differ, which is what a copy is.
        private static bool SamePrefix(RecordPrefix copied, RecordPrefix asked)
        {
            if (asked == null) return copied == null;
            return copied != null && copied.Stream == asked.Stream && copied.End == asked.End
                && copied.LastSequence == asked.LastSequence
                && string.Equals(copied.SourceId, asked.SourceId, StringComparison.Ordinal)
                && string.Equals(copied.ChainDigest, asked.ChainDigest, StringComparison.Ordinal);
        }

        //◆ A rejected append, reported as its own standing; null means the record accepted it. An Existing
        //◆  answer is accepted as committed, so an exact retry converges instead of appending twice.
        private ReconcileAnswer Append(FactWriteAnswer appended, string what)
        {
            if (appended == null)
                return Answer(ReconcileStatus.Unavailable, true, "this execution's record gave no answer for "
                    + what);
            //◇ The record's own status and fault travel in the reason, so a refusal names which prerequisite
            //◇ it was rather than only which step refused.
            if (appended.Status != FactWriteStatus.Committed && appended.Status != FactWriteStatus.Existing)
                return Answer(ReportedWrite(appended.Status), true,
                    what + " was not accepted by its own record: " + appended.Status + "/" + appended.Fault);
            return null;
        }

        //◆ One arm of this execution's recovery is still owed, named as the exact obligation it is. The course
        //◆  stays retained for every owed arm this pass can still take itself, so the native custody it holds
        //◆  is disclosed alongside rather than closed by a pending answer. An accepted materialization arm on
        //◆  a course this writer handed over itself is the one exception, and it is released at that pass's
        //◆  own boundary, which no pending ANSWER does.
        private static ReconcileAnswer Pending(ReconcilePending owed, string reason)
        {
            return new ReconcileAnswer(ReconcileStatus.Pending,
                ImmutableArray.Create(owed, ReconcilePending.NativeCustodyOwed), true, reason);
        }

        //◆ That SAME owed obligation, reported as work THIS pass cannot advance: what it waits on is outside the
        //◆  pass — a cause only a producer records, or another holder of an input file. The owed set and the
        //◆  retained custody are stated exactly as a pending answer states them, so the public record stays
        //◆  Owed and nothing is invented for it. It is no claim that the obligation is permanent: a blocked
        //◆  answer appends nothing, so a later authorized pass takes the same arm from the durable facts.
        //◇ The caller classifies on the named owed set beside this status, never on the reason text: a status
        //◇ alone cannot say whether an unavailable answer is a transient one or a durably blocked obligation.
        private static ReconcileAnswer Blocked(ReconcilePending owed, string reason)
        {
            return new ReconcileAnswer(ReconcileStatus.Unavailable,
                ImmutableArray.Create(owed, ReconcilePending.NativeCustodyOwed), true, reason);
        }

        //◆ A stable identity for a fact this recovery authors, derived from the execution it belongs to, so an
        //◆  exact retry authors the same identity and the record answers Existing instead of appending twice.
        private static string Identity(string what, ExecutionBinding binding)
        {
            return "recovered-" + what + "-" + binding.ExecutionId;
        }

        //◆ The observation this worker stamps on a fact IT authors: one reading of the host clock, in this
        //◆  worker's own configured clock domain. A fact recovered from the record keeps its original source
        //◆  observation verbatim; only a fact this pass itself establishes is stamped here.
        //◆ Null stays null: no reading was established, so no domain, tick or UTC is manufactured for it, and
        //◆  no raw process timestamp is reinterpreted as a coordinate in the original activation's domain.
        //◇ One reading per pass, taken once: a second read would stamp two facts of the same pass with two
        //◇ different instants without either being more true.
        private ObservationTime Stamp()
        {
            ClockReading reading = _observation.ReadClock();
            return reading == null ? null : reading.Observed;
        }

        //◆ A media answer's own standing as its own name. The names are written out because a kind of this
        //◆  profile may not ask an enum to format itself, and a reason a caller reads should say the standing
        //◆  the surface itself declares rather than a number.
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

        //◆ The actual reason a deferral deferred, so an unchanged wait is meaningful rather than generic.
        private static string PendingName(VideoPendingReason reason)
        {
            if (reason == VideoPendingReason.Cpu) return "Pending for processor capacity";
            if (reason == VideoPendingReason.Disk) return "Pending for disk capacity";
            if (reason == VideoPendingReason.EncoderBusy) return "Pending because its encoder is busy";
            if (reason == VideoPendingReason.Sharing) return "Pending on a sharing conflict";
            if (reason == VideoPendingReason.IoFailure) return "Pending after an input or output failure";
            if (reason == VideoPendingReason.NativeTail) return "Pending on its own retained native tail";
            if (reason == VideoPendingReason.Unknown) return "Pending for an unestablished reason";
            //◆ This attempt's own session, and nothing else: the JOB is still pending and nothing here says it
            //◆  ended or failed. It is the one reason a reader may read as "no attempt of it is acting now".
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
            return "Refused";
        }

        //◆ The qualifier's own typed refusal, so an unqualifiable candidate records what was actually wrong with
        //◆  it instead of a healthy-looking default.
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

        //◆ This execution's frozen video specification and capture terms, or null where its activation froze no
        //◆  policy: the media surface then decides from an absent term rather than an invented one.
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

        //◆ The position of that exact command reference among the ones this walk has seen, or -1.
        private static int IndexOfCommand(CommandReference[] references, int count, CommandReference asked)
        {
            for (int i = 0; i < count; i++) if (SameCommand(references[i], asked)) return i;
            return -1;
        }

        //◆ One command is the same as another only by its own exact execution, admission and sequence; no
        //◆  nearest or newest reference is ever treated as it.
        private static bool SameCommand(CommandReference held, CommandReference asked)
        {
            return held != null && asked != null && held.Sequence == asked.Sequence
                && string.Equals(held.AdmissionId, asked.AdmissionId, StringComparison.Ordinal)
                && string.Equals(held.ExecutionId, asked.ExecutionId, StringComparison.Ordinal);
        }

        //◆ The latest accepted state of that exact named reference, or null where this prefix holds none.
        private static OutcomeCommand LatestOf(CommandReference[] references, OutcomeCommand[] latest, int count,
            CommandReference asked)
        {
            int at = IndexOfCommand(references, count, asked);
            return at < 0 ? null : latest[at];
        }

        //◆ The admitted frontier: the admitted command of greatest sequence, answered as its own latest accepted
        //◆  state. Null is the proven absence of any admitted command in a fully read prefix.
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

        //◆ A succeeded session end whose own session identity and occurrence match that exact probe's session.
        //◆  No last or global end is accepted for a different session.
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

        //◆ Whether a discovered prefix is this exact execution's own: the same root, execution and activation
        //◆  the accepted open established. A null prefix is lazy absence and is left to its own branch.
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

        //◆ Whether this closed capture's own window set names that exact window.
        private static bool Names(ImmutableArray<string> windowIds, string windowId)
        {
            for (int i = 0; i < windowIds.Length; i++)
                if (string.Equals(windowIds[i], windowId, StringComparison.Ordinal)) return true;
            return false;
        }

        //◆ Whether this accepted prefix already holds that job durably, so an exact retry appends it once.
        private static bool AlreadyDurable(VideoJob[] jobs, int count, string jobId)
        {
            for (int i = 0; i < count; i++)
                if (jobs[i] != null && string.Equals(jobs[i].JobId, jobId, StringComparison.Ordinal)) return true;
            return false;
        }

        //◆ Exactly the rows one walk actually filled, copied into their own fresh fixed-size array. The walk's
        //◆  array is sized from the prefix's own declared row count, so the tail of it holds nothing.
        private static ImmutableArray<T> Exact<T>(T[] filled, int count)
        {
            var exact = new T[count];
            for (int i = 0; i < count; i++) exact[i] = filled[i];
            return ImmutableArray.Create(exact);
        }

        //◆ A read standing other than the accepted end, reported as this operation's standing of the same name.
        private static ReconcileStatus ReportedRead(RecordReadStatus status)
        {
            if (status == RecordReadStatus.Refused) return ReconcileStatus.Refused;
            if (status == RecordReadStatus.Expired) return ReconcileStatus.Expired;
            if (status == RecordReadStatus.Cancelled) return ReconcileStatus.Cancelled;
            return ReconcileStatus.Unavailable;
        }

        //◆ A rejected job append, reported as this operation's standing of the same name.
        private static ReconcileStatus ReportedWrite(FactWriteStatus status)
        {
            if (status == FactWriteStatus.Refused || status == FactWriteStatus.Conflict)
                return ReconcileStatus.Refused;
            if (status == FactWriteStatus.Expired) return ReconcileStatus.Expired;
            if (status == FactWriteStatus.Cancelled) return ReconcileStatus.Cancelled;
            return ReconcileStatus.Unavailable;
        }

        //◆ The bindings of the courses actually retained now: only a course that Retain holds and no confirmed
        //◆  Close has removed appears here.
        public ImmutableArray<ExecutionBinding> ReadRetainedBindings()
        {
            return _custody.ReadBindings();
        }

        //◆ Ask every retained course to Close and clear custody only where that exact owner's answer actually
        //◆  observed both streams closed. One course's unfinished native ownership never stops another's close,
        //◆  so an independently healthy course still retires in the same pass.
        //◆ Outcomes: Settled means no retained course remains. Pending with NativeCustodyOwed discloses that at
        //◆  least one course is still held; a lapsed cut or a withdrawn caller never converts that into Settled,
        //◆  and a later Retire answers Settled once those closes actually end.
        //◆ Unavailable with CleanupOwed is the opposite disclosure: every course did close, and a frame sweep
        //◆  this process can never safely establish was withheld on at least one of them. It is this
        //◆  retirement's own residue, never owed native custody, and no later Retire turns it into Settled.
        //◆ The global encoder and qualifier retirements ARE asked here, first, and an unretired answer from
        //◆  either keeps this retirement owed. Settled therefore states that both of those owners answered
        //◆  Retired and that no record course, owed read cursor or held media attempt remains.
        //◆ Owed: the file tails. Nothing here claims every native owner of this host has ended.
        //◆ Admission closes first, so no further recovery pass opens a course or a cursor while this retirement
        //◆  runs. Every retained course's own owed cursor is asked again before its streams are, and a cursor
        //◆  whose close is still not observed Retired keeps its course held however the streams answered.
        //◇ Closing a handle this component already holds is its owned cleanup, so the pass is not skipped once
        //◇ the cut has ended; the cut is handed to each course, which bounds its own waits with it. Every close
        //◇ is asked outside the custody's own gate, so one stalled cursor never blocks another execution.
        public ReconcileAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            _custody.CloseAdmission();
            ImmutableArray<ExecutionBinding> retained = _custody.ReadBindings();
            bool owed = false;
            bool mediaFailed = false;
            //◇ The encoder owns work that reads this execution's own inputs and writes its own outputs, so the
            //◇ record close follows it. This is the ONLY place that global retirement belongs; no job pass asks.
            VideoRetirement videoEnded = _videoRetirement.Retire(cut, cancellation);
            mediaFailed = videoEnded?.Status == VideoRetirementStatus.Failed;
            if (!mediaFailed && videoEnded?.Status != VideoRetirementStatus.Retired) owed = true;
            //◆ From the first call no new decode starts.
            QualificationRetirement qualificationEnded = _qualificationRetirement.Retire(cut, cancellation);
            if (qualificationEnded == QualificationRetirement.Failed) mediaFailed = true;
            else if (qualificationEnded != QualificationRetirement.Retired) owed = true;
            //◆ Whole-execution frame cleanup belongs HERE and only here, because this is the one place a prior
            //◆  native retirement of both dependent owners is actually established. An owed retirement from
            //◆  either of them removes nothing: doubt never deletes.
            bool retiredOwners = !owed && !mediaFailed;
            for (int i = 0; i < retained.Length; i++)
            {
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
            if (_custody.CleanupWithheld)
                return new ReconcileAnswer(ReconcileStatus.Unavailable,
                    ImmutableArray.Create(ReconcilePending.CleanupOwed), false,
                    "record custody closed with frame cleanup withheld");
            return Answer(ReconcileStatus.Settled, false, "no record course or owed read cursor remains retained");
        }

        //◆ Remove this execution's unpromised temporary frames, once and only inside retirement.
        //◆ Scope, exactly: ONE additional forward walk of this execution's whole accepted Evidence prefix, here
        //◆  in retirement and nowhere else, to build its promised membership locally and hand it to the cleanup
        //◆  port. The set is built, used and dropped inside this call. Nothing is kept for another binding,
        //◆  another pass or another retirement, and no catalog or reservation of membership exists.
        //◆ Every prerequisite must hold or NOTHING is removed: both dependent native owners already answered
        //◆  Retired (the caller's own gate), this course's own pass slot is claimable so no pass, cursor or
        //◆  media attempt of it is in flight, its accepted activation is known and froze a usable frame
        //◆  bound, its source pair reads, its Evidence prefix exists, the walk reaches its accepted END, and
        //◆  that walk actually observed a capture closure. Closed admission alone is NOT one of these: it
        //◆  stops new passes and does not end a pass already running, which is why the slot is claimed here
        //◆  too.
        //◆ A missing prerequisite takes one of THREE answers, decided by two questions: could a later
        //◆  retirement still establish it, and is the sweep this process's own obligation at all.
        //◆   Still establishable stays OWED and is asked again: an unreturned cursor close, a Busy read or
        //◆    fault, a lapsed cut, a slot another pass of this course holds, a walk that stopped short with
        //◆    nothing unsafe established.
        //◆   Never establishable AND this owner's own WITHHOLDS the deletion and discloses CleanupOwed, while
        //◆    the course still takes its own Close: an unsafe or changed accepted source, an opened course
        //◆    that established no activation or froze no usable frame bound, and a walk whose own standing,
        //◆    fault or overflowed membership leaves the promised set unsafe or incomplete. Holding one for a
        //◆    prerequisite that cannot arrive would keep its record streams open for ever.
        //◆   No obligation of this process at all sweeps nothing and claims nothing, so its Close proceeds
        //◆    with no debt disclosed: a course it never opened, a source read answering NoActivation or
        //◆    Absent, a Read pair whose Evidence is stated missing, and a walk that reached its accepted END
        //◆    having observed no capture closure. Every OTHER unread or absent pair stays owed above.
        //◆ The promised set is every frame of every accepted window plus every frame a retained still names, so
        //◆  a frame this prefix promises anywhere survives.
        //◆ The port owns what it deletes and never an execution folder; this caller owns only the exact set.
        //◇ The walk's own cursor is held in this course's custody and released only on an observed close, on the
        //◇ same terms as a pass's. The original retirement cut is handed down unchanged, so cleanup inherits the
        //◇ caller's bound rather than opening a new one, and a cursor still owed keeps this binding retained for
        //◇ a later retirement to ask again.
        private bool Cleaned(ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            IRecordControl control;
            IRecordCommands commands;
            IRecordWork work;
            if (!_custody.TryRead(binding, out control, out commands, out work)) return false;
            //◆ One own state check that no pass of this course is acting, since closed admission does not end
            //◆  one. The slot is released in every exit below.
            if (_custody.CleanupIsWithheld(binding, control, false)) return true;
            if (!_custody.TryReserveCleanup(binding, control)) return false;
            try
            {
                RecordOpenAnswer opened;
                //◆ Never opened. Retain precedes Open, so this course's own Open was refused or answered
                //◆  nothing, and no activation, promised membership or media work of that execution was ever
                //◆  this process's. There is no obligation here to owe or to withhold: its own Close proceeds
                //◆  and nothing is claimed for it. A refusal is the routine answer while another writer is
                //◆  still live, and that writer owns its frames; whichever pass does open the course sweeps
                //◆  them.
                if (!_custody.TryReadAcceptedOpen(binding, control, out opened))
                    return true;
                //◆ Opened, yet the course established no activation. This is NOT the case above: the record
                //◆  takes the Commands exclusion before answering, so this process holds that course and no
                //◆  other writer can sweep that execution, while without the activation neither the frozen
                //◆  frame bound nor the port's own subject exists. The sweep is this owner's and it cannot be
                //◆  established, so that debt is real and is disclosed rather than dropped.
                //◇ Reachable from the real record, not a fail-closed guard: its Open answers with whatever
                //◇ its Commands scan found, including no activation row at all.
                //◇ Untested: this unit's own course double completes an Opened answer's activation from the
                //◇ binding it was asked about, so no case drives this arm. It stays conservative for that
                //◇ reason rather than being relaxed to match the arm above.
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
                //◆ The membership is bounded by this execution's OWN frozen maximum number of frames, which is
                //◆  the only established bound on how many frames its prefix can promise. A row count is not
                //◆  that bound: one window promises as many frames as it names.
                //◆ Without a usable frozen bound nothing is swept, and that is PERMANENT: the accepted
                //◆  activation is immutable and every later pass replays the same row, so this is never owed.
                //◆  The sweep is this owner's — the course is opened and its exclusion held — so the debt is
                //◆  disclosed and this course's own handles still close. No bound is invented, and no frame is
                //◆  declared absent from an activation that merely froze no terms.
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
                //◆ An unfinished walk, or one that never saw this execution's capture closure, states nothing
                //◆  about what was promised. Neither is an empty set and neither permits a deletion.
                //◆ A prefix that promises more frames than this execution's own frozen maximum allows leaves a
                //◆  membership this call cannot complete, and a short membership would delete real evidence, so
                //◆  that too sweeps nothing.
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

        //◆ Whether this frame can be part of a promised membership at all: a frame with no identity of its own
        //◆  names nothing the pool could retain by it.
        private static bool Promisable(FrameReference frame)
        {
            return frame != null && !string.IsNullOrEmpty(frame.Identity);
        }

        //◆ Whether the membership built so far already holds that exact frame, so each promised frame is named
        //◆  once however many windows and stills promise it.
        private static bool AlreadyPromised(FrameReference[] membership, int held, FrameReference frame)
        {
            for (int i = 0; i < held; i++) if (SameFrame(membership[i], frame)) return true;
            return false;
        }


        //◆ Hand back this execution's one canonical course, constructing and retaining one only when none is
        //◆  held yet. Retain always precedes Open, so a bounded or failing return can never leave an opened
        //◆  native holding that nothing retains.
        //◆ contended says a course for this execution is held under another activation: that owner keeps it, and
        //◆  this caller opens nothing. A constructed course that custody did not take is dropped unopened, which
        //◆  holds nothing, because construction itself acquires no native resource.
        //◇ Retain is void and the first caller for an execution wins, so the canonical offers are read back from
        //◇ custody afterwards rather than assumed to be the ones just constructed.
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
            //◆ A course constructed after retirement closed admission is never retained, so this late caller is
            //◆  told the execution is unavailable to it and drops that unopened course, which holds nothing.
            if (!_custody.Retain(binding, made, madeCommands, madeWork))
            {
                contended = true;
                return false;
            }
            if (_custody.TryRead(binding, out control, out commands, out work)) return true;
            contended = true;
            return false;
        }

        //◆ The course's own open standing, reported as this operation's standing of the same name; an opened
        //◆  course is never routed here.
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

        //◆ The two arms whose own facts make this pass's end a lawful tenure boundary, named as the branch each
        //◆  one actually is rather than as the owed enum they share with arms that must keep their course.
        //◆  CapturedClosure is the recovered capture closure this pass itself appended over membership the
        //◆  Evidence fold had already closed, so the work that follows it is finite and attributable.
        //◆  MaterializationPending is established job membership whose accepted materialization no holder of
        //◆  this record writer advances, which may stay pending across passes with nothing new appended.
        //◆ Membership that is NOT established is neither of them: a later pass of this same tenure could still
        //◆  establish it, so closing and replaying a prefix for it buys nothing.
        private enum ReleasableArm { None, CapturedClosure, MaterializationPending }

        //◆ What one pass established about its OWN tenure, carried through the arms that establish it so the
        //◆  boundary reads the actual branch and the actual recovered identity instead of the answer's text or
        //◆  its owed enum. It is created per pass, lives only for it, and starts claiming nothing, so every
        //◆  early return of every arm is covered by construction rather than by threading.
        //◇ Held is the course this entry holds NOW: a boundary that gave the entry its next course moves it, so
        //◇ the pass slot is released on the control custody actually has.
        private sealed class PassTenure
        {
            internal PassTenure(IRecordControl control) { Held = control; }

            internal IRecordControl Held { get; set; }
            internal bool RecoveredHandoff { get; set; }
            internal ReleasableArm Arm { get; set; }
        }

        //◆ Exactly what the one Evidence walk of this pass folded, carried together so the arms above it take
        //◆  one argument instead of eleven and no arm can be handed one fold's rows with another's counts.
        //◆ It is no inventory, index or catalog: it holds the rows that one forward walk actually read, lives
        //◆  only for this pass, and is never consulted again or kept across one.
        //◇ CaptureClosed is null where no Evidence prefix was established at all, and false where the walk
        //◇ reached its accepted end and found no closure. An absence is never read as a healthy empty capture.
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
            //◆ One coverage per diagnostics identity this prefix actually holds, each from its own latest row.
            internal ImmutableArray<UnassignedDiagnosticCoverage> Diagnostics { get; }
            internal long? ResourceSamples { get; }
            internal bool? CaptureClosed { get; }
            //◆ The jobs this pass derived from the closed capture through the shared pure union.
            internal ImmutableArray<VideoJob> Rebuilt { get; }
            //◆ Whether this pass itself appended to Evidence, which is what stops it finalizing a prefix it
            //◆  has already grown past.
            internal bool Appended { get; }

            internal FoldedEvidence Deriving(ImmutableArray<VideoJob> rebuilt, bool appended)
            {
                return new FoldedEvidence(Windows, Jobs, Progress, Artifacts, Stills, Gaps, Absences, Diagnostics,
                    ResourceSamples, CaptureClosed, rebuilt, appended);
            }
        }

        //◆ Exactly what the one Commands walk of this pass folded, on the same terms as its Evidence twin: the
        //◆  compact per-command coverage, the lifecycle facts, and the terminal, finalization and publications
        //◆  this prefix already holds.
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
            //◆ The logical recording closure this prefix already holds, from whichever writer established it.
            internal RecordingClosure RecordingClosed { get; }
            //◆ The handoff this prefix already holds, from whichever writer bound it.
            internal HandoffFact Handoff { get; }
        }
    }
}

