// ◆ Public record/inventory/publication producers and a bounded shipping offline-review process over owned storage.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.Tests.TestFacilities.Controls_TestProcesses;

namespace Mega.Tests.CooperationGuarantees
{
    // [Constraint] Every instance owns fresh roots, exact acquisition contexts and child Jobs. A failed assertion or
    //   setup retains its inputs/output, while cleanup still reconciles and releases every attempted writer tenure.
    //   The Entry is a sibling runtime asset from the same two-root verified build, never a compile dependency.
    internal sealed class OfflineReviewJsonCase
    {
        private readonly TimeProvider _time = TimeProvider.System;
        private readonly string _parent;
        private readonly List<Acquisition> _acquisitions = new List<Acquisition>();
        private int _runs;

        private OfflineReviewJsonCase()
        {
            _parent = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar);
            string key = Guid.NewGuid().ToString("N").Substring(0, 10);
            Root = Path.Combine(_parent, "xjc-" + key);
            DataRoot = Path.Combine(_parent, "xjd-" + key);
            PublicationRoot = Path.Combine(_parent, "xjp-" + key);
            string bin = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".."));
            Image = Path.Combine(bin, "Runs_RuntimeCommands.Entry", "Mega.TestExecution.Runs_RuntimeCommands.Entry.exe");
            Storage = new StorageRoot(DataRoot);
            Writer = SingleExecutionWriterBox.Create(new SingleExecutionWriterOptions(Storage, _time));
            Record = ExecutionRecordBox.Create(new ExecutionRecordOptions(Storage, _time), Writer.WriteTail);
        }

        internal string Root { get; }
        internal string DataRoot { get; }
        internal string PublicationRoot { get; }
        internal string Image { get; }
        internal StorageRoot Storage { get; }
        internal SingleExecutionWriterOffer Writer { get; }
        internal ExecutionRecordOffer Record { get; }

        internal static void WithCase(Action<OfflineReviewJsonCase> body)
        {
            var owner = new OfflineReviewJsonCase();
            Exception failure = null;
            try { owner.Prepare(); body(owner); }
            catch (Exception primary) { failure = primary; }
            finally
            {
                try { owner.ReleaseWriters(); }
                catch (Exception cleanup)
                {
                    failure = failure == null ? cleanup : new AggregateException("export assertion/setup and cleanup failed", failure, cleanup);
                }
                if (failure == null) owner.RemoveRoots();
                else failure.Data["OfflineReviewRetainedRoots"] = owner.Root + ";" + owner.DataRoot + ";" + owner.PublicationRoot;
            }
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private void Prepare()
        {
            if (PublicationRoot.Length > 46) throw new InvalidOperationException("owned TEMP exceeds publication root budget");
            foreach (string path in new[] { Root, DataRoot, PublicationRoot })
            {
                if (Directory.Exists(path)) throw new InvalidOperationException("fresh export root already exists");
                Directory.CreateDirectory(path);
            }
            Directory.CreateDirectory(Path.Combine(DataRoot, ".frames"));
            if (!File.Exists(Image)) throw new InvalidOperationException("the two-root build's exact shipping image is missing");
        }

        internal MonotonicCut Cut()
        {
            return new MonotonicCut(_time.GetTimestamp(), TimeSpan.FromSeconds(30));
        }

        internal static ObservationTime At(long tick)
        {
            var utc = new DateTimeOffset(2026, 10, 28, 11, 12, 13, TimeSpan.FromHours(2)).AddTicks(17);
            return new ObservationTime("export-corpus-clock", false, long.MinValue + 31, tick,
                Disposition.Unavailable, utc, utc.AddTicks(9), TimeShape.Interval, TimeSpan.FromTicks(7));
        }

        internal WriterGrant Seed(string invocation, ExternalReferences references)
        {
            ExecutionBinding binding = Record.Activation.BindInvocation(invocation);
            var acquisition = new Acquisition(binding, "export-owner-" + _acquisitions.Count.ToString(CultureInfo.InvariantCulture));
            _acquisitions.Add(acquisition);
            AcquireResult acquired = Writer.Authority.Acquire(new AcquireRequest(binding, acquisition.Holder, GrantPurpose.Live, Cut()), CancellationToken.None);
            acquisition.Grant = acquired.Grant;
            if (acquired.Status != AcquireStatus.Acquired || acquired.Grant == null)
                throw new InvalidOperationException("public writer acquisition failed: " + acquired.Status);
            var duration = TimeSpan.FromMinutes(20);
            ActivateResult activated = Record.Activation.Activate(new ActivateRequest(acquired.Grant, invocation, references,
                new LifecycleSettings(duration, true, 7, true),
                new FrozenPolicyResolution(FrozenPolicyKind.NoConfiguredCoverage, null, null, InvalidSettingsReason.None),
                new DeadlineCoordinates(123, "export-corpus-clock", duration), At(9007199254740993), Cut()), CancellationToken.None);
            if (activated.Status != ActivateStatus.Accepted) throw new InvalidOperationException("public activation failed: " + activated.Status);
            return acquired.Grant;
        }

        internal ReviewCommand Read(params string[] arguments)
        {
            string stem = Path.Combine(Root, "read-" + (++_runs).ToString("D3", CultureInfo.InvariantCulture));
            var command = new StringBuilder(Quote(Image)).Append(" --mega-review");
            foreach (string argument in arguments) command.Append(' ').Append(Quote(argument));
            var environment = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "SystemRoot", Environment.GetEnvironmentVariable("SystemRoot") },
                { "TEMP", Root }, { "TMP", Root },
                { "MEGA_DATA_ROOT", DataRoot }, { "MEGA_PUBLICATION_ROOT", PublicationRoot },
                { "MEGA_OPERATOR_READ_TIMEOUT_MS", "10000" },
                { "MEGA_REPORT_WRITE_TIMEOUT_MS", "10000" },
                { "MEGA_RETIRE_ATTEMPT_TIMEOUT_MS", "5000" },
            };
            JobLaunchResult launch = JobLaunch.RunWithEnvironment(command.ToString(), Root, environment,
                stem + ".stdout.txt", stem + ".stderr.txt", 30000);
            return new ReviewCommand(launch, File.ReadAllText(stem + ".stdout.txt"), File.ReadAllText(stem + ".stderr.txt"));
        }

        private void ReleaseWriters()
        {
            foreach (Acquisition acquisition in _acquisitions)
            {
                if (acquisition.Grant == null)
                {
                    AcquireResult reconciled = Writer.Authority.Acquire(
                        new AcquireRequest(acquisition.Binding, acquisition.Holder, GrantPurpose.Live, Cut()), CancellationToken.None);
                    acquisition.Grant = reconciled.Grant;
                    if (acquisition.Grant == null) throw new InvalidOperationException("attempted writer acquisition was not reconciled");
                }
                ReleaseResult released = Writer.Authority.Release(new ReleaseRequest(acquisition.Grant, Cut()), CancellationToken.None);
                if (released.Status != AuthorityReleaseStatus.Released || released.Acting != 0)
                    throw new InvalidOperationException("writer cleanup remains: " + released.Status);
            }
        }

        private void RemoveRoots()
        {
            foreach (string path in new[] { Root, DataRoot, PublicationRoot })
            {
                string absolute = Path.GetFullPath(path);
                if (!absolute.StartsWith(_parent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("cleanup target escaped owned TEMP");
                if (Directory.Exists(absolute)) Directory.Delete(absolute, true);
            }
        }

        private static string Quote(string value)
        {
            var text = new StringBuilder("\"");
            int slashes = 0;
            foreach (char character in value)
            {
                if (character == '\\') { slashes++; continue; }
                text.Append('\\', character == '"' ? slashes * 2 + 1 : slashes);
                text.Append(character);
                slashes = 0;
            }
            return text.Append('\\', slashes * 2).Append('"').ToString();
        }

        private sealed class Acquisition
        {
            internal Acquisition(ExecutionBinding binding, string holder) { Binding = binding; Holder = holder; }
            internal ExecutionBinding Binding { get; }
            internal string Holder { get; }
            internal WriterGrant Grant { get; set; }
        }
    }

    internal sealed class ReviewCommand
    {
        internal ReviewCommand(JobLaunchResult launch, string output, string error) { Launch = launch; Output = output; Error = error; }
        internal JobLaunchResult Launch { get; }
        internal string Output { get; }
        internal string Error { get; }
        internal string Describe() { return Launch.Describe() + Environment.NewLine + Output + Environment.NewLine + Error; }
    }
}
