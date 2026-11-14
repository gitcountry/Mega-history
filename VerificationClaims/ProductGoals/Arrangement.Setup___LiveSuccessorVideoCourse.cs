//◆ Scope: Owns a background stock-runner course, a case's hold and, when held, its frame open and loopback navigation.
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
    //◆ Scope:
    //◆   Covers:     The background runner, its live report and join, one hold the case hands over, and for a held
    //◆               course one frame hold and one nonce navigation responder. The outer assertion owns each oracle.
    //◆   Excludes:   Opener identity or deletion by this arrangement.
    //◆ Duty:
    //◆   Actor:      Course arrangement.
    //◆   Do:         Release and join every owned resource on all paths, combining cleanup and body failures.
    internal sealed class LiveSuccessorVideoCourse : IDisposable
    {
        //◇ CiteReliedOnFact:
        //◇   Source:     Capture's layout and admission-numbered filenames.
        //◇   Fact:       The last ordinal name under the execution's frames folder is its latest frame.
        private const string FramesFolder = "frames";
        private const string FramePattern = "frame-*.jpg";
        private const string HeldBody = "<!doctype html><html><head><meta charset=\"utf-8\"><title>Mega successor"
            + "</title></head><body><h1 id=\"greeting\">Hello successor</h1></body></html>";
        private static readonly TimeSpan FramePollStep = TimeSpan.FromMilliseconds(50);
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Join a course begun on the ordinary run bound within that bound plus one minute.
        //◇   Because:    The owned Job ends the course at that bound at the latest, and the minute covers its
        //◇               termination, drain observation and report reads.
        internal static readonly TimeSpan CourseJoin =
            TimeSpan.FromMilliseconds(StockRunnerCase.SlimRunBoundMs + 60000);

        private readonly StockRunnerCase _runnerCase;
        private readonly HeldLoopbackNavigation _navigation;
        private FileOpenOplock _hold;
        private FileStream _denied;
        private IDisposable _caseHold;
        private Task<SlimRun> _course;
        private TimeSpan _join = CourseJoin;
        private volatile string _reportPath;
        private bool _disposed;

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Start the loopback responder before authoring any steps.
        //◇   Because:    The navigation target uses its actual port and nonce.
        private LiveSuccessorVideoCourse(StockRunnerCase runnerCase, bool navigated)
        {
            if (runnerCase == null) throw new ArgumentNullException(nameof(runnerCase));
            _runnerCase = runnerCase;
            MarkerFile = runnerCase.NewFile("live-successor-marker.txt");
            MarkerNonce = Guid.NewGuid().ToString("N");
            _navigation = navigated ? new HeldLoopbackNavigation(HeldBody) : null;
        }

        internal static void Run(StockRunnerCase runnerCase, Action<LiveSuccessorVideoCourse> body)
        {
            Run(new LiveSuccessorVideoCourse(runnerCase, true), body);
        }

        //◆ Scope:
        //◆   Covers:     The same owned runner launch, live report and join, with no navigation responder and no
        //◆               frame hold. A hold of the case's own stays the case's until it hands it to the course.
        internal static void RunUnheld(StockRunnerCase runnerCase, Action<LiveSuccessorVideoCourse> body)
        {
            Run(new LiveSuccessorVideoCourse(runnerCase, false), body);
        }

        private static void Run(LiveSuccessorVideoCourse course, Action<LiveSuccessorVideoCourse> body)
        {
            if (body == null) throw new ArgumentNullException(nameof(body));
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

        //◆ Invariant:    Publish the marker nonce only after acquiring the promised frame hold.
        internal string MarkerFile { get; }
        internal string MarkerNonce { get; }

        internal string NavigationNonce { get { return Navigation.NavigationNonce; } }
        internal string StartLocation { get { return Navigation.StartLocation; } }

        internal string HeldFrame { get; private set; }

        internal string RequestTarget { get { return Navigation.RequestTarget; } }

        internal int OtherRequests { get { return Navigation.OtherRequests; } }

        internal string AnswerFault { get { return Navigation.AnswerFault; } }

        private HeldLoopbackNavigation Navigation
        {
            get
            {
                if (_navigation == null) throw new InvalidOperationException("this course has no navigation");
                return _navigation;
            }
        }

        internal bool CourseEnded { get { return _course != null && _course.IsCompleted; } }

        //◆ BoundInference:
        //◆   From:       After disposal, a course never begun, or one joined whose owned Job's cleanup was confirmed.
        //◆   Warrants:   No process this course launched still runs.
        internal bool ContainmentConfirmed
        {
            get
            {
                return _disposed && (_course == null || (_course.Status == TaskStatus.RanToCompletion
                    && _course.Result.Launch.CleanupConfirmed));
            }
        }

        //◆ Duty:
        //◆   Actor:      Course arrangement.
        //◆   Do:         Start the runner on its owned join, witness the caller's ordinal in flight, hold a new frame
        //◆               produced during that call, and recheck the ordinal before publishing the marker. Refuse
        //◆               missed, ambiguous or already-ended setup.
        internal void BeginHeldCourse(IDictionary<string, string> environment, string[] steps,
            int outstandingCallOrdinal, TimeSpan bound)
        {
            Begin(environment, steps, outstandingCallOrdinal, bound, false);
        }

        //◆ Scope:
        //◆   Covers:     An alternative FileAccess.Read hold that shares read and write but not delete. It admits the
        //◆               capture's own write of that frame, which may still be open when the frame first appears, and
        //◆               the ordinary encoder read, while denying removal even across runner exit, drain and later
        //◆               kick.
        //◆   Excludes:   The separate oplock's conflicting-open observation.
        internal void BeginDeniedDeleteCourse(IDictionary<string, string> environment, string[] steps,
            int outstandingCallOrdinal, TimeSpan bound)
        {
            Begin(environment, steps, outstandingCallOrdinal, bound, true);
        }

        //◆ Duty:
        //◆   Actor:      Course arrangement.
        //◆   Do:         Start the runner within the caller's outer and steps bounds, and join it on disposal
        //◆               within the caller's join, which must cover that outer bound.
        internal void BeginBoundedCourse(IDictionary<string, string> environment, int boundMs, int stepsBudgetMs,
            TimeSpan join, string[] steps)
        {
            if (environment == null) throw new ArgumentNullException(nameof(environment));
            if (steps == null) throw new ArgumentNullException(nameof(steps));
            if (Milliseconds(join) <= boundMs) throw new ArgumentOutOfRangeException(nameof(join));
            if (_course != null) throw new InvalidOperationException("this course was already begun");
            _join = join;
            _course = Task.Factory.StartNew(() => _runnerCase.RunWithin(environment, path => _reportPath = path,
                boundMs, stepsBudgetMs, steps), TaskCreationOptions.LongRunning);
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
            if (denyDelete) _denied = new FileStream(HeldFrame, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            else _hold = FileOpenOplock.Open(HeldFrame);
            if (!StillOutstanding(outstandingCallOrdinal))
            {
                ReleaseFrameRead();
                throw new InvalidOperationException("call " + outstandingCallOrdinal
                    + " answered before this case's own hold was actually taken on " + HeldFrame);
            }
            File.WriteAllText(MarkerFile, MarkerNonce, new UTF8Encoding(false));
        }

        //◆ BoundInference:
        //◆   From:       A signaled oplock break.
        //◆   Warrants:   A conflicting native open reached this frame. A missing signal leaves arrival unestablished.
        //◆   LeavesOpen: Opener identity.
        internal bool AwaitConflictingFrameOpen(TimeSpan bound)
        {
            if (_hold == null) throw new InvalidOperationException("no frame is held to observe an open on");
            return _hold.WaitBreak(bound);
        }

        //◆ BoundInference:
        //◆   From:       A retained request for the course's nonce path.
        //◆   Warrants:   The successor's authored navigation reached the responder. False leaves arrival unestablished
        //◆               within the bound.
        internal bool AwaitNavigationRequest(TimeSpan bound)
        {
            return Navigation.AwaitNavigationRequest(bound);
        }

        //◆ Duty:
        //◆   Actor:      Course arrangement.
        //◆   Do:         Close the oplock to complete a held break, or dispose the read handle to admit deletion. Use
        //◆               this same idempotent release on all paths.
        internal void ReleaseFrameRead()
        {
            if (_hold != null) { _hold.Close(); _hold = null; }
            if (_denied != null) { _denied.Dispose(); _denied = null; }
        }

        //◆ Duty:
        //◆   Actor:      Course arrangement.
        //◆   Do:         Own the case's one hold from here. Release it when the case asks, or else before the
        //◆               cleanup join, and report a failed release beside the body's failure, never instead of it.
        internal void TakeCaseHold(IDisposable hold)
        {
            if (hold == null) throw new ArgumentNullException(nameof(hold));
            if (_caseHold != null) throw new InvalidOperationException("this course already owns a case hold");
            _caseHold = hold;
        }

        internal void ReleaseCaseHold()
        {
            IDisposable hold = _caseHold;
            _caseHold = null;
            if (hold != null) hold.Dispose();
        }

        internal void AnswerNavigation() { Navigation.AnswerNavigation(); }

        internal SlimRun AwaitCourse(TimeSpan bound)
        {
            if (_course == null) throw new InvalidOperationException("no course was begun to join");
            if (!_course.Wait(Milliseconds(bound)))
                throw new InvalidOperationException("the stock-runner course did not end within "
                    + Milliseconds(bound).ToString(CultureInfo.InvariantCulture) + " ms");
            return _course.Result;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            var faults = new List<Exception>();
            if (_navigation != null)
            {
                try { AnswerNavigation(); }
                catch (Exception failure) { faults.Add(failure); }
            }
            try { ReleaseFrameRead(); }
            catch (Exception failure) { faults.Add(failure); }
            try { ReleaseCaseHold(); }
            catch (Exception failure) { faults.Add(failure); }
            if (_navigation != null)
            {
                try { _navigation.Dispose(); }
                catch (Exception failure) { faults.Add(failure); }
            }
            if (_course != null)
            {
                bool joined;
                try { joined = _course.Wait(Milliseconds(_join)); }
                catch (Exception failure) { faults.Add(failure); joined = false; }
                if (!joined)
                    faults.Add(new InvalidOperationException("the stock-runner course did not join within "
                        + Milliseconds(_join).ToString(CultureInfo.InvariantCulture) + " ms"));
            }
            if (faults.Count != 0)
                throw new AggregateException("this course's own cleanup was not fully confirmed", faults);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Count only complete next-call, next-make and answer lines from the report.
        //◇   Because:    A torn final line cannot establish a rendezvous. The shared progress reader does not need
        //◇               these counters.
        private static void ReportCounts(string reportPath, out int started, out int answered)
        {
            started = 0; answered = 0;
            foreach (string line in CompleteLines(reportPath))
            {
                bool next = line.StartsWith("next-call ", StringComparison.Ordinal)
                    || line.StartsWith("next-make ", StringComparison.Ordinal);
                if (next) started++;
                else if (line.StartsWith("answer ", StringComparison.Ordinal)) answered++;
            }
        }

        //◆ Invariant:    Only the live report's complete lines, so a torn final line is never read.
        internal string[] ReportLines() { return CompleteLines(_reportPath); }

        private static string[] CompleteLines(string reportPath)
        {
            if (reportPath == null || !File.Exists(reportPath)) return new string[0];
            string text;
            try
            {
                using (var stream = new FileStream(reportPath, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(stream)) text = reader.ReadToEnd();
            }
            catch (IOException) { return new string[0]; }
            int complete = text.LastIndexOf('\n');
            return complete < 0 ? new string[0] : text.Substring(0, complete + 1)
                .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
        }

        //◆ BoundInference:
        //◆   From:       StillOutstanding for an ordinal.
        //◆   Warrants:   The report has ordinal answering-step starts and ordinal minus one replies. The caller's
        //◆               script owns which step that is.
        private bool StillOutstanding(int ordinal)
        {
            int started, answered;
            ReportCounts(_reportPath, out started, out answered);
            return started == ordinal && answered == ordinal - 1;
        }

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

        //◆ Invariant:    A frame qualifies only when it newly appears while that same ordinal is still outstanding.
        //◆               Recheck before returning it.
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

        internal string Ended()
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
