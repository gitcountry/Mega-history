//◆ Holds one produced frame open and, once a break arrives, ends exactly this child's own owned worker.
//◆ Best-known arts: positive native-I/O rendezvous; birth-checked owned process intervention.
//◇ Minimal sufficiency: One held open under the actual frame layout replaces polling and payload-path parsing.
using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.Tests.TestFacilities.Controls_FileOplocks;

namespace Mega.Tests.ProductGoals
{
    //◆ Holds one frame this execution actually produced, by taking a read-write-handle oplock on it and never
    //◆  acknowledging the break. A break is an unattributed conflicting open: it establishes that some real
    //◆  native open arrived and is held inside CreateFile, never which thread or component requested it.
    //◆ The frame comes from this child's own configured data root, so only product-produced files are held.
    //◆ Each phase writes one line to its own owned report, which the run owner reads while the child runs.
    //◆ No break means no interruption: the worker is ended only after that break actually arrived, and Dispose
    //◆  releases this arrangement's own oplock on every path so no product read stays blocked by it.
    //◇ The worker is named by its own mode argument and this child's subject root, never by image alone: the
    //◇ runtime host runs that same image. The kill itself stays with the owner of that discipline and handles.
    //◇ One frame is held, so this assumes a product read opens that frame within the break bound; if another is
    //◇ opened first the phase is an honest break none, never a false interruption.
    internal sealed class HeldPayloadWorkerInterruption : IDisposable
    {
        //◆ The product's own frame layout: TemporaryFrames writes
        //◆  <data root>\<execution id, lower case>\frames\frame-<sequence>.jpg, so the subject folder is exactly
        //◆  one level under this child's configured root and the flat root holds no produced frame at all.
        private const string FramesFolder = "frames";
        private const string FramePattern = "frame-*.jpg";
        private static readonly TimeSpan BreakWait = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan AppearStep = TimeSpan.FromMilliseconds(50);

        private readonly int _runnerPid;
        private readonly string _runnerImage;
        private readonly Func<int> _remaining;
        private readonly Action<string> _report;
        private readonly Func<string, string, string, string> _interrupt;
        private FileOpenOplock _hold;
        private string _frame;
        private string _subject;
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

        //◆ Take the hold on the latest frame this execution has produced so far, then return so the script
        //◆  continues: the break arrives later, when some product open reaches that frame.
        //◆ Latest, not earliest, and armed before the failing operation rather than after it: a failure
        //◆  window reaches back one configured lead-in from that operation's start and never past its end, so
        //◆  the newest already-produced frame is inside the window by its own age, while the earliest file on
        //◆  disk can lie before the lead-in and be removed as unpromised instead, and a frame written after
        //◆  the operation ended would be outside it. The caller owns that placement; the run owner still
        //◆  proves this exact frame's membership in the accepted job from the published rows.
        //◆ The report names the exact held path and the execution folder it was found under, so the run owner
        //◆  binds both to that execution's own public identity. The run, test and attempt fields are this
        //◆  scenario's own labels, recorded as metadata: they are no grant, holder or job identity.
        internal void Hold(string reportPath, string run, string test, string attempt)
        {
            Require(reportPath, "an owned report path");
            if (_hold != null) throw new InvalidOperationException("this interruption already holds a frame");
            Appeared();
            _hold = FileOpenOplock.Open(_frame);
            Write(reportPath, "held " + Encoded(_frame) + " execution " + Encoded(_subject) + " run "
                + Encoded(run) + " test " + Encoded(test) + " attempt " + Encoded(attempt));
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

        //◆ Closing the oplock handle completes the break and releases the held open, so the product's own read
        //◆  proceeds and nothing stays blocked by this arrangement.
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_hold != null) _hold.Close();
        }

        //◆ This child's own configured read root: the parent of every execution's own frame folder, and the
        //◆  exact subject root argument the owned worker carries.
        private static string Root()
        {
            return Configured("MEGA_DATA_ROOT");
        }

        //◆ The image both the runtime host and its shared worker run, so it never identifies one alone. No
        //◆  name carries it any more: this child derives it exactly as the fixture does, from the package the
        //◆  runner was deployed into, so a wrong derivation shows up here as an unmatched image rather than as a
        //◆  silently different subject.
        private string Image()
        {
            string package = Path.GetDirectoryName(Path.GetFullPath(_runnerImage));
            string stage = package == null ? null : Path.GetDirectoryName(package);
            if (string.IsNullOrEmpty(stage))
                throw new InvalidOperationException("this child's runner image names no deployment package: " + _runnerImage);
            return Path.Combine(stage, HostPackage, HostImageName);
        }

        private const string HostPackage = "Runs_RuntimeCommands.Entry";
        private const string HostImageName = "Mega.TestExecution.Runs_RuntimeCommands.Entry.exe";

        private static string Configured(string setting)
        {
            string value = Environment.GetEnvironmentVariable(setting);
            if (string.IsNullOrEmpty(value))
                throw new InvalidOperationException("this child has no configured " + setting);
            return value;
        }

        //◆ The latest frame of the one execution folder under this child's own root that actually holds
        //◆  produced frames, waited for within the remaining budget. A frame that never appears is a setup
        //◆  failure, never a silently skipped hold, and two folders holding frames are an ambiguous subject
        //◆  that refuses rather than guesses an identity. Only this root's own first level is read.
        private void Appeared()
        {
            while (true)
            {
                if (Carrying()) return;
                if (_remaining.Invoke() <= 0)
                    throw new InvalidOperationException("no produced frame appeared under one execution folder of "
                        + Root());
                Thread.Sleep(AppearStep);
            }
        }

        //◆ True once exactly one execution folder holds at least one produced frame, with the latest of them
        //◆  retained by name order: the frame name carries capture's own zero-padded admission sequence, so
        //◆  ordinal name order is that sequence's order. An unreadable listing answers false and is read again.
        private bool Carrying()
        {
            string[] folders;
            try { folders = Directory.GetDirectories(Root()); }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            string subject = null;
            string frame = null;
            foreach (string folder in folders)
            {
                string inside = Path.Combine(folder, FramesFolder);
                string[] produced;
                try { produced = Directory.Exists(inside) ? Directory.GetFiles(inside, FramePattern) : new string[0]; }
                catch (IOException) { return false; }
                catch (UnauthorizedAccessException) { return false; }
                if (produced.Length == 0) continue;
                if (subject != null)
                    throw new InvalidOperationException("two execution folders of " + Root()
                        + " hold produced frames, so this child's own subject is not established");
                Array.Sort(produced, StringComparer.OrdinalIgnoreCase);
                subject = Path.GetFileName(folder);
                frame = produced[produced.Length - 1];
            }
            if (subject == null) return false;
            _subject = subject;
            _frame = frame;
            return true;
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
