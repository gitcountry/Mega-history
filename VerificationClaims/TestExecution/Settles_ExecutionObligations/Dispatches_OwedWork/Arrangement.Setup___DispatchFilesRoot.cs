//◆ Scope: Owns exclusion-file holders, one relative-path control and one held native Run open.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork;
using Mega.Tests.TestFacilities.Controls_FileOplocks;

namespace Mega.Tests.TestExecution.Settles_ExecutionObligations.Dispatches_OwedWork
{
    //◆ Invariant:    The case owns a GUID-named root under process TEMP. Dispose removes it only after the held open
    //◆               and its acquisition call both end.
    //◆               A registered relative-path control is removed only after every owned dispatcher retires.
    internal sealed class DispatchFilesRootSetup : IDisposable
    {
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use the expected Run filename independently of the subject's private constant.
        //◇   Because:    A renamed production file would leave the held file untouched and fail the case's positive
        //◇               arrival check.
        private const string RunFileName = "run.lock";
        private static readonly TimeSpan JoinBound = TimeSpan.FromSeconds(60);
        private FileOpenOplock _hold;
        private Thread _acquiring;
        //◆ Invariant:    The acquisition finally signals completion after AcquireRun returns or throws. Concurrent
        //◆               observation uses that signal rather than thread liveness or an unsynchronized answer.
        private readonly ManualResetEventSlim _acquisitionEnded = new ManualResetEventSlim(false);
        private bool _signalDisposed;
        private WorkerExclusionStanding? _standing;
        private Exception _thrown;
        private readonly List<IWorkDispatchRetirement> _retirements = new List<IWorkDispatchRetirement>();
        private string _strayPath;

        internal DispatchFilesRootSetup()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                "mega-dispatch-files-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        internal string Path { get; }

        internal DispatchFiles Own(DispatchFiles files)
        {
            _retirements.Add(files);
            return files;
        }

        internal void Own(IWorkDispatchRetirement retirement) { _retirements.Add(retirement); }

        internal string Sub(string name)
        {
            string sub = System.IO.Path.Combine(Path, name);
            Directory.CreateDirectory(sub);
            return sub;
        }

        internal string Uncreated(string name)
        {
            return System.IO.Path.Combine(Path, name);
        }

        internal string UncreatedRelative()
        {
            if (_strayPath != null) throw new InvalidOperationException("the case already owns a relative-path control");
            string name = "mega-dispatch-relative-" + Guid.NewGuid().ToString("N");
            string path = System.IO.Path.Combine(Directory.GetCurrentDirectory(), name);
            if (Directory.Exists(path) || File.Exists(path))
                throw new InvalidOperationException("the fresh relative-path control already exists: " + path);
            _strayPath = path;
            return name;
        }

        //◆ Precondition:
        //◆   Requires:   Use the same configured exclusion directory as the subject instance.
        //◆   By:         The case.
        //◆ Duty:
        //◆   Actor:      The arrangement.
        //◆   Do:         Hold the real Run file open with an unacknowledged Windows oplock and run the instance's
        //◆               AcquireRun on an owned thread. Release and join on every exit, reporting unsettled cleanup
        //◆               beside any primary failure.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Pre-create the Run file before taking the oplock.
        //◇   Because:    An exact existing file is needed for the hold. The break shows a conflicting open, and the
        //◇               call's independent completion signal identifies whether that acquisition remains pending.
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

        //◆ BoundInference:
        //◆   From:       The oplock break arrives within the observation bound.
        //◆   Warrants:   A conflicting native open reached this exact Run file.
        //◆   LeavesOpen: The opener's identity and whether the arranged acquisition is still pending.
        internal bool AwaitHeldRunOpen(TimeSpan timeout)
        {
            return _hold != null && _hold.WaitBreak(timeout);
        }

        internal bool HeldRunUnreturned
        {
            get { return !_acquisitionEnded.IsSet; }
        }

        //◆ Precondition: The arrangement returned with the held acquisition joined before this answer is read.
        internal WorkerExclusionStanding? HeldRunStanding { get { return _standing; } }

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
            //◇ JustifyNonobviousChoice:
            //◇   Choice:     Use a background thread for host-exit safety.
            //◇   Because:    It still requires an actual join before cleanup can remove files.
            _acquiring.IsBackground = true;
            _acquiring.Start();
        }

        //◆ Duty:
        //◆   Actor:      The arrangement.
        //◆   Do:         Close the oplock and join the actual acquisition before reporting cleanup settled. Preserve
        //◆               the thread reference, signal and root while the join is unconfirmed. Repeated cleanup is safe.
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
            var failures = new List<Exception>();
            foreach (IWorkDispatchRetirement retirement in _retirements)
            {
                try
                {
                    var cut = new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromHours(1));
                    ReaderCloseAnswer answer = retirement.Retire(cut, CancellationToken.None);
                    if (answer.Status != ReaderCloseStatus.Retired)
                        throw new InvalidOperationException("an owned dispatcher did not retire: "
                            + answer.Status + "/" + answer.Fault);
                }
                catch (Exception failure) { failures.Add(failure); }
            }
            if (failures.Count > 0)
                throw new AggregateException("exclusion cleanup was not confirmed; retained " + Path, failures);
            foreach (string directory in new[] { _strayPath, Path })
            {
                try { if (directory != null && Directory.Exists(directory)) Directory.Delete(directory, true); }
                catch (Exception failure) { failures.Add(failure); }
            }
            if (failures.Count > 0) throw new AggregateException("owned exclusion directories were not removed", failures);
        }
    }
}
