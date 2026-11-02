//◆ Recover the actual accepted course, resume media, reclaim safely and finalize its exact source pair.
//◆ Best-known arts: idempotent recovery; functional outcome/completeness; explicit native ownership.
//◇ Minimal sufficiency: no browser replay, duplicate union, repeated per-key scans or persistent scheduler state.
using System;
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
        private readonly RecoveryCustody _custody;
        private readonly TimeProvider _time;

        //◆ Precondition: the seven collaborators this component's implemented operations actually reach are
        //◆  required here, because no truthful answer exists without them.
        //◆ Owed: the cleanup, media, qualification, completeness, process, observation and file surfaces, the
        //◆  publication destination and every operation that reaches them.
        //◇ Those parameters are deliberately not retained yet. A field nothing reads would claim a collaborator
        //◇ this component does not use, so each increment adds the one its own body actually calls.
        internal ExecutionRecovery(StorageRoot root,
            IRecordCourseFactory courses,
            IRecordRead read,
            IExecutionOutcomeRules outcomes,
            IWindowUnion union,
            ITemporaryFrameCleanup cleanup,
            IVideoProcessing video,
            IVideoRetirement videoRetirement,
            IRepresentationQualification qualifier, IQualificationRetirement qualificationRetirement,
            IEvidenceCompleteness completeness, IOwnedProcessControl processes, IOwnedProcessRead processRead,
            IHostObservation observation, IWorkFiles files, RecoveryCustody custody,
            string publicationDestination, TimeProvider time)
        {
            if (root == null) throw new ArgumentNullException("root");
            if (courses == null) throw new ArgumentNullException("courses");
            if (read == null) throw new ArgumentNullException("read");
            if (outcomes == null) throw new ArgumentNullException("outcomes");
            if (union == null) throw new ArgumentNullException("union");
            if (custody == null) throw new ArgumentNullException("custody");
            if (time == null) throw new ArgumentNullException("time");
            _root = root;
            _courses = courses;
            _read = read;
            _outcomes = outcomes;
            _union = union;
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
        //◆ NativeCustodyOwed is true from the moment this execution's course is retained until a Close has
        //◆  actually observed both streams closed, so a failed Open still leaves its custody disclosed.
        //◆ Owed: classifying an opened course's accepted facts. That branch throws rather than answering, so no
        //◆  caller can read an unfinished classification as a settled or pending recovery.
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
            try
            {
                return Pass(request.Binding, control, work, cut, cancellation);
            }
            finally
            {
                _custody.ReleasePass(request.Binding, control);
            }
        }

        //◆ One recovery pass of this course: resume the open it already accepted or perform that one open, then
        //◆  discover its actual accepted prefix pair and fold the evidence.
        //◆ The record refuses a second open of an already opened course, so the accepted open standing is kept
        //◆  and reused; this never asks the record to open the same course twice.
        private ReconcileAnswer Pass(ExecutionBinding binding, IRecordControl control, IRecordWork work,
            MonotonicCut cut, CancellationToken cancellation)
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
            return Classified(binding, control, work, opened, cut, cancellation);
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
        //◆ An exact retry converges: a job this prefix already holds durably is not appended again, and the
        //◆  record's own Existing answer is accepted as committed.
        //◇ One fact is requested per page, so no page allocates the whole prefix. The window and job references
        //◇ this fold keeps still grow with the accepted row count, bounded only by that prefix's own
        //◇ LastSequence; no quota, cache or row cap is invented to hide that, and the actual cost is measured
        //◇ against a real record rather than assumed here.
        private ReconcileAnswer Classified(ExecutionBinding binding, IRecordControl control, IRecordWork work,
            RecordOpenAnswer opened, MonotonicCut cut, CancellationToken cancellation)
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
                return RemainingRecovery(binding, control, work, opened, sources,
                    default(ImmutableArray<VideoJob>), cut, cancellation);
            long rows = sources.Evidence.LastSequence + 1;
            if (rows < 1 || rows > int.MaxValue)
                return Answer(ReconcileStatus.Unavailable, true,
                    "this execution's accepted evidence prefix declares more rows than one fold can hold");
            int capacity = (int)rows;
            var windows = new WindowFact[capacity];
            var durable = new string[capacity];
            int held = 0;
            int durableHeld = 0;
            CaptureClosure closed = null;
            IEvidenceFactReader cursor;
            RecordReadStatus opening = _read.OpenEvidence(_root, sources.Evidence, out cursor, cut, cancellation);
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
                            durable[durableHeld] = row.Job.JobId;
                            durableHeld++;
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
            if (closed == null || closed.WindowIds.IsDefault)
                return RemainingRecovery(binding, control, work, opened, sources,
                    default(ImmutableArray<VideoJob>), cut, cancellation);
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
                return RemainingRecovery(binding, control, work, opened, sources,
                    default(ImmutableArray<VideoJob>), cut, cancellation);
            var exact = new WindowFact[chose];
            for (int i = 0; i < chose; i++) exact[i] = selected[i];
            ImmutableArray<VideoJob> jobs = _union.Merge(ImmutableArray.Create(exact));
            if (jobs.IsDefault)
                return RemainingRecovery(binding, control, work, opened, sources,
                    default(ImmutableArray<VideoJob>), cut, cancellation);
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
            }
            return RemainingRecovery(binding, control, work, opened, sources, jobs, cut, cancellation);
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
            ImmutableArray<VideoJob> rebuiltJobs, MonotonicCut cut, CancellationToken cancellation)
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
            int distinct = 0;
            CommandOutcomeSummary summary = new CommandOutcomeSummary(0, false, 0);
            TerminalSnapshot acceptedTerminal = null;
            LifecycleFact cause = null;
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
                        if (row.Lifecycle != null && cause == null) cause = row.Lifecycle;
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
            //◆ An accepted terminal already stands: it is preserved and this pass proposes nothing over it.
            if (acceptedTerminal != null)
                return Owed(rebuiltJobs, "this execution's accepted terminal already stands and is preserved");
            OutcomeCommand frontier = FinalAdmitted(references, latest, admitted, distinct);
            OutcomeCommand prior;
            OutcomeCommand sessionEnd = null;
            if (cause != null && cause.Command != null)
            {
                //◆ The cause positively names a command, so only that exact reference answers. A fully read
                //◆  prefix that does not hold it leaves the cause genuinely unestablished.
                prior = LatestOf(references, latest, distinct, cause.Command);
                if (prior == null)
                    return Answer(ReconcileStatus.Unavailable, true,
                        "this execution's recorded cause names a command its own accepted prefix does not hold");
                sessionEnd = SucceededSessionEnd(latest, distinct, prior.Session);
            }
            else
            {
                prior = frontier;
                sessionEnd = prior != null ? SucceededSessionEnd(latest, distinct, prior.Session) : null;
            }
            ExecutionDecision decision = _outcomes.Propose(new OutcomeFacts(summary, prior, sessionEnd, null,
                frontier != null ? frontier.Command.Sequence : 0L,
                opened.Activation != null && opened.Activation.Settings != null
                    ? opened.Activation.Settings.SoftFailureMaximum : 0),
                null, cause);
            if (decision == null)
                return Answer(ReconcileStatus.Unavailable, true,
                    "this execution's outcome policy proposed nothing for its accepted facts");
            //◆ Only a cause this record actually holds is appended, with the policy's own proposed terminal; a
            //◆  pass with no recorded cause proposes no lifecycle of its own.
            if (cause != null)
            {
                CutEnd ending = End(cut, cancellation);
                if (ending != CutEnd.None)
                    return Answer(ending == CutEnd.Expired ? ReconcileStatus.Expired : ReconcileStatus.Cancelled,
                        true, "this execution's proposed outcome was not appended: the cut ended first");
                FactWriteAnswer appended = work.RecordRecoveredLifecycle(cause, decision.Terminal, cut,
                    cancellation);
                if (appended == null)
                    return Answer(ReconcileStatus.Unavailable, true,
                        "this execution's record gave no answer for its recovered lifecycle");
                if (appended.Status != FactWriteStatus.Committed && appended.Status != FactWriteStatus.Existing)
                    return Answer(ReportedWrite(appended.Status), true,
                        "this execution's recovered lifecycle was not accepted by its own record");
            }
            return Owed(rebuiltJobs, "this execution's outcome is settled from its own accepted facts");
        }

        //◆ Owed: evidence completeness, finalization, configured publication and media resume for this
        //◆  execution. Reaching it throws, so the facts this pass did settle are never reported as a settled or
        //◆  pending recovery, and the course stays retained so Retire still closes exactly what was opened.
        private ReconcileAnswer Owed(ImmutableArray<VideoJob> rebuiltJobs, string settled)
        { throw new System.NotImplementedException(); }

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
        private static bool AlreadyDurable(string[] jobIds, int count, string jobId)
        {
            for (int i = 0; i < count; i++)
                if (string.Equals(jobIds[i], jobId, StringComparison.Ordinal)) return true;
            return false;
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

        //◆ The bindings of the courses actually retained now. It is neither discovered history nor a scheduler
        //◆  registry: only a course that Retain holds and no confirmed Close has removed appears here.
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
        //◆ Owed: retiring the media, qualification and file tails. Settled here states only that no record
        //◆  course and no owed read cursor remains retained, never that every native owner of this execution
        //◆  has ended.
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
                RecordCloseAnswer observed = control.Close(cut, cancellation);
                if (!_custody.ConfirmRetired(retained[i], control, observed)) owed = true;
            }
            if (owed)
                return new ReconcileAnswer(ReconcileStatus.Pending,
                    ImmutableArray.Create(ReconcilePending.NativeCustodyOwed), true,
                    "at least one retained record course still owes a read cursor or an observed stream close");
            return Answer(ReconcileStatus.Settled, false, "no record course or owed read cursor remains retained");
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
    }
}

