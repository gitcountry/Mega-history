// ◆ Controlled delivery at the real admission boundary: forwards every BeginTail to the actual writer's tail and, once
//   armed, runs one action after the next real admission has returned.
using System;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.Tests.TestFacilities.Controls_FileOplocks;

namespace Mega.Tests.TestExecution.Maintains_ExecutionRecord
{
    // [Constraint] it never answers for the authority: the status and tail are exactly the real writer's. The armed
    //   action only moves logical time (or another case-owned control) between the real admission and the caller's
    //   next step, then disarms.
    internal sealed class AdmissionDeliveryTail : IExecutionWriteTail, IDisposable
    {
        private readonly IExecutionWriteTail _real;
        private Action _afterNextAdmission;
        private string _oplockPath;
        private ManualResetEventSlim _oplockReady;
        private FileOpenOplock _oplock;

        internal AdmissionDeliveryTail(IExecutionWriteTail real) { _real = real; }

        internal void ArmAfterNextAdmission(Action action) { _afterNextAdmission = action; }

        // [Constraint] the new bounded derivation may read the log before any write tail. This hold is installed
        //   only after the real authority admits the mutating call, so its break witnesses that call's native open.
        //   The case closes it and joins the issuing task before disposing this arrangement.
        internal void ArmOplockAfterNextAdmission(string path)
        { _oplockPath = path; _oplockReady = new ManualResetEventSlim(false); }

        internal bool WaitOplockBreak(TimeSpan watchdog)
        { return _oplockReady.Wait(watchdog) && _oplock != null && _oplock.WaitBreak(watchdog); }

        internal void CloseOplock() { if (_oplock != null) _oplock.Close(); }

        public void Dispose()
        {
            CloseOplock();
            if (_oplockReady != null) _oplockReady.Dispose();
        }

        public BeginTailStatus BeginTail(BeginTailRequest request, out IWriteTail tail)
        {
            BeginTailStatus status = _real.BeginTail(request, out tail);
            if (status == BeginTailStatus.Admitted && _oplockPath != null)
            {
                string path = _oplockPath; _oplockPath = null;
                try { _oplock = FileOpenOplock.Open(path); }
                catch
                {
                    tail.Dispose(); tail = null;
                    throw;
                }
                finally { _oplockReady.Set(); }
            }
            Action action = _afterNextAdmission;
            _afterNextAdmission = null;
            if (action != null) action();
            return status;
        }
    }
}
