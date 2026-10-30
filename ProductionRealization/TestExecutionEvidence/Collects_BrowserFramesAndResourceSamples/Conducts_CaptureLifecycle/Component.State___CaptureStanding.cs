// ◆ Capture's phase, open protections and one claimed pending boundary course per protection.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    // [Constraint] Owns: one capture's memory under one short gate: phase, the latched cutoff and admission, acting
    //   boundaries, start steps (and a failed series start with its frozen late-start gap), the held execution cut,
    //   the fixed facts, the Starts' publications in flight, open
    //   protections, unprotected commands, pending courses with their claims, and the ended-window counts. Every
    //   member is one atomic step; no collaborator or native call and no disposal happens under the gate.
    internal sealed class CaptureStanding
    {
        private readonly object _gate = new object();
        private CapturePhase _phase;
        private CaptureOwedStage _owed;
        private bool _latched;
        private ObservationTime _cutoff;
        private bool _endingClosed;
        private int _acting;
        private CaptureStartSteps _established;
        private CaptureStartSteps _starting;
        private bool _cutHeld;
        private MonotonicCut _executionCut;
        private CaptureFacts _facts;
        private bool _seriesStartFailed;
        private EvidenceGap _seriesLateGap;
        private bool _seriesLateHanded;
        private readonly List<Publication> _publishing = new List<Publication>();
        private readonly List<FrameProtection> _open = new List<FrameProtection>();
        private readonly List<UnprotectedCommand> _unprotected = new List<UnprotectedCommand>();
        private readonly List<Course> _courses = new List<Course>();
        private int _transferred, _abandoned, _unresolved, _finalGaps, _deferred;
        private bool _fencing;

        internal CapturePhase Phase { get { lock (_gate) return _phase; } }
        internal CaptureOwedStage Owed { get { lock (_gate) return _owed; } }

        // [Constraint] first exact cutoff (StopCaptureSources' or RetireCapture's) is latched under this short gate;
        //   never changed by retries, a later latch or an Owed phase. Start (new protection) and source admission stay
        //   closed thereafter; an ending boundary of an opened protection stays admitted until CloseEndingAdmission.
        //   Reached may retain a late-started resource for cleanup but cannot publish Started/reopen admission. No
        //   collaborator call is made under this gate.
        internal bool LatchCutoff(ObservationTime cutoff)
        {
            lock (_gate)
            {
                if (_latched) return false;
                _latched = true;
                _cutoff = cutoff;
                return true;
            }
        }

        // [Constraint] RetireCapture's closure of every boundary admission, after the cutoff is latched; idempotent.
        internal void CloseEndingAdmission() { lock (_gate) _endingClosed = true; }

        // [Constraint] TryEnterBoundary, LatchCutoff and CloseEndingAdmission use this same short gate, never spanning
        //   a collaborator/native call or disposal. After the latch a Start is refused while an ending phase of an
        //   opened protection is admitted; after CloseEndingAdmission every phase is refused, so BoundariesActing can
        //   only fall after closure.
        //   Every admitted boundary returns its protection claim, then ExitBoundary in finally, on every
        //   answer/exception/cancel; not merely when its cut lapses: an A32 tail remains counted until its actual work
        //   returns. Retirement already has the execution lifecycle's exclusive attempt slot; no second
        //   retirement/start driver or counter is needed.
        internal bool TryEnterBoundary(BoundaryPhase phase)
        {
            lock (_gate)
            {
                if (_endingClosed || (_latched && phase == BoundaryPhase.Start)) return false;
                _acting++;
                return true;
            }
        }

        internal void ExitBoundary() { lock (_gate) _acting--; }
        internal int BoundariesActing { get { lock (_gate) return _acting; } }
        internal bool CutoffLatched { get { lock (_gate) return _latched; } }
        internal ObservationTime Cutoff { get { lock (_gate) return _cutoff; } }

        // [Constraint] the start steps established so far; any other step is owed. Steps are independent: frames may
        //   run while the registration is owed. A retry, a later submission or Flush performs only owed steps and never
        //   repeats one.
        internal CaptureStartSteps Established { get { lock (_gate) return _established; } }

        // [Constraint] reserves one owed start step for one caller: false once the cutoff is latched (a step still
        //   owed then never starts), when it is established or when another caller is performing it, so no step runs
        //   twice at once. EndStep returns the reservation, establishing the step only when `reached`.
        internal bool TryBeginStep(CaptureStartSteps step)
        {
            lock (_gate)
            {
                if (_latched || (_established & step) != 0 || (_starting & step) != 0) return false;
                if (step == CaptureStartSteps.SeriesStarted && (_established & CaptureStartSteps.SeriesClosed) != 0) return false;
                _starting |= step;
                return true;
            }
        }

        internal void EndStep(CaptureStartSteps step, bool reached)
        {
            lock (_gate)
            {
                _starting &= ~step;
                if (reached) _established |= step;
            }
        }

        // [Constraint] the first StartCapture request's ExecutionCut, held unchanged for the capture's life. Every
        //   series start, the first and each owed-step retry from a retried StartCapture, a boundary, a submission or
        //   Flush, uses this held cut, never the retrying call's own cut; a later request carrying another cut does not
        //   replace it. HoldExecutionCut is false when a cut is already held, which stays.
        internal bool HoldExecutionCut(MonotonicCut executionCut)
        {
            lock (_gate)
            {
                if (_cutHeld) return false;
                _cutHeld = true;
                _executionCut = executionCut;
                return true;
            }
        }

        internal MonotonicCut ExecutionCut { get { lock (_gate) return _executionCut; } }

        internal void Reached(CaptureStartSteps step) { lock (_gate) _established |= step; }

        // [Constraint] a resource-series Start attempt failed (threw) before the series step was established; the fact
        //   stays for the capture's life (a later successful attempt never erases it).
        internal void SeriesStartFailed()
        {
            lock (_gate)
            {
                if ((_established & CaptureStartSteps.SeriesStarted) == 0) _seriesStartFailed = true;
            }
        }

        // [Constraint] the series' late-start gap still to hand to submission: null unless a Start attempt failed and
        //   the series step is now established, and once handed. The first `formed` gap is frozen and every later
        //   call answers that same gap (one GapId, one content).
        internal EvidenceGap LateSeriesStart(EvidenceGap formed)
        {
            lock (_gate)
            {
                if (!_seriesStartFailed || (_established & CaptureStartSteps.SeriesStarted) == 0 || _seriesLateHanded) return null;
                if (_seriesLateGap == null) _seriesLateGap = formed;
                return _seriesLateGap;
            }
        }

        // [Constraint] RecordGap returned for the late-start gap: submission owns it from here.
        internal void LateSeriesStartHanded() { lock (_gate) _seriesLateHanded = true; }

        // [Constraint] fixes the capture's facts once; the first fixed facts are answered to every later caller.
        internal CaptureFacts Fix(CaptureFacts facts)
        {
            lock (_gate)
            {
                if (_facts == null) _facts = facts;
                return _facts;
            }
        }

        internal CaptureFacts Facts { get { lock (_gate) return _facts; } }

        // [Constraint] one Start call's publication, reserved before its Protect call so a displacement that arrives
        //   before the call publishes is retained for it. The returned entry is the call's own opaque token: the
        //   caller only passes it unchanged to Opened and to Published, which removes exactly this entry, never
        //   another call's entry of the same command. Entries live only while their admitted boundary acts, so at most
        //   BoundariesActing are held.
        internal object Publishing(CommandReference command)
        {
            var entry = new Publication(command);
            lock (_gate) _publishing.Add(entry);
            return entry;
        }

        // [Constraint] removes exactly `entry` (by identity) on every exit of its call, whatever Protect answered or
        //   threw; null (no reservation was made) removes nothing.
        internal void Published(object entry)
        {
            lock (_gate)
            {
                for (int i = _publishing.Count - 1; i >= 0; i--) if (ReferenceEquals(_publishing[i], entry)) _publishing.RemoveAt(i);
            }
        }

        // [Constraint] publishes the protection the Start holding `entry` (Publishing's token for that call) opened;
        //   ignored when that protection or command is already open or held by a course (a repeated Start never
        //   duplicates it). When the buffer displaced this very protection before it was published (Displace marked
        //   the entry with it), it is never opened: its command takes the unprotected CaptureMissing standing (stage
        //   displaced), unless the command already has an unprotected standing, which holds. A protection an ending
        //   already consumed while this call was in flight (the ending's Locate of a marked handle, or Ended of its
        //   course) is published as nothing, so a delayed duplicate never recreates or reopens it. When the command's
        //   ending already ran while a Start of it was publishing (Locate found and settled a standing), a live
        //   protection published now is never opened for retirement to decide: it is held as a settled course
        //   (Settled: Stage End, Released) and true is answered, so this call drives that End itself; a displaced one
        //   publishes nothing, and one the ending's own open standing holds stays the ending's.
        internal bool Opened(object entry, FrameProtection protection)
        {
            lock (_gate)
            {
                var publication = (Publication)entry;
                CommandReference command = publication.Command;
                if (protection == null || CourseOf(protection) >= 0) return false;
                for (int i = 0; i < _courses.Count; i++) if (SameCommand(_courses[i].Boundary.Command, command)) return false;
                if (ReferenceEquals(publication.Consumed, protection)) return false;
                if (EndingRan(command))
                {
                    if (ReferenceEquals(protection, publication.Displaced) || OpenIndex(command) >= 0) return false;
                    _courses.Add(new Course(Settled(protection, command)));
                    return true;
                }
                if (OpenIndex(command) >= 0) return false;
                if (ReferenceEquals(publication.Displaced, protection))
                {
                    if (UnprotectedIndex(command) < 0) _unprotected.Add(new UnprotectedCommand(command, GapKind.CaptureMissing, "displaced", true));
                    return false;
                }
                _open.Add(protection);
                return false;
            }
        }

        // [Constraint] one gate step reading where `command` stands: its unprotected standing, its open protection or
        //   its pending course's protection, so a displacement between separate lookups can never hide all three.
        //   Nothing is removed: the open protection stays owned until Hold replaces it or EndedOpen records its actual
        //   End, so a throw between them never leaves an unowned protection. Locate is the command's ending step, and
        //   in the same gate step:
        //   - every Start of the command still publishing a handle the buffer displaced (its mark, an already ended
        //     protection) has that handle consumed, whatever the ending finds, so that call's later Opened never
        //     creates a displaced standing after the ending;
        //   - when it finds a standing or protection, the ending settles the command: every Start of it still
        //     publishing is marked so its later publication creates no standing (Opened, Unprotected), and an open
        //     protection beside an unprotected standing (a duplicate Start's live handle after an OverBound one) is
        //     replaced by a settled course answered as `held` beside `unprotected`, for the ending to drive.
        internal void Locate(CommandReference command, out UnprotectedCommand unprotected, out FrameProtection open, out FrameProtection held)
        {
            lock (_gate)
            {
                for (int i = 0; i < _publishing.Count; i++)
                    if (SameCommand(_publishing[i].Command, command) && _publishing[i].Displaced != null) _publishing[i].Consumed = _publishing[i].Displaced;
                int at = UnprotectedIndex(command);
                unprotected = at < 0 ? null : _unprotected[at];
                at = OpenIndex(command);
                open = unprotected == null && at >= 0 ? _open[at] : null;
                held = null;
                if (unprotected != null && at >= 0)
                {
                    held = _open[at];
                    _open.RemoveAt(at);
                    _courses.Add(new Course(Settled(held, command)));
                }
                else if (unprotected == null && open == null)
                {
                    for (int i = 0; i < _courses.Count; i++) if (SameCommand(_courses[i].Boundary.Command, command)) held = _courses[i].Boundary.Protection;
                }
                if (unprotected == null && open == null && held == null) return;
                for (int i = 0; i < _publishing.Count; i++) if (SameCommand(_publishing[i].Command, command)) _publishing[i].Ending = true;
            }
        }

        // [Constraint] the protections still open (no ending boundary reached them), for retirement to decide one at a
        //   time; each stays owned here until its own Hold or EndedOpen.
        internal ImmutableArray<FrameProtection> OpenProtections()
        {
            lock (_gate)
            {
                FrameProtection[] open = new FrameProtection[_open.Count];
                for (int i = 0; i < open.Length; i++) open[i] = _open[i];
                return ImmutableArray.Create(open);
            }
        }

        // [Constraint] an open protection's actual End was called: it leaves the open standing and its end is counted
        //   (Counted).
        internal void EndedOpen(FrameProtection protection, ProtectionEnd end, bool windowed)
        {
            lock (_gate)
            {
                for (int i = _open.Count - 1; i >= 0; i--) if (ReferenceEquals(_open[i], protection)) _open.RemoveAt(i);
                Count(end, windowed);
            }
        }

        // [Constraint] an admitted Start left without protection (UnprotectedCommand); the first standing for a command
        //   holds. None is created once the command's ending settled it while a Start of it was publishing (Locate).
        internal void Unprotected(CommandReference command, GapKind kind, string stage)
        {
            lock (_gate)
            {
                if (UnprotectedIndex(command) < 0 && !EndingRan(command)) _unprotected.Add(new UnprotectedCommand(command, kind, stage, false));
            }
        }

        // [Constraint] the unprotected standing of `command`, left in place until RemoveUnprotected after its gap was
        //   handed to submission, so a throw before that leaves it for the next decision.
        internal UnprotectedCommand PeekUnprotected(CommandReference command)
        {
            lock (_gate)
            {
                int at = UnprotectedIndex(command);
                return at < 0 ? null : _unprotected[at];
            }
        }

        internal void RemoveUnprotected(CommandReference command)
        {
            lock (_gate)
            {
                int at = UnprotectedIndex(command);
                if (at >= 0) _unprotected.RemoveAt(at);
            }
        }

        internal ImmutableArray<UnprotectedCommand> UnprotectedCommands()
        {
            lock (_gate)
            {
                UnprotectedCommand[] all = new UnprotectedCommand[_unprotected.Count];
                for (int i = 0; i < all.Length; i++) all[i] = _unprotected[i];
                return ImmutableArray.Create(all);
            }
        }

        // [Constraint] a protection the buffer displaced (already ended Abandoned): an open one becomes its command's
        //   unprotected CaptureMissing standing (stage displaced), never an open protection to decide or count; a
        //   pending course is marked so its holder records the remaining uses' gaps and ends it. Every Start of its
        //   command still publishing retains this exact handle, so a call that obtained it but has not yet published
        //   it publishes it as displaced (Opened). False when nothing here holds or may still publish it: a late
        //   displacement of a course already ended is ignored.
        internal bool Displace(FrameProtection protection)
        {
            lock (_gate)
            {
                if (protection == null) return false;
                bool publishing = false;
                for (int i = 0; i < _publishing.Count; i++)
                {
                    if (!SameCommand(_publishing[i].Command, protection.Command)) continue;
                    _publishing[i].Displaced = protection;
                    publishing = true;
                }
                for (int i = 0; i < _open.Count; i++)
                {
                    if (!ReferenceEquals(_open[i], protection)) continue;
                    _open.RemoveAt(i);
                    if (UnprotectedIndex(protection.Command) < 0) _unprotected.Add(new UnprotectedCommand(protection.Command, GapKind.CaptureMissing, "displaced", true));
                    return true;
                }
                int at = CourseOf(protection);
                if (at < 0) return publishing;
                _courses[at].Displaced = true;
                return true;
            }
        }

        // [Constraint] Hold replaces the open standing once with its immutable boundary inputs, never duplicates it. A
        //   protection has at most one claim. Boundary retries and retirement both claim before any collaborator call;
        //   contention skips this protection and leaves it owed. Release advances only that claim's stage or preserves
        //   it for retry; it never reopens boundary/start admission. Ended removes it only after the holder's actual
        //   End. No collaborator/native call or disposal occurs under this short gate. Displaced optional protections
        //   are removed with their own-use final gaps; a Required protection is never displaced.
        internal void Hold(PendingBoundary boundary)
        {
            lock (_gate)
            {
                if (CourseOf(boundary.Protection) >= 0) return;
                bool open = false;
                for (int i = _open.Count - 1; i >= 0; i--)
                {
                    if (!ReferenceEquals(_open[i], boundary.Protection)) continue;
                    _open.RemoveAt(i);
                    open = true;
                }
                var course = new Course(boundary);
                int displaced = UnprotectedIndex(boundary.Command);
                if (!open && displaced >= 0 && _unprotected[displaced].Displaced)
                {
                    _unprotected.RemoveAt(displaced);
                    course.Displaced = true;
                }
                _courses.Add(course);
            }
        }

        internal ImmutableArray<FrameProtection> Pending()
        {
            lock (_gate)
            {
                FrameProtection[] pending = new FrameProtection[_courses.Count];
                for (int i = 0; i < pending.Length; i++) pending[i] = _courses[i].Boundary.Protection;
                return ImmutableArray.Create(pending);
            }
        }

        internal bool TryClaim(FrameProtection protection, out PendingBoundary boundary)
        {
            lock (_gate)
            {
                int at = CourseOf(protection);
                boundary = null;
                if (at < 0 || _courses[at].Claimed) return false;
                _courses[at].Claimed = true;
                boundary = _courses[at].Boundary;
                return true;
            }
        }

        // [Constraint] the course of `protection` was displaced by the buffer (Displace).
        internal bool IsDisplaced(FrameProtection protection)
        {
            lock (_gate)
            {
                int at = CourseOf(protection);
                return at >= 0 && _courses[at].Displaced;
            }
        }

        internal void Release(FrameProtection protection, PendingBoundary next)
        {
            lock (_gate)
            {
                int at = CourseOf(protection);
                if (at < 0) return;
                _courses[at].Boundary = next;
                _courses[at].Claimed = false;
            }
        }

        // [Constraint] the claim holder's actual End: the course leaves and the end is counted (Counted). A Start of
        //   its command still publishing this same protection has it consumed, so that call's later Opened does not
        //   reopen the ended protection.
        internal void Ended(FrameProtection protection, ProtectionEnd end, bool windowed)
        {
            lock (_gate)
            {
                int at = CourseOf(protection);
                if (at >= 0)
                {
                    for (int i = 0; i < _publishing.Count; i++)
                        if (SameCommand(_publishing[i].Command, _courses[at].Boundary.Command)) _publishing[i].Consumed = protection;
                    _courses.RemoveAt(at);
                }
                Count(end, windowed);
            }
        }

        // [Constraint] counts one protection's end: Transferred as a transferred window, Abandoned as an abandoned
        //   window only when a window was decided, Unresolved always (a window whose delivery stayed unknown, or with
        //   no established terminal an open protection no ending reached); Released is no window.
        internal void Counted(ProtectionEnd end, bool windowed) { lock (_gate) Count(end, windowed); }

        internal int WindowsTransferred { get { lock (_gate) return _transferred; } }
        internal int WindowsAbandoned { get { lock (_gate) return _abandoned; } }
        internal int WindowsUnresolved { get { lock (_gate) return _unresolved; } }

        // [Constraint] retirement reached its producer fences: from the first fence attempt on, every producer's final
        //   gaps may be fixed, so a later attempt sends no delivery, Flush or gap again and only repeats the fences.
        internal void BeginFencing() { lock (_gate) _fencing = true; }
        internal bool Fencing { get { lock (_gate) return _fencing; } }

        // [Constraint] the final gap count each producer's last retirement answered, and deferred temporary files.
        internal void Settled(int finalGaps, int deferred)
        {
            lock (_gate)
            {
                _finalGaps = finalGaps;
                _deferred = deferred;
            }
        }

        internal int FinalGaps { get { lock (_gate) return _finalGaps; } }
        internal int TemporaryFilesDeferred { get { lock (_gate) return _deferred; } }

        // [Constraint] startup publication and source cutoff use this same gate. A late admitted resource remains
        //   owned for cleanup, but no call publishes Started after cutoff or retirement began.
        internal bool TryPublishStarted()
        {
            lock (_gate)
            {
                if (_latched || (_phase != CapturePhase.Starting && _phase != CapturePhase.Started)) return false;
                _phase = CapturePhase.Started;
                _owed = CaptureOwedStage.None;
                return true;
            }
        }

        internal void Move(CapturePhase next, CaptureOwedStage owed)
        {
            lock (_gate)
            {
                if (_phase == CapturePhase.Retired) return;
                _phase = next;
                _owed = owed;
            }
        }

        private void Count(ProtectionEnd end, bool windowed)
        {
            if (end == ProtectionEnd.Transferred) _transferred++;
            else if (end == ProtectionEnd.Abandoned && windowed) _abandoned++;
            else if (end == ProtectionEnd.Unresolved) _unresolved++;
        }

        private int OpenIndex(CommandReference command)
        {
            for (int i = 0; i < _open.Count; i++) if (SameCommand(_open[i].Command, command)) return i;
            return -1;
        }

        private int UnprotectedIndex(CommandReference command)
        {
            for (int i = 0; i < _unprotected.Count; i++) if (SameCommand(_unprotected[i].Command, command)) return i;
            return -1;
        }

        private int CourseOf(FrameProtection protection)
        {
            for (int i = 0; i < _courses.Count; i++) if (ReferenceEquals(_courses[i].Boundary.Protection, protection)) return i;
            return -1;
        }

        // [Constraint] one command: its execution ignoring ASCII letter case, AdmissionId and Sequence.
        private static bool SameCommand(CommandReference a, CommandReference b)
        {
            if (a == null || b == null) return false;
            return string.Equals(a.ExecutionId, b.ExecutionId, StringComparison.OrdinalIgnoreCase) && string.Equals(a.AdmissionId, b.AdmissionId) && a.Sequence == b.Sequence;
        }

        // [Constraint] the command's ending (Locate) found and settled it while a Start of it, still publishing now,
        //   was in flight. Known only while such a Start acts.
        private bool EndingRan(CommandReference command)
        {
            for (int i = 0; i < _publishing.Count; i++) if (_publishing[i].Ending && SameCommand(_publishing[i].Command, command)) return true;
            return false;
        }

        // [Constraint] a live protection of a command whose ending already settled its uses: its only remaining step is
        //   the End, Released, with no still, window or use left to record.
        private static PendingBoundary Settled(FrameProtection protection, CommandReference command)
        {
            return new PendingBoundary(protection, command, protection.From, 0, null, null, null, null, BoundaryDeliveryStage.End, ProtectionEnd.Released);
        }

        // [Constraint] one Start call's publication in flight: its command, the handle the buffer displaced before the
        //   call published it, the handle whose standing an ending consumed while it was in flight (each null while
        //   none), and whether the command's ending settled it meanwhile (Ending), read and changed only under the
        //   gate.
        private sealed class Publication
        {
            internal Publication(CommandReference command) { Command = command; }
            internal CommandReference Command { get; }
            internal FrameProtection Displaced;
            internal FrameProtection Consumed;
            internal bool Ending;
        }

        // [Constraint] one pending course: its current boundary snapshot, whether a driver holds its claim, and whether
        //   the buffer displaced its protection.
        private sealed class Course
        {
            internal Course(PendingBoundary boundary) { Boundary = boundary; }
            internal PendingBoundary Boundary;
            internal bool Claimed;
            internal bool Displaced;
        }
    }
}
