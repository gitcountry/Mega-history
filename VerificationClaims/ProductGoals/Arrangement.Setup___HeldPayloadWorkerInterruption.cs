//◆ Scope: Holds one produced frame open and, once a break arrives, ends exactly this child's own owned worker.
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
    //◆ Scope:
    //◆   Covers:     An oplock over one actually produced frame and exact owned worker intervention only after a
    //◆               witnessed conflicting open. The report carries each phase while the child runs.
    //◆   Excludes:   Naming the opener, its thread or component. A missing break before the bound authorizes no
    //◆               interruption.
    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Identify the worker by mode and exact subject in addition to image.
    //◇   Because:    The live host runs the same image. The intervention owner keeps its exact handles and rechecks
    //◇               birth.
    internal sealed class HeldPayloadWorkerInterruption : IDisposable
    {
        //◇ CiteReliedOnFact:
        //◇   Source:     TemporaryFrames' staged layout.
        //◇   Fact:       A produced frame is under the lowercase execution's frames folder one level below the
        //◇               configured root, never loose in the root.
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

        internal static bool IsNeeded(string[] steps)
        {
            return Array.Exists(steps, s => s.StartsWith("hold-payload ", StringComparison.Ordinal)
                || s.StartsWith("interrupt-held-worker ", StringComparison.Ordinal));
        }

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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Arm a hold on the latest produced frame before the failure window.
        //◇   Because:    An early frame may precede the lead-in and a later frame may follow the end. The report names
        //◇               the exact path and execution folder for the public job-membership oracle. Run, test and
        //◇               attempt are only labels.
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

        //◆ Duty:
        //◆   When:       A real break arrives before the wait bound.
        //◆   Actor:      Held-frame arrangement.
        //◆   Do:         End only the exact owned worker for this child's subject root. Report its revalidated PID,
        //◆               birth and exit or the owner's refusal. Without a break, end nothing.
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

        //◆ Duty:
        //◆   Actor:      Held-frame arrangement.
        //◆   Do:         Close the oplock on every path so the held open can proceed.
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            if (_hold != null) _hold.Close();
        }

        private static string Root()
        {
            return Configured("MEGA_DATA_ROOT");
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Derive the sibling runtime image from the deployed runner package.
        //◇   Because:    It gives the exact image check shared with the fixture. Image alone still cannot distinguish
        //◇               host from worker.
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

        //◆ Precondition:
        //◆   Requires:   Exactly one first-level execution folder of this owned root produces frames within the
        //◆               remaining budget.
        //◆   By:         Refuse missing or ambiguous subject before holding a file.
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

        //◇ CiteReliedOnFact:
        //◇   Source:     Capture's zero-padded admission sequence in frame names.
        //◇   Fact:       Ordinal filename order identifies the latest frame. Retry an unreadable listing.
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
