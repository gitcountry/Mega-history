//◆ Holds one promised-frame read and ends exactly the owned worker blocked on it.
//◆ Best-known arts: positive native-I/O rendezvous; birth-checked owned process intervention.
//◇ Minimal sufficiency: One reached frame read replaces polling and retired inventory payload-path parsing.
using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.Tests.TestFacilities.Controls_FileOplocks;

namespace Mega.Tests.ProductGoals
{
    //◆ Holds the actual promised frame the encoder must read, by taking a read-write-handle oplock on it
    //◆  and never acknowledging the break. The break notification is the positive witness that a real
    //◆  native read arrived and is held inside CreateFile; nothing is inferred from timing or absence.
    //◆ The frame comes from this child's own configured data root, so only product-produced files are held.
    //◆ Each phase writes one line to its own owned report, which the run owner reads while the child runs.
    //◆ No break means no interruption: the worker is ended only after that break actually arrived, and Dispose
    //◆  releases this arrangement's own oplock on every path so no product read stays blocked by it.
    //◇ The worker is named by its own mode argument and this child's subject root, never by image alone: the
    //◇ runtime host runs that same image. The kill itself stays with the owner of that discipline and handles.
    //◇ One frame is held, so this assumes the encoder opens that frame within the break bound; if it opens a
    //◇ different one first the phase is an honest break none, never a false interruption.
    internal sealed class HeldPayloadWorkerInterruption : IDisposable
    {
        private const string FramesFolder = ".frames";
        private const string FramePattern = "*.jpg";
        private static readonly TimeSpan BreakWait = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan AppearStep = TimeSpan.FromMilliseconds(50);

        private readonly int _runnerPid;
        private readonly string _runnerImage;
        private readonly Func<int> _remaining;
        private readonly Action<string> _report;
        private readonly Func<string, string, string, string> _interrupt;
        private FileOpenOplock _hold;
        private string _frame;
        private bool _broken;
        private bool _disposed;

        //◆ Whether any step names this scenario's own two verbs, matched exactly as SlimSteps' own grammar
        //◆  does (the trailing space included, so a verb that merely starts with the same text cannot qualify).
        internal static bool IsNeeded(string[] steps)
        {
            return Array.Exists(steps, s => s.StartsWith("hold-payload ", StringComparison.Ordinal)
                || s.StartsWith("interrupt-held-worker ", StringComparison.Ordinal));
        }

        //◆ interrupt receives the owned worker's image, its mode argument and this child's own subject root, and
        //◆  answers the owned-kill line its own owner produces, so no process handle type crosses this boundary.
        internal HeldPayloadWorkerInterruption(int runnerPid, string runnerImage, Func<int> remaining,
            Action<string> report, Func<string, string, string, string> interrupt)
        {
            if (remaining == null) throw new ArgumentNullException(nameof(remaining));
            if (report == null) throw new ArgumentNullException(nameof(report));
            if (interrupt == null) throw new ArgumentNullException(nameof(interrupt));
            _runnerPid = runnerPid;
            _runnerImage = runnerImage;
            _remaining = remaining;
            _report = report;
            _interrupt = interrupt;
        }

        //◆ Take the hold on the first promised frame this execution actually produced, then return so the
        //◆  script continues: the break arrives later, when the encoder opens that frame.
        internal void Hold(string reportPath, string run, string test, string attempt)
        {
            Require(reportPath, "an owned report path");
            if (_hold != null) throw new InvalidOperationException("this interruption already holds a frame");
            string frames = Path.Combine(Root(), FramesFolder);
            _frame = Appeared(frames);
            _hold = FileOpenOplock.Open(_frame);
            Write(reportPath, "held " + Encoded(_frame) + " run " + Encoded(run) + " test " + Encoded(test)
                + " attempt " + Encoded(attempt));
            _report.Invoke("held-frame " + ChildText.Encode(_frame));
        }

        //◆ The break gates the interruption: without it no native read was ever held, so there is nothing whose
        //◆  loss an interruption could be, and this ends no process at all. With it, end exactly the owned worker
        //◆  of this child's own subject root and record the pid, birth and exit its owner revalidated. A refusal
        //◆  is answered, never thrown and never guessed.
        internal void Interrupt(string reportPath)
        {
            Require(reportPath, "an owned report path");
            if (_hold == null) throw new InvalidOperationException("no frame is held to interrupt");
            _broken = _hold.WaitBreak(Bounded(BreakWait));
            Write(reportPath, "break " + (_broken ? "observed" : "none"));
            if (!_broken)
            {
                Write(reportPath, "interrupted none " + Encoded("no break arrived within the bound, so no held"
                    + " native read was ever interrupted and nothing was ended"));
                _report.Invoke("held-interrupt none");
                return;
            }
            SlimKill ended = SlimKill.Parse(_interrupt.Invoke(Image(), WorkerLaunchTerms.SharedWorkerMode,
                Root()).Split(' '));
            if (ended.Refusal != null)
            {
                Write(reportPath, "interrupted none " + Encoded(ended.Refusal + "; runner "
                    + Number(_runnerPid) + " " + _runnerImage));
                _report.Invoke("held-interrupt none");
                return;
            }
            Write(reportPath, "interrupted " + Number(ended.Pid) + " " + Number(ended.CreatedTicks));
            Write(reportPath, "interrupted-exit "
                + (ended.ExitCode.HasValue ? Number(ended.ExitCode.Value) : "none"));
            _report.Invoke("held-interrupt " + Number(ended.Pid));
        }

        //◆ Closing the oplock handle completes the break and releases the held read, so the encoder's own
        //◆  open proceeds and nothing stays blocked by this arrangement.
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_hold != null) _hold.Close();
        }

        //◆ This child's own configured read root, which is where every promised frame of this execution is and
        //◆  which the owned worker carries as its own subject root argument.
        private static string Root()
        {
            return Configured("MEGA_DATA_ROOT");
        }

        //◆ The image both the runtime host and its shared worker run, so it never identifies one alone.
        private static string Image()
        {
            return Configured("MEGA_RUNTIME_EXECUTABLE");
        }

        private static string Configured(string setting)
        {
            string value = Environment.GetEnvironmentVariable(setting);
            if (string.IsNullOrEmpty(value))
                throw new InvalidOperationException("this child has no configured " + setting);
            return value;
        }

        //◆ The first frame this execution actually produced, waited for within the remaining budget. A frame
        //◆  that never appears is a setup failure, never a silently skipped hold.
        private string Appeared(string frames)
        {
            while (true)
            {
                string[] produced;
                try { produced = Directory.Exists(frames) ? Directory.GetFiles(frames, FramePattern) : new string[0]; }
                catch (IOException) { produced = new string[0]; }
                catch (UnauthorizedAccessException) { produced = new string[0]; }
                if (produced.Length > 0)
                {
                    Array.Sort(produced, StringComparer.OrdinalIgnoreCase);
                    return produced[0];
                }
                if (_remaining.Invoke() <= 0)
                    throw new InvalidOperationException("no promised frame appeared under " + frames);
                Thread.Sleep(AppearStep);
            }
        }

        //◆ Never longer than this child's own remaining budget, so one bound governs the whole course.
        private TimeSpan Bounded(TimeSpan wanted)
        {
            int left = _remaining.Invoke();
            if (left <= 0) return TimeSpan.Zero;
            return wanted.TotalMilliseconds < left ? wanted : TimeSpan.FromMilliseconds(left);
        }

        private static void Require(string value, string what)
        {
            if (string.IsNullOrEmpty(value)) throw new InvalidDataException("this interruption needs " + what);
        }

        //◆ One newline-terminated line, appended where a reader may hold the file open at the same time.
        private static void Write(string path, string line)
        {
            using (var stream = new FileStream(path, FileMode.Append, FileAccess.Write,
                FileShare.ReadWrite | FileShare.Delete))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                writer.Write(line + "\r\n");
        }

        private static string Encoded(string text)
        {
            return ChildText.Encode(text);
        }

        private static string Number(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}
