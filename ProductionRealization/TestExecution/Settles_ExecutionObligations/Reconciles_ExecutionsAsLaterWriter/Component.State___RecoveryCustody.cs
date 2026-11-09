//◆ Retain only the actual record courses whose native custody has not retired.
//◆ Best-known arts: linear resource ownership; explicit state transitions; independent consistency boundaries.
//◇ Minimal sufficiency: unfinished owners only, with no discovered job history or scheduler registry.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    //◆ State: one private gate guards the held list; every member answers at once and performs no IO, Clock or
    //◆  Close call of its own. Lifetime/protocol owns asking Open or Close; this type only keeps what Retain was
    //◆  given and validates the already observed RecordCloseAnswer.
    internal sealed class RecoveryCustody
    {
        private readonly object _gate = new object();
        private readonly List<Held> _held = new List<Held>();
        //◆ Set once at retirement so no further recovery pass is admitted, which stops a native open and a
        //◆  cursor alike. It exists only for that actual lifetime fact; a pass or cursor already held keeps its
        //◆  custody across it.
        private bool _admissionClosed;
        private bool _cleanupWithheld;

        internal bool CleanupWithheld
        {
            get { lock (_gate) { return _cleanupWithheld; } }
        }

        //◆ Keep these actual offers before opening; a bounded return never abandons or rebinds their native holdings.
        //◆ The first Retain for an execution wins: an exact retry leaves the original offers unreplaced, and a
        //◆  foreign activation for the same execution cannot rebind the slot it already holds.
        //◆ False only once retirement closed admission: no execution gains custody here after that, so a course
        //◆  constructed by a caller that arrived too late is never retained and never appears as unclosed work.
        //◇ The admission decision is taken inside this same gate as the add, so a retirement running beside a
        //◇ late caller cannot leave one newly held course behind it. No IO happens under the gate.
        internal bool Retain(ExecutionBinding binding, IRecordControl control, IRecordCommands commands,
            IRecordWork work)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            if (control == null) throw new ArgumentNullException(nameof(control));
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            if (work == null) throw new ArgumentNullException(nameof(work));
            lock (_gate)
            {
                if (_admissionClosed) return false;
                for (int i = 0; i < _held.Count; i++)
                    if (SameExecution(_held[i].Binding, binding)) return true;
                _held.Add(new Held(binding, control, commands, work));
            }
            return true;
        }

        //◆ The offers held for this exact binding only; a foreign activation of the same execution id never
        //◆  reads another owner's held control, commands or work.
        internal bool TryRead(ExecutionBinding binding, out IRecordControl control, out IRecordCommands commands,
            out IRecordWork work)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    if (!Same(_held[i].Binding, binding)) continue;
                    control = _held[i].Control;
                    commands = _held[i].Commands;
                    work = _held[i].Work;
                    return true;
                }
            }
            control = null;
            commands = null;
            work = null;
            return false;
        }

        //◆ The immutable bindings of every actually unclosed native course; no discovered job or finished
        //◆  execution ever widens this list beyond what Retain actually holds.
        internal ImmutableArray<ExecutionBinding> ReadBindings()
        {
            lock (_gate)
            {
                var bindings = new ExecutionBinding[_held.Count];
                for (int i = 0; i < _held.Count; i++) bindings[i] = _held[i].Binding;
                return ImmutableArray.Create(bindings);
            }
        }

        //◆ Claim this exact held course's one recovery pass, before any native open or cursor on it, so nothing
        //◆  native can be started that this custody has not already reserved a place for.
        //◆ Refuses when the course is not held, when a pass of it is already in flight, or once retirement
        //◆  closed admission. A refusal is the honest answer to a competing pass of the same course; it never
        //◆  displaces the pass already running.
        internal bool TryReservePass(ExecutionBinding binding, IRecordControl control)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            if (control == null) throw new ArgumentNullException(nameof(control));
            lock (_gate)
            {
                if (_admissionClosed) return false;
                for (int i = 0; i < _held.Count; i++)
                {
                    if (!Same(_held[i].Binding, binding) || !ReferenceEquals(_held[i].Control, control)) continue;
                    //◆ A cursor this course still owes a close for blocks the next pass just as an in-flight one
                    //◆  does. Refusing here, before any native work, is what keeps that owed cursor the only one:
                    //◆  a pass admitted past it would open a second cursor it could not then be given.
                    if (_held[i].PassReserved || _held[i].Cursor != null
                        || _held[i].CommandCursor != null) return false;
                    _held[i] = _held[i].Reserving(true);
                    return true;
                }
            }
            return false;
        }

        //◆ Claim this held course's own pass slot for retirement's own work, on the same terms as a pass except
        //◆  that closed admission does not refuse it: closing admission stops a NEW pass from starting and does
        //◆  not end one already running, so retirement must still claim this slot rather than assume it.
        //◆ Refuses while a pass is in flight or either cursor still owes a close.
        //◆ After both media owners retire, clears only this course's attempt and reserves its pass.
        //◇ It performs no IO and decides nothing about what retirement then does; it only establishes that no
        //◇ other work of this exact course is acting while that work runs.
        internal bool TryReserveCleanup(ExecutionBinding binding, IRecordControl control)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            if (control == null) throw new ArgumentNullException(nameof(control));
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    if (!Same(_held[i].Binding, binding) || !ReferenceEquals(_held[i].Control, control)) continue;
                    if (_held[i].PassReserved || _held[i].Cursor != null || _held[i].CommandCursor != null) return false;
                    _held[i] = _held[i].Attempting(null).Reserving(true);
                    return true;
                }
            }
            return false;
        }

        internal bool CleanupIsWithheld(ExecutionBinding binding, IRecordControl control, bool withhold)
        {
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    Held course = _held[i];
                    if (!Same(course.Binding, binding) || !ReferenceEquals(course.Control, control)) continue;
                    if (withhold && !course.Withheld) _held[i] = course.Withholding();
                    return course.Withheld || withhold;
                }
                return false;
            }
        }

        internal RecordPrefix KeepCleanupPrefix(ExecutionBinding binding, IRecordControl control, RecordPrefix prefix)
        {
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    Held course = _held[i];
                    if (!Same(course.Binding, binding) || !ReferenceEquals(course.Control, control)) continue;
                    if (!course.PassReserved) return null;
                    if (course.CleanupPrefix != null || prefix == null) return course.CleanupPrefix;
                    _held[i] = course.BindingCleanupPrefix(prefix);
                    return prefix;
                }
            }
            return null;
        }

        //◆ End this course's pass. An owed cursor is tracked separately and keeps its own custody, so releasing
        //◆  the pass never releases a cursor whose close was not observed.
        internal void ReleasePass(ExecutionBinding binding, IRecordControl control)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            if (control == null) throw new ArgumentNullException(nameof(control));
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    if (!Same(_held[i].Binding, binding) || !ReferenceEquals(_held[i].Control, control)) continue;
                    _held[i] = _held[i].Reserving(false);
                    return;
                }
            }
        }

        //◆ Keep the standing of the one native open this course actually accepted, so a later pass resumes that
        //◆  same open instead of asking the record to open an already opened course again.
        //◆ The first accepted open wins: a repeat never replaces the activation and prefix already established.
        internal void AcceptOpen(ExecutionBinding binding, IRecordControl control, RecordOpenAnswer opened)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            if (control == null) throw new ArgumentNullException(nameof(control));
            if (opened == null) throw new ArgumentNullException(nameof(opened));
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    if (!Same(_held[i].Binding, binding) || !ReferenceEquals(_held[i].Control, control)) continue;
                    if (_held[i].Opened != null) return;
                    _held[i] = _held[i].Accepting(opened);
                    return;
                }
            }
        }

        //◆ The open standing this course already accepted, or false when it has never been opened.
        internal bool TryReadAcceptedOpen(ExecutionBinding binding, IRecordControl control,
            out RecordOpenAnswer opened)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            if (control == null) throw new ArgumentNullException(nameof(control));
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    if (!Same(_held[i].Binding, binding) || !ReferenceEquals(_held[i].Control, control)) continue;
                    if (_held[i].Opened == null) break;
                    opened = _held[i].Opened;
                    return true;
                }
            }
            opened = null;
            return false;
        }

        //◆ Attach the actual cursor the reserving caller opened. It is admitted only into that caller's own
        //◆  reserved and still cursorless slot, so no real cursor can ever replace or discard another.
        //◆ A false answer means this custody did not take the cursor and its opener still owns closing it.
        internal bool TryHoldCursor(ExecutionBinding binding, IRecordControl control, IEvidenceFactReader cursor)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            if (control == null) throw new ArgumentNullException(nameof(control));
            if (cursor == null) throw new ArgumentNullException(nameof(cursor));
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    if (!Same(_held[i].Binding, binding) || !ReferenceEquals(_held[i].Control, control)) continue;
                    if (!_held[i].PassReserved || _held[i].Cursor != null) return false;
                    _held[i] = _held[i].Holding(cursor);
                    return true;
                }
            }
            return false;
        }

        //◆ The cursor this course still owes a close for, with its own control, so retirement can ask it again.
        internal bool TryReadOwedCursor(ExecutionBinding binding, out IRecordControl control,
            out IEvidenceFactReader cursor)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    if (!Same(_held[i].Binding, binding) || _held[i].Cursor == null) continue;
                    control = _held[i].Control;
                    cursor = _held[i].Cursor;
                    return true;
                }
            }
            control = null;
            cursor = null;
            return false;
        }

        //◆ Drop the cursor reference only on an actually observed Retired close of that exact cursor. Any other
        //◆  answer, including a failed or unreturned close, keeps that reference, so a stream that happened to
        //◆  close never discards an owned cursor.
        internal bool ReleaseCursor(ExecutionBinding binding, IRecordControl control, IEvidenceFactReader cursor,
            ReaderCloseAnswer observed)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            if (control == null) throw new ArgumentNullException(nameof(control));
            if (observed == null || observed.Status != ReaderCloseStatus.Retired) return false;
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    if (!Same(_held[i].Binding, binding) || !ReferenceEquals(_held[i].Control, control)) continue;
                    if (!ReferenceEquals(_held[i].Cursor, cursor)) return false;
                    _held[i] = _held[i].Holding(null);
                    return true;
                }
            }
            return false;
        }

        //◆ Attach the actual commands cursor the reserving caller opened, into its own slot of that caller's own
        //◆  reserved entry, on exactly the terms the evidence cursor is held on.
        internal bool TryHoldCommandCursor(ExecutionBinding binding, IRecordControl control,
            ICommandFactReader cursor)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            if (control == null) throw new ArgumentNullException(nameof(control));
            if (cursor == null) throw new ArgumentNullException(nameof(cursor));
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    if (!Same(_held[i].Binding, binding) || !ReferenceEquals(_held[i].Control, control)) continue;
                    if (!_held[i].PassReserved || _held[i].CommandCursor != null) return false;
                    _held[i] = _held[i].HoldingCommands(cursor);
                    return true;
                }
            }
            return false;
        }

        //◆ The commands cursor this course still owes a close for, with its own control, so retirement can ask
        //◆  it again.
        internal bool TryReadOwedCommandCursor(ExecutionBinding binding, out IRecordControl control,
            out ICommandFactReader cursor)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    if (!Same(_held[i].Binding, binding) || _held[i].CommandCursor == null) continue;
                    control = _held[i].Control;
                    cursor = _held[i].CommandCursor;
                    return true;
                }
            }
            control = null;
            cursor = null;
            return false;
        }

        //◆ Drop the commands cursor reference only on an actually observed Retired close of that exact cursor,
        //◆  on the same terms as the evidence one: any other answer keeps the reference.
        internal bool ReleaseCommandCursor(ExecutionBinding binding, IRecordControl control,
            ICommandFactReader cursor, ReaderCloseAnswer observed)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            if (control == null) throw new ArgumentNullException(nameof(control));
            if (observed == null || observed.Status != ReaderCloseStatus.Retired) return false;
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    if (!Same(_held[i].Binding, binding) || !ReferenceEquals(_held[i].Control, control)) continue;
                    if (!ReferenceEquals(_held[i].CommandCursor, cursor)) return false;
                    _held[i] = _held[i].HoldingCommands(null);
                    return true;
                }
            }
            return false;
        }

        //◆ Claim this course's one media attempt slot for that exact job, keeping the attempt key and the scratch
        //◆  destination this worker chose. A later pass of the same job is given back the SAME key and scratch, so
        //◆  the encoder resumes that one attempt on its own retained inputs instead of starting a second.
        //◆ False while the slot is held for a DIFFERENT job: one attempt acts at a time, and a job whose earlier
        //◆  attempt is still acting is never regrouped or re-encoded under a new key by this pass.
        //◇ One slot per held course, not an attempt history: it holds the one key a pass may still need and is
        //◇ dropped as soon as that job reaches a terminal observation, or as soon as that ATTEMPT's own native
        //◇ custody has ended with nothing of it retained.
        //◇ A pass given back no key derives the same one again: it is a function of this binding, this job and
        //◇ this worker process (MediaIdentity.Attempt), so a slot dropped between passes costs no identity.
        internal bool TryHoldAttempt(ExecutionBinding binding, IRecordControl control, string jobId,
            string attemptId, string scratch)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            if (control == null) throw new ArgumentNullException(nameof(control));
            if (string.IsNullOrEmpty(jobId)) throw new ArgumentException("one job names the attempt", "jobId");
            if (string.IsNullOrEmpty(attemptId))
                throw new ArgumentException("one attempt key is held", "attemptId");
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    if (!Same(_held[i].Binding, binding) || !ReferenceEquals(_held[i].Control, control)) continue;
                    MediaAttempt acting = _held[i].Attempt;
                    if (acting != null && !string.Equals(acting.JobId, jobId, StringComparison.Ordinal))
                        return false;
                    if (acting != null) return true;
                    _held[i] = _held[i].Attempting(new MediaAttempt(jobId, attemptId, scratch));
                    return true;
                }
            }
            return false;
        }

        //◆ The attempt key and scratch this course already holds for that exact job, or false where it holds none
        //◆  for it. A caller given false names a fresh attempt; a caller given true must reuse exactly these.
        internal bool TryReadAttempt(ExecutionBinding binding, string jobId, out string attemptId,
            out string scratch)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    if (!Same(_held[i].Binding, binding) || _held[i].Attempt == null) continue;
                    if (!string.Equals(_held[i].Attempt.JobId, jobId, StringComparison.Ordinal)) continue;
                    attemptId = _held[i].Attempt.AttemptId;
                    scratch = _held[i].Attempt.Scratch;
                    return true;
                }
            }
            attemptId = null;
            scratch = null;
            return false;
        }

        //◆ Keep the EXACT facts this attempt authored but has not had acknowledged: its qualified artifact and
        //◆  its terminal completion, as the immutable values they were first authored as.
        //◆ Why they are kept: the record keys an artifact by its own content identity and keeps one terminal
        //◆  slot per job, converging on an identical payload and CONFLICTING on any difference. A new
        //◆  observation is read once when the fact is first authored; a retry of that same fact must therefore
        //◆  submit the same payload, including its own Observed, rather than a newer instant under the same
        //◆  identity. Holding the two values is what makes that retry possible.
        //◇ This is the attempt slot this course already holds, carrying two more immutable values. It is no
        //◇ outbox, store, catalog or identity: one attempt's own pending pair, dropped with the slot.
        internal void RememberPending(ExecutionBinding binding, IRecordControl control, string jobId,
            QualifiedArtifact artifact, JobProgress completion)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            if (control == null) throw new ArgumentNullException(nameof(control));
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    if (!Same(_held[i].Binding, binding) || !ReferenceEquals(_held[i].Control, control)) continue;
                    MediaAttempt acting = _held[i].Attempt;
                    if (acting == null || !string.Equals(acting.JobId, jobId, StringComparison.Ordinal)) return;
                    _held[i] = _held[i].Attempting(new MediaAttempt(acting.JobId, acting.AttemptId,
                        acting.Scratch, artifact, completion));
                    return;
                }
            }
        }

        //◆ The exact terminal write and any artifact it needs. The caller retries them without reauthoring.
        internal bool TryReadPending(ExecutionBinding binding, string jobId, out QualifiedArtifact artifact,
            out JobProgress completion)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    if (!Same(_held[i].Binding, binding) || _held[i].Attempt == null) continue;
                    if (!string.Equals(_held[i].Attempt.JobId, jobId, StringComparison.Ordinal)) continue;
                    artifact = _held[i].Attempt.Artifact;
                    completion = _held[i].Attempt.Completion;
                    return completion != null && (artifact != null || completion.Standing == JobStanding.Irrecoverable);
                }
            }
            artifact = null;
            completion = null;
            return false;
        }

        //◆ Hold the observation this course's own recording closure was first authored with. That closure's
        //◆  identity is fixed, and the record serialises its payload under it, so a retry carrying a newer
        //◆  instant would be a different payload for the same key and conflict for ever. Holding the first
        //◆  reading is what lets an unacknowledged closure be submitted again unchanged.
        //◇ One immutable value on the entry this course already has. It is no outbox, store or identity of its
        //◇ own: it is dropped with the entry, and a restart instead reads the accepted closure back from the
        //◇ record's own Commands prefix.
        internal void RememberClosure(ExecutionBinding binding, IRecordControl control, ObservationTime observed)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            if (control == null) throw new ArgumentNullException(nameof(control));
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    if (!Same(_held[i].Binding, binding) || !ReferenceEquals(_held[i].Control, control)) continue;
                    if (_held[i].Closure != null) return;
                    _held[i] = _held[i].Closing(observed);
                    return;
                }
            }
        }

        //◆ The observation this course already authored its own recording closure with, or none where it has
        //◆  authored no closure in this tenure. A caller given one submits precisely that again.
        internal ObservationTime TryReadClosure(ExecutionBinding binding)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    if (!Same(_held[i].Binding, binding)) continue;
                    return _held[i].Closure;
                }
            }
            return null;
        }

        //◆ Drop that held observation once the record has actually accepted the closure, so the slot never
        //◆  outlives the uncertainty it exists for.
        internal void ReleaseClosure(ExecutionBinding binding, IRecordControl control)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            if (control == null) throw new ArgumentNullException(nameof(control));
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    if (!Same(_held[i].Binding, binding) || !ReferenceEquals(_held[i].Control, control)) continue;
                    if (_held[i].Closure == null) return;
                    _held[i] = _held[i].Closing(null);
                    return;
                }
            }
        }

        //◆ Drop the slot only for that exact job, and only on one of the two facts that actually end what it
        //◆  reserves: a terminal observation of that job recorded by this course, or an established end of that
        //◆  ATTEMPT's own native custody with nothing of it retained - no session, no turn, no unremoved
        //◆  scratch. Both mean the same thing about this slot: nothing of that attempt is acting.
        //◆ A deferral, a busy encoder, an unconfirmed scratch removal and an unfinished native tail keep it, so
        //◆  the next pass resumes the same attempt rather than opening a second one.
        //◇ Dropping it loses no identity: the key and the scratch are pure derivations of this binding, this
        //◇ job and this worker process (MediaIdentity.Attempt, WorkFiles.VideoScratch), so a later pass of the
        //◇ same job reproduces both exactly. It is a reservation, never an observation.
        internal bool ReleaseAttempt(ExecutionBinding binding, IRecordControl control, string jobId)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            if (control == null) throw new ArgumentNullException(nameof(control));
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    if (!Same(_held[i].Binding, binding) || !ReferenceEquals(_held[i].Control, control)) continue;
                    if (_held[i].Attempt == null) return false;
                    if (!string.Equals(_held[i].Attempt.JobId, jobId, StringComparison.Ordinal)) return false;
                    _held[i] = _held[i].Attempting(null);
                    return true;
                }
            }
            return false;
        }

        //◆ Whether this exact held course may be given up NOW: it is held under this control, it owes no read
        //◆  cursor's close, it holds no observation of a closure this record has not acknowledged, and it holds
        //◆  no artifact or completion this course authored and has not had acknowledged. Those are the only
        //◆  state of this entry a later tenure could not reproduce: each carries an observation that was read
        //◆  once, and a newer instant under its own fixed key would conflict for ever.
        //◆ It permits EXACTLY this: ending this pass's own record tenure. It permits no reclamation, no seal, no
        //◆  publication and no media decision, and it says nothing about what the encoder has produced.
        //◆ The attempt KEY and its scratch are deliberately not among them, and are not dropped either: they
        //◆  travel to the next tenure on this same entry (see ConfirmRelinquished).
        //◆ closeOwed is the OPPOSITE reservation state of this same entry: an earlier boundary close that this
        //◆  custody did not observe as both streams closed. attemptHeld says a media attempt key is still here.
        //◇ It decides nothing about closing and performs no IO. The caller that holds this course's reserved
        //◇ pass slot asks it, observes the Close itself, and then confirms it.
        internal bool Reproducible(ExecutionBinding binding, IRecordControl control, out bool closeOwed,
            out bool attemptHeld)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            if (control == null) throw new ArgumentNullException(nameof(control));
            closeOwed = false;
            attemptHeld = false;
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    Held course = _held[i];
                    if (!Same(course.Binding, binding) || !ReferenceEquals(course.Control, control)) continue;
                    closeOwed = course.CloseOwed;
                    attemptHeld = course.Attempt != null;
                    return course.Cursor == null && course.CommandCursor == null && course.Closure == null
                        && (course.Attempt == null
                            || (course.Attempt.Artifact == null && course.Attempt.Completion == null));
                }
            }
            return false;
        }

        //◆ End this exact course's tenure at its own pass boundary and give the entry the next course.
        //◆ The reserving caller is implicit here: this is the pass ENDING its own tenure, so its reserved slot
        //◆  must not refuse the clear it asked for. An owed read cursor still refuses, as it does everywhere.
        //◆ A close this custody did not observe as BOTH streams closed changes nothing except that this entry
        //◆  now owes that close: the course stays held and the next pass resumes it before any ordinary work.
        //◆ With no attempt held the entry goes, exactly as ConfirmRetired clears one: this execution then
        //◆  retains no course and no attempt, which is what ReadBindings must then say.
        //◆ With an attempt held the entry KEEPS that attempt and takes the supplied unopened course, so the
        //◆  next pass hands the encoder the same key and the same scratch and no second attempt is ever named.
        //◆  The accepted open goes with the course that closed: a fresh course opens once, itself.
        //◆ A caller that has an attempt to carry and no usable replacement to carry it on must not call this.
        //◆  The entry is never swapped to null and the retained attempt is never lost here.
        internal bool ConfirmRelinquished(ExecutionBinding binding, IRecordControl control,
            RecordCloseAnswer observed, IRecordControl made, IRecordCommands madeCommands, IRecordWork madeWork)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            if (control == null) throw new ArgumentNullException(nameof(control));
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    Held course = _held[i];
                    if (!Same(course.Binding, binding) || !ReferenceEquals(course.Control, control)) continue;
                    if (course.Cursor != null || course.CommandCursor != null) return false;
                    if (observed == null || !observed.CommandsClosed || !observed.EvidenceClosed)
                    {
                        _held[i] = course.ClosingOwed(true);
                        return false;
                    }
                    if (course.Attempt == null)
                    {
                        _cleanupWithheld |= course.Withheld;
                        _held.RemoveAt(i);
                        return true;
                    }
                    if (made == null || madeCommands == null || madeWork == null) return false;
                    _held[i] = course.Rebinding(made, madeCommands, madeWork);
                    return true;
                }
            }
            return false;
        }

        //◆ Retirement admits no further recovery pass, so nothing native is opened or read after it. It stops
        //◆  new work only; it neither closes nor forgets a pass or cursor already held.
        internal void CloseAdmission()
        {
            lock (_gate) { _admissionClosed = true; }
        }

        //◆ Remove only after this exact owner's Close observed both streams closed; a cut or timeout never clears
        //◆ custody.
        //◆ A course whose pass is still in flight, or whose cursor's own close was never observed Retired,
        //◆  stays held whatever its streams answered.
        internal bool ConfirmRetired(ExecutionBinding binding, IRecordControl control, RecordCloseAnswer observed)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            if (control == null) throw new ArgumentNullException(nameof(control));
            if (observed == null || !observed.CommandsClosed || !observed.EvidenceClosed) return false;
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    if (!Same(_held[i].Binding, binding) || !ReferenceEquals(_held[i].Control, control)) continue;
                    if (_held[i].PassReserved || _held[i].Cursor != null
                        || _held[i].CommandCursor != null) return false;
                    _cleanupWithheld |= _held[i].Withheld;
                    _held.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        //◆ Root identity, ExecutionId and exact ActivationId: the one binding this offer is actually held for.
        private static bool Same(ExecutionBinding held, ExecutionBinding other)
        {
            return SameExecution(held, other)
                && string.Equals(held.ActivationId, other.ActivationId, StringComparison.Ordinal);
        }

        //◆ Root identity and ExecutionId alone, ASCII letter case aliasing one execution: the slot a retry or a
        //◆  foreign activation would contend for, independent of which activation holds it.
        private static bool SameExecution(ExecutionBinding held, ExecutionBinding other)
        {
            string heldRoot = held.Root == null ? null : held.Root.Identity;
            string otherRoot = other.Root == null ? null : other.Root.Identity;
            return string.Equals(heldRoot, otherRoot, StringComparison.OrdinalIgnoreCase)
                && string.Equals(held.ExecutionId, other.ExecutionId, StringComparison.OrdinalIgnoreCase);
        }

        //◆ One media attempt's own key and the scratch destination the worker that opened it chose. It is a key,
        //◆  not an observation: holding it claims nothing about what the encoder has produced.
        private sealed class MediaAttempt
        {
            internal MediaAttempt(string jobId, string attemptId, string scratch)
                : this(jobId, attemptId, scratch, null, null)
            {
            }

            internal MediaAttempt(string jobId, string attemptId, string scratch, QualifiedArtifact artifact,
                JobProgress completion)
            {
                JobId = jobId;
                AttemptId = attemptId;
                Scratch = scratch;
                Artifact = artifact;
                Completion = completion;
            }
            internal string JobId { get; }
            internal string AttemptId { get; }
            internal string Scratch { get; }
            internal QualifiedArtifact Artifact { get; }
            internal JobProgress Completion { get; }
        }

        private sealed class Held
        {
            internal Held(ExecutionBinding binding, IRecordControl control, IRecordCommands commands,
                IRecordWork work)
                : this(binding, control, commands, work, false, null, null, null, null, null, null, false, false)
            {
            }

            private Held(ExecutionBinding binding, IRecordControl control, IRecordCommands commands,
                IRecordWork work, bool passReserved, IEvidenceFactReader cursor, ICommandFactReader commandCursor,
                RecordOpenAnswer opened, MediaAttempt attempt, ObservationTime closure, RecordPrefix cleanupPrefix, bool withheld,
                bool closeOwed)
            {
                CloseOwed = closeOwed;
                CleanupPrefix = cleanupPrefix;
                Withheld = withheld;
                Closure = closure;
                Attempt = attempt;
                Binding = binding;
                Control = control;
                Commands = commands;
                Work = work;
                PassReserved = passReserved;
                Cursor = cursor;
                CommandCursor = commandCursor;
                Opened = opened;
            }
            internal ExecutionBinding Binding { get; }
            internal IRecordControl Control { get; }
            internal IRecordCommands Commands { get; }
            internal IRecordWork Work { get; }
            //◆ One recovery pass of this course at a time, reserved from before anything native is started.
            internal bool PassReserved { get; }
            //◆ The cursor whose own close this course still owes, independent of the pass that opened it.
            //◇ Held opaquely and never called here: this State asks no read and closes no cursor.
            internal IEvidenceFactReader Cursor { get; }
            //◆ The commands cursor whose own close this course still owes. It is its own slot because the two
            //◆  streams are two separate native readers: one owed close never stands for the other's.
            //◇ Held opaquely and never called here, exactly as the evidence cursor is.
            internal ICommandFactReader CommandCursor { get; }
            internal RecordOpenAnswer Opened { get; }
            //◆ The one media attempt key this course still holds, or none.
            internal MediaAttempt Attempt { get; }
            internal ObservationTime Closure { get; }
            internal RecordPrefix CleanupPrefix { get; }
            internal bool Withheld { get; }
            //◆ This entry's own boundary close was asked and NOT observed as both streams closed, so this
            //◆  course may already have lost one stream while the other stayed writable. It owes that close
            //◆  before anything ordinary runs on it again.
            internal bool CloseOwed { get; }

            internal Held ClosingOwed(bool closeOwed)
            {
                return new Held(Binding, Control, Commands, Work, PassReserved, Cursor, CommandCursor, Opened,
                    Attempt, Closure, CleanupPrefix, Withheld, closeOwed);
            }

            //◆ The SAME entry with its next course: the binding and the held media attempt stay, the offers and
            //◆  the accepted open are the new course's, the pass slot this boundary runs under is kept, and the
            //◆  owed close is settled because the close that ended the old course was observed.
            internal Held Rebinding(IRecordControl control, IRecordCommands commands, IRecordWork work)
            {
                return new Held(Binding, control, commands, work, PassReserved, null, null, null,
                    Attempt, null, null, Withheld, false);
            }


            //◆ The same held offers with one slot replaced, so a slot moves only by replacing the whole entry
            //◆  and the offers or accepted open it holds can never be rebound.
            internal Held Reserving(bool passReserved)
            {
                return new Held(Binding, Control, Commands, Work, passReserved, Cursor, CommandCursor, Opened,
                    Attempt, Closure, CleanupPrefix, Withheld, CloseOwed);
            }

            internal Held Holding(IEvidenceFactReader cursor)
            {
                return new Held(Binding, Control, Commands, Work, PassReserved, cursor, CommandCursor, Opened,
                    Attempt, Closure, CleanupPrefix, Withheld, CloseOwed);
            }

            internal Held HoldingCommands(ICommandFactReader cursor)
            {
                return new Held(Binding, Control, Commands, Work, PassReserved, Cursor, cursor, Opened, Attempt,
                    Closure, CleanupPrefix, Withheld, CloseOwed);
            }

            internal Held Accepting(RecordOpenAnswer opened)
            {
                return new Held(Binding, Control, Commands, Work, PassReserved, Cursor, CommandCursor, opened,
                    Attempt, Closure, CleanupPrefix, Withheld, CloseOwed);
            }

            internal Held Attempting(MediaAttempt attempt)
            {
                return new Held(Binding, Control, Commands, Work, PassReserved, Cursor, CommandCursor, Opened,
                    attempt, Closure, CleanupPrefix, Withheld, CloseOwed);
            }

            internal Held BindingCleanupPrefix(RecordPrefix prefix)
            {
                return new Held(Binding, Control, Commands, Work, PassReserved, Cursor, CommandCursor, Opened,
                    Attempt, Closure, prefix, Withheld, CloseOwed);
            }

            internal Held Withholding()
            {
                return new Held(Binding, Control, Commands, Work, PassReserved, Cursor, CommandCursor, Opened,
                    Attempt, Closure, CleanupPrefix, true, CloseOwed);
            }

            internal Held Closing(ObservationTime closure)
            {
                return new Held(Binding, Control, Commands, Work, PassReserved, Cursor, CommandCursor, Opened,
                    Attempt, closure, CleanupPrefix, Withheld, CloseOwed);
            }
        }
    }
}
