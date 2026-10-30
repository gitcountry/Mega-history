// ◆ Composes the actual inventory box over the actual Qualifies_EvidenceBytes box and the actual SingleExecutionWriter
//   box on one owned storage root and one logical clock; releases its grants, retires the qualification boxes and
//   removes the root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.Tests.TestFacilities.Controls_TestTime;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory
{
    // [Constraint] the edge's two principals and the authority are real: EvidenceInventoryBox.Create receives the
    //   EvidenceBytesBox qualification and the SingleExecutionWriterBox write tail (or a forwarding tail over it that
    //   only moves logical time after the real tail is given back). The one neighbour stand-in is the execution read,
    //   which supplies the activation's frozen policy and answers nothing on the proven edge. Every Compose builds new
    //   instances (no in-memory carryover). The clock is logical; real decodes and real files run in real time.
    internal sealed class EvidenceInventoryPairSetup : IDisposable
    {
        private readonly List<KeyValuePair<SingleExecutionWriterOffer, WriterGrant>> _grants = new List<KeyValuePair<SingleExecutionWriterOffer, WriterGrant>>();
        private readonly List<EvidenceBytesOffer> _qualifiers = new List<EvidenceBytesOffer>();

        internal EvidenceInventoryPairSetup()
        {
            RootPath = Path.Combine(Path.GetTempPath(), "mega-e1-m2-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(RootPath);
            Root = new StorageRoot(RootPath);
        }

        internal string RootPath { get; }
        internal StorageRoot Root { get; }
        internal UndeliveredTimerClock Clock { get; } = new UndeliveredTimerClock();
        internal SourceReadAdmissionLimits ReadLimits { get; } = new SourceReadAdmissionLimits(4,
            8 * 1024 * 1024, 32 * 1024 * 1024, 1024 * 1024, TimeSpan.FromSeconds(120));

        internal ExecutionBinding Binding(string executionId) { return new ExecutionBinding(Root, executionId, "act-1"); }

        internal SingleExecutionWriterOffer ComposeWriter() { return SingleExecutionWriterBox.Create(new SingleExecutionWriterOptions(Root, Clock)); }

        // [Constraint] `configure` sets what the stand-in's current snapshot carries (a terminal and closure for the
        //   handoff and the seal); it never answers on the proven edge.
        internal EvidenceInventoryOffer ComposeInventory(ExecutionBinding binding, IExecutionWriteTail tail, Action<ScriptedExecutionRead> configure = null)
        {
            var qualifier = EvidenceBytesBox.Create(new EvidenceBytesOptions(RootPath, Clock));
            _qualifiers.Add(qualifier);
            var history = new ScriptedExecutionRead(binding, MaintainsEvidenceInventorySetup.Resolved(MaintainsEvidenceInventorySetup.Terms()), Clock);
            if (configure != null) configure(history);
            return EvidenceInventoryBox.Create(new EvidenceInventoryOptions(Root, Clock, ReadLimits), history, tail, qualifier.Qualification);
        }

        internal MonotonicCut Cut(double seconds = 30) { return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.FromSeconds(seconds)); }

        // [Constraint] retires the most recently composed real qualification box: from then on it answers Unavailable
        //   by its own contract (no new decode starts). Disposal retires it again, which is safe.
        internal QualificationRetirement RetireLastQualifier()
        {
            return _qualifiers[_qualifiers.Count - 1].Retirement.Retire(Cut(), CancellationToken.None);
        }

        internal string Folder(ExecutionBinding binding) { return Path.Combine(RootPath, binding.ExecutionId, "inventory"); }

        // [Constraint] Return one public selected page, not an aggregate snapshot. Helpers own all issued cursors;
        //   these closed fixtures require Complete for the selected arm rather than silently dropping More rows.
        internal EvidenceReadPage Page(EvidenceInventoryOffer inventory, ExecutionBinding binding,
            EvidenceReadSelection selection, int maxItems, InventoryReadExpectation expected = null, long from = 0)
        {
            EvidenceAnswer answer = MaintainsEvidenceInventorySetup.ReadSelection(inventory.Read, binding, selection,
                maxItems, Cut(), expected, from);
            if (answer == null || answer.Status != EvidenceReadStatus.Ready || answer.Page == null
                || answer.Page.Pin == null || !ScriptedExecutionRead.SameBinding(answer.Page.Pin.Binding, binding)
                || answer.Page.Selection == null || answer.Page.Selection.Kind != selection.Kind
                || answer.Page.End != SourcePageEnd.Complete || answer.Page.Continuation != null)
                throw new InvalidOperationException("closed Pair selection not complete: " + (answer == null ? "null" : answer.Status.ToString()));
            return answer.Page;
        }

        internal SourceAnswer Open(EvidenceInventoryOffer inventory, ExecutionBinding binding, string digest)
        { return MaintainsEvidenceInventorySetup.Open(inventory.Read, binding, digest, Cut()); }

        internal SealedSourcePage SourcePage(EvidenceInventoryOffer inventory, SourceManifest manifest,
            SealedSourceList list, int maxItems, EvidenceReference parent = null, long from = 0)
        { return MaintainsEvidenceInventorySetup.SourcePage(inventory.Read, manifest, list, maxItems, Cut(), parent, from); }

        internal int PayloadCount(ExecutionBinding binding)
        {
            string payloads = Path.Combine(Folder(binding), "payloads");
            return Directory.Exists(payloads) ? Directory.GetFiles(payloads).Length : 0;
        }

        // [Constraint] acquires through the real authority and records the grant for release at disposal.
        internal WriterGrant Acquire(SingleExecutionWriterOffer writer, ExecutionBinding binding, string holder = "live-holder", GrantPurpose purpose = GrantPurpose.Live)
        {
            AcquireResult result = writer.Authority.Acquire(new AcquireRequest(binding, holder, purpose, Cut()), CancellationToken.None);
            if (result.Status != AcquireStatus.Acquired) throw new InvalidOperationException("setup acquire answered " + result.Status);
            _grants.Add(new KeyValuePair<SingleExecutionWriterOffer, WriterGrant>(writer, result.Grant));
            return result.Grant;
        }

        internal AuthorityReleaseStatus Release(SingleExecutionWriterOffer writer, WriterGrant grant)
        {
            return writer.Authority.Release(new ReleaseRequest(grant, Cut()), CancellationToken.None).Status;
        }

        // [Constraint] every recorded grant must answer Released (again) or StaleAuthority, every qualification box
        //   must retire Retired, and the root must be removed; anything else fails the case.
        public void Dispose()
        {
            var problems = new List<string>();
            foreach (KeyValuePair<SingleExecutionWriterOffer, WriterGrant> grant in _grants)
            {
                AuthorityReleaseStatus status = Release(grant.Key, grant.Value);
                if (status != AuthorityReleaseStatus.Released && status != AuthorityReleaseStatus.StaleAuthority) problems.Add(grant.Value.Binding.ExecutionId + " epoch " + grant.Value.Epoch + " answered " + status);
            }
            foreach (EvidenceBytesOffer qualifier in _qualifiers)
            {
                QualificationRetirement retired = qualifier.Retirement.Retire(new MonotonicCut(Clock.GetTimestamp(), TimeSpan.FromSeconds(30)), CancellationToken.None);
                if (retired != QualificationRetirement.Retired) problems.Add("qualification retirement answered " + retired);
            }
            for (int attempt = 0; attempt < 40 && Directory.Exists(RootPath); attempt++)
            {
                try { Directory.Delete(RootPath, true); }
                catch (IOException) { Thread.Sleep(50); }
                catch (UnauthorizedAccessException) { Thread.Sleep(50); }
            }
            if (Directory.Exists(RootPath)) problems.Add("owned root not removed: " + RootPath);
            if (problems.Count > 0) throw new InvalidOperationException("pair cleanup refused: " + string.Join("; ", problems));
        }
    }
}
