// ◆ Composes this box through its public factory over a test-owned storage root, a controlled clock, a scripted write
//   authority, a scripted execution read and a scripted qualification; owns the root's cleanup.
using System;
using System.Collections.Immutable;
using System.IO;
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
            History = new ScriptedExecutionRead(Binding, Resolved(Terms()));
        }

        internal string RootPath { get; }
        internal StorageRoot Root { get; }
        internal ExecutionBinding Binding { get; }
        internal WriterGrant Grant { get; }
        internal UndeliveredTimerClock Clock { get; } = new UndeliveredTimerClock();
        internal ScriptedWriteTail Tail { get; } = new ScriptedWriteTail();
        internal ScriptedExecutionRead History { get; }
        internal ScriptedQualification Qualification { get; } = new ScriptedQualification();

        internal EvidenceInventoryOffer Compose()
        {
            return EvidenceInventoryBox.Create(new EvidenceInventoryOptions(Root, Clock), History, Tail, Qualification);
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
