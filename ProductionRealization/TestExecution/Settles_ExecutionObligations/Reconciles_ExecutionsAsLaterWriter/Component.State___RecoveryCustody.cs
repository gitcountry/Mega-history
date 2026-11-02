//◆ Retain only the actual record courses whose native custody has not retired.
//◆ Best-known arts: linear resource ownership; explicit state transitions; independent consistency boundaries.
//◇ Minimal sufficiency: unfinished owners only, with no discovered job history or scheduler registry.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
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

        private sealed class Held
        {
            internal Held(ExecutionBinding binding, IRecordControl control, IRecordCommands commands,
                IRecordWork work)
                : this(binding, control, commands, work, false, null, null, null)
            {
            }

            private Held(ExecutionBinding binding, IRecordControl control, IRecordCommands commands,
                IRecordWork work, bool passReserved, IEvidenceFactReader cursor, ICommandFactReader commandCursor,
                RecordOpenAnswer opened)
            {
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
            //◆ The standing of the one native open this course accepted, so a later pass resumes it.
            internal RecordOpenAnswer Opened { get; }

            //◆ The same held offers with one slot replaced, so a slot moves only by replacing the whole entry
            //◆  and the offers or accepted open it holds can never be rebound.
            internal Held Reserving(bool passReserved)
            {
                return new Held(Binding, Control, Commands, Work, passReserved, Cursor, CommandCursor, Opened);
            }

            internal Held Holding(IEvidenceFactReader cursor)
            {
                return new Held(Binding, Control, Commands, Work, PassReserved, cursor, CommandCursor, Opened);
            }

            internal Held HoldingCommands(ICommandFactReader cursor)
            {
                return new Held(Binding, Control, Commands, Work, PassReserved, Cursor, cursor, Opened);
            }

            internal Held Accepting(RecordOpenAnswer opened)
            {
                return new Held(Binding, Control, Commands, Work, PassReserved, Cursor, CommandCursor, opened);
            }
        }
    }
}
