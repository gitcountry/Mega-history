// ◆ Exclusively opened lock files; released by handle close or process exit.
using System;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    // [Constraint] Each lock is one file in the configured directory ("run.lock", "waiter.lock"), opened with no
    //   sharing: Windows ends the hold when this owner closes the handle or its process exits. The file itself is
    //   never deleted; holding it is the open handle.
    // [Constraint] TryTake never waits and decides elapsed first: the cut is read before any other answer, again
    //   before each native submission (creating the directory, opening the file) and once more after the open
    //   returned: after a successful open, whose handle is closed again when the cut lapsed meanwhile, and after a
    //   sharing or lock violation, which answers Expired rather than Busy when the cut lapsed during the open. A
    //   lapsed cut answers Expired, also when the token is withdrawn too and for a lock this instance already holds;
    //   a withdrawn token answers Unavailable; either way nothing is held. Another holder's open handle (sharing or
    //   lock violation) is Busy; any other failure, including a missing or unusable directory or a directory at the
    //   lock path, is Unavailable. A lock this instance already holds is Busy too.
    // [Constraint] Close releases a lock only for the exact hold object TryTake issued for it (a stale or foreign
    //   hold, even with the same lock name, changes nothing) and runs whatever the cut.
    internal sealed class DispatchExclusion : IDispatchExclusion
    {
        private const int SharingViolation = unchecked((int)0x80070020);
        private const int LockViolation = unchecked((int)0x80070021);

        private readonly string _directory;
        private readonly TimeProvider _time;
        private readonly object _gate = new object();
        private FileStream _run;
        private FileStream _waiter;
        private DispatchHold _runHold;
        private DispatchHold _waiterHold;

        internal DispatchExclusion(string directory, TimeProvider time)
        {
            _directory = directory;
            _time = time;
        }

        public DispatchHold TryTake(DispatchLock which, MonotonicCut cut, CancellationToken cancellation)
        {
            DispatchHoldStatus? stop = Admit(cut, cancellation);
            if (stop.HasValue) return new DispatchHold(stop.Value, which);
            lock (_gate)
            {
                if (Stream(which) != null) return new DispatchHold(DispatchHoldStatus.Busy, which);
            }
            if (string.IsNullOrEmpty(_directory) || !Path.IsPathRooted(_directory)) return new DispatchHold(DispatchHoldStatus.Unavailable, which);
            try { Directory.CreateDirectory(_directory); }
            catch (IOException) { return new DispatchHold(DispatchHoldStatus.Unavailable, which); }
            catch (UnauthorizedAccessException) { return new DispatchHold(DispatchHoldStatus.Unavailable, which); }
            catch (ArgumentException) { return new DispatchHold(DispatchHoldStatus.Unavailable, which); }
            catch (NotSupportedException) { return new DispatchHold(DispatchHoldStatus.Unavailable, which); }

            stop = Admit(cut, cancellation);
            if (stop.HasValue) return new DispatchHold(stop.Value, which);
            FileStream opened;
            try { opened = new FileStream(Path.Combine(_directory, which == DispatchLock.Run ? "run.lock" : "waiter.lock"), FileMode.OpenOrCreate, FileAccess.Read, FileShare.None); }
            catch (IOException failure) when (failure.HResult == SharingViolation || failure.HResult == LockViolation)
            {
                stop = Admit(cut, cancellation);
                return new DispatchHold(stop.HasValue ? stop.Value : DispatchHoldStatus.Busy, which);
            }
            catch (IOException) { return new DispatchHold(DispatchHoldStatus.Unavailable, which); }
            catch (UnauthorizedAccessException) { return new DispatchHold(DispatchHoldStatus.Unavailable, which); }
            catch (ArgumentException) { return new DispatchHold(DispatchHoldStatus.Unavailable, which); }
            catch (NotSupportedException) { return new DispatchHold(DispatchHoldStatus.Unavailable, which); }

            stop = Admit(cut, cancellation);
            if (stop.HasValue)
            {
                opened.Dispose();
                return new DispatchHold(stop.Value, which);
            }
            var hold = new DispatchHold(DispatchHoldStatus.Held, which);
            lock (_gate)
            {
                if (Stream(which) != null)
                {
                    opened.Dispose();
                    return new DispatchHold(DispatchHoldStatus.Busy, which);
                }
                if (which == DispatchLock.Run) { _run = opened; _runHold = hold; }
                else { _waiter = opened; _waiterHold = hold; }
            }
            return hold;
        }

        public void Close(DispatchHold hold)
        {
            if (hold == null || hold.Status != DispatchHoldStatus.Held) return;
            FileStream held = null;
            lock (_gate)
            {
                if (hold.Which == DispatchLock.Run && ReferenceEquals(hold, _runHold)) { held = _run; _run = null; _runHold = null; }
                else if (hold.Which == DispatchLock.Waiter && ReferenceEquals(hold, _waiterHold)) { held = _waiter; _waiter = null; _waiterHold = null; }
            }
            if (held != null) held.Dispose();
        }

        private FileStream Stream(DispatchLock which)
        {
            return which == DispatchLock.Run ? _run : _waiter;
        }

        private DispatchHoldStatus? Admit(MonotonicCut cut, CancellationToken cancellation)
        {
            if (cut.Lapsed(_time.GetElapsedTime(cut.EntryTimestamp))) return DispatchHoldStatus.Expired;
            if (cancellation.IsCancellationRequested) return DispatchHoldStatus.Unavailable;
            return null;
        }
    }
}
