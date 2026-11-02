//◆ Owns one fresh temp root for exclusion files and observations, and one held native Run open on it.
//◆ Best-known arts: per-case filesystem isolation; owner-driven cleanup; release and join before removal.
//◇ Minimal sufficiency: one owned root with named subdirectories and one existing neutral oplock facility.
using System;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork;
using Mega.Tests.TestFacilities.Controls_FileOplocks;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    //◆ Under the process TEMP directory with a fresh GUID name, so concurrent cases and runs never share a
    //◆  root. Dispose first ends this owner's own held open and the call it holds, and removes the root only
    //◆  once that actually ended, so the delete never races a live handle.
    internal sealed class DispatchFilesRootSetup : IDisposable
    {
        //◆ The Run exclusion file this owner's held open is taken on, stated here independently of the
        //◆  mechanism's own private constant: a renamed production file leaves the hold on nothing, which
        //◆  fails the case that waits for a real open rather than passing quietly.
        private const string RunFileName = "run.lock";
        //◆ This owner's own finite bound for ending its held activity. It bounds the observation, never the
        //◆  work: an unjoined acquisition is reported, never reported as ended.
        private static readonly TimeSpan JoinBound = TimeSpan.FromSeconds(60);
        private FileOpenOplock _hold;
        private Thread _acquiring;
        //◆ Set only in the held acquisition's own finally, after AcquireRun actually returned or threw:
        //◆  the one safe cross-thread completion signal this owner publishes. A concurrent reader checks
        //◆  this event, never Thread.IsAlive (which can still read true briefly after a delegate body
        //◆  returns) and never a nullable-struct field read without that barrier.
        private readonly ManualResetEventSlim _acquisitionEnded = new ManualResetEventSlim(false);
        private bool _signalDisposed;
        private WorkerExclusionStanding? _standing;
        private Exception _thrown;

        internal DispatchFilesRootSetup()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                "mega-dispatch-files-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        internal string Path { get; }

        internal string Sub(string name)
        {
            string sub = System.IO.Path.Combine(Path, name);
            Directory.CreateDirectory(sub);
            return sub;
        }

        //◇ A name under this root that is deliberately never created, for a missing-directory observation.
        internal string Uncreated(string name)
        {
            return System.IO.Path.Combine(Path, name);
        }

        //◆ Runs one case body while this owner holds a real unacknowledged Windows oplock on the given
        //◆  exclusion directory's Run file and runs that instance's own AcquireRun of that same file on an
        //◆  owned thread, then releases the hold and joins the actual call before returning, so the body's
        //◆  later observations read an ended call. The hold is released and the call joined on every exit,
        //◆  an assertion fault included; a primary failure keeps its own stack and is reported together
        //◆  with an unconfirmed release or join instead of being replaced by it.
        //◆ The caller passes the same exclusion directory the instance was configured with; a mismatch leaves
        //◆  the hold on a file nothing opens, which its own positive wait then refuses.
        //◇ The Run file is pre-created empty so the oplock can be taken on that exact path before the subject
        //◇  opens it. The oplock's break event only establishes that some conflicting native open arrived and
        //◇  is held there, never which open: any conflicting open of that same file breaks the same oplock.
        //◇ The completion signal below, not the break, establishes that this exact call has not returned.
        internal void UnderHeldRunOpen(DispatchFiles files, string exclusionDirectory, MonotonicCut cut,
            Action body)
        {
            Hold(files, exclusionDirectory, cut);
            try
            {
                body();
            }
            catch (Exception primary)
            {
                string unconfirmed = Release();
                if (unconfirmed != null) throw new AggregateException(unconfirmed, primary);
                throw;
            }
            string ended = Release();
            if (ended != null) throw new InvalidOperationException(ended);
        }

        //◆ True once a real conflicting open has reached the held Run file and is being stalled there by
        //◆  the oplock. This observes that some native open arrived, never which one: an unrelated opener
        //◆  would break the same oplock. False means none arrived within the timeout, so no case may claim
        //◆  a native open is stalled at all.
        internal bool AwaitHeldRunOpen(TimeSpan timeout)
        {
            return _hold != null && _hold.WaitBreak(timeout);
        }

        //◆ True while the held acquisition's own completion signal is unset: this call's own finally sets
        //◆  it only after AcquireRun actually returned or threw, so a concurrent read of this event, not
        //◆  Thread.IsAlive or an unsynchronized nullable-struct read, is what establishes that this exact
        //◆  call has not come back. While the hold is in place the open cannot complete, so a true reading
        //◆  here is settled, not a timing guess.
        internal bool HeldRunUnreturned
        {
            get { return !_acquisitionEnded.IsSet; }
        }

        //◆ The standing the held acquisition actually answered, and null while it answered none. Meaningful
        //◆  only after UnderHeldRunOpen returned, whose confirmed join publishes it.
        internal WorkerExclusionStanding? HeldRunStanding { get { return _standing; } }

        //◆ The failure the held acquisition threw instead of answering, kept so its case reports it rather
        //◆  than an unobserved thread ending the test host.
        internal Exception HeldRunFailure { get { return _thrown; } }

        private void Hold(DispatchFiles files, string exclusionDirectory, MonotonicCut cut)
        {
            string runFile = System.IO.Path.Combine(exclusionDirectory, RunFileName);
            Directory.CreateDirectory(exclusionDirectory);
            File.WriteAllBytes(runFile, new byte[0]);
            _hold = FileOpenOplock.Open(runFile);
            _acquiring = new Thread(delegate ()
            {
                try { _standing = files.AcquireRun(cut, CancellationToken.None); }
                catch (Exception failure) { _thrown = failure; }
                finally { _acquisitionEnded.Set(); }
            });
            //◇ A background thread is only a host-exit safety net should a join ever time out. It is neither a
            //◇  join nor owned cleanup.
            _acquiring.IsBackground = true;
            _acquiring.Start();
        }

        //◆ Closes the oplock, which releases the held open, then joins the actual acquisition and reports what
        //◆  is unconfirmed: null only once that call has truly ended. Idempotent, so a case and this owner's
        //◆  own disposal may both reach it. An unjoined call keeps its thread reference and authorizes no
        //◆  removal of the root, and disposes no signal that call could still set.
        private string Release()
        {
            string released = null;
            if (_hold != null)
            {
                try { _hold.Close(); }
                catch (Exception failure)
                { released = "the native Run hold was not released cleanly: " + failure.Message; }
                _hold = null;
            }
            if (_acquiring == null)
            {
                DisposeSignal();
                return released;
            }
            if (!_acquiring.Join(JoinBound))
                return Combined(released,
                    "the held Run acquisition did not end within its join bound, so its thread may still act");
            _acquiring = null;
            DisposeSignal();
            return released;
        }

        //◆ Disposes the completion signal once, only once no thread can still call its Set.
        private void DisposeSignal()
        {
            if (_signalDisposed) return;
            _signalDisposed = true;
            _acquisitionEnded.Dispose();
        }

        private static string Combined(string first, string second)
        {
            if (first == null) return second;
            return first + "; " + second;
        }

        public void Dispose()
        {
            string unconfirmed = Release();
            if (unconfirmed != null)
                throw new InvalidOperationException(unconfirmed + "; the owned root is retained at " + Path);
            if (Directory.Exists(Path)) Directory.Delete(Path, true);
        }
    }
}
