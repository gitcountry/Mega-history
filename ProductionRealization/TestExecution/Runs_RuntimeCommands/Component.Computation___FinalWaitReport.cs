// ◆ The operator final-wait report text: each selected execution's actual readiness, jobs, reasons and failure.
using System.Collections.Immutable;
using System.Globalization;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal static class FinalWaitReport
    {
        // [Constraint] Readiness is reported against the selection by position. A missing answer, a missing readiness
        //   row or a count that differs from the selection is written as such, never as a readiness.
        internal static string Render(ImmutableArray<ExecutionBinding> selection, FinalWaitAnswer answer)
        {
            string text = "mega final wait\r\n";
            if (answer == null) return text + "answer: none\r\n";
            text += "exit: " + answer.Exit + " (" + ((int)answer.Exit).ToString(CultureInfo.InvariantCulture) + "); a finalization result, not a test verdict\r\n";
            text += "selected: " + selection.Length.ToString(CultureInfo.InvariantCulture) + (selection.Length == 0 ? " (explicitly empty)" : "") + "\r\n";
            int rows = answer.Readiness.IsDefault ? 0 : answer.Readiness.Length;
            if (rows != selection.Length) text += "readiness rows: " + rows.ToString(CultureInfo.InvariantCulture) + ", which differs from the selection\r\n";
            for (int i = 0; i < selection.Length; i++)
            {
                text += "execution " + selection[i].ExecutionId + " activation " + selection[i].ActivationId + "\r\n";
                text += i < rows && answer.Readiness[i] != null ? Readiness(answer.Readiness[i]) : "  readiness: not answered\r\n";
            }
            return text;
        }

        // [Constraint] UTF-8 without a byte order mark; an unpaired surrogate is written as U+FFFD.
        internal static byte[] Utf8(string text)
        {
            int length = 0;
            for (int i = 0; i < text.Length; i += Units(text, i)) length += Width(CodePoint(text, i));
            var bytes = new byte[length];
            int at = 0;
            for (int i = 0; i < text.Length; i += Units(text, i))
            {
                int code = CodePoint(text, i);
                if (code < 0x80) bytes[at++] = (byte)code;
                else if (code < 0x800) { bytes[at++] = (byte)(0xC0 | (code >> 6)); bytes[at++] = (byte)(0x80 | (code & 0x3F)); }
                else if (code < 0x10000) { bytes[at++] = (byte)(0xE0 | (code >> 12)); bytes[at++] = (byte)(0x80 | ((code >> 6) & 0x3F)); bytes[at++] = (byte)(0x80 | (code & 0x3F)); }
                else { bytes[at++] = (byte)(0xF0 | (code >> 18)); bytes[at++] = (byte)(0x80 | ((code >> 12) & 0x3F)); bytes[at++] = (byte)(0x80 | ((code >> 6) & 0x3F)); bytes[at++] = (byte)(0x80 | (code & 0x3F)); }
            }
            return bytes;
        }

        private static string Readiness(Readiness readiness)
        {
            string text = "  readiness: " + readiness.Kind + "\r\n";
            if (!readiness.Pending.IsDefaultOrEmpty)
            {
                text += "  pending:";
                for (int i = 0; i < readiness.Pending.Length; i++) text += " " + readiness.Pending[i];
                text += "\r\n";
            }
            if (!readiness.PendingJobs.IsDefaultOrEmpty)
                for (int i = 0; i < readiness.PendingJobs.Length; i++)
                {
                    PendingJob job = readiness.PendingJobs[i];
                    text += "  pending job " + (job == null || job.Job == null ? "unknown" : job.Job.JobId) + ": " + (job == null ? "unknown" : "" + job.Reason) + "\r\n";
                }
            if (readiness.Failure != null)
                text += "  finalization failure: " + readiness.Failure.Reason + (readiness.Failure.ItemCount.HasValue
                    ? ", items " + readiness.Failure.ItemCount.Value.ToString(CultureInfo.InvariantCulture)
                    : ", item count unknown") + "\r\n";
            if (readiness.Unavailable != ReadinessUnavailable.None)
                text += "  unavailable: " + readiness.Unavailable + (string.IsNullOrEmpty(readiness.UnavailableWhat) ? "" : " (" + readiness.UnavailableWhat + ")") + "\r\n";
            return text;
        }

        private static int Width(int code)
        {
            return code < 0x80 ? 1 : code < 0x800 ? 2 : code < 0x10000 ? 3 : 4;
        }

        // [Constraint] 2 for a well-formed surrogate pair starting at i, else 1.
        private static int Units(string text, int i)
        {
            char c = text[i];
            return c >= 0xD800 && c <= 0xDBFF && i + 1 < text.Length && text[i + 1] >= 0xDC00 && text[i + 1] <= 0xDFFF ? 2 : 1;
        }

        private static int CodePoint(string text, int i)
        {
            char c = text[i];
            if (Units(text, i) == 2) return 0x10000 + ((c - 0xD800) << 10) + (text[i + 1] - 0xDC00);
            if (c >= 0xD800 && c <= 0xDFFF) return 0xFFFD;
            return c;
        }
    }
}
