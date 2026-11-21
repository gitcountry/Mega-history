//◆ Scope: Owns a windowless child in the test Job; release ends it with code 23.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.TestExecution.Controls_OwnedProcesses.Holds_OwnedProcessHandles
{
    //◆ Scope:        Nothing here pins, observes or kills it for the store under test; the start time is read
    //◆               independently through System.Diagnostics.
    internal sealed class OwnedChildSetup : IDisposable
    {
        internal const int ExitCode = 23;
        private static readonly TimeSpan Published = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan Ended = TimeSpan.FromSeconds(30);
        private readonly ChildRoot _root;
        private readonly Task<JobLaunchResult> _job;
        private JobLaunchResult _finished;
        private bool _disposed;

        //◆ Precondition: Use the original bound test output.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use a windowless executable for the file-only child.
        //◇   Because:    WinExe gives this file-only child no console-helper lifetime.
        internal OwnedChildSetup()
        {
            _root = new ChildRoot("owned-child-");
            try
            {
                string command = ChildRoot.Quote(LaunchedChild.Executable) + " owned-child " + ChildRoot.Quote(_root.Path);
                string root = _root.Path;
                _job = Task.Factory.StartNew(() => JobLaunch.Run(command, root, System.IO.Path.Combine(root, "stdout.txt"), System.IO.Path.Combine(root, "stderr.txt"), 60000, IntPtr.Zero), TaskCreationOptions.LongRunning);
                int pid;
                if (!_root.WaitPublished(Published, () => _job.IsCompleted, out pid))
                    throw new InvalidOperationException("the owned child published no pid: " + Describe());
                Pid = pid;
                using (Process independent = Process.GetProcessById(pid))
                    IndependentStartTime = new DateTimeOffset(independent.StartTime.ToUniversalTime(), TimeSpan.Zero);
            }
            catch (Exception primary)
            {
                var failures = new List<Exception> { primary };
                OwnedProcessCase.CleanupStep(failures, _root.Release);
                bool joined = _job == null;
                if (_job != null) OwnedProcessCase.CleanupStep(failures, () =>
                {
                    if (!_job.Wait(Ended))
                        throw new TimeoutException("the failed owned-child setup did not join; retained " + _root.Path);
                    joined = true;
                });
                if (joined) OwnedProcessCase.CleanupStep(failures, _root.Dispose);
                if (failures.Count > 1)
                    throw new AggregateException("owned-child setup and cleanup failed; inputs at " + _root.Path, failures);
                throw;
            }
        }

        internal int Pid { get; }
        internal DateTimeOffset IndependentStartTime { get; }
        internal string Root { get { return _root.Path; } }

        private static int Main(string[] args)
        {
            if (args.Length == 2 && args[0] == "owned-child") return ChildRoot.PublishThenAwaitRelease(args[1], ExitCode);
            return LaunchedChild.Run(args);
        }

        //◆ Duty:
        //◆   Actor:      The child arrangement
        //◆   Do:         Lets the child end on its own (never a kill from this arrangement), joins it and requires the
        //◆               facility's normal completion of exactly one process: even a short-lived extra process in this
        //◆               one-child Job fails.
        internal JobLaunchResult Finish()
        {
            if (_finished != null) return _finished;
            _root.Release();
            if (!_job.Wait(Ended)) throw new InvalidOperationException("the owned child did not end after its release");
            JobLaunchResult result = _job.Result;
            if (!result.NormalCompletion || !result.SingleProcess || result.ExitCode != ExitCode || result.ChildPid != Pid) throw new InvalidOperationException("the owned child did not complete normally: " + result.Describe());
            _finished = result;
            return result;
        }

        //◆ Duty:
        //◆   Actor:      The child arrangement
        //◆   Do:         Joins the Job run without releasing the child, for a case whose subject ended the child;
        //◆               returns the facility's account (the root's exit code included) without judging it.
        internal JobLaunchResult Join()
        {
            if (!_job.Wait(Ended)) throw new InvalidOperationException("the owned child's Job run did not end");
            return _job.Result;
        }

        //◆ Duty:
        //◆   Actor:      The child arrangement
        //◆   Do:         Releases the child if it still runs and joins it, then removes the root; a refusal of either
        //◆               is reported, and a later Dispose tries again.
        public void Dispose()
        {
            if (_disposed) return;
            if (!_job.IsCompleted)
            {
                _root.Release();
                if (!_job.Wait(Ended)) throw new InvalidOperationException("cleanup refused: the owned child did not end after its release: " + _root.Path);
            }
            _root.Dispose();
            _disposed = true;
        }

        private string Describe()
        {
            if (!_job.IsCompleted) return "the child is still running in " + _root.Path;
            return _job.IsFaulted ? _job.Exception.GetBaseException().Message : _job.Result.Describe();
        }
    }
}
