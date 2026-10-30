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
        private readonly List<Acquisition> _grants = new List<Acquisition>();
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
        // [Constraint] Finite experimental fixture admission, not a shipping profile. Sized to admit the four
        //   concurrent full reservations current production takes for a seal; whether a seal should need them is P1,
        //   open with the inventory owner (E1). Revisit when P1 is decided.
        internal SourceReadAdmissionLimits ReadLimits { get; } = new SourceReadAdmissionLimits(4,
            8 * 1024 * 1024, 40 * 1024 * 1024, 1024 * 1024, TimeSpan.FromSeconds(120));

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

        // [Constraint] custody precedes the real acquisition call; a lost/throwing reply is reconciled by the same
        //   binding/holder/purpose at cleanup, never by inventing a grant or reporting unknown ownership released.
        internal WriterGrant Acquire(SingleExecutionWriterOffer writer, ExecutionBinding binding, string holder = "live-holder", GrantPurpose purpose = GrantPurpose.Live)
        {
            var pending = new Acquisition { Writer = writer, Binding = binding, Holder = holder, Purpose = purpose };
            _grants.Add(pending);
            AcquireResult result = writer.Authority.Acquire(new AcquireRequest(binding, holder, purpose, Cut()), CancellationToken.None);
            if (result != null)
            {
                pending.Grant = result.Grant;
                pending.DefinitivelyUnowned = result.Grant == null && (result.Status == AcquireStatus.Refused || result.Status == AcquireStatus.Busy);
            }
            if (result == null || result.Status != AcquireStatus.Acquired || result.Grant == null)
                throw new InvalidOperationException("setup acquire answered " + (result == null ? "null" : result.Status.ToString()));
            return result.Grant;
        }

        internal AuthorityReleaseStatus Release(SingleExecutionWriterOffer writer, WriterGrant grant)
        {
            return writer.Authority.Release(new ReleaseRequest(grant, Cut()), CancellationToken.None).Status;
        }

        // [Constraint] attempt every owned cleanup independently. The actual consumer is the xUnit test class's
        //   IDisposable; its pinned runner aggregates this exception beside the primary assertion. Unknown resource
        //   cleanup retains this exact owned root; a returned Retired/Released never substitutes for a thrown call.
        public void Dispose()
        {
            var problems = new List<Exception>();
            foreach (Acquisition owned in _grants)
            {
                try
                {
                    if (owned.DefinitivelyUnowned) continue;
                    if (owned.Grant == null)
                    {
                        AcquireResult reconciled = owned.Writer.Authority.Acquire(new AcquireRequest(owned.Binding,
                            owned.Holder, owned.Purpose, Cut()), CancellationToken.None);
                        if (reconciled == null || (reconciled.Status != AcquireStatus.Acquired && reconciled.Status != AcquireStatus.Existing)
                            || reconciled.Grant == null) throw new InvalidOperationException("same-holder acquisition cleanup remained unknown");
                        owned.Grant = reconciled.Grant;
                    }
                    AuthorityReleaseStatus status = Release(owned.Writer, owned.Grant);
                    if (status != AuthorityReleaseStatus.Released && status != AuthorityReleaseStatus.StaleAuthority)
                        throw new InvalidOperationException("release answered " + status);
                }
                catch (Exception failure)
                {
                    problems.Add(new InvalidOperationException("pair authority cleanup failed at " + RootPath + "; execution " +
                        owned.Binding.ExecutionId + "; holder " + owned.Holder + "; epoch " +
                        (owned.Grant == null ? "unknown" : owned.Grant.Epoch.ToString(System.Globalization.CultureInfo.InvariantCulture)), failure));
                }
            }
            foreach (EvidenceBytesOffer qualifier in _qualifiers)
            {
                try
                {
                    QualificationRetirement retired = qualifier.Retirement.Retire(new MonotonicCut(Clock.GetTimestamp(), TimeSpan.FromSeconds(30)), CancellationToken.None);
                    if (retired != QualificationRetirement.Retired) throw new InvalidOperationException("qualification retirement answered " + retired);
                }
                catch (Exception failure) { problems.Add(new InvalidOperationException("pair qualification cleanup failed at " + RootPath, failure)); }
            }
            if (problems.Count == 0)
            {
                try
                {
                    string full = Path.GetFullPath(RootPath);
                    string temporary = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                    if (!full.StartsWith(temporary, StringComparison.OrdinalIgnoreCase)
                        || !Path.GetFileName(full).StartsWith("mega-e1-m2-", StringComparison.Ordinal))
                        throw new InvalidOperationException("pair cleanup root escaped its owned TEMP");
                    Exception last = null;
                    for (int attempt = 0; attempt < 40 && Directory.Exists(full); attempt++)
                    {
                        try { Directory.Delete(full, true); }
                        catch (IOException failure) { last = failure; Thread.Sleep(50); }
                        catch (UnauthorizedAccessException failure) { last = failure; Thread.Sleep(50); }
                    }
                    if (Directory.Exists(full)) throw new IOException("owned pair root not removed: " + full, last);
                }
                catch (Exception failure) { problems.Add(failure); }
            }
            if (problems.Count > 0)
            {
                var failure = new AggregateException("pair cleanup incomplete; retained " + RootPath, problems);
                failure.Data["EvidenceInventoryPairRoot"] = RootPath;
                throw failure;
            }
        }

        private sealed class Acquisition
        {
            internal SingleExecutionWriterOffer Writer;
            internal ExecutionBinding Binding;
            internal string Holder;
            internal GrantPurpose Purpose;
            internal WriterGrant Grant;
            internal bool DefinitivelyUnowned;
        }
    }
}
