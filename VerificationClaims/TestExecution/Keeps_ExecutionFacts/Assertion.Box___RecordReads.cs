//◆ Scope: Verifies bounded authenticated fact pages, ordered continuation and exact release observations.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.TestExecution.Keeps_ExecutionFacts
{
    public sealed class RecordReadsTest
    {
        private readonly ITestOutputHelper _output;

        public RecordReadsTest(ITestOutputHelper output)
        {
            _output = output;
        }

        //◆ Scope:        Check literal activation and read standing through full-binding ReadActivation and folder-only
        //◆               DiscoverActivation, including missing, inaccessible and damaged sources.
        [Fact]
        public void ReadActivation_PreservesTheFrozenSnapshotAndAbsentUnavailableCorruptDistinctions()
        {
            var arrangement = new BoxArrangement("activation-read");
            arrangement.Run(() =>
            {
                ExecutionFactsOffer prober = arrangement.Offer();

                ExecutionBinding missing = arrangement.Bind("never-opened");
                ActivationRead absent = prober.Read.ReadActivation(arrangement.Root, missing, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Absent, absent.Status);
                Assert.Equal(RecordFault.Missing, absent.Fault);
                Assert.Null(absent.Activation);
                Assert.Null(absent.Commands);
                ActivationRead discoveredAbsent = prober.Read.DiscoverActivation(arrangement.Root,
                    missing.ExecutionId, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Absent, discoveredAbsent.Status);
                Assert.Equal(RecordFault.Missing, discoveredAbsent.Fault);

                ExecutionBinding real = arrangement.Binding;
                ExecutionFactsOffer owner = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, owner.Control.Open(real, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                ActivationSnapshot written = arrangement.Snapshot(binding: real,
                    invocationId: "invocation-activation-read", run: "run-activation-read",
                    test: "SuiteBox.ActivationRead", attempt: "attempt-activation-read",
                    executionDuration: TimeSpan.FromMinutes(23), durationOverridden: true, softFailureMaximum: 7,
                    softFailureOverridden: true, policyKind: FrozenPolicyKind.Resolved,
                    policyDigest: "policy-activation-read", armedTick: 990000001L,
                    clockDomain: "clock-domain-activation-read", deadlineDuration: TimeSpan.FromMinutes(24),
                    hostPid: 4321, hostStart: arrangement.Moment(3), hostRole: "host-activation-read",
                    runnerPid: 987, runnerStart: arrangement.Moment(5), runnerRole: "runner-activation-read",
                    activated: arrangement.Observed(13579000L), revision: 9L,
                    meaningDigest: "meaning-activation-read");
                Assert.Equal(FactWriteStatus.Committed,
                    owner.Commands.Activate(written, arrangement.Cut(), CancellationToken.None).Status);
                RecordCloseAnswer closed = owner.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);

                ActivationRead read = prober.Read.ReadActivation(arrangement.Root, real, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, read.Status);
                Assert.Equal(RecordFault.None, read.Fault);
                AssertFrozenSnapshot(written, read.Activation);
                Assert.Equal(1L, read.Commands.LastSequence);

                ActivationRead discovered = prober.Read.DiscoverActivation(arrangement.Root, real.ExecutionId,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, discovered.Status);
                AssertFrozenSnapshot(written, discovered.Activation);

                string commandsPath = SoleFileOfLength(arrangement.RootPath, read.Commands);
                using (var hold = new FileStream(commandsPath, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    ActivationRead denied = prober.Read.ReadActivation(arrangement.Root, real, arrangement.Cut(),
                        CancellationToken.None);
                    Assert.Equal(RecordReadStatus.Unavailable, denied.Status);
                    Assert.Equal(RecordFault.Busy, denied.Fault);
                    Assert.Null(denied.Activation);
                    Assert.Null(denied.Commands);
                }
                ActivationRead restored = prober.Read.ReadActivation(arrangement.Root, real, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, restored.Status);
                AssertFrozenSnapshot(written, restored.Activation);

                FlipByte(commandsPath, read.Commands.End / 2);
                ActivationRead corrupted = prober.Read.ReadActivation(arrangement.Root, real, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Unavailable, corrupted.Status);
                Assert.Equal(RecordFault.Corrupt, corrupted.Fault);
                Assert.Null(corrupted.Activation);
            });
        }

        //◆ Scope:
        //◆   Covers:     Bind the requested folder to the execution its own authenticated bytes name: a lawful copy at
        //◆               a new physical root still discovers its original binding, ASCII case aliasing still resolves,
        //◆               and another execution's genuine closed stream placed under this folder is refused.
        //◆   Excludes:   Locate's folder traversal and any Review cursor, which keep their own homes.
        [Fact]
        public void DiscoverActivation_RefusesAForeignAuthenticatedStreamUnderTheRequestedFolderAndKeepsLawfulCopies()
        {
            var arrangement = new BoxArrangement("discover-placement");
            arrangement.Run(() =>
            {
                ExecutionFactsOffer prober = arrangement.Offer();
                ExecutionBinding own = arrangement.Binding;
                ActivationSnapshot ownWritten = WriteActivated(arrangement, own, "meaning-placement-own");
                ExecutionBinding elsewhere = arrangement.Bind("placement-elsewhere");
                ActivationSnapshot elsewhereWritten = WriteActivated(arrangement, elsewhere,
                    "meaning-placement-elsewhere");
                string ownCommands = Path.Combine(arrangement.RootPath, own.ExecutionId, "commands.mrf");
                string elsewhereCommands = Path.Combine(arrangement.RootPath, elsewhere.ExecutionId, "commands.mrf");
                Assert.True(File.Exists(ownCommands), "this execution wrote no Commands file: " + ownCommands);
                Assert.True(File.Exists(elsewhereCommands),
                    "the other execution wrote no Commands file: " + elsewhereCommands);

                //◆ Invariant:    A lawful copy is the same bytes under the same folder name at a new physical root.
                string copyPath = Path.Combine(arrangement.OwnedRoot, "lawful-copy");
                Directory.CreateDirectory(Path.Combine(copyPath, own.ExecutionId));
                File.Copy(ownCommands, Path.Combine(copyPath, own.ExecutionId, "commands.mrf"));
                var copyRoot = new StorageRoot(copyPath);

                ActivationRead copied = prober.Read.DiscoverActivation(copyRoot, own.ExecutionId,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, copied.Status);
                Assert.Equal(RecordFault.None, copied.Fault);
                AssertFrozenSnapshot(ownWritten, copied.Activation);
                //◆ Invariant:    The discovered binding keeps the original provenance. The physical read root is not
                //◆               the origin root and never replaces it.
                Assert.Equal(arrangement.RootPath, copied.Activation.Binding.Root.Identity);
                Assert.Equal(arrangement.RootPath, copied.Commands.Binding.Root.Identity);
                Assert.NotEqual(copyPath, copied.Commands.Binding.Root.Identity);

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Request the same folder by its uppercase execution text.
                //◇   Because:    Record folds ASCII execution-ID case into one folder, so an exact-ordinal comparison
                //◇               here would refuse a lawful request this Record itself can write and open.
                ActivationRead aliased = prober.Read.DiscoverActivation(copyRoot, own.ExecutionId.ToUpperInvariant(),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, aliased.Status);
                AssertFrozenSnapshot(ownWritten, aliased.Activation);

                ActivationRead boundToTheCopy = prober.Read.ReadActivation(copyRoot, own, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, boundToTheCopy.Status);
                AssertFrozenSnapshot(ownWritten, boundToTheCopy.Activation);

                //◆ Invariant:    The misplaced file is the other execution's own authentic closed stream, byte for
                //◆               byte, beneath this execution's folder name at a separate root.
                string wrongPath = Path.Combine(arrangement.OwnedRoot, "wrong-folder");
                string misplaced = Path.Combine(wrongPath, own.ExecutionId, "commands.mrf");
                Directory.CreateDirectory(Path.Combine(wrongPath, own.ExecutionId));
                File.Copy(elsewhereCommands, misplaced);
                var wrongRoot = new StorageRoot(wrongPath);
                byte[] placed = File.ReadAllBytes(elsewhereCommands);
                Assert.Equal(placed, File.ReadAllBytes(misplaced));

                ActivationRead misplacedRead = prober.Read.DiscoverActivation(wrongRoot, own.ExecutionId,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Refused, misplacedRead.Status);
                Assert.Equal(RecordFault.ForeignBinding, misplacedRead.Fault);
                Assert.Null(misplacedRead.Activation);
                Assert.Null(misplacedRead.Commands);
                Assert.Equal(placed, File.ReadAllBytes(misplaced));

                //◆ Invariant:    The refusal follows the placement, not the bytes. The same stream still discovers
                //◆               under its own folder, and its own name is absent at the wrong root.
                ActivationRead underItsOwnName = prober.Read.DiscoverActivation(arrangement.Root,
                    elsewhere.ExecutionId, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, underItsOwnName.Status);
                AssertFrozenSnapshot(elsewhereWritten, underItsOwnName.Activation);
                ActivationRead notAtTheWrongRoot = prober.Read.DiscoverActivation(wrongRoot, elsewhere.ExecutionId,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Absent, notAtTheWrongRoot.Status);
                Assert.Equal(RecordFault.Missing, notAtTheWrongRoot.Fault);
            });
        }

        //◆ Scope:
        //◆   Covers:     Read a dense real prefix under item and byte limits.
        //◆   Excludes:   A heap or memory-residency measurement. The discriminator against a per-page prefix
        //◆               rescan is Assertion.Unit___RecordReadWork's cumulative read extent.
        [Fact]
        public void ReadNext_HoldsEachPageWithinItsFactAndByteBoundsAndContinuesInSequenceToTheEnd()
        {
            var arrangement = new BoxArrangement("bounds-dense");
            arrangement.Run(() =>
            {
                const int Dense = 4096;
                const int PageFacts = 64;
                ExecutionFactsOffer offer = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, offer.Control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                offer.Commands.Activate(arrangement.Snapshot(), arrangement.Cut(), CancellationToken.None);

                //◆ Invariant:    Warm the stream head first so the observed append extent measures one row.
                Assert.Equal(FactWriteStatus.Committed, offer.Capture.RecordSample(
                    MinimalSample("tick-warm-dense", arrangement.Observed(1L)), arrangement.Cut(),
                    CancellationToken.None).Status);
                SourceRead warmed = offer.Read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, warmed.Status);
                long before = warmed.Evidence.End;

                FactWriteAnswer firstRow = offer.Capture.RecordSample(
                    MinimalSample(DenseTickId(0), arrangement.Observed(2L)), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, firstRow.Status);
                long rowBytes = firstRow.Prefix.End - before;
                for (int i = 1; i < Dense; i++)
                    Assert.Equal(FactWriteStatus.Committed, offer.Capture.RecordSample(
                        MinimalSample(DenseTickId(i), arrangement.Observed(2L + i)), arrangement.Cut(),
                        CancellationToken.None).Status);

                SourceRead sources = offer.Read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(before + (long)Dense * rowBytes, sources.Evidence.End);

                Assert.Equal(RecordReadStatus.Read, offer.Read.OpenEvidence(arrangement.Root, sources.Evidence,
                    out IEvidenceFactReader reader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);

                EvidencePage warmPage = reader.ReadNext(1, before, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, warmPage.Status);
                Assert.Single(warmPage.Facts);

                //◆ Invariant:    One byte below the row refuses without advancing. Exact fit is the positive control.
                EvidencePage tooNarrow = reader.ReadNext(1, rowBytes - 1, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Refused, tooNarrow.Status);
                Assert.Equal(RecordFault.Capacity, tooNarrow.Fault);
                Assert.Empty(tooNarrow.Facts);

                EvidencePage fits = reader.ReadNext(1, rowBytes, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, fits.Status);
                Assert.Single(fits.Facts);
                Assert.Equal(DenseTickId(0), fits.Facts[0].ResourceSample.TickId);

                var seen = new HashSet<int>();
                long nextSequence = fits.NextSequence;

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Use a loose item bound with a tight byte allowance.
                //◇   Because:    A genuine byte cap must stop before the next whole frame even when item capacity
                //◇               remains.
                const int AsymmetricRows = 7;
                EvidencePage asymmetric = reader.ReadNext(PageFacts, rowBytes * AsymmetricRows, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, asymmetric.Status);
                Assert.Equal(AsymmetricRows, asymmetric.Facts.Length);
                for (int i = 0; i < AsymmetricRows; i++)
                {
                    RecordedEvidence fact = asymmetric.Facts[i];
                    Assert.Equal(nextSequence, fact.Sequence);
                    nextSequence++;
                    Assert.Equal(DenseTickId(i + 1), fact.ResourceSample.TickId);
                    Assert.True(seen.Add(i + 1), "a dense tick id repeated: " + (i + 1).ToString());
                }
                Assert.Equal(nextSequence, asymmetric.NextSequence);

                //◆ Invariant:    Each continued page stays within both source limits and reaches End without loss.
                int pages = 0;
                while (true)
                {
                    EvidencePage page = reader.ReadNext(PageFacts, rowBytes * PageFacts, arrangement.Cut(),
                        CancellationToken.None);
                    Assert.Equal(RecordFault.None, page.Fault);
                    if (page.Status == RecordReadStatus.End) { Assert.Empty(page.Facts); break; }
                    Assert.Equal(RecordReadStatus.Read, page.Status);
                    Assert.True(page.Facts.Length > 0 && page.Facts.Length <= PageFacts,
                        "a page exceeded its own facts bound: " + page.Facts.Length.ToString());
                    for (int i = 0; i < page.Facts.Length; i++)
                    {
                        RecordedEvidence fact = page.Facts[i];
                        Assert.Equal(nextSequence, fact.Sequence);
                        nextSequence++;
                        int index = int.Parse(fact.ResourceSample.TickId.Substring("tick-dense-".Length));
                        Assert.True(seen.Add(index), "a dense tick id repeated: " + index.ToString());
                    }
                    Assert.Equal(nextSequence, page.NextSequence);
                    pages++;
                    Assert.True(pages <= Dense, "paging did not advance");
                }
                Assert.Equal(Dense - 1, seen.Count);
                for (int i = 1; i < Dense; i++) Assert.Contains(i, seen);
                Assert.True(pages > 3, "expected many bounded pages, saw " + pages.ToString());

                Assert.Equal(ReaderCloseStatus.Retired, reader.Close(arrangement.Cut(), CancellationToken.None)
                    .Status);
                RecordCloseAnswer closed = offer.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);
            });
        }

        //◆ Invariant:    Equal-looking facts with distinct identities remain in original accepted order.
        [Fact]
        public void ReadNext_PreservesOrderAndAllRepeatedFactsAcrossContinuations()
        {
            var arrangement = new BoxArrangement("preserve-order");
            arrangement.Run(() =>
            {
                const int Repeated = 37;
                const int Tail = 5;
                const int PageFacts = 3;
                ExecutionFactsOffer offer = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, offer.Control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                offer.Commands.Activate(arrangement.Snapshot(), arrangement.Cut(), CancellationToken.None);

                ObservationTime sharedObserved = arrangement.Observed(777000L);
                for (int i = 0; i < Repeated; i++)
                    Assert.Equal(FactWriteStatus.Committed, offer.Capture.RecordSample(
                        MinimalSample(RepeatedTickId(i), sharedObserved), arrangement.Cut(), CancellationToken.None)
                        .Status);

                SourceRead original = offer.Read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, original.Status);
                RecordPrefix frozen = original.Evidence;

                Assert.Equal(RecordReadStatus.Read, offer.Read.OpenEvidence(arrangement.Root, frozen,
                    out IEvidenceFactReader reader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);

                //◆ Invariant:    Append a real later tail only after binding the original cursor.
                for (int i = 0; i < Tail; i++)
                    Assert.Equal(FactWriteStatus.Committed, offer.Capture.RecordSample(
                        MinimalSample(TailTickId(i), sharedObserved), arrangement.Cut(), CancellationToken.None)
                        .Status);
                SourceRead grown = offer.Read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, grown.Status);
                Assert.True(grown.Evidence.End > frozen.End, "the new tail did not actually grow the live source");

                var order = new List<string>();
                long nextSequence = 1L;
                int pages = 0;
                while (true)
                {
                    EvidencePage page = reader.ReadNext(PageFacts, frozen.End, arrangement.Cut(),
                        CancellationToken.None);
                    Assert.Equal(RecordFault.None, page.Fault);
                    if (page.Status == RecordReadStatus.End) { Assert.Empty(page.Facts); break; }
                    Assert.Equal(RecordReadStatus.Read, page.Status);
                    Assert.True(page.Facts.Length > 0 && page.Facts.Length <= PageFacts);
                    for (int i = 0; i < page.Facts.Length; i++)
                    {
                        RecordedEvidence fact = page.Facts[i];
                        Assert.Equal(nextSequence, fact.Sequence);
                        nextSequence++;
                        order.Add(fact.ResourceSample.TickId);
                    }
                    Assert.Equal(nextSequence, page.NextSequence);
                    Assert.Equal(frozen.End, page.Prefix.End);
                    pages++;
                    Assert.True(pages <= Repeated, "continuation across the frozen prefix did not advance");
                }

                Assert.Equal(Repeated, order.Count);
                Assert.Equal(Repeated, new HashSet<string>(order).Count);
                for (int i = 0; i < Repeated; i++) Assert.Equal(RepeatedTickId(i), order[i]);
                for (int i = 0; i < Tail; i++) Assert.DoesNotContain(TailTickId(i), order);

                //◆ Invariant:    A second reader proves the later facts exist independently of the fixed-prefix
                //◆               exclusion.
                Assert.Equal(RecordReadStatus.Read, offer.Read.OpenEvidence(arrangement.Root, grown.Evidence,
                    out IEvidenceFactReader grownReader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(grownReader);
                var everything = new HashSet<string>();
                int grownPages = 0;
                while (true)
                {
                    EvidencePage page = grownReader.ReadNext(PageFacts, grown.Evidence.End, arrangement.Cut(),
                        CancellationToken.None);
                    Assert.Equal(RecordFault.None, page.Fault);
                    if (page.Status == RecordReadStatus.End) { Assert.Empty(page.Facts); break; }
                    Assert.Equal(RecordReadStatus.Read, page.Status);
                    for (int i = 0; i < page.Facts.Length; i++)
                        Assert.True(everything.Add(page.Facts[i].ResourceSample.TickId),
                            "a repeated-content fact was lost to dedupe: " + page.Facts[i].ResourceSample.TickId);
                    grownPages++;
                    Assert.True(grownPages <= Repeated + Tail, "continuation over the grown source did not advance");
                }
                Assert.Equal(Repeated + Tail, everything.Count);

                Assert.Equal(ReaderCloseStatus.Retired, reader.Close(arrangement.Cut(), CancellationToken.None)
                    .Status);
                Assert.Equal(ReaderCloseStatus.Retired, grownReader.Close(arrangement.Cut(), CancellationToken.None)
                    .Status);
                RecordCloseAnswer closed = offer.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);
            });
        }

        //◆ Scope:        Vary foreign and changed prefixes and actual early or middle damage in both streams.
        [Fact]
        public void OpenCommandsAndEvidence_BindTheExactAuthenticatedFixedPrefix()
        {
            var arrangement = new BoxArrangement("bind-prefix");
            arrangement.Run(() =>
            {
                ExecutionBinding bindingA = arrangement.Binding;
                ExecutionFactsOffer offerA = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, offerA.Control.Open(bindingA, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                offerA.Commands.Activate(arrangement.Snapshot(binding: bindingA), arrangement.Cut(),
                    CancellationToken.None);
                offerA.Commands.Admit(arrangement.Admission("adm-1", 1L, binding: bindingA), arrangement.Cut(),
                    CancellationToken.None);
                offerA.Commands.Admit(arrangement.Admission("adm-2", 2L, binding: bindingA), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, offerA.Capture.RecordSample(
                    MinimalSample("tick-a", arrangement.Observed(10000000L)), arrangement.Cut(),
                    CancellationToken.None).Status);

                SourceRead sourcesA = offerA.Read.ReadSources(arrangement.Root, bindingA, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sourcesA.Status);
                Assert.Equal(RecordFault.None, sourcesA.Fault);
                RecordPrefix validA = sourcesA.Commands;
                RecordPrefix validEvidenceA = sourcesA.Evidence;
                Assert.NotNull(validEvidenceA);

                var foreignSource = new RecordPrefix(validA.Binding, RecordStream.Commands, "not-this-source",
                    validA.End, validA.LastSequence, validA.ChainDigest);
                RecordReadStatus foreignBind = offerA.Read.OpenCommands(arrangement.Root, foreignSource,
                    out ICommandFactReader foreignReader, arrangement.Cut(), CancellationToken.None);
                arrangement.Retain(foreignReader);
                Assert.Equal(RecordReadStatus.Changed, foreignBind);
                Assert.Null(foreignReader);

                var extendedSource = new RecordPrefix(validA.Binding, RecordStream.Commands, validA.SourceId,
                    validA.End + 64, validA.LastSequence, validA.ChainDigest);
                RecordReadStatus extendedBind = offerA.Read.OpenCommands(arrangement.Root, extendedSource,
                    out ICommandFactReader extendedReader, arrangement.Cut(), CancellationToken.None);
                arrangement.Retain(extendedReader);
                Assert.Equal(RecordReadStatus.Changed, extendedBind);
                Assert.Null(extendedReader);

                RecordReadStatus healthyBind = offerA.Read.OpenCommands(arrangement.Root, validA,
                    out ICommandFactReader healthy, arrangement.Cut(), CancellationToken.None);
                arrangement.Retain(healthy);
                Assert.Equal(RecordReadStatus.Read, healthyBind);
                Assert.Equal(ReaderCloseStatus.Retired, healthy.Close(arrangement.Cut(), CancellationToken.None)
                    .Status);

                var foreignEvidenceSource = new RecordPrefix(validEvidenceA.Binding, RecordStream.Evidence,
                    "not-this-source", validEvidenceA.End, validEvidenceA.LastSequence, validEvidenceA.ChainDigest);
                IEvidenceFactReader foreignEvidenceReader;
                RecordReadStatus foreignEvidenceBind = offerA.Read.OpenEvidence(arrangement.Root,
                    foreignEvidenceSource, out foreignEvidenceReader, out _, out _, arrangement.Cut(), CancellationToken.None);
                arrangement.Retain(foreignEvidenceReader);
                Assert.Equal(RecordReadStatus.Changed, foreignEvidenceBind);
                Assert.Null(foreignEvidenceReader);

                var extendedEvidenceSource = new RecordPrefix(validEvidenceA.Binding, RecordStream.Evidence,
                    validEvidenceA.SourceId, validEvidenceA.End + 64, validEvidenceA.LastSequence,
                    validEvidenceA.ChainDigest);
                IEvidenceFactReader extendedEvidenceReader;
                RecordReadStatus extendedEvidenceBind = offerA.Read.OpenEvidence(arrangement.Root,
                    extendedEvidenceSource, out extendedEvidenceReader, out _, out _, arrangement.Cut(), CancellationToken.None);
                arrangement.Retain(extendedEvidenceReader);
                Assert.Equal(RecordReadStatus.Changed, extendedEvidenceBind);
                Assert.Null(extendedEvidenceReader);

                RecordReadStatus healthyEvidenceBind = offerA.Read.OpenEvidence(arrangement.Root, validEvidenceA,
                    out IEvidenceFactReader healthyEvidence, out _, out _, arrangement.Cut(), CancellationToken.None);
                arrangement.Retain(healthyEvidence);
                Assert.Equal(RecordReadStatus.Read, healthyEvidenceBind);
                Assert.Equal(ReaderCloseStatus.Retired,
                    healthyEvidence.Close(arrangement.Cut(), CancellationToken.None).Status);

                RecordCloseAnswer closedA = offerA.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(closedA.CommandsClosed && closedA.EvidenceClosed);

                string commandsPathA = SoleFileOfLength(arrangement.RootPath, validA);
                FlipByte(commandsPathA, 2L);
                RecordReadStatus earlyBind = offerA.Read.OpenCommands(arrangement.Root, validA,
                    out ICommandFactReader earlyReader, arrangement.Cut(), CancellationToken.None);
                arrangement.Retain(earlyReader);
                Assert.Equal(RecordReadStatus.Unavailable, earlyBind);
                Assert.Null(earlyReader);

                string evidencePathA = SoleFileOfLength(arrangement.RootPath, validEvidenceA);
                using (var exclusion = new FileStream(evidencePathA, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    RecordReadStatus busy = offerA.Read.OpenEvidence(arrangement.Root, validEvidenceA,
                        out IEvidenceFactReader unavailable, out RecordFault busyFault, out _, arrangement.Cut(),
                        CancellationToken.None);
                    arrangement.Retain(unavailable);
                    Assert.Equal(RecordReadStatus.Unavailable, busy);
                    Assert.Equal(RecordFault.Busy, busyFault);
                    Assert.Null(unavailable);
                }

                FlipByte(evidencePathA, 2L);
                IEvidenceFactReader earlyEvidenceReader;
                RecordReadStatus earlyEvidenceBind = offerA.Read.OpenEvidence(arrangement.Root, validEvidenceA,
                    out earlyEvidenceReader, out RecordFault corruptFault, out ReaderCloseAnswer corruptClose, arrangement.Cut(), CancellationToken.None);
                arrangement.Retain(earlyEvidenceReader);
                Assert.Equal(RecordReadStatus.Unavailable, earlyEvidenceBind);
                Assert.Equal(RecordFault.Corrupt, corruptFault);
                Assert.Equal(ReaderCloseStatus.Retired, corruptClose.Status);
                Assert.Null(earlyEvidenceReader);

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Use an independent execution for middle-byte damage.
                //◇   Because:    The control isolates a fresh source from earlier mutations.
                ExecutionBinding bindingB = arrangement.Bind("second");
                ExecutionFactsOffer offerB = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, offerB.Control.Open(bindingB, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                offerB.Commands.Activate(arrangement.Snapshot(binding: bindingB, meaningDigest: "meaning-B"),
                    arrangement.Cut(), CancellationToken.None);
                offerB.Commands.Admit(arrangement.Admission("adm-b1", 1L, binding: bindingB), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, offerB.Capture.RecordSample(
                    MinimalSample("tick-b", arrangement.Observed(20000000L)), arrangement.Cut(),
                    CancellationToken.None).Status);
                SourceRead sourcesB = offerB.Read.ReadSources(arrangement.Root, bindingB, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sourcesB.Status);
                RecordPrefix validB = sourcesB.Commands;
                RecordPrefix validEvidenceB = sourcesB.Evidence;
                Assert.NotNull(validEvidenceB);
                RecordCloseAnswer closedB = offerB.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(closedB.CommandsClosed && closedB.EvidenceClosed);

                string commandsPathB = SoleFileOfLength(arrangement.RootPath, validB);
                FlipByte(commandsPathB, validB.End / 2);
                RecordReadStatus middleBind = offerB.Read.OpenCommands(arrangement.Root, validB,
                    out ICommandFactReader middleReader, arrangement.Cut(), CancellationToken.None);
                arrangement.Retain(middleReader);
                Assert.Equal(RecordReadStatus.Unavailable, middleBind);
                Assert.Null(middleReader);

                string evidencePathB = SoleFileOfLength(arrangement.RootPath, validEvidenceB);
                FlipByte(evidencePathB, validEvidenceB.End / 2);
                IEvidenceFactReader middleEvidenceReader;
                RecordReadStatus middleEvidenceBind = offerB.Read.OpenEvidence(arrangement.Root, validEvidenceB,
                    out middleEvidenceReader, out _, out _, arrangement.Cut(), CancellationToken.None);
                arrangement.Retain(middleEvidenceReader);
                Assert.Equal(RecordReadStatus.Unavailable, middleEvidenceBind);
                Assert.Null(middleEvidenceReader);
            });
        }

        //◆ Scope:
        //◆   Covers:     Confirm OpenCommands reached a real Windows oplock, then check page admission under the
        //◆               original cut, withdrawal and a fresh cut.
        //◆   Excludes:   The timing of an in-kernel ReadAt. A clock-read ordinal alone cannot establish a native hold.
        [Fact]
        public void ReadNext_ObservesOriginalCutAndCancellationAfterHeldIoReturns()
        {
            var arrangement = new BoxArrangement("held-reader-open");
            arrangement.Run(() =>
            {
                ExecutionFactsOffer author = arrangement.ScheduledOffer();
                Assert.Equal(RecordOpenStatus.Opened, author.Control.Open(arrangement.Binding,
                    RecordOpenPurpose.Live, arrangement.ScheduledCut(TimeSpan.FromMinutes(2)),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, author.Commands.Activate(
                    arrangement.Snapshot(meaningDigest: "meaning-held-read"),
                    arrangement.ScheduledCut(TimeSpan.FromMinutes(2)), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, author.Commands.Admit(
                    arrangement.Admission("adm-held-read", 1L),
                    arrangement.ScheduledCut(TimeSpan.FromMinutes(2)), CancellationToken.None).Write.Status);
                SourceRead authored = author.Read.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.ScheduledCut(TimeSpan.FromMinutes(2)), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, authored.Status);
                RecordCloseAnswer authorClosed = author.Control.Close(
                    arrangement.ScheduledCut(TimeSpan.FromMinutes(2)), CancellationToken.None);
                Assert.True(authorClosed.CommandsClosed && authorClosed.EvidenceClosed);

                arrangement.HoldNativeOpen(SoleFileOfLength(arrangement.RootPath, authored.Commands));
                ExecutionFactsOffer reading = arrangement.ScheduledOffer();
                MonotonicCut original = arrangement.ScheduledCut(TimeSpan.FromMinutes(2));
                ICommandFactReader reader = null;
                RecordReadStatus bound = RecordReadStatus.Refused;
                Task opening = arrangement.Begin(() => bound = reading.Read.OpenCommands(arrangement.Root,
                    authored.Commands, out reader, original, CancellationToken.None));
                arrangement.WaitNativeBreak();
                Assert.True(arrangement.StillOutstanding(opening), "the held reader open already returned");

                arrangement.ReleaseNativeHold();
                arrangement.Join(opening);
                Assert.Equal(RecordReadStatus.Read, bound);
                Assert.NotNull(reader);
                arrangement.Retain(reader);

                //◆ Invariant:    The same lapsed cut reaches the page after the late native open. A fresh cut still
                //◆               reads the bound source.
                arrangement.Advance(TimeSpan.FromMinutes(3));
                CommandPage expired = reader.ReadNext(20, arrangement.MaximumRowBytes * 4, original,
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Expired, expired.Status);
                Assert.Equal(RecordFault.None, expired.Fault);
                Assert.Equal(0, expired.Facts.Length);
                Assert.Equal(0L, expired.NextSequence);
                Assert.Equal(authored.Commands.End, expired.Prefix.End);

                using (var withdrawn = new CancellationTokenSource())
                {
                    withdrawn.Cancel();
                    CommandPage cancelled = reader.ReadNext(20, arrangement.MaximumRowBytes * 4,
                        arrangement.ScheduledCut(TimeSpan.FromMinutes(2)), withdrawn.Token);
                    Assert.Equal(RecordReadStatus.Cancelled, cancelled.Status);
                    Assert.Equal(RecordFault.None, cancelled.Fault);
                    Assert.Equal(0, cancelled.Facts.Length);
                    Assert.Equal(0L, cancelled.NextSequence);
                }

                CommandPage page = reader.ReadNext(20, arrangement.MaximumRowBytes * 4,
                    arrangement.ScheduledCut(TimeSpan.FromMinutes(2)), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, page.Status);
                Assert.Equal(2, page.Facts.Length);
                Assert.Equal(CommandFactKind.Activation, page.Facts[0].Kind);
                Assert.Equal("meaning-held-read", page.Facts[0].Activation.MeaningDigest);
                Assert.Equal(CommandFactKind.Admission, page.Facts[1].Kind);
                Assert.Equal("adm-held-read", page.Facts[1].Command.Admission.Reference.AdmissionId);
                Assert.Equal(ReaderCloseStatus.Retired, reader.Close(
                    arrangement.ScheduledCut(TimeSpan.FromMinutes(2)), CancellationToken.None).Status);
            });
        }

        //◆ Scope:        Read a real finalized stable boundary and preserve a genuinely absent Evidence prefix.
        [Fact]
        public void ReadSources_ReportsBoundPrefixesAndFinalizedWithoutInventingFinality()
        {
            var arrangement = new BoxArrangement("sources-finalized");
            arrangement.Run(() =>
            {
                ExecutionFactsOffer offer = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, offer.Control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                offer.Commands.Activate(arrangement.Snapshot(), arrangement.Cut(), CancellationToken.None);

                SourceRead before = offer.Read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, before.Status);
                Assert.Equal(RecordFault.Missing, before.Fault);
                Assert.Null(before.Evidence);
                Assert.Null(before.Finalized);
                Assert.Null(before.FinalizedCommands);

                CommandAdmission admission = arrangement.Admission("adm-1", 1L);
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Commands.Admit(admission, arrangement.Cut(), CancellationToken.None).Write.Status);

                var pending = new OutcomeCommand(admission.Reference, admission.Meaning.Intent,
                    admission.Classification, CommandStage.Completed, ObjectiveResultKind.Failed,
                    UncertaintyKind.None, null, arrangement.Observed(66600000L));
                var facts = new OutcomeFacts(new CommandOutcomeSummary(0, false, 0), null, null, null,
                    admission.Reference.Sequence, 4);
                ExecutionDecision decision = offer.Outcome.Propose(facts, pending, null);
                CommandWriteAnswer completed = offer.Commands.RecordResult(admission.Reference, null,
                    arrangement.LocallyFailed("finalize probe failure"), decision.Continuation, 0, decision.Terminal,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, completed.Write.Status);
                TerminalBasis basis = completed.Terminal.Basis;

                Assert.Equal(FactWriteStatus.Committed, offer.Commands.CloseRecording(
                    new RecordingClosure("closure-1", basis, arrangement.Observed(66600001L)), arrangement.Cut(),
                    CancellationToken.None).Status);

                var finalized = new FinalizedFact("finalized-1", basis, null, EvidenceCompleteness.Degraded,
                    ObservedEffect.None, arrangement.Observed(66600002L));
                FactWriteAnswer finalizedWrite = offer.Work.Finalize(finalized, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, finalizedWrite.Status);
                RecordPrefix boundary = finalizedWrite.Prefix;

                SourceRead atFinalized = offer.Read.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, atFinalized.Status);
                Assert.Equal(RecordFault.Missing, atFinalized.Fault);
                Assert.Equal("finalized-1", atFinalized.Finalized.Identity);
                Assert.Equal(EvidenceCompleteness.Degraded, atFinalized.Finalized.Completeness);
                Assert.Equal(boundary.End, atFinalized.FinalizedCommands.End);
                Assert.Equal(atFinalized.Commands.End, atFinalized.FinalizedCommands.End);

                var handoff = new HandoffFact("handoff-1", basis, ObservedEffect.None,
                    TerminalDeliveryStanding.Delivered, null, null, RecordFault.None, null,
                    arrangement.Observed(66600003L));
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Commands.BindHandoff(handoff, arrangement.Cut(), CancellationToken.None).Status);

                SourceRead afterTail = offer.Read.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, afterTail.Status);
                Assert.True(afterTail.Commands.End > afterTail.FinalizedCommands.End,
                    "the operational tail did not grow past the stable finalized boundary");
                Assert.Equal(atFinalized.FinalizedCommands.End, afterTail.FinalizedCommands.End);
                Assert.Equal("finalized-1", afterTail.Finalized.Identity);

                RecordCloseAnswer closed = offer.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);
            });
        }

        //◆ Scope:        Bind the actual origin handoff prefix with a real deny-writer probe before and after writer
        //◆               close. Both the shared activation read and the exclusive reread name the first accepted
        //◆               terminal, apart from the handoff.
        [Fact]
        public void ReadReleasedHandoff_WitnessesExactCommandsExclusionAndBoundHandoff()
        {
            var arrangement = new BoxArrangement("released-handoff");
            arrangement.Run(() =>
            {
                ExecutionFactsOffer offer = arrangement.Offer();
                ExecutionFactsOffer prober = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, offer.Control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                offer.Commands.Activate(arrangement.Snapshot(), arrangement.Cut(), CancellationToken.None);
                ActivationRead unproposed = prober.Read.ReadActivation(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, unproposed.Status);
                Assert.Null(unproposed.AcceptedTerminal);

                CommandAdmission admission = arrangement.Admission("adm-1", 1L);
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Commands.Admit(admission, arrangement.Cut(), CancellationToken.None).Write.Status);

                var pending = new OutcomeCommand(admission.Reference, admission.Meaning.Intent,
                    admission.Classification, CommandStage.Completed, ObjectiveResultKind.Failed,
                    UncertaintyKind.None, null, arrangement.Observed(55500000L));
                var facts = new OutcomeFacts(new CommandOutcomeSummary(0, false, 0), null, null, null,
                    admission.Reference.Sequence, 4);
                ExecutionDecision decision = offer.Outcome.Propose(facts, pending, null);
                CommandWriteAnswer completed = offer.Commands.RecordResult(admission.Reference, null,
                    arrangement.LocallyFailed("handoff probe failure"), decision.Continuation, 0, decision.Terminal,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, completed.Write.Status);
                TerminalBasis basis = completed.Terminal.Basis;

                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Commit a later row that proposes its own terminal before any handoff exists.
                //◇   Because:    Only the first terminal row is the accepted one, and the open read must name it
                //◇               while the handoff is still absent.
                CommandAdmission later = arrangement.Admission("adm-2", 2L);
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Commands.Admit(later, arrangement.Cut(), CancellationToken.None).Write.Status);
                ExecutionDecision laterDecision = offer.Outcome.Propose(
                    new OutcomeFacts(new CommandOutcomeSummary(0, false, 0), null, null, null,
                        later.Reference.Sequence, 4),
                    new OutcomeCommand(later.Reference, later.Meaning.Intent, later.Classification,
                        CommandStage.Completed, ObjectiveResultKind.Failed, UncertaintyKind.None, null,
                        arrangement.Observed(55500000L)),
                    null);
                Assert.Equal("adm-2", laterDecision.Terminal.Basis.FactId);
                Assert.Equal(FactWriteStatus.Committed, offer.Commands.RecordResult(later.Reference, null,
                    arrangement.LocallyFailed("later probe failure"), laterDecision.Continuation, 0,
                    laterDecision.Terminal, arrangement.Cut(), CancellationToken.None).Write.Status);
                ActivationRead proposed = prober.Read.ReadActivation(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, proposed.Status);
                AssertAcceptedTerminal(completed.Terminal, proposed.AcceptedTerminal);

                Assert.Equal(FactWriteStatus.Committed, offer.Commands.CloseRecording(
                    new RecordingClosure("closure-1", basis, arrangement.Observed(55500001L)), arrangement.Cut(),
                    CancellationToken.None).Status);

                var handoff = new HandoffFact("handoff-1", basis, ObservedEffect.None,
                    TerminalDeliveryStanding.Delivered, null, null, RecordFault.None, null,
                    arrangement.Observed(55500002L));
                FactWriteAnswer bound = offer.Commands.BindHandoff(handoff, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, bound.Status);
                RecordPrefix boundPrefix = bound.Prefix;

                ReleaseRead busy = offer.Read.ReadReleasedHandoff(arrangement.Binding, boundPrefix, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(ReleaseReadStatus.Busy, busy.Status);
                Assert.Equal(RecordFault.Busy, busy.Fault);
                Assert.Null(busy.Handoff);
                Assert.Null(busy.AcceptedTerminal);

                RecordCloseAnswer closed = offer.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);

                ReleaseRead released = offer.Read.ReadReleasedHandoff(arrangement.Binding, boundPrefix,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(ReleaseReadStatus.WriterExcluded, released.Status);
                Assert.Equal(RecordFault.None, released.Fault);
                Assert.Equal("handoff-1", released.Handoff.Identity);
                Assert.Equal(TerminalDeliveryStanding.Delivered, released.Handoff.Delivery);
                AssertAcceptedTerminal(completed.Terminal, released.AcceptedTerminal);

                var shifted = new RecordPrefix(boundPrefix.Binding, RecordStream.Commands, boundPrefix.SourceId,
                    boundPrefix.End, boundPrefix.LastSequence - 1L, boundPrefix.ChainDigest);
                ReleaseRead refused = offer.Read.ReadReleasedHandoff(arrangement.Binding, shifted, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(ReleaseReadStatus.Refused, refused.Status);
                Assert.Equal(RecordFault.ForeignBinding, refused.Fault);
                Assert.Null(refused.Handoff);
            });
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the admission ID fixed-width while varying diagnostic payload length.
        //◇   Because:    The adjacent fit/refusal boundary must vary only the measured encoded payload.
        [Fact]
        public void ReadNext_FitsTheLargestLegalResultRowWithinItsConfiguredBound()
        {
            var arrangement = new BoxArrangement("largest-result");
            arrangement.Run(() =>
            {
                const long Bound = 16384;
                ExecutionFactsOffer offer = arrangement.Offer(Bound);
                Assert.Equal(RecordOpenStatus.Opened, offer.Control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                offer.Commands.Activate(arrangement.Snapshot(), arrangement.Cut(), CancellationToken.None);

                int counter = 0;
                long good = 0;
                long bad = -1;
                long probe = 64;
                while (bad < 0)
                {
                    counter++;
                    CommandWriteAnswer attempt = AttemptResult(offer, arrangement, counter, probe);
                    if (attempt.Write.Status == FactWriteStatus.Committed) { good = probe; probe = probe * 2; }
                    else
                    {
                        Assert.Equal(RecordFault.Capacity, attempt.Write.Fault);
                        bad = probe;
                    }
                    Assert.True(probe <= Bound * 4, "search did not find a refusal within a sane range");
                }
                while (bad - good > 1)
                {
                    long mid = good + (bad - good) / 2;
                    counter++;
                    CommandWriteAnswer attempt = AttemptResult(offer, arrangement, counter, mid);
                    if (attempt.Write.Status == FactWriteStatus.Committed) good = mid;
                    else
                    {
                        Assert.Equal(RecordFault.Capacity, attempt.Write.Fault);
                        bad = mid;
                    }
                }

                //◆ Invariant:    Bracket the largest accepted result row with the adjacent failing write under the same
                //◆               ID shape.
                counter++;
                string acceptedId = ProbeId(counter);
                CommandAdmission acceptedAdmission = arrangement.Admission(acceptedId, counter);
                CommandWriteAnswer acceptedAdmit = offer.Commands.Admit(acceptedAdmission, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, acceptedAdmit.Write.Status);
                long before = acceptedAdmit.Write.Prefix.End;
                string acceptedDiagnostic = new string('x', (int)good);
                CommandWriteAnswer accepted = offer.Commands.RecordResult(acceptedAdmission.Reference, null,
                    arrangement.LocallyFailed(acceptedDiagnostic), ContinuationKind.Continue, 0, null,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, accepted.Write.Status);
                long rowBytes = accepted.Write.Prefix.End - before;

                counter++;
                CommandAdmission refusedAdmission = arrangement.Admission(ProbeId(counter), counter);
                Assert.Equal(FactWriteStatus.Committed,
                    offer.Commands.Admit(refusedAdmission, arrangement.Cut(), CancellationToken.None).Write.Status);
                CommandWriteAnswer refused = offer.Commands.RecordResult(refusedAdmission.Reference, null,
                    arrangement.LocallyFailed(new string('x', (int)(good + 1))), ContinuationKind.Continue, 0, null,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, refused.Write.Status);
                Assert.Equal(RecordFault.Capacity, refused.Write.Fault);

                SourceRead sources = offer.Read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);

                RecordReadStatus opened = offer.Read.OpenCommands(arrangement.Root, sources.Commands,
                    out ICommandFactReader reader, arrangement.Cut(), CancellationToken.None);
                arrangement.Retain(reader);
                Assert.Equal(RecordReadStatus.Read, opened);

                CommandPage page;
                do
                {
                    page = reader.ReadNext(1, Bound, arrangement.Cut(), CancellationToken.None);
                    Assert.Equal(RecordReadStatus.Read, page.Status);
                    Assert.Equal(1, page.Facts.Length);
                } while (!(page.Facts[0].Kind == CommandFactKind.Admission
                    && page.Facts[0].Command.Admission.Reference.AdmissionId == acceptedId));

                CommandPage tooNarrow = reader.ReadNext(1, rowBytes - 1, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Refused, tooNarrow.Status);
                Assert.Equal(RecordFault.Capacity, tooNarrow.Fault);
                Assert.Empty(tooNarrow.Facts);

                CommandPage fits = reader.ReadNext(1, rowBytes, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, fits.Status);
                Assert.Single(fits.Facts);
                RecordedCommand fact = fits.Facts[0];
                Assert.Equal(acceptedId, fact.Command.Admission.Reference.AdmissionId);
                Assert.Equal(ObjectiveResultKind.Failed, fact.Command.Result.Kind);
                Assert.Single(fact.Command.Result.Observations.Diagnostics);
                Assert.Equal(acceptedDiagnostic, fact.Command.Result.Observations.Diagnostics[0].Message);

                Assert.Equal(ReaderCloseStatus.Retired, reader.Close(arrangement.Cut(), CancellationToken.None)
                    .Status);
                RecordCloseAnswer closed = offer.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);
            });
        }

        //◆ Scope:
        //◆   Covers:     Use the largest window admitted by this fixture's own frozen producer profile.
        //◆   Excludes:   A global maximum inferred from the fixture.
        [Fact]
        public void ReadNext_FitsTheLargestLegalWindowRowWithinItsConfiguredBound()
        {
            var arrangement = new BoxArrangement("largest-window");
            arrangement.Run(() =>
            {
                int legalMaximumFrames = arrangement.DefaultTerms().Capture.MaxFramesPerWindow;
                Assert.Equal(400, legalMaximumFrames);

                ExecutionFactsOffer offer = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, offer.Control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                offer.Commands.Activate(arrangement.Snapshot(), arrangement.Cut(), CancellationToken.None);

                Assert.Equal(FactWriteStatus.Committed, offer.Capture.RecordSample(
                    MinimalSample("tick-warm-window", arrangement.Observed(1L)), arrangement.Cut(),
                    CancellationToken.None).Status);
                SourceRead warmed = offer.Read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, warmed.Status);
                long before = warmed.Evidence.End;

                WindowFact window = arrangement.Window("window-legal-max", legalMaximumFrames);
                FactWriteAnswer written = offer.Capture.RecordWindow(window, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, written.Status);
                long rowBytes = written.Prefix.End - before;
                //◆ Duty:
                //◆   Actor:      This case.
                //◆   Do:         Report the measured row size through the runner's own output, because row and
                //◆               reader cost is a measured obligation of this owner and a bare Console write never
                //◆               reaches the receipt.
                _output.WriteLine("ReadNext_FitsTheLargestLegalWindowRowWithinItsConfiguredBound: "
                    + legalMaximumFrames.ToString() + "-frame window rowBytes=" + rowBytes.ToString());

                SourceRead sources = offer.Read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);

                Assert.Equal(RecordReadStatus.Read, offer.Read.OpenEvidence(arrangement.Root, sources.Evidence,
                    out IEvidenceFactReader reader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);

                EvidencePage warmPage = reader.ReadNext(1, before, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, warmPage.Status);
                Assert.Single(warmPage.Facts);

                EvidencePage tooNarrow = reader.ReadNext(1, rowBytes - 1, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Refused, tooNarrow.Status);
                Assert.Equal(RecordFault.Capacity, tooNarrow.Fault);
                Assert.Empty(tooNarrow.Facts);

                EvidencePage fits = reader.ReadNext(1, rowBytes, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, fits.Status);
                Assert.Single(fits.Facts);
                RecordedEvidence fact = fits.Facts[0];
                Assert.Equal(EvidenceFactKind.Window, fact.Kind);
                WindowFact read = fact.Window;

                Assert.Equal(window.WindowId, read.WindowId);
                Assert.Null(read.Command);
                Assert.Equal(window.TriggerClass, read.TriggerClass);
                Assert.Equal(window.Obligation.Source, read.Obligation.Source);
                Assert.Equal(window.Obligation.Requirement, read.Obligation.Requirement);
                Assert.Equal(window.Obligation.TriggerClass, read.Obligation.TriggerClass);
                Assert.Equal(window.ProfileDigest, read.ProfileDigest);
                Assert.Equal(window.Clamped, read.Clamped);
                AssertObservationTime(window.From, read.From);
                AssertObservationTime(window.To, read.To);
                AssertObservationTime(window.Mark, read.Mark);
                Assert.Equal(window.LifecycleFactIdentity, read.LifecycleFactIdentity);
                Assert.Empty(read.Missing);

                Assert.Equal(legalMaximumFrames, read.Frames.Length);
                for (int i = 0; i < legalMaximumFrames; i++)
                {
                    FrameReference expected = window.Frames[i];
                    FrameReference actual = read.Frames[i];
                    Assert.Equal(expected.Identity, actual.Identity);
                    Assert.Equal(expected.RelativePath, actual.RelativePath);
                    Assert.Equal(expected.Content.Sha256, actual.Content.Sha256);
                    Assert.Equal(expected.Content.Length, actual.Content.Length);
                    Assert.Equal(expected.Session.SessionId, actual.Session.SessionId);
                    Assert.Equal(expected.Session.Occurrence, actual.Session.Occurrence);
                    AssertObservationTime(expected.Source, actual.Source);
                    AssertObservationTime(expected.Represented, actual.Represented);
                    Assert.Equal(expected.Representation, actual.Representation);
                    Assert.Equal(expected.Sequence, actual.Sequence);
                }
                FrameReference lastActual = read.Frames[legalMaximumFrames - 1];
                Assert.Equal("frame-" + (legalMaximumFrames - 1).ToString("D4"), lastActual.Identity);
                Assert.Equal((long)(legalMaximumFrames - 1), lastActual.Sequence);

                Assert.Equal(ReaderCloseStatus.Retired, reader.Close(arrangement.Cut(), CancellationToken.None)
                    .Status);
                RecordCloseAnswer closed = offer.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);
            });
        }

        //◆ Scope:        Write and close one real activated execution at the arrangement's own root so its persisted
        //◆               header and activation are available to read.
        private static ActivationSnapshot WriteActivated(BoxArrangement arrangement, ExecutionBinding binding,
            string meaningDigest)
        {
            ExecutionFactsOffer owner = arrangement.Offer();
            Assert.Equal(RecordOpenStatus.Opened, owner.Control.Open(binding, RecordOpenPurpose.Live,
                arrangement.Cut(), CancellationToken.None).Status);
            ActivationSnapshot written = arrangement.Snapshot(binding: binding,
                invocationId: "invocation-" + meaningDigest, meaningDigest: meaningDigest);
            Assert.Equal(FactWriteStatus.Committed,
                owner.Commands.Activate(written, arrangement.Cut(), CancellationToken.None).Status);
            RecordCloseAnswer closed = owner.Control.Close(arrangement.Cut(), CancellationToken.None);
            Assert.True(closed.CommandsClosed && closed.EvidenceClosed);
            return written;
        }

        private static string ProbeId(int counter) { return "probe-" + counter.ToString("D4"); }

        private static string DenseTickId(int index) { return "tick-dense-" + index.ToString("D4"); }
        private static string RepeatedTickId(int index) { return "tick-repeat-" + index.ToString("D2"); }
        private static string TailTickId(int index) { return "tick-tail-" + index.ToString("D2"); }

        private static CommandWriteAnswer AttemptResult(ExecutionFactsOffer offer, BoxArrangement arrangement,
            int counter, long diagnosticLength)
        {
            CommandAdmission admission = arrangement.Admission(ProbeId(counter), counter);
            Assert.Equal(FactWriteStatus.Committed,
                offer.Commands.Admit(admission, arrangement.Cut(), CancellationToken.None).Write.Status);
            return offer.Commands.RecordResult(admission.Reference, null,
                arrangement.LocallyFailed(new string('x', (int)diagnosticLength)), ContinuationKind.Continue, 0,
                null, arrangement.Cut(), CancellationToken.None);
        }

        private static ResourceSample MinimalSample(string tickId, ObservationTime observed)
        {
            return new ResourceSample(tickId,
                new Measured<double>(Disposition.Observed, 10.5),
                new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromSeconds(1)),
                new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromSeconds(2)),
                new Measured<long>(Disposition.Observed, 1000L),
                new Measured<long>(Disposition.Observed, 2000L),
                new Measured<long>(Disposition.Observed, 3000L),
                ImmutableArray<ProcessResources>.Empty,
                observed);
        }

        //◆ Invariant:    Compare all nine persisted observation fields against the authored value.
        private static void AssertObservationTime(ObservationTime expected, ObservationTime actual)
        {
            Assert.Equal(expected.ClockDomain, actual.ClockDomain);
            Assert.Equal(expected.SourceKnown, actual.SourceKnown);
            Assert.Equal(expected.SourceTick, actual.SourceTick);
            Assert.Equal(expected.ReceiptTick, actual.ReceiptTick);
            Assert.Equal(expected.UtcDisposition, actual.UtcDisposition);
            Assert.Equal(expected.UtcBefore, actual.UtcBefore);
            Assert.Equal(expected.UtcAfter, actual.UtcAfter);
            Assert.Equal(expected.Shape, actual.Shape);
            Assert.Equal(expected.Precision, actual.Precision);
        }

        private static void AssertAcceptedTerminal(TerminalSnapshot expected, TerminalSnapshot actual)
        {
            Assert.NotNull(actual);
            Assert.Equal(expected.Identity, actual.Identity);
            Assert.Equal(expected.Outcome, actual.Outcome);
            Assert.Equal(expected.AdmittedThroughSequence, actual.AdmittedThroughSequence);
            Assert.Equal(expected.Basis.Kind, actual.Basis.Kind);
            Assert.Equal(expected.Basis.FactId, actual.Basis.FactId);
            AssertObservationTime(expected.Observed, actual.Observed);
        }

        private static void AssertFrozenSnapshot(ActivationSnapshot expected, ActivationSnapshot actual)
        {
            Assert.Equal(expected.Binding.ExecutionId, actual.Binding.ExecutionId);
            Assert.Equal(expected.Binding.ActivationId, actual.Binding.ActivationId);
            Assert.Equal(expected.Binding.Root.Identity, actual.Binding.Root.Identity);
            Assert.Equal(expected.InvocationId, actual.InvocationId);
            Assert.Equal(expected.ExternalReferences.Run, actual.ExternalReferences.Run);
            Assert.Equal(expected.ExternalReferences.Test, actual.ExternalReferences.Test);
            Assert.Equal(expected.ExternalReferences.Attempt, actual.ExternalReferences.Attempt);
            Assert.Equal(expected.Settings.ExecutionDuration, actual.Settings.ExecutionDuration);
            Assert.Equal(expected.Settings.DurationOverridden, actual.Settings.DurationOverridden);
            Assert.Equal(expected.Settings.SoftFailureMaximum, actual.Settings.SoftFailureMaximum);
            Assert.Equal(expected.Settings.SoftFailureOverridden, actual.Settings.SoftFailureOverridden);
            Assert.Equal(expected.Policy.Kind, actual.Policy.Kind);
            Assert.Equal(expected.Policy.Digest, actual.Policy.Digest);
            Assert.Equal(expected.Policy.InvalidReason, actual.Policy.InvalidReason);
            Assert.Equal(expected.Deadline.ArmedMonotonicTick, actual.Deadline.ArmedMonotonicTick);
            Assert.Equal(expected.Deadline.ClockDomain, actual.Deadline.ClockDomain);
            Assert.Equal(expected.Deadline.Duration, actual.Deadline.Duration);
            Assert.Equal(expected.Host.Pid, actual.Host.Pid);
            Assert.Equal(expected.Host.StartTime, actual.Host.StartTime);
            Assert.Equal(expected.Host.Role, actual.Host.Role);
            Assert.Equal(expected.Runner.Pid, actual.Runner.Pid);
            Assert.Equal(expected.Runner.StartTime, actual.Runner.StartTime);
            Assert.Equal(expected.Runner.Role, actual.Runner.Role);
            Assert.Equal(expected.Activated.SourceTick, actual.Activated.SourceTick);
            Assert.Equal(expected.Revision, actual.Revision);
            Assert.Equal(expected.MeaningDigest, actual.MeaningDigest);
        }

        //◆ Invariant:    Resolve extent inside this execution's directory so another source of equal length cannot
        //◆               satisfy the setup.
        private static string SoleFileOfLength(string rootPath, RecordPrefix prefix)
        {
            var matched = new List<string>();
            string executionRoot = Path.Combine(rootPath, prefix.Binding.ExecutionId);
            foreach (string path in Directory.GetFiles(executionRoot, "*", SearchOption.AllDirectories))
                if (new FileInfo(path).Length == prefix.End) matched.Add(path);
            Assert.Single(matched);
            return matched[0];
        }

        //◆ Invariant:    Flip one byte without changing file length.
        private static void FlipByte(string path, long offset)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                stream.Seek(offset, SeekOrigin.Begin);
                int original = stream.ReadByte();
                Assert.True(original >= 0, "the offset is past the end of the file: " + offset.ToString());
                stream.Seek(offset, SeekOrigin.Begin);
                stream.WriteByte((byte)(original ^ 0xFF));
            }
        }
    }
}
