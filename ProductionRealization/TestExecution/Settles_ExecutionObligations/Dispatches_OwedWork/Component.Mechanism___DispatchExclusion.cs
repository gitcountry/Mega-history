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
    // [Constraint] TryTake never waits: each native submission (creating the directory, opening the file) starts only
    //   after the cut is checked, elapsed first; a lapsed cut answers Expired, a withdrawn token answers Unavailable,
    //   with nothing taken. Another holder's open handle (sharing or lock violation) is Busy; any other failure,
    //   including a missing or unusable directory, is Unavailable. A lock this instance already holds is Busy too.
    //   Close disposes only a handle this instance holds and runs whatever the cut.
    internal sealed class DispatchExclusion : IDispatchExclusion
    {
        private const int SharingViolation = unchecked((int)0x80070020);
        private const int LockViolation = unchecked((int)0x80070021);

        private readonly string _directory;
        private readonly TimeProvider _time;
        private readonly object _gate = new object();
        private FileStream _run;
        private FileStream _waiter;

        internal DispatchExclusion(string directory, TimeProvider time)
        {
            _directory = directory;
            _time = time;
        }

        public DispatchHold TryTake(DispatchLock which, MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate)
            {
                if (Held(which) != null) return new DispatchHold(DispatchHoldStatus.Busy, which);
            }
            if (string.IsNullOrEmpty(_directory) || !Path.IsPathRooted(_directory)) return new DispatchHold(DispatchHoldStatus.Unavailable, which);
            DispatchHoldStatus? stop = Admit(cut, cancellation);
            if (stop.HasValue) return new DispatchHold(stop.Value, which);
            try { Directory.CreateDirectory(_directory); }
            catch (IOException) { return new DispatchHold(DispatchHoldStatus.Unavailable, which); }
            catch (UnauthorizedAccessException) { return new DispatchHold(DispatchHoldStatus.Unavailable, which); }
            catch (ArgumentException) { return new DispatchHold(DispatchHoldStatus.Unavailable, which); }
            catch (NotSupportedException) { return new DispatchHold(DispatchHoldStatus.Unavailable, which); }

            stop = Admit(cut, cancellation);
            if (stop.HasValue) return new DispatchHold(stop.Value, which);
            FileStream opened;
            try { opened = new FileStream(Path.Combine(_directory, which == DispatchLock.Run ? "run.lock" : "waiter.lock"), FileMode.OpenOrCreate, FileAccess.Read, FileShare.None); }
            catch (IOException failure) when (failure.HResult == SharingViolation || failure.HResult == LockViolation) { return new DispatchHold(DispatchHoldStatus.Busy, which); }
            catch (IOException) { return new DispatchHold(DispatchHoldStatus.Unavailable, which); }
            catch (UnauthorizedAccessException) { return new DispatchHold(DispatchHoldStatus.Unavailable, which); }
            catch (ArgumentException) { return new DispatchHold(DispatchHoldStatus.Unavailable, which); }
            catch (NotSupportedException) { return new DispatchHold(DispatchHoldStatus.Unavailable, which); }

            lock (_gate)
            {
                if (Held(which) != null)
                {
                    opened.Dispose();
                    return new DispatchHold(DispatchHoldStatus.Busy, which);
                }
                if (which == DispatchLock.Run) _run = opened;
                else _waiter = opened;
            }
            return new DispatchHold(DispatchHoldStatus.Held, which);
        }

        public void Close(DispatchHold hold)
        {
            if (hold == null || hold.Status != DispatchHoldStatus.Held) return;
            FileStream held;
            lock (_gate)
            {
                held = Held(hold.Which);
                if (hold.Which == DispatchLock.Run) _run = null;
                else _waiter = null;
            }
            if (held != null) held.Dispose();
        }

        private FileStream Held(DispatchLock which)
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
