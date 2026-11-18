//◆ Scope: Retain unretired record courses and released courses whose frame sweep is owed.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.TestExecution.Settles_ExecutionObligations.Reconciles_ExecutionsAsLaterWriter
{
    //◆ Scope:
    //◆   Covers:     Exact retained offers and their observed custody, and the released courses that still owe a
    //◆               frame sweep, under one gate.
    //◆   Excludes:   Native calls, time reads and decisions to open or close.
    internal sealed class RecoveryCustody
    {
        private readonly object _gate = new object();
        private readonly List<Held> _held = new List<Held>();
        private readonly List<Released> _released = new List<Released>();
        private bool _admissionClosed;
        private bool _cleanupWithheld;

        internal bool CleanupWithheld
        {
            get { lock (_gate) { return _cleanupWithheld; } }
        }

        //◆ Invariant:    Retain before opening. Under the same gate, first offers per execution win and closed
        //◆               admission refuses new custody. A foreign activation cannot rebind a held entry or a
        //◆               released course's marker.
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
                for (int i = 0; i < _released.Count; i++)
                    if (SameExecution(_released[i].Binding, binding) && !Same(_released[i].Binding, binding))
                        return true;
                _held.Add(new Held(binding, control, commands, work));
            }
            return true;
        }

        //◆ Invariant:    Read only the exact activation's offers. Sharing the execution slot does not confer access.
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

        internal ImmutableArray<ExecutionBinding> ReadBindings()
        {
            lock (_gate)
            {
                var bindings = new ExecutionBinding[_held.Count];
                for (int i = 0; i < _held.Count; i++) bindings[i] = _held[i].Binding;
                return ImmutableArray.Create(bindings);
            }
        }

        internal bool CourseIsReserved(ExecutionBinding binding)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    if (Same(_held[i].Binding, binding)) return _held[i].PassReserved;
                }
                return false;
            }
        }

        //◆ Precondition: Claim the exact held course before opening native work. An in-flight pass or an owed cursor
        //◆               precludes another pass, and the caller learns when an owed cursor refused it.
        internal bool TryReservePass(ExecutionBinding binding, IRecordControl control, out bool cursorOwed)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            if (control == null) throw new ArgumentNullException(nameof(control));
            cursorOwed = false;
            lock (_gate)
            {
                if (_admissionClosed) return false;
                for (int i = 0; i < _held.Count; i++)
                {
                    if (!Same(_held[i].Binding, binding) || !ReferenceEquals(_held[i].Control, control)) continue;
                    if (_held[i].PassReserved) return false;
                    cursorOwed = _held[i].Cursor != null || _held[i].CommandCursor != null;
                    if (cursorOwed) return false;
                    _held[i] = _held[i].Reserving(true);
                    return true;
                }
            }
            return false;
        }

        //◆ Invariant:    A cursor still on a course no pass is acting on is one whose close was not observed. Only
        //◆               retirement asks that close again.
        internal bool CursorOwed()
        {
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                    if (!_held[i].PassReserved && (_held[i].Cursor != null || _held[i].CommandCursor != null))
                        return true;
            }
            return false;
        }

        //◆ Invariant:    A verification is owed to retirement alone when its attempt carries the mark and keeps a
        //◆               Refused answer for that exact path. Judge the named execution's course, or without one, every
        //◆               course no pass is acting on.
        internal bool VerificationOwed(ExecutionBinding binding = null)
        {
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    MediaAttempt held = _held[i].Attempt;
                    if ((binding == null ? !_held[i].PassReserved : Same(_held[i].Binding, binding)) && held != null
                        && held.Verifying != null && held.Video != null
                        && held.Video.Status == VideoProcessingStatus.Refused
                        && string.Equals(held.AnswerPath, held.Verifying, StringComparison.Ordinal)) return true;
                }
            }
            return false;
        }

        //◆ Precondition: Before reserving retirement cleanup, observe both media owners retired. Require neither
        //◆               another pass nor an owed cursor.
        //◆ Invariant:    Closed admission does not prevent reserving cleanup of an existing course.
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

        //◆ Invariant:    Release the pass independently of each owed cursor.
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

        //◆ Invariant:    Preserve the first accepted open and its activation and prefix so later passes use the same
        //◆               native open.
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

        //◆ Invariant:    Hold an opened Evidence cursor only in the reserving caller's own empty slot. If refused, its
        //◆               opener still owes its close.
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

        //◆ Invariant:    Clear the exact Evidence cursor only after its own close answers Retired.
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

        //◆ Invariant:    Hold an opened Commands cursor only in the reserving caller's own empty slot. If refused, its
        //◆               opener still owes its close.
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

        //◆ Invariant:    Clear the exact Commands cursor only after its own close answers Retired.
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

        //◆ Invariant:    Keep one media attempt per course. The same job reuses its exact key and scratch while the
        //◆               slot is held; a different job cannot take it.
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

        internal bool TryReadAttempt(ExecutionBinding binding, string jobId, out string attemptId,
            out string scratch, out string publishedPath, out ContentBinding expectedContent)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    if (!Same(_held[i].Binding, binding) || _held[i].Attempt == null) continue;
                    if (!string.Equals(_held[i].Attempt.JobId, jobId, StringComparison.Ordinal)) continue;
                    MediaAttempt attempt = _held[i].Attempt;
                    attemptId = attempt.AttemptId;
                    scratch = attempt.Scratch;
                    publishedPath = attempt.PublishedPath;
                    expectedContent = attempt.ExpectedContent;
                    return true;
                }
            }
            attemptId = null;
            scratch = null;
            publishedPath = null;
            expectedContent = null;
            return false;
        }

        //◆ Duty:
        //◆   Actor:      Recovery.
        //◆   Do:         Keep the existing output locator and candidate binding on this exact attempt before
        //◆               verification, and clear them only when that verification reaches a decisive answer.
        internal bool TrySetPublishedVerification(ExecutionBinding binding, IRecordControl control, string jobId,
            string attemptId, string publishedPath, ContentBinding expectedContent)
        {
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    if (!Same(_held[i].Binding, binding) || !ReferenceEquals(_held[i].Control, control)) continue;
                    MediaAttempt held = _held[i].Attempt;
                    if (held == null || !string.Equals(held.JobId, jobId, StringComparison.Ordinal)
                        || !string.Equals(held.AttemptId, attemptId, StringComparison.Ordinal)) return false;
                    _held[i] = _held[i].Attempting(new MediaAttempt(held.JobId, held.AttemptId, held.Scratch,
                        held.Artifact, held.Completion, publishedPath, expectedContent, verifying: held.Verifying));
                    return true;
                }
            }
            return false;
        }

        //◆ Invariant:    A media step may be asked only while no course of this worker may hold a Record writer: none
        //◆               has an accepted open or an owed close, and no other course has a pass in flight. The exact
        //◆               attempt must still stand on this execution's entry to carry the answer.
        internal bool MayAsk(ExecutionBinding binding, string jobId, string attemptId)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            bool standing = false;
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    Held course = _held[i];
                    bool own = Same(course.Binding, binding);
                    if (course.Opened != null || course.CloseOwed || (course.PassReserved && !own)) return false;
                    standing |= own && course.Attempt != null && string.Equals(course.Attempt.JobId, jobId,
                        StringComparison.Ordinal) && string.Equals(course.Attempt.AttemptId, attemptId,
                        StringComparison.Ordinal);
                }
            }
            return standing;
        }

        //◆ Invariant:    Keep the answer on the exact attempt it was asked for, replacing any earlier one. An attempt
        //◆               released or replaced since the ask keeps nothing.
        internal void KeepAnswer(ExecutionBinding binding, string jobId, string attemptId, string path,
            VideoProcessingAnswer video, QualificationResult still)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    MediaAttempt held = _held[i].Attempt;
                    if (!Same(_held[i].Binding, binding) || held == null
                        || !string.Equals(held.JobId, jobId, StringComparison.Ordinal)
                        || !string.Equals(held.AttemptId, attemptId, StringComparison.Ordinal)) continue;
                    _held[i] = _held[i].Attempting(new MediaAttempt(held.JobId, held.AttemptId, held.Scratch,
                        held.Artifact, held.Completion, held.PublishedPath, held.ExpectedContent, path, video, still,
                        held.Verifying));
                    return;
                }
            }
        }

        //◆ Invariant:    Mark the exact attempt whose deferred verification of its job's completed output at this
        //◆               path it carries, matched later by binding, job, attempt and path.
        internal void MarkVerification(ExecutionBinding binding, IRecordControl control, string jobId,
            string attemptId, string outputPath)
        {
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    MediaAttempt held = _held[i].Attempt;
                    if (!Same(_held[i].Binding, binding) || !ReferenceEquals(_held[i].Control, control)
                        || held == null || !string.Equals(held.JobId, jobId, StringComparison.Ordinal)
                        || !string.Equals(held.AttemptId, attemptId, StringComparison.Ordinal)) continue;
                    _held[i] = _held[i].Attempting(new MediaAttempt(held.JobId, held.AttemptId, held.Scratch,
                        held.Artifact, held.Completion, held.PublishedPath, held.ExpectedContent, held.AnswerPath,
                        held.Video, held.Still, outputPath));
                    return;
                }
            }
        }

        internal bool CarriesVerification(ExecutionBinding binding, string jobId, string attemptId, string outputPath)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    MediaAttempt held = _held[i].Attempt;
                    if (Same(_held[i].Binding, binding) && held != null && held.Verifying != null
                        && string.Equals(held.JobId, jobId, StringComparison.Ordinal)
                        && string.Equals(held.AttemptId, attemptId, StringComparison.Ordinal)
                        && string.Equals(held.Verifying, outputPath, StringComparison.Ordinal)) return true;
                }
            }
            return false;
        }

        //◆ Invariant:    Read without taking: the answer stays until replaced, cleared by a published verification,
        //◆               or released with its attempt.
        internal bool TryReadAnswer(ExecutionBinding binding, string jobId, string attemptId, string path,
            out VideoProcessingAnswer video, out QualificationResult still)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            video = null;
            still = null;
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    MediaAttempt held = _held[i].Attempt;
                    if (!Same(_held[i].Binding, binding) || held == null
                        || !string.Equals(held.JobId, jobId, StringComparison.Ordinal)
                        || !string.Equals(held.AttemptId, attemptId, StringComparison.Ordinal)
                        || !string.Equals(held.AnswerPath, path, StringComparison.Ordinal)) continue;
                    video = held.Video;
                    still = held.Still;
                    return video != null || still != null;
                }
            }
            return false;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Retain the exact unacknowledged artifact and terminal, or a still's artifact or gap, on the
        //◇               attempt.
        //◇   Because:    The record converges on identical payloads. Reauthoring their observation time under the same
        //◇               identity would conflict.
        internal void RememberPending(ExecutionBinding binding, IRecordControl control, string jobId,
            QualifiedArtifact artifact, JobProgress completion, GapFact gap = null)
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
                        acting.Scratch, artifact, completion, gap: gap));
                    return;
                }
            }
        }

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

        //◆ Invariant:    Read the still artifact or gap this still's own attempt authored and whose write the record
        //◆               has not settled; a video job's attempt answers nothing here.
        internal bool TryReadStill(ExecutionBinding binding, string artifactId, out QualifiedArtifact artifact,
            out GapFact gap)
        {
            if (binding == null) throw new ArgumentNullException(nameof(binding));
            artifact = null;
            gap = null;
            lock (_gate)
            {
                for (int i = 0; i < _held.Count; i++)
                {
                    MediaAttempt held = _held[i].Attempt;
                    if (!Same(_held[i].Binding, binding) || held == null || held.Completion != null
                        || !string.Equals(held.JobId, artifactId, StringComparison.Ordinal)) continue;
                    artifact = held.Artifact;
                    gap = held.Gap;
                    return artifact != null || gap != null;
                }
            }
            return false;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the first closure observation for the pending write.
        //◇   Because:    A newer observation would conflict under the same closure key. After restart, read the
        //◇               accepted closure from Commands.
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

        //◆ Invariant:    Clear the held closure observation only after record acceptance.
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

        //◆ Duty:
        //◆   Actor:      The recovery caller.
        //◆   Do:         Release this job's reservation only after accepted terminal or observed end of its own
        //◆               session, turn and scratch. Retain it for deferral, busy, owed removal or unfinished native
        //◆               work.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Derive the attempt key from binding, job and worker process, and the scratch locator from
        //◇               the execution root, job and key.
        //◇   Because:    A later pass with unchanged inputs rederives both. Releasing the slot proves no outcome.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Judge only the unacknowledged slots, never the attempt key or its scratch.
        //◇   Because:    Each unacknowledged slot carries an observation read once, so a newer instant under
        //◇               its fixed key would conflict for ever. The key and scratch are re-derived and
        //◇               travel to the next tenure on this same entry.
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
                        && (course.Attempt == null || (course.Attempt.Artifact == null
                            && course.Attempt.Completion == null && course.Attempt.Gap == null));
                }
            }
            return false;
        }

        //◆ Invariant:    An owed cursor refuses the close and changes nothing. Otherwise an observed both-closed answer
        //◆               is the only one that ends a tenure here. Any other changes nothing but the owed-close fact,
        //◆               except that a concluded tenure has its binding marked with the frame sweep owed before the
        //◆               close answer is known; an existing marker is kept. The entry is never swapped to null. A
        //◆               retained attempt is lost only by a concluded tenure whose close is observed.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Let the reserved pass slot travel with the replacement course.
        //◇   Because:    Closing admission is not available to the pass ending its own tenure, so its own
        //◇               slot must not refuse the clear it asked for.
        internal bool ConfirmRelinquished(ExecutionBinding binding, IRecordControl control,
            RecordCloseAnswer observed, IRecordControl made, IRecordCommands madeCommands, IRecordWork madeWork,
            bool concluded)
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
                    if (concluded && ReleasedAt(binding) < 0)
                        _released.Add(new Released(binding, course.Opened?.Activation?.Host));
                    if (observed == null || !observed.CommandsClosed || !observed.EvidenceClosed)
                    {
                        _held[i] = course.ClosingOwed(true);
                        return false;
                    }
                    if (course.Attempt == null || concluded)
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

        //◆ Invariant:    Closed admission bars new passes. An already held pass or cursor retains custody.
        internal void CloseAdmission()
        {
            lock (_gate) { _admissionClosed = true; }
        }

        //◆ Invariant:    Remove only the exact course whose own Close established both streams closed, with no pass or
        //◆               owed cursor. A timeout cannot clear custody.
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
                    int marker = ReleasedAt(binding);
                    if (_held[i].Opened != null && marker >= 0) _released.RemoveAt(marker);
                    _held.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        //◆ Invariant:    The marked host and first-unopened cut are reported whenever this exact binding has a
        //◆               marker, including while a course of its execution is held again. The returned standing
        //◆               adds that no course of this execution is held, which answering or sweeping requires.
        internal bool MarkerStandsUnheld(ExecutionBinding binding, out ParticipantIdentity markedHost,
            out MonotonicCut? markedFirstUnopened)
        {
            lock (_gate)
            {
                int at = ReleasedAt(binding);
                markedHost = at < 0 ? null : _released[at].Host;
                markedFirstUnopened = at < 0 ? null : _released[at].FirstUnopened;
                return at >= 0 && !HeldExecution(binding);
            }
        }

        internal ImmutableArray<ExecutionBinding> ReadReleased()
        {
            lock (_gate)
            {
                var bindings = new ExecutionBinding[_released.Count];
                for (int i = 0; i < _released.Count; i++) bindings[i] = _released[i].Binding;
                return ImmutableArray.Create(bindings);
            }
        }

        //◆ Invariant:    Closed admission does not prevent reclaiming a marked course for its sweep.
        internal bool Reclaim(ExecutionBinding binding, IRecordControl control, IRecordCommands commands,
            IRecordWork work)
        {
            lock (_gate)
            {
                if (ReleasedAt(binding) < 0 || HeldExecution(binding)) return false;
                _held.Add(new Held(binding, control, commands, work));
                return true;
            }
        }

        internal void KeepReleased(ExecutionBinding binding, MonotonicCut cut)
        {
            lock (_gate)
            {
                int at = ReleasedAt(binding);
                if (at >= 0) _released[at].Unopened(cut);
            }
        }

        internal void ForgetReleased(ExecutionBinding binding, bool withhold)
        {
            lock (_gate)
            {
                int at = ReleasedAt(binding);
                if (at < 0) return;
                _released.RemoveAt(at);
                _cleanupWithheld |= withhold;
            }
        }

        private int ReleasedAt(ExecutionBinding binding)
        {
            for (int i = 0; i < _released.Count; i++)
                if (Same(_released[i].Binding, binding)) return i;
            return -1;
        }

        private bool HeldExecution(ExecutionBinding binding)
        {
            for (int i = 0; i < _held.Count; i++)
                if (SameExecution(_held[i].Binding, binding)) return true;
            return false;
        }

        private static bool Same(ExecutionBinding held, ExecutionBinding other)
        {
            return SameExecution(held, other)
                && string.Equals(held.ActivationId, other.ActivationId, StringComparison.Ordinal);
        }

        //◆ Invariant:    Root and execution identity compare without case. Activation identity is exact and determines
        //◆               access to that shared slot.
        private static bool SameExecution(ExecutionBinding held, ExecutionBinding other)
        {
            string heldRoot = held.Root == null ? null : held.Root.Identity;
            string otherRoot = other.Root == null ? null : other.Root.Identity;
            return string.Equals(heldRoot, otherRoot, StringComparison.OrdinalIgnoreCase)
                && string.Equals(held.ExecutionId, other.ExecutionId, StringComparison.OrdinalIgnoreCase);
        }

        private sealed class MediaAttempt
        {
            internal MediaAttempt(string jobId, string attemptId, string scratch)
                : this(jobId, attemptId, scratch, null, null)
            {
            }

            internal MediaAttempt(string jobId, string attemptId, string scratch, QualifiedArtifact artifact,
                JobProgress completion, string publishedPath = null, ContentBinding expectedContent = null,
                string answerPath = null, VideoProcessingAnswer video = null, QualificationResult still = null,
                string verifying = null, GapFact gap = null)
            {
                JobId = jobId;
                AttemptId = attemptId;
                Scratch = scratch;
                Artifact = artifact;
                Completion = completion;
                PublishedPath = publishedPath;
                ExpectedContent = expectedContent;
                AnswerPath = answerPath;
                Video = video;
                Still = still;
                Verifying = verifying;
                Gap = gap;
            }
            internal string JobId { get; }
            internal string AttemptId { get; }
            internal string Scratch { get; }
            internal QualifiedArtifact Artifact { get; }
            internal JobProgress Completion { get; }
            internal string PublishedPath { get; }
            internal ContentBinding ExpectedContent { get; }
            //◆ Invariant:    The last media answer asked for this exact attempt after its course was given back,
            //◆               with the output path it was asked about, null for an encode.
            internal string AnswerPath { get; }
            internal VideoProcessingAnswer Video { get; }
            internal QualificationResult Still { get; }
            //◆ Invariant:    The completed output path whose deferred verification this attempt carries; null for
            //◆               every other attempt.
            internal string Verifying { get; }
            //◆ Invariant:    The still gap this attempt authored and whose write the record has not settled; null for
            //◆               every other attempt.
            internal GapFact Gap { get; }
        }

        private sealed class Released
        {
            internal Released(ExecutionBinding binding, ParticipantIdentity host) { Binding = binding; Host = host; }
            internal ExecutionBinding Binding { get; }
            internal ParticipantIdentity Host { get; }
            internal MonotonicCut? FirstUnopened { get; private set; }
            internal void Unopened(MonotonicCut cut) { if (!FirstUnopened.HasValue) FirstUnopened = cut; }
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
            internal bool PassReserved { get; }
            internal IEvidenceFactReader Cursor { get; }
            internal ICommandFactReader CommandCursor { get; }
            internal RecordOpenAnswer Opened { get; }
            internal MediaAttempt Attempt { get; }
            internal ObservationTime Closure { get; }
            internal RecordPrefix CleanupPrefix { get; }
            internal bool Withheld { get; }
            //◆ Invariant:    Its boundary close was asked and not observed as both-closed, so one stream may
            //◆               be gone while the other stayed writable and that close is owed first.
            internal bool CloseOwed { get; }

            internal Held ClosingOwed(bool closeOwed)
            {
                return new Held(Binding, Control, Commands, Work, PassReserved, Cursor, CommandCursor, Opened,
                    Attempt, Closure, CleanupPrefix, Withheld, closeOwed);
            }

            internal Held Rebinding(IRecordControl control, IRecordCommands commands, IRecordWork work)
            {
                return new Held(Binding, control, commands, work, PassReserved, null, null, null,
                    Attempt, null, null, Withheld, false);
            }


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
