// ◆ One retained real-record case. Track acquisition before calling A1; cleanup reconciles a lost reply using the
//   same binding/holder, then confirms release. Every cleanup error remains visible beside the primary assertion.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;

namespace Mega.Tests.CooperationGuarantees
{
    internal sealed class ReadSelectionRecordCase
    {
        internal const string Invocation = "read-selection-zero-observation";
        private const string Holder = "cooperation-owner";
        private readonly TimeProvider _time;
        private readonly List<ReleaseResult> _releases = new List<ReleaseResult>();
        private bool _attempted;
        private int _cleanup;

        internal ReadSelectionRecordCase(TimeProvider time)
        {
            _time = time;
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "cr-record-" + Guid.NewGuid().ToString("N"));
        }

        internal string Path { get; }
        internal SingleExecutionWriterOffer Writer { get; private set; }
        internal ExecutionRecordOffer Record { get; private set; }
        internal ExecutionBinding Binding { get; private set; }
        internal WriterGrant Grant { get; private set; }
        internal AcquireResult Reconciled { get; private set; }
        internal IReadOnlyList<ReleaseResult> Releases { get { return _releases; } }
        internal bool Released { get; private set; }
        // [Constraint] Closed TEST corpus: four short commands, or acquisition/release only. These exact objects
        //   govern the actual ER/EI producers, independently of the controlled authority clock.
        internal ExecutionReadAdmissionLimits HistoryReadLimits { get; } = new ExecutionReadAdmissionLimits(2,
            1024 * 1024, 2L * 1024 * 1024, 65536, 256 * 1024, TimeSpan.FromMinutes(2));
        internal SourceReadAdmissionLimits InventoryReadLimits { get; } = new SourceReadAdmissionLimits(4,
            16L * 1024 * 1024, 64L * 1024 * 1024, 1024 * 1024, TimeSpan.FromMinutes(2));

        internal MonotonicCut Cut(TimeSpan bound) { return new MonotonicCut(_time.GetTimestamp(), bound); }

        // [Constraint] Roots and pointer precede all acquisition. Inert compositions create no tenure or native work.
        internal void Prepare()
        {
            Directory.CreateDirectory(Path);
            var root = new StorageRoot(System.IO.Path.Combine(Path, "data"));
            Directory.CreateDirectory(root.Identity);
            Writer = SingleExecutionWriterBox.Create(new SingleExecutionWriterOptions(root, _time));
            Record = ExecutionRecordBox.Create(new ExecutionRecordOptions(root, _time, HistoryReadLimits,
                8, 2, 2L * 1024 * 1024, 4L * 1024 * 1024, 4L * 1024 * 1024,
                new ExecutionReadPageBudget(1, 65536), new ExecutionReadWorkBudget(65536, 16), 8), Writer.WriteTail);
            Binding = Record.Activation.BindInvocation(Invocation);
            File.WriteAllLines(System.IO.Path.Combine(Path, "record-binding.txt"), new[] { root.Identity, Binding.ExecutionId, Binding.ActivationId });
        }

        internal AcquireResult Acquire()
        {
            _attempted = true;
            AcquireResult answer = Writer.Authority.Acquire(new AcquireRequest(Binding, Holder, GrantPurpose.Live, Cut(TimeSpan.FromSeconds(30))), CancellationToken.None);
            if (answer != null && answer.Grant != null) Grant = answer.Grant;
            // [Constraint] A definitive refusal or another holder's Busy answer with no grant installed no tenure for
            //   this case.
            if (answer != null && answer.Grant == null && (answer.Status == AcquireStatus.Refused || answer.Status == AcquireStatus.Busy)) _attempted = false;
            return answer;
        }

        // [Constraint] A fresh cleanup cut may recover an installed tenure whose original acknowledgement was lost;
        //   it never repeats activation or a command. An adverse nonthrowing status is an error, even with a primary
        //   assertion already held. Leave attempted set until actual Released/zero-acting confirmation.
        internal Exception Cleanup(TimeSpan releaseBound)
        {
            if (!_attempted) return null;
            Exception failure = null;
            string report = "retained root: " + Path + Environment.NewLine;
            try
            {
                if (Grant == null)
                {
                    Reconciled = Writer.Authority.Acquire(new AcquireRequest(Binding, Holder, GrantPurpose.Live, Cut(TimeSpan.FromSeconds(30))), CancellationToken.None);
                    report += "reconcile: " + (Reconciled == null ? "null" : Reconciled.Status.ToString()) + Environment.NewLine;
                    if (Reconciled == null || (Reconciled.Status != AcquireStatus.Existing && Reconciled.Status != AcquireStatus.Acquired) || Reconciled.Grant == null)
                        throw new InvalidOperationException("acquisition cleanup could not establish its exact same-holder grant");
                    Grant = Reconciled.Grant;
                }
                ReleaseResult answer = Writer.Authority.Release(new ReleaseRequest(Grant, Cut(releaseBound)), CancellationToken.None);
                _releases.Add(answer);
                report += "epoch: " + Grant.Epoch.ToString(CultureInfo.InvariantCulture) + "; release: " + (answer == null ? "null" : answer.Status + "; acting: " + answer.Acting.ToString(CultureInfo.InvariantCulture)) + Environment.NewLine;
                if (answer == null || answer.Status != AuthorityReleaseStatus.Released || answer.Acting != 0)
                    throw new InvalidOperationException("authority cleanup not confirmed: " + (answer == null ? "null" : answer.Status + ", acting " + answer.Acting.ToString(CultureInfo.InvariantCulture)));
                Released = true;
                _attempted = false;
            }
            catch (Exception cleanup) { failure = cleanup; }
            try { File.WriteAllText(System.IO.Path.Combine(Path, "cleanup-" + (++_cleanup).ToString(CultureInfo.InvariantCulture) + ".txt"), report); }
            catch (Exception evidence) { failure = Combine(failure, evidence); }
            if (failure != null) failure.Data["ReadSelectionRetainedRoot"] = Path;
            return failure;
        }

        internal static Exception Combine(Exception primary, Exception cleanup)
        {
            return primary == null ? cleanup : cleanup == null ? primary : new AggregateException("case and cleanup failed", primary, cleanup);
        }
    }

    // [Constraint] A primitive clock control, observing only A1's public standing. It moves once, at the first
    //   elapsed read after a real tenure is installed, so Acquire's own elapsed-first reply is Expired/null. No
    //   authority answer, grant, file layout or store body is substituted. Reentrant clock reads cannot probe again.
    internal sealed class InstalledTenureLapseClock : TimeProvider
    {
        private bool _probing;
        private bool _armed;
        private long _stamp = 1000;
        internal Func<bool> Installed { get; set; }
        internal int Lapses { get; private set; }
        public override long TimestampFrequency { get { return TimeSpan.TicksPerSecond; } }
        internal void Arm() { _armed = true; }
        internal void Disarm() { _armed = false; }
        internal long Stamp { get { return _stamp; } }

        public override long GetTimestamp()
        {
            if (_armed && !_probing && Installed != null)
            {
                _probing = true;
                try
                {
                    if (Installed()) { _stamp += TimeSpan.FromSeconds(31).Ticks; _armed = false; Lapses++; }
                }
                finally { _probing = false; }
            }
            return _stamp;
        }
    }
}
