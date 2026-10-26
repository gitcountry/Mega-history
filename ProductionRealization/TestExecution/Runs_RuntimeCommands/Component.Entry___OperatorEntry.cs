// ◆ The operator final-wait helper: explicit selection, bounded observation and a newly created report.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal static partial class RuntimeCommandEntry
    {
        // [Constraint] Parse exactly Main's final-wait grammar. Require --empty or one or more complete --execution
        //   EXECUTION ACTIVATION pairs, using the configured logical root; never a missing-identity default. Default
        //   timeout 600 seconds/poll 1000 ms; accept timeout 0..86400 seconds and poll 50..10000 ms (PRODUCT).
        //   Invalid CLI shape/selection returns 2 before waiting. WaitForFinalization, render each selected execution's
        //   actual readiness/jobs/reasons/failure, then pass --report-file's directory/leaf to CreateNew. That output
        //   owner admits the actual destination under its own configured cut; Entry does no filesystem check.
        //   Any result but Written is 2; otherwise preserve the wait's 0/1/3 finalization exit, never an automation
        //   verdict. Report output overwrites nothing. The routine's observation is bounded by wait plus output cuts;
        //   Main retains output retirement before actual process exit, also on failed/partial/late output setup.
        //   This read root has no process/video/qualification box retirement; output I/O is a distinct owned tail.
        // [Constraint] --report-file has LocalPathText's canonical directory-plus-leaf shape at grammar time;
        //   CreateNew still admits the physical destination. Each EXECUTION is a valid ExecutionId. Flags may appear
        //   in any order after the mode token. A throwing WaitForFinalization is reported and exits 2 with no report.
        private static class OperatorEntry
        {
            private const string ReportFileFlag = "--report-file";
            private const string EmptyFlag = "--empty";
            private const string ExecutionFlag = "--execution";
            private const string TimeoutFlag = "--timeout-seconds";
            private const string PollFlag = "--poll-ms";

            internal static string Refusal(string[] arguments)
            {
                FinalWaitCommand command;
                return Parse(arguments, null, out command);
            }

            internal static int RunFinalWait(IFinalWait wait, IOperatorOutputFile output, string[] arguments, RuntimeDeployment deployment, TimeProvider time)
            {
                FinalWaitCommand command;
                string refusal = Parse(arguments, new StorageRoot(deployment.DataRoot), out command);
                if (refusal != null) return Refuse(refusal);
                var request = new FinalWaitRequest(command.Selection, new TimeSpan(command.TimeoutSeconds * TimeSpan.TicksPerSecond), Milliseconds(command.PollMilliseconds));
                FinalWaitAnswer answer;
                try { answer = wait.WaitForFinalization(request, CancellationToken.None); }
                catch (Exception)
                {
                    Report("final wait threw; no report written");
                    return Refused;
                }
                string report = FinalWaitReport.Render(command.Selection, answer);
                Console.WriteLine(report);
                var cut = Stamp(time, deployment.OutputBudget);
                OperatorOutputWrite written = output.CreateNew(command.Directory, command.Leaf, FinalWaitReport.Utf8(report), cut, CancellationToken.None);
                if (written != OperatorOutputWrite.Written) return Refuse("final-wait report not written: " + written);
                if (answer == null) return Refused;
                return (int)answer.Exit;
            }

            private static string Parse(string[] arguments, StorageRoot root, out FinalWaitCommand command)
            {
                command = null;
                string reportFile = null, timeout = null, poll = null;
                bool empty = false;
                var listed = new ExecutionBinding[arguments.Length];
                int count = 0;
                for (int i = 1; i < arguments.Length; i++)
                {
                    string flag = arguments[i];
                    if (flag == EmptyFlag)
                    {
                        if (empty) return "duplicate " + EmptyFlag;
                        empty = true;
                    }
                    else if (flag == ExecutionFlag)
                    {
                        if (i + 2 >= arguments.Length || !OperatorArgumentText.ExecutionId(arguments[i + 1]) || arguments[i + 2].Length == 0) return ExecutionFlag + " needs a valid EXECUTION and a nonempty ACTIVATION";
                        listed[count++] = new ExecutionBinding(root, arguments[i + 1], arguments[i + 2]);
                        i += 2;
                    }
                    else if (flag == ReportFileFlag || flag == TimeoutFlag || flag == PollFlag)
                    {
                        if (i + 1 >= arguments.Length || arguments[i + 1].Length == 0) return flag + " needs a nonempty value";
                        string value = arguments[++i];
                        if (flag == ReportFileFlag) { if (reportFile != null) return "duplicate " + flag; reportFile = value; }
                        else if (flag == TimeoutFlag) { if (timeout != null) return "duplicate " + flag; timeout = value; }
                        else { if (poll != null) return "duplicate " + flag; poll = value; }
                    }
                    else return "unknown final-wait token " + flag;
                }
                if (reportFile == null) return ReportFileFlag + " is required";
                if (empty == (count > 0)) return "final wait needs exactly one of " + EmptyFlag + " or one or more " + ExecutionFlag + " pairs";
                long timeoutSeconds = 600, pollMilliseconds = 1000;
                if (timeout != null && (!Decimal(timeout, out timeoutSeconds) || timeoutSeconds > 86400)) return TimeoutFlag + " accepts 0 through 86400";
                if (poll != null && (!Decimal(poll, out pollMilliseconds) || pollMilliseconds < 50 || pollMilliseconds > 10000)) return PollFlag + " accepts 50 through 10000";
                string directory = LocalPathText.DirectoryOf(reportFile), leaf = LocalPathText.LeafOf(reportFile);
                if (directory == null || leaf == null) return ReportFileFlag + " must be an absolute local directory and file name";
                var selection = new ExecutionBinding[count];
                for (int k = 0; k < count; k++) selection[k] = listed[k];
                command = new FinalWaitCommand(ImmutableArray.Create(selection), directory, leaf, timeoutSeconds, pollMilliseconds);
                return null;
            }

            private sealed class FinalWaitCommand
            {
                internal FinalWaitCommand(ImmutableArray<ExecutionBinding> selection, string directory, string leaf, long timeoutSeconds, long pollMilliseconds)
                { Selection = selection; Directory = directory; Leaf = leaf; TimeoutSeconds = timeoutSeconds; PollMilliseconds = pollMilliseconds; }
                internal ImmutableArray<ExecutionBinding> Selection { get; }
                internal string Directory { get; }
                internal string Leaf { get; }
                internal long TimeoutSeconds { get; }
                internal long PollMilliseconds { get; }
            }
        }
    }
}
