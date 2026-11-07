//◆ Owns this scenario's held frame open, held loopback navigation and the background stock-runner course.
//◆ Best-known arts: positive rendezvous; exception-safe ownership of one socket, one handle and one join.
//◇ Minimal sufficiency: One case-local listener and the existing oplock avoid a web server or a scheduler.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Mega.Tests.TestFacilities.Controls_FileOplocks;

namespace Mega.Tests.ProductGoals
{
    //◆ Owns three real resources: the background stock-runner join, a read-write-handle oplock on one
    //◆  promised frame, and a loopback TCP responder holding one navigation request. It decides nothing and
    //◆  asserts nothing; every phase is answered as a fact and the assertion owns every oracle.
    //◇ The oplock break names no opener (FSCTL_REQUEST_OPLOCK carries no requester identity); it witnesses
    //◇  only that some conflicting open of the held file arrived and is held inside CreateFile.
    //◆ Run always disposes this course, on every path including a failed body, combining a body fault with
    //◆  any cleanup fault rather than letting either silently replace the other; nothing is ever deleted.
    internal sealed class LiveSuccessorVideoCourse : IDisposable
    {
        //◆ The capture owner's own layout under the configured data root: one folder per execution, its frames
        //◆  beside it, one file per accepted observation named by that observation's increasing admission mark, so
        //◆  frame order is admission order and the ordinally last name is this execution's own latest frame.
        private const string FramesFolder = "frames";
        private const string FramePattern = "frame-*.jpg";
        private const string HeldBody = "<!doctype html><html><head><meta charset=\"utf-8\"><title>Mega successor"
            + "</title></head><body><h1 id=\"greeting\">Hello successor</h1></body></html>";
        private static readonly TimeSpan FramePollStep = TimeSpan.FromMilliseconds(50);
        private static readonly TimeSpan DisposeCourseJoin = TimeSpan.FromMinutes(4);

        private readonly StockRunnerCase _runnerCase;
        private readonly HeldLoopbackNavigation _navigation;
        private FileOpenOplock _hold;
        //◆ The alternative hold: this test process's own read handle on the same one frame, opened without
        //◆  delete sharing. Only one of the two is ever taken by a course.
        private FileStream _denied;
        private Task<SlimRun> _course;
        private volatile string _reportPath;
        private bool _disposed;

        //◆ Starts the loopback responder before any step text is built, so the successor's authored navigation
        //◆  target is this owner's own address and nonce rather than a guessed port. Private: Run is the only
        //◆  constructor and the only owner of this course's Dispose.
        private LiveSuccessorVideoCourse(StockRunnerCase runnerCase)
        {
            if (runnerCase == null) throw new ArgumentNullException(nameof(runnerCase));
            _runnerCase = runnerCase;
            MarkerFile = runnerCase.NewFile("live-successor-marker.txt");
            MarkerNonce = Guid.NewGuid().ToString("N");
            _navigation = new HeldLoopbackNavigation(HeldBody);
        }

        //◆ Constructs the course and runs body, then always disposes it exactly once: a body fault and a
        //◆  cleanup fault are both retained and combined, the same primary/cleanup shape
        //◆  Arrangement.Setup___ShippingRuntimeCommand.cs's WithRoots already uses, so an earlier assertion
        //◆  fault or an earlier course fault is never silently replaced by a later Dispose fault.
        internal static void Run(StockRunnerCase runnerCase, Action<LiveSuccessorVideoCourse> body)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));
            var course = new LiveSuccessorVideoCourse(runnerCase);
            Exception failure = null;
            try { body(course); }
            catch (Exception primary) { failure = primary; }
            finally
            {
                try { course.Dispose(); }
                catch (Exception cleanup)
                {
                    failure = failure == null ? cleanup
                        : new AggregateException("this course's body failed and its cleanup was not fully confirmed",
                            failure, cleanup);
                }
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        //◆ The marker path and nonce the course's own await-marker step is given: the course stays at that
        //◆  barrier until this owner has actually taken the frame hold.
        internal string MarkerFile { get; }
        internal string MarkerNonce { get; }

        //◆ The nonce path only this course's own navigation can ask for, and the absolute location the
        //◆  successor's EstablishSession row is authored with.
        internal string NavigationNonce { get { return _navigation.NavigationNonce; } }
        internal string StartLocation { get { return _navigation.StartLocation; } }

        //◆ The actual promised frame this owner holds; null until the hold was taken.
        internal string HeldFrame { get; private set; }

        //◆ The request target of the one held navigation request, exactly as it arrived; null while none has.
        internal string RequestTarget { get { return _navigation.RequestTarget; } }

        //◆ Every other connection this responder answered itself (a browser preconnect or a later asset ask),
        //◆  so a nonce request is never confused with one of them.
        internal int OtherRequests { get { return _navigation.OtherRequests; } }

        //◆ Why the held response could not be written, or null when it was written whole.
        internal string AnswerFault { get { return _navigation.AnswerFault; } }

        //◆ Whether the background course has already ended, which no phase of this overlap may be waiting on.
        internal bool CourseEnded { get { return _course != null && _course.IsCompleted; } }

        //◆ Launches the course on its own owned join, waits for outstandingCallOrdinal's own call to be
        //◆  outstanding (StillOutstanding), takes the oplock on a frame produced during that same call, confirms
        //◆  it is still outstanding once the oplock is actually granted, and only then publishes the marker
        //◆  nonce. The caller's own script fixes which call that ordinal names; this owner reads only counts. A
        //◆  missed window, an ambiguous data root or a course that ended first is a setup failure here, never a
        //◆  silently skipped hold.
        internal void BeginHeldCourse(IDictionary<string, string> environment, string[] steps,
            int outstandingCallOrdinal, TimeSpan bound)
        {
            Begin(environment, steps, outstandingCallOrdinal, bound, false);
        }

        //◆ The same course and the same rendezvous, holding that one frame with this test process's own read
        //◆  handle instead of the oplock: FileAccess.Read with FileShare.Read, which denies every delete of that
        //◆  name while it stands and still admits the ordinary encoder read (the encoder opens a frame
        //◆  Open/Read/FileShare.Read). A handle this process owns also outlives the runner child, so the hold
        //◆  stands across the course's own end, a drain and a later kick.
        //◇ The oplock scenario is untouched: that path still takes FileOpenOplock and this one never does, so
        //◇ AwaitConflictingFrameOpen stays the oplock course's own observation and is not available here.
        internal void BeginDeniedDeleteCourse(IDictionary<string, string> environment, string[] steps,
            int outstandingCallOrdinal, TimeSpan bound)
        {
            Begin(environment, steps, outstandingCallOrdinal, bound, true);
        }

        private void Begin(IDictionary<string, string> environment, string[] steps, int outstandingCallOrdinal,
            TimeSpan bound, bool denyDelete)
        {
            if (environment == null) throw new ArgumentNullException(nameof(environment));
            if (steps == null) throw new ArgumentNullException(nameof(steps));
            if (outstandingCallOrdinal <= 0) throw new ArgumentOutOfRangeException(nameof(outstandingCallOrdinal));
            if (_course != null) throw new InvalidOperationException("this course was already begun");
            _course = Task.Factory.StartNew(() => _runnerCase.Run(environment, path => _reportPath = path, steps),
                TaskCreationOptions.LongRunning);
            HeldFrame = FrameDuringOutstandingCall(outstandingCallOrdinal, bound);
            if (denyDelete) _denied = new FileStream(HeldFrame, FileMode.Open, FileAccess.Read, FileShare.Read);
            else _hold = FileOpenOplock.Open(HeldFrame);
            if (!StillOutstanding(outstandingCallOrdinal))
            {
                ReleaseFrameRead();
                throw new InvalidOperationException("call " + outstandingCallOrdinal
                    + " answered before this case's own hold was actually taken on " + HeldFrame);
            }
            File.WriteAllText(MarkerFile, MarkerNonce, new UTF8Encoding(false));
        }

        //◆ True once a conflicting open of the held frame has broken this oplock: an OS fact about the file
        //◆  that names no opener. False when none arrived within the bound, which claims no opener acted at all.
        internal bool AwaitConflictingFrameOpen(TimeSpan bound)
        {
            if (_hold == null) throw new InvalidOperationException("no frame is held to observe an open on");
            return _hold.WaitBreak(bound);
        }

        //◆ True once this responder has actually received and retained the course's own nonce request, which is
        //◆  the successor's authored navigation reaching the network; false when none arrived within the bound.
        internal bool AwaitNavigationRequest(TimeSpan bound)
        {
            return _navigation.AwaitNavigationRequest(bound);
        }

        //◆ Releases whichever hold this course took: closing the oplock handle completes a held break, and
        //◆  disposing the read handle is what first admits a delete of that frame. Idempotent, and the only
        //◆  release path, so Dispose ends either hold on every path including a failed body.
        internal void ReleaseFrameRead()
        {
            if (_hold != null) { _hold.Close(); _hold = null; }
            if (_denied != null) { _denied.Dispose(); _denied = null; }
        }

        internal void AnswerNavigation() { _navigation.AnswerNavigation(); }

        //◆ Joins the owned course and answers the one real SlimRun it produced; a course that does not end
        //◆  within the bound, or that faulted, is that failure and never a completed run.
        internal SlimRun AwaitCourse(TimeSpan bound)
        {
            if (_course == null) throw new InvalidOperationException("no course was begun to join");
            if (!_course.Wait(Milliseconds(bound)))
                throw new InvalidOperationException("the stock-runner course did not end within "
                    + Milliseconds(bound).ToString(CultureInfo.InvariantCulture) + " ms");
            return _course.Result;
        }

        //◆ Attempts every owned release and join, preserving each fault for the caller.
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            var faults = new List<Exception>();
            try { AnswerNavigation(); }
            catch (Exception failure) { faults.Add(failure); }
            try { ReleaseFrameRead(); }
            catch (Exception failure) { faults.Add(failure); }
            try { _navigation.Dispose(); }
            catch (Exception failure) { faults.Add(failure); }
            if (_course != null)
            {
                bool joined;
                try { joined = _course.Wait(Milliseconds(DisposeCourseJoin)); }
                catch (Exception failure) { faults.Add(failure); joined = false; }
                if (!joined)
                    faults.Add(new InvalidOperationException("the stock-runner course did not join within "
                        + Milliseconds(DisposeCourseJoin).ToString(CultureInfo.InvariantCulture) + " ms"));
            }
            if (faults.Count != 0)
                throw new AggregateException("this course's own cleanup was not fully confirmed", faults);
        }

        //◆ The report's own next-call/next-make and answer line counts, counting only complete lines (the same
        //◆  partial-read discipline StockRunnerProgress.Read uses): a torn last line counts toward neither.
        //◇ StockRunnerProgress itself keeps no field for these two prefixes, so this owner reads the report's
        //◇ own text directly rather than extend a shared helper for this one case.
        private static void ReportCounts(string reportPath, out int started, out int answered)
        {
            started = 0; answered = 0;
            if (reportPath == null || !File.Exists(reportPath)) return;
            string text;
            try
            {
                using (var stream = new FileStream(reportPath, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(stream)) text = reader.ReadToEnd();
            }
            catch (IOException) { return; }
            int complete = text.LastIndexOf('\n');
            if (complete < 0) return;
            string[] lines = text.Substring(0, complete + 1)
                .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string line in lines)
            {
                bool next = line.StartsWith("next-call ", StringComparison.Ordinal)
                    || line.StartsWith("next-make ", StringComparison.Ordinal);
                if (next) started++;
                else if (line.StartsWith("answer ", StringComparison.Ordinal)) answered++;
            }
        }

        //◆ True exactly when ordinal next-call/next-make lines have been written and ordinal-1 answered: the
        //◆  one authored call at that ordinal is in flight right now, blocked on its own exchange. Which call
        //◆  that ordinal names is the caller's own script; this owner reads only counts, never content.
        private bool StillOutstanding(int ordinal)
        {
            int started, answered;
            ReportCounts(_reportPath, out started, out answered);
            return started == ordinal && answered == ordinal - 1;
        }

        //◆ Waits for StillOutstanding(ordinal). A course that already passed it, or ended first, is a setup
        //◆  failure here rather than a silently missed window.
        private void AwaitOutstandingCall(int ordinal, Stopwatch waited, TimeSpan bound)
        {
            while (!StillOutstanding(ordinal))
            {
                int started, answered;
                ReportCounts(_reportPath, out started, out answered);
                if (started > ordinal || answered >= ordinal)
                    throw new InvalidOperationException("the course reached " + started + "/" + answered
                        + " before this case observed its own outstanding call " + ordinal);
                if (CourseEnded)
                    throw new InvalidOperationException("the course ended before its outstanding call " + ordinal
                        + " was observed: " + Ended());
                if (waited.Elapsed >= bound)
                    throw new InvalidOperationException("no outstanding call " + ordinal + " was observed within "
                        + Milliseconds(bound).ToString(CultureInfo.InvariantCulture) + " ms");
                Thread.Sleep(FramePollStep);
            }
        }

        //◆ The latest produced frame once a genuinely new one appears while ordinal's own call is still
        //◆  outstanding, re-confirmed right before it is returned. A frame already produced when the call
        //◆  became outstanding never qualifies as new; one produced after that call already answered is
        //◆  refused rather than silently held.
        private string FrameDuringOutstandingCall(int ordinal, TimeSpan bound)
        {
            Stopwatch waited = Stopwatch.StartNew();
            AwaitOutstandingCall(ordinal, waited, bound);
            string baseline = Produced();
            while (true)
            {
                string produced = Produced();
                if (produced != null && !string.Equals(produced, baseline, StringComparison.OrdinalIgnoreCase))
                {
                    if (!StillOutstanding(ordinal))
                        throw new InvalidOperationException("call " + ordinal + " already answered before this"
                            + " case could observe a new frame produced during it");
                    return produced;
                }
                if (CourseEnded)
                    throw new InvalidOperationException("the course ended before a new frame appeared during its"
                        + " outstanding call " + ordinal + ": " + Ended());
                if (waited.Elapsed >= bound)
                    throw new InvalidOperationException("no new frame appeared during the outstanding call "
                        + ordinal + " within " + Milliseconds(bound).ToString(CultureInfo.InvariantCulture) + " ms");
                Thread.Sleep(FramePollStep);
            }
        }

        //◆ Null while no ordinary execution folder of this data root holds a frame yet; a transient listing
        //◆  refusal is simply "not yet", because only an actual file can be held.
        private string Produced()
        {
            string[] executions;
            try { executions = Directory.GetDirectories(_runnerCase.DataRoot); }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            string latest = null;
            int holders = 0;
            foreach (string execution in executions)
            {
                string leaf = Path.GetFileName(execution);
                //◆ A dot-prefixed child is one of the root's own fixed folders, never a discoverable execution.
                if (leaf.Length == 0 || leaf[0] == '.') continue;
                string frames = Path.Combine(execution, FramesFolder);
                string[] produced;
                try { produced = Directory.Exists(frames) ? Directory.GetFiles(frames, FramePattern) : new string[0]; }
                catch (IOException) { return null; }
                catch (UnauthorizedAccessException) { return null; }
                if (produced.Length == 0) continue;
                holders++;
                Array.Sort(produced, StringComparer.OrdinalIgnoreCase);
                latest = produced[produced.Length - 1];
            }
            if (holders > 1)
                throw new InvalidOperationException("more than one execution already holds promised frames under "
                    + _runnerCase.DataRoot);
            return holders == 1 ? latest : null;
        }

        //◆ What the ended course actually answered, for a setup failure's own message.
        private string Ended()
        {
            if (_course.IsFaulted) return "faulted: " + _course.Exception.GetBaseException().Message;
            if (_course.Status != TaskStatus.RanToCompletion) return "ended as " + _course.Status;
            return _course.Result.Describe();
        }

        private static int Milliseconds(TimeSpan bound)
        {
            double value = bound.TotalMilliseconds;
            return value < 0 ? 0 : value > int.MaxValue ? int.MaxValue : (int)value;
        }
    }
}
