// ◆ Composes this box through its public factory over a test-owned storage root, a controlled clock, a scripted write
//   authority, a scripted execution read and a scripted qualification; owns the root's cleanup.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.Tests.TestFacilities.Controls_TestTime;

namespace Mega.Tests.TestExecutionEvidence.Maintains_EvidenceInventory
{
    // [Constraint] controlled box evidence, not the M2 join: the real units and store, with scripted stand-ins for
    //   Enforces_SingleExecutionWriter, Maintains_ExecutionRecord and Qualifies_EvidenceBytes. Compose may be called
    //   again for a fresh box instance over the same root (reconstruction). It names only the box's on-disk file names
    //   (inventory\log, inventory\head, inventory\payloads\<generation>), never their layout.
    internal sealed class MaintainsEvidenceInventorySetup : IDisposable
    {
        internal const string ExecutionId = "exec-1";

        internal MaintainsEvidenceInventorySetup()
        {
            RootPath = Path.Combine(Path.GetTempPath(), "mega-e1-box-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(RootPath);
            Root = new StorageRoot(RootPath);
            Binding = new ExecutionBinding(Root, ExecutionId, "act-1");
            Grant = new WriterGrant(Binding, "live-holder", 3, "fence-3", GrantPurpose.Live);
            Tail.Current = Grant;
            History = new ScriptedExecutionRead(Binding, Resolved(Terms()), Clock);
        }

        internal string RootPath { get; }
        internal StorageRoot Root { get; }
        internal ExecutionBinding Binding { get; }
        internal WriterGrant Grant { get; }
        internal UndeliveredTimerClock Clock { get; } = new UndeliveredTimerClock();
        internal ScriptedWriteTail Tail { get; } = new ScriptedWriteTail();
        internal ScriptedExecutionRead History { get; }
        internal ScriptedQualification Qualification { get; } = new ScriptedQualification();
        // [Constraint] Finite experimental fixture admission, shared by every reconstruction; not a shipping profile.
        //   Sized to admit the four concurrent full reservations current production takes for a seal; whether a seal should
        //   need them is P1, open with the inventory owner (E1). Revisit when P1 is decided.
        internal SourceReadAdmissionLimits ReadLimits { get; } = new SourceReadAdmissionLimits(4,
            8 * 1024 * 1024, 40 * 1024 * 1024, 1024 * 1024, TimeSpan.FromSeconds(120));

        internal EvidenceInventoryOffer Compose()
        {
            return EvidenceInventoryBox.Create(new EvidenceInventoryOptions(Root, Clock, ReadLimits), History, Tail, Qualification);
        }

        // [Constraint] Pumps one named public selection under its original cut. No selected list is reconstructed;
        //   every issued cursor is captured before inspection and released independently on every exit.
        internal static EvidenceAnswer ReadSelection(IEvidenceRead read, ExecutionBinding binding,
            EvidenceReadSelection selection, int maxItems, MonotonicCut cut,
            InventoryReadExpectation expected = null, long from = 0, CancellationToken cancellation = default(CancellationToken))
        {
            var issued = new List<EvidenceReadCursor>();
            EvidenceReadCursor cursor = null;
            Exception primary = null;
            try
            {
                for (int call = 0; call < 256; call++)
                {
                    EvidenceAnswer answer = read.ReadEvidence(new ReadEvidenceRequest(binding, expected, selection,
                        from, new SourceReadPageBudget(maxItems, 1024 * 1024), new SourceReadWorkBudget(65536), cursor, cut), cancellation);
                    if (answer != null && answer.Page != null && answer.Page.Continuation != null) issued.Add(answer.Page.Continuation);
                    if (answer != null && answer.Progress != null && answer.Progress.Continuation != null) issued.Add(answer.Progress.Continuation);
                    if (answer == null || answer.Status != EvidenceReadStatus.Scanning) return answer;
                    if (answer.Progress == null || answer.Progress.Continuation == null) throw new InvalidOperationException("scanning selection gave no continuation");
                    cursor = answer.Progress.Continuation;
                }
                throw new InvalidOperationException("finite selected read did not finish within256 calls");
            }
            catch (Exception error) { primary = error; throw; }
            finally
            {
                var errors = new List<Exception>();
                foreach (EvidenceReadCursor token in issued)
                    try { read.ReleaseEvidenceRead(token); } catch (Exception error) { errors.Add(error); }
                if (errors.Count != 0)
                { if (primary != null) errors.Insert(0, primary); throw new AggregateException("selection cursor release failed", errors); }
            }
        }

        internal EvidenceReadPage Page(EvidenceInventoryOffer offer, EvidenceReadSelection selection, int maxItems,
            InventoryReadExpectation expected = null, ExecutionBinding binding = null)
        {
            EvidenceAnswer answer = ReadSelection(offer.Read, binding ?? Binding, selection, maxItems, Cut(), expected);
            if (answer == null || answer.Status != EvidenceReadStatus.Ready || answer.Page == null
                || answer.Page.Selection == null || answer.Page.Selection.Kind != selection.Kind
                || answer.Page.Pin == null || !ScriptedExecutionRead.SameBinding(answer.Page.Pin.Binding, binding ?? Binding)
                || expected != null && expected.ExactPin != null && (answer.Page.Pin.Revision != expected.ExactPin.Revision
                    || answer.Page.Pin.CommittedEndOffset != expected.ExactPin.CommittedEndOffset || answer.Page.Pin.TailDigest != expected.ExactPin.TailDigest)
                || answer.Page.End != SourcePageEnd.Complete || answer.Page.Continuation != null)
                throw new InvalidOperationException("closed case selection not complete: " + (answer == null ? "no answer" : answer.Status + "/" + answer.Issue));
            return answer.Page;
        }

        internal static SourceAnswer Open(IEvidenceRead read, ExecutionBinding binding, string digest, MonotonicCut cut)
        {
            var issued = new List<SourceReadCursor>();
            SourceReadCursor cursor = null;
            Exception primary = null;
            try
            {
                for (int call = 0; call < 256; call++)
                {
                    SourceAnswer answer = read.OpenSource(new OpenSourceRequest(binding, digest, new SourceReadWorkBudget(65536), cursor, cut), CancellationToken.None);
                    if (answer != null && answer.Progress != null && answer.Progress.Continuation != null) issued.Add(answer.Progress.Continuation);
                    if (answer == null || answer.Status != SourceStatus.Scanning) return answer;
                    if (answer.Progress == null || answer.Progress.Continuation == null) throw new InvalidOperationException("scanning source gave no continuation");
                    cursor = answer.Progress.Continuation;
                }
                throw new InvalidOperationException("finite source open did not finish within256 calls");
            }
            catch (Exception error) { primary = error; throw; }
            finally
            {
                var errors = new List<Exception>();
                foreach (SourceReadCursor token in issued)
                    try { read.ReleaseSourceRead(token); } catch (Exception error) { errors.Add(error); }
                if (errors.Count != 0)
                { if (primary != null) errors.Insert(0, primary); throw new AggregateException("source open cursor release failed", errors); }
            }
        }

        internal static SealedSourcePage SourcePage(IEvidenceRead read, SourceManifest manifest, SealedSourceList list,
            int maxItems, MonotonicCut cut, EvidenceReference parent = null, long from = 0)
        {
            var issued = new List<SourceReadCursor>();
            SourceReadCursor cursor = null;
            Exception primary = null;
            try
            {
                for (int call = 0; call < 256; call++)
                {
                    var pageBudget = new SourceReadPageBudget(maxItems, 1024 * 1024);
                    var work = new SourceReadWorkBudget(65536);
                    ReadSourcePageRequest request = list == SealedSourceList.ItemUses
                        ? new ReadSourcePageRequest(manifest.Reference, parent, from, pageBudget, work, cursor, cut)
                        : new ReadSourcePageRequest(manifest.Reference, list, from, pageBudget, work, cursor, cut);
                    SourcePageAnswer answer = read.ReadSourcePage(request, CancellationToken.None);
                    if (answer != null && answer.Page != null && answer.Page.Continuation != null) issued.Add(answer.Page.Continuation);
                    if (answer != null && answer.Progress != null && answer.Progress.Continuation != null) issued.Add(answer.Progress.Continuation);
                    if (answer != null && answer.Status == SourcePageStatus.Scanning)
                    {
                        if (answer.Progress == null || answer.Progress.Continuation == null) throw new InvalidOperationException("scanning source page gave no continuation");
                        cursor = answer.Progress.Continuation;
                        continue;
                    }
                    if (answer == null || answer.Status != SourcePageStatus.Page || answer.Page == null
                        || answer.Page.List != list || answer.Page.FromIndex != from || answer.Page.End != SourcePageEnd.Complete
                        || answer.Page.Continuation != null || answer.Page.Source == null
                        || answer.Page.Source.ManifestDigest != manifest.Reference.ManifestDigest
                        || answer.Page.Source.InventoryRevision != manifest.Reference.InventoryRevision
                        || !ScriptedExecutionRead.SameBinding(answer.Page.Source.Binding, manifest.Reference.Binding)
                        || answer.Page.Source.ManifestEncoding != manifest.Reference.ManifestEncoding)
                        throw new InvalidOperationException("closed sealed selection not complete: " + (answer == null ? "no answer" : answer.Status + "/" + answer.Issue));
                    return answer.Page;
                }
                throw new InvalidOperationException("finite sealed page did not finish within256 calls");
            }
            catch (Exception error) { primary = error; throw; }
            finally
            {
                var errors = new List<Exception>();
                foreach (SourceReadCursor token in issued)
                    try { read.ReleaseSourceRead(token); } catch (Exception error) { errors.Add(error); }
                if (errors.Count != 0)
                { if (primary != null) errors.Insert(0, primary); throw new AggregateException("sealed page cursor release failed", errors); }
            }
        }

        internal MonotonicCut Cut(double seconds = 30) { return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.FromSeconds(seconds)); }

        internal string Folder { get { return Path.Combine(RootPath, ExecutionId, "inventory"); } }
        internal string PayloadPath(string generation) { return Path.Combine(Folder, "payloads", generation); }
        internal int PayloadCount { get { string d = Path.Combine(Folder, "payloads"); return Directory.Exists(d) ? Directory.GetFiles(d).Length : 0; } }
        internal long LogLength { get { string log = Path.Combine(Folder, "log"); return File.Exists(log) ? new FileInfo(log).Length : -1; } }

        internal static PolicyTerms Terms()
        {
            ImmutableArray<EvidenceObligation> obligations = ImmutableArray.Create(
                new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.BlockingFailure),
                new EvidenceObligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Required, null));
            var capture = new CaptureTerms(TimeSpan.FromMilliseconds(250), 960, 600, 55, 196608, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(90),
                404, 8, 4096, 805306368, 2097152, TimeSpan.FromSeconds(1), 64);
            var video = new VideoSpecification(960, 600, 4, 700000, 100663296, 60, 11796480, 16);
            return new PolicyTerms("1", obligations, capture, video, new AdmissionTerms(50, 90, "machine", TimeSpan.FromMinutes(1)));
        }

        internal static FrozenPolicyResolution Resolved(PolicyTerms terms) { return new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "settings-digest", terms, InvalidSettingsReason.None); }

        internal static ObservationTime Time(long tick)
        {
            var utc = new DateTimeOffset(2026, 10, 24, 12, 0, 0, TimeSpan.Zero);
            return new ObservationTime("boot-1", true, tick, tick, Disposition.Observed, utc, utc, TimeShape.Point, TimeSpan.FromTicks(1));
        }

        internal ProducerRef Producer(long generation = 1) { return new ProducerRef(ExecutionId, "capture", EvidenceSourceKind.BrowserFrames, generation); }

        // [Constraint] the candidate's binding is computed here from its own bytes, as a producer would.
        internal CandidateRequest Candidate(byte[] bytes, string occurrenceId = "frame-1", string windowId = "w-1", CandidateKind kind = CandidateKind.Jpeg, MonotonicCut? cut = null, ProducerRef producer = null)
        {
            var occurrence = new SourceOccurrence(occurrenceId, new ObservedSession("s-1", 1), Time(10), false, new ContentBinding(bytes.Length, Sha(bytes)));
            var use = new ItemUse(ItemRole.VideoInput, EvidenceRequirement.Optional, new CommandReference(ExecutionId, "adm-3", 3), windowId, TriggerClass.BlockingFailure);
            return new CandidateRequest(Grant, producer ?? Producer(), ImmutableArray.Create(bytes), kind, occurrence, use, cut ?? Cut());
        }

        internal static string Sha(byte[] bytes)
        {
            byte[] hash;
            using (var sha = new System.Security.Cryptography.SHA256Managed()) { hash = sha.ComputeHash(bytes); }
            return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
        }

        internal static EvidenceGap Gap(string id, string diagnostics = "lost")
        {
            return new EvidenceGap(id, new EvidenceObligation(EvidenceSourceKind.BrowserFrames, EvidenceRequirement.Optional, null), EvidenceRequirement.Optional, GapKind.Degraded, "Provider", Time(1), Time(2), diagnostics);
        }

        public void Dispose()
        {
            if (!Directory.Exists(RootPath)) return;
            Exception last = null;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                try
                {
                    foreach (string file in Directory.GetFiles(RootPath, "*", SearchOption.AllDirectories)) File.SetAttributes(file, FileAttributes.Normal);
                    Directory.Delete(RootPath, true);
                    return;
                }
                catch (IOException e) { last = e; }
                catch (UnauthorizedAccessException e) { last = e; }
                System.Threading.Thread.Sleep(100);
            }
            throw new InvalidOperationException("owned inventory box root cleanup incomplete: " + RootPath, last);
        }
    }
}
