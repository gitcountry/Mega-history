//◆ Verifies bounded authenticated fact pages, ordered continuation and exact release observations.
//◆ Best-known arts: streaming boundary testing; independent corruption controls.
//◇ Minimal sufficiency: Chosen pages need no per-key genesis scans or cumulative payload cache.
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

namespace Mega.Tests.TestExecution.Keeps_ExecutionFacts
{
    public sealed class RecordReadsTest
    {
        //◆ Test independent literal values and inaccessible/missing/damaged sources as different partitions, through
        //◆  both DiscoverActivation (folder identity alone) and ReadActivation (full binding).
        [Fact]
        public void ReadActivation_PreservesTheFrozenSnapshotAndAbsentUnavailableCorruptDistinctions()
        {
            using (var arrangement = new BoxArrangement("activation-read"))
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
                //◆ Every frozen identity/configuration/time group gets its own distinguishing literal; the
                //◆  read-back assertions below compare against this arranged input only, never a second
                //◆  SUT-returned value.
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
                //◆ A real exclusive handle makes intact bytes unavailable; releasing it restores the same snapshot.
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

                //◆ Complete committed damage preserves length but no longer authenticates.
                FlipByte(commandsPath, read.Commands.End / 2);
                ActivationRead corrupted = prober.Read.ReadActivation(arrangement.Root, real, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Unavailable, corrupted.Status);
                Assert.Equal(RecordFault.Corrupt, corrupted.Fault);
                Assert.Null(corrupted.Activation);
            }
        }

        //◆ Use a dense long prefix and maximum legal row; memory scales with page/metadata, not all payload bytes.
        [Fact]
        public void ReadNext_BoundsFactsAndBytesWithoutWholeHistoryMaterialization()
        {
            using (var arrangement = new BoxArrangement("bounds-dense"))
            {
                //◆ The actual public claim: Dense real Evidence facts, each a fixed small literal -- never a native
                //◆  JPEG or job-volume claim.
                const int Dense = 4096;
                const int PageFacts = 64;
                ExecutionFactsOffer offer = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, offer.Control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                offer.Commands.Activate(arrangement.Snapshot(), arrangement.Cut(), CancellationToken.None);

                //◆ One throwaway sample establishes the Evidence stream head, so the measured row size below
                //◆  excludes that one-time head frame.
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

                IEvidenceFactReader reader;
                Assert.Equal(RecordReadStatus.Read, offer.Read.OpenEvidence(arrangement.Root, sources.Evidence,
                    out reader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);

                //◆ Skip the warm sample in isolation, so the exact-fit/one-byte-under checks below measure the
                //◆  first dense row alone.
                EvidencePage warmPage = reader.ReadNext(1, before, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, warmPage.Status);
                Assert.Single(warmPage.Facts);

                //◆ Never always Capacity green: one byte under the measured row still refuses it and consumes
                //◆  nothing -- the identical request at the exact size immediately afterward still succeeds from
                //◆  the same position.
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

                //◆ One real ASYMMETRIC page: a loose facts bound (PageFacts=64) paired with a tight byte bound
                //◆  that only admits AsymmetricRows=7 rows. PageFacts alone would allow far more than 7 here, so
                //◆  the observed exact 7-row cap can only come from the bytes bound -- independently proving it,
                //◆  rather than the facts/bytes pair below that is mathematically coincident at uniform row size
                //◆  and so cannot tell which bound is actually doing the work.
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

                //◆ Healthy continuation from the advanced position: bound every remaining page by BOTH facts
                //◆  (PageFacts) and bytes (exactly that many rows), the "no whole history materialization" claim
                //◆  that no call below ever requests more than PageFacts rows or more than their own exact byte
                //◆  cost, however many Dense rows remain.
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
                //◆ Exactly tick-dense-0001 .. tick-dense-4095: tick-dense-0000 was already consumed above by the
                //◆  exact-fit check, and the warm sample carries no "tick-dense-" id at all.
                Assert.Equal(Dense - 1, seen.Count);
                for (int i = 1; i < Dense; i++) Assert.Contains(i, seen);
                Assert.True(pages > 3, "expected many bounded pages, saw " + pages.ToString());

                Assert.Equal(ReaderCloseStatus.Retired, reader.Close(arrangement.Cut(), CancellationToken.None)
                    .Status);
                RecordCloseAnswer closed = offer.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);
            }
        }

        //◆ No repeated event is silently deduplicated; continuation never skips or duplicates the boundary row.
        [Fact]
        public void ReadNext_PreservesOrderAndAllRepeatedFactsAcrossContinuations()
        {
            using (var arrangement = new BoxArrangement("preserve-order"))
            {
                const int Repeated = 37;
                const int Tail = 5;
                const int PageFacts = 3;
                ExecutionFactsOffer offer = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, offer.Control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                offer.Commands.Activate(arrangement.Snapshot(), arrangement.Cut(), CancellationToken.None);

                //◆ Every one of these carries identical measured content; only its own TickId distinguishes it, so
                //◆  a content-keyed dedupe (rather than an identity-keyed one) would collapse them and this case
                //◆  would fail below.
                ObservationTime sharedObserved = arrangement.Observed(777000L);
                for (int i = 0; i < Repeated; i++)
                    Assert.Equal(FactWriteStatus.Committed, offer.Capture.RecordSample(
                        MinimalSample(RepeatedTickId(i), sharedObserved), arrangement.Cut(), CancellationToken.None)
                        .Status);

                //◆ The frozen original prefix: captured once, before any later tail exists.
                SourceRead original = offer.Read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, original.Status);
                RecordPrefix frozen = original.Evidence;

                IEvidenceFactReader reader;
                Assert.Equal(RecordReadStatus.Read, offer.Read.OpenEvidence(arrangement.Root, frozen, out reader, out _, out _,
                    arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);

                //◆ A new tail arrives only after the prefix above was captured and this reader was already bound
                //◆  to it.
                for (int i = 0; i < Tail; i++)
                    Assert.Equal(FactWriteStatus.Committed, offer.Capture.RecordSample(
                        MinimalSample(TailTickId(i), sharedObserved), arrangement.Cut(), CancellationToken.None)
                        .Status);
                SourceRead grown = offer.Read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, grown.Status);
                Assert.True(grown.Evidence.End > frozen.End, "the new tail did not actually grow the live source");

                //◆ Read the frozen reader to its own End through small continuation pages (PageFacts, never the
                //◆  whole Repeated count at once), tracking order and membership so no boundary row is skipped or
                //◆  duplicated.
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

                //◆ Exactly the Repeated ids, each once, in the exact order they were admitted -- none of the later
                //◆  tail ids crossed the frozen boundary, and none of the Repeated ids was skipped or repeated.
                Assert.Equal(Repeated, order.Count);
                Assert.Equal(Repeated, new HashSet<string>(order).Count);
                for (int i = 0; i < Repeated; i++) Assert.Equal(RepeatedTickId(i), order[i]);
                for (int i = 0; i < Tail; i++) Assert.DoesNotContain(TailTickId(i), order);

                //◆ The later tail's own facts are themselves real and distinct, not merely assumed: a second,
                //◆  independent reader over the GROWN source sees all Repeated + Tail ids, each exactly once.
                IEvidenceFactReader grownReader;
                Assert.Equal(RecordReadStatus.Read, offer.Read.OpenEvidence(arrangement.Root, grown.Evidence,
                    out grownReader, out _, out _, arrangement.Cut(), CancellationToken.None));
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
            }
        }

        //◆ Reject foreign/changed prefixes, complete corruption and early/middle byte damage, not only the tail,
        //◆  for Commands AND Evidence readers alike -- a guard proven only on one stream is not this promise.
        [Fact]
        public void OpenCommandsAndEvidence_BindTheExactAuthenticatedFixedPrefix()
        {
            using (var arrangement = new BoxArrangement("bind-prefix"))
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
                ICommandFactReader foreignReader;
                RecordReadStatus foreignBind = offerA.Read.OpenCommands(arrangement.Root, foreignSource,
                    out foreignReader, arrangement.Cut(), CancellationToken.None);
                arrangement.Retain(foreignReader);
                Assert.Equal(RecordReadStatus.Changed, foreignBind);
                Assert.Null(foreignReader);

                var extendedSource = new RecordPrefix(validA.Binding, RecordStream.Commands, validA.SourceId,
                    validA.End + 64, validA.LastSequence, validA.ChainDigest);
                ICommandFactReader extendedReader;
                RecordReadStatus extendedBind = offerA.Read.OpenCommands(arrangement.Root, extendedSource,
                    out extendedReader, arrangement.Cut(), CancellationToken.None);
                arrangement.Retain(extendedReader);
                Assert.Equal(RecordReadStatus.Changed, extendedBind);
                Assert.Null(extendedReader);

                //◆ The real bound prefix still opens and reads cleanly before any byte is damaged.
                ICommandFactReader healthy;
                RecordReadStatus healthyBind = offerA.Read.OpenCommands(arrangement.Root, validA, out healthy,
                    arrangement.Cut(), CancellationToken.None);
                arrangement.Retain(healthy);
                Assert.Equal(RecordReadStatus.Read, healthyBind);
                Assert.Equal(ReaderCloseStatus.Retired, healthy.Close(arrangement.Cut(), CancellationToken.None)
                    .Status);

                //◆ The same three guards on the Evidence reader, over its own authenticated prefix: a foreign
                //◆  SourceId and an extended End are Changed there too, not only on Commands.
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

                IEvidenceFactReader healthyEvidence;
                RecordReadStatus healthyEvidenceBind = offerA.Read.OpenEvidence(arrangement.Root, validEvidenceA,
                    out healthyEvidence, out _, out _, arrangement.Cut(), CancellationToken.None);
                arrangement.Retain(healthyEvidence);
                Assert.Equal(RecordReadStatus.Read, healthyEvidenceBind);
                Assert.Equal(ReaderCloseStatus.Retired,
                    healthyEvidence.Close(arrangement.Cut(), CancellationToken.None).Status);

                RecordCloseAnswer closedA = offerA.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(closedA.CommandsClosed && closedA.EvidenceClosed);

                //◆ An early byte, inside each stream's own first frames, is damage too -- not only a tail byte --
                //◆  on both the Commands and the Evidence file.
                string commandsPathA = SoleFileOfLength(arrangement.RootPath, validA);
                FlipByte(commandsPathA, 2L);
                ICommandFactReader earlyReader;
                RecordReadStatus earlyBind = offerA.Read.OpenCommands(arrangement.Root, validA, out earlyReader,
                    arrangement.Cut(), CancellationToken.None);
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

                //◆ A distinct execution establishes independently sized files so a middle-byte control does not
                //◆  depend on restoring the first execution's own damaged bytes.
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
                ICommandFactReader middleReader;
                RecordReadStatus middleBind = offerB.Read.OpenCommands(arrangement.Root, validB, out middleReader,
                    arrangement.Cut(), CancellationToken.None);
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
            }
        }

        //◆ Use a semantic real I/O rendezvous for Box proof; a clock-read ordinal cannot establish it.
        //◆ The rendezvous is a real Windows oplock break: this reader's own native open is stopped inside the kernel
        //◆  and returns only once the hold is released. The caller's budget is then spent on an injected reading, so
        //◆  the first page observes the original cut, a withdrawn caller its own, and a fresh cut the actual facts.
        //◇ This holds OpenCommands, not ReadAt: it proves later page admission, not an in-kernel read's timing.
        //◇ Uncancellable storage I/O may overrun its cut under A32.
        [Fact]
        public void ReadNext_ObservesOriginalCutAndCancellationAfterHeldIoReturns()
        {
            using (var arrangement = new BoxArrangement("held-reader-open"))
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

                //◆ The reader's exact source, located by the Box's own published prefix and held before this course
                //◆  opens it: a real oplock is granted only while no other handle holds that file.
                arrangement.HoldNativeOpen(SoleFileOfLength(arrangement.RootPath, authored.Commands));
                ExecutionFactsOffer reading = arrangement.ScheduledOffer();
                MonotonicCut original = arrangement.ScheduledCut(TimeSpan.FromMinutes(2));
                ICommandFactReader reader = null;
                RecordReadStatus bound = RecordReadStatus.Refused;
                Task opening = arrangement.Begin(() => bound = reading.Read.OpenCommands(arrangement.Root,
                    authored.Commands, out reader, original, CancellationToken.None));
                arrangement.WaitNativeBreak();
                Assert.True(arrangement.StillOutstanding(opening), "the held reader open already returned");

                //◆ Released, that open returns late and still binds the exact prefix it was given.
                arrangement.ReleaseNativeHold();
                arrangement.Join(opening);
                Assert.Equal(RecordReadStatus.Read, bound);
                Assert.NotNull(reader);
                arrangement.Retain(reader);

                //◆ The caller's own budget is spent after that late return, so the page's first native read observes
                //◆  the original cut instead of reading on a budget that is gone. Nothing is delivered and the
                //◆  reader's own position has not moved.
                arrangement.Advance(TimeSpan.FromMinutes(3));
                CommandPage expired = reader.ReadNext(20, arrangement.MaximumRowBytes * 4, original,
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Expired, expired.Status);
                Assert.Equal(RecordFault.None, expired.Fault);
                Assert.Equal(0, expired.Facts.Length);
                Assert.Equal(0L, expired.NextSequence);
                Assert.Equal(authored.Commands.End, expired.Prefix.End);

                //◆ A withdrawn caller, under its own fresh cut so the stimulus belongs to this call alone.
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

                //◆ Neither answer damaged the reader the hold delayed: under its own fresh cut the same reader
                //◆  delivers exactly the facts the author accepted, from the start of that prefix.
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
            }
        }

        //◆ Compare exact prefixes/Finalized through a real Finalize call. Unused Evidence stays the lazy Missing
        //◆  absence, never an invented empty source, and no Finalized fact exists before Finalize actually runs.
        //◆  An operational tail appended after Finalize grows Commands further without moving the stable boundary.
        [Fact]
        public void ReadSources_ReportsBoundPrefixesAndFinalizedWithoutInventingFinality()
        {
            using (var arrangement = new BoxArrangement("sources-finalized"))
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

                //◆ The real pure Outcome rule, not a hand-authored terminal, decides this failure is terminal.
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
            }
        }

        //◆ A real deny-writer probe binds the actual origin handoff prefix, through the public Box factory only.
        //◆  Busy while this course's own Commands handle is still live, WriterExcluded with the bound handoff once
        //◆  it actually closes, and Refused for a prefix this stream never authenticated.
        [Fact]
        public void ReadReleasedHandoff_WitnessesExactCommandsExclusionAndBoundHandoff()
        {
            using (var arrangement = new BoxArrangement("released-handoff"))
            {
                ExecutionFactsOffer offer = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, offer.Control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                offer.Commands.Activate(arrangement.Snapshot(), arrangement.Cut(), CancellationToken.None);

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

                Assert.Equal(FactWriteStatus.Committed, offer.Commands.CloseRecording(
                    new RecordingClosure("closure-1", basis, arrangement.Observed(55500001L)), arrangement.Cut(),
                    CancellationToken.None).Status);

                var handoff = new HandoffFact("handoff-1", basis, ObservedEffect.None,
                    TerminalDeliveryStanding.Delivered, null, null, RecordFault.None, null,
                    arrangement.Observed(55500002L));
                FactWriteAnswer bound = offer.Commands.BindHandoff(handoff, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, bound.Status);
                RecordPrefix boundPrefix = bound.Prefix;

                //◆ The writer still holds Commands, so a real deny-writer open cannot witness a release yet.
                ReleaseRead busy = offer.Read.ReadReleasedHandoff(arrangement.Binding, boundPrefix, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(ReleaseReadStatus.Busy, busy.Status);
                Assert.Equal(RecordFault.Busy, busy.Fault);
                Assert.Null(busy.Handoff);

                RecordCloseAnswer closed = offer.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);

                ReleaseRead released = offer.Read.ReadReleasedHandoff(arrangement.Binding, boundPrefix,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(ReleaseReadStatus.WriterExcluded, released.Status);
                Assert.Equal(RecordFault.None, released.Fault);
                Assert.Equal("handoff-1", released.Handoff.Identity);
                Assert.Equal(TerminalDeliveryStanding.Delivered, released.Handoff.Delivery);

                //◆ A changed/foreign prefix is refused rather than answered from a different extent.
                var shifted = new RecordPrefix(boundPrefix.Binding, RecordStream.Commands, boundPrefix.SourceId,
                    boundPrefix.End, boundPrefix.LastSequence - 1L, boundPrefix.ChainDigest);
                ReleaseRead refused = offer.Read.ReadReleasedHandoff(arrangement.Binding, shifted, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(ReleaseReadStatus.Refused, refused.Status);
                Assert.Equal(RecordFault.ForeignBinding, refused.Fault);
                Assert.Null(refused.Handoff);
            }
        }

        //◆ A close request cannot report Retired until its own native reader has ended.
        //◇ Owed: the existing oplock holds opens, not ReadAt on an already-open handle. Unit coverage proves
        //◇ Protocol handling of Owed, not the native acting-to-Owed branch; that physical race remains unproved.
        [Fact]
        public void ReaderClose_RemainsOwedUntilItsOwnNativeCustodyEnds()
        { throw new System.NotImplementedException(); }

        //◆ Locate this course's own exact configured capacity by probing real writes under a FIXED-WIDTH admission
        //◆  id (never varying the id's own serialized length across probes, which would confound a one-dimensional
        //◆  diagnostic-length boundary), then prove ReadNext both refuses one byte short of that one row and
        //◆  delivers it whole, with its exact diagnostic content, at the exact bound.
        [Fact]
        public void ReadNext_FitsTheLargestLegalResultRowWithinItsConfiguredBound()
        {
            using (var arrangement = new BoxArrangement("largest-result"))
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

                //◆ The exact adjacent accept/refuse bracket, under the identical fixed-width id shape used by
                //◆  every probe above: one committed row at `good`, immediately followed by one refused attempt
                //◆  at `good + 1`. Never weakened to a fit-only or refusal-only claim.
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

                ICommandFactReader reader;
                RecordReadStatus opened = offer.Read.OpenCommands(arrangement.Root, sources.Commands, out reader,
                    arrangement.Cut(), CancellationToken.None);
                arrangement.Retain(reader);
                Assert.Equal(RecordReadStatus.Read, opened);

                //◆ Skip every fact ahead of the one accepted maximal row, one at a time, so the budget below is
                //◆  isolated to that row alone.
                CommandPage page;
                do
                {
                    page = reader.ReadNext(1, Bound, arrangement.Cut(), CancellationToken.None);
                    Assert.Equal(RecordReadStatus.Read, page.Status);
                    Assert.Equal(1, page.Facts.Length);
                } while (!(page.Facts[0].Kind == CommandFactKind.Admission
                    && page.Facts[0].Command.Admission.Reference.AdmissionId == acceptedId));

                //◆ Never always Capacity green: one byte under the measured row still refuses it.
                CommandPage tooNarrow = reader.ReadNext(1, rowBytes - 1, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Refused, tooNarrow.Status);
                Assert.Equal(RecordFault.Capacity, tooNarrow.Fault);
                Assert.Empty(tooNarrow.Facts);

                //◆ The exact measured bound fits the largest legal row whole, with its exact diagnostic content
                //◆  (an independent oracle this case itself wrote), not merely a matching kind and id.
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
            }
        }

        //◆ "Largest legal window" here means the largest window this fixture's own frozen producer profile
        //◆  declares (PolicyTerms.Capture.MaxFramesPerWindow), never a claim that Record enforces Capture's
        //◆  policy itself (RecordWindow/BuildWindow bound only framed-row bytes, no frame-count ceiling of
        //◆  their own -- confirmed by reading both) and never a claim about actual physically captured footage.
        [Fact]
        public void ReadNext_FitsTheLargestLegalWindowRowWithinItsConfiguredBound()
        {
            using (var arrangement = new BoxArrangement("largest-window"))
            {
                //◆ The frozen fixture's own declared policy literal, asserted as a PREREQUISITE before anything
                //◆  is written -- never derived from how RecordWindow happens to behave.
                int legalMaximumFrames = arrangement.DefaultTerms().Capture.MaxFramesPerWindow;
                Assert.Equal(400, legalMaximumFrames);

                ExecutionFactsOffer offer = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, offer.Control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                offer.Commands.Activate(arrangement.Snapshot(), arrangement.Cut(), CancellationToken.None);

                //◆ One throwaway sample establishes the Evidence stream head, so the measured window row below
                //◆  excludes that one-time head frame.
                Assert.Equal(FactWriteStatus.Committed, offer.Capture.RecordSample(
                    MinimalSample("tick-warm-window", arrangement.Observed(1L)), arrangement.Cut(),
                    CancellationToken.None).Status);
                SourceRead warmed = offer.Read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, warmed.Status);
                long before = warmed.Evidence.End;

                //◆ The real write, through the public Box, of exactly legalMaximumFrames independently authored
                //◆  frames (no fabricated 401st frame bracketing a Capture policy this Box does not enforce):
                //◆  if the existing configured row bound cannot actually hold this legitimate shape, this
                //◆  Committed assertion is where that profile mismatch would surface, not a raised budget.
                WindowFact window = arrangement.Window("window-legal-max", legalMaximumFrames);
                FactWriteAnswer written = offer.Capture.RecordWindow(window, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, written.Status);
                long rowBytes = written.Prefix.End - before;
                //◆ Diagnostic only, not an assertion: this run's own measured 400-frame row size, so a human
                //◆  reading actual output sees the real encoded scope without a metrics store or new file.
                Console.WriteLine("ReadNext_FitsTheLargestLegalWindowRowWithinItsConfiguredBound: "
                    + legalMaximumFrames.ToString() + "-frame window rowBytes=" + rowBytes.ToString());

                SourceRead sources = offer.Read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);

                IEvidenceFactReader reader;
                Assert.Equal(RecordReadStatus.Read, offer.Read.OpenEvidence(arrangement.Root, sources.Evidence,
                    out reader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);

                //◆ Skip the warm sample in isolation, so the exact-fit/one-byte-under checks below measure the
                //◆  window row alone.
                EvidencePage warmPage = reader.ReadNext(1, before, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, warmPage.Status);
                Assert.Single(warmPage.Facts);

                //◆ Never always Capacity green: one byte under the measured row still refuses it and consumes
                //◆  nothing -- the identical request at the exact size immediately afterward still succeeds from
                //◆  the same position.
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

                //◆ Original window/linkage fields, each against this case's own authored literal.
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

                //◆ Independent count (this case's own literal, never derived from the SUT) plus every frame's own
                //◆  field set -- identity, path, content digest, session, both times and sequence -- including
                //◆  the last frame, where an array-copy or off-by-one defect would most plausibly surface.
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
                //◆ The last frame explicitly, by its own distinguishing literal, not only as an index inside the
                //◆  loop above.
                FrameReference lastActual = read.Frames[legalMaximumFrames - 1];
                Assert.Equal("frame-" + (legalMaximumFrames - 1).ToString("D4"), lastActual.Identity);
                Assert.Equal((long)(legalMaximumFrames - 1), lastActual.Sequence);

                Assert.Equal(ReaderCloseStatus.Retired, reader.Close(arrangement.Cut(), CancellationToken.None)
                    .Status);
                RecordCloseAnswer closed = offer.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);
            }
        }

        //◆ Fixed-width admission id for every probe in the capacity search, so only the diagnostic message length
        //◆  this case passes in ever varies the serialized row's own size.
        private static string ProbeId(int counter) { return "probe-" + counter.ToString("D4"); }

        //◆ Fixed-width tick ids for the dense-paging and repeated-order cases, so no identity's own length ever
        //◆  varies a row's serialized size.
        private static string DenseTickId(int index) { return "tick-dense-" + index.ToString("D4"); }
        private static string RepeatedTickId(int index) { return "tick-repeat-" + index.ToString("D2"); }
        private static string TailTickId(int index) { return "tick-tail-" + index.ToString("D2"); }

        //◆ One Admit + one RecordResult of a given diagnostic length, under that fixed-width id.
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

        //◆ One minimal real resource-series fact, enough to establish Evidence through the public Capture port;
        //◆  the measured quantities themselves are not this file's own claim.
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

        //◆ Every one of ObservationTime's own nine persisted fields, against this case's own authored value. The
        //◆  shared codec (PutTime/TakeTime) writes all nine identically for every fact kind, but no existing case
        //◆  in the suite had asserted more than SourceTick (plus UtcDisposition once, elsewhere, for a different
        //◆  field) through it -- this is the full oracle, never a second SUT-returned value.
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

        //◆ Compare every frozen identity/configuration/time field against the arranged input, never a second
        //◆  SUT-returned value.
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

        //◆ Locate an exact extent only inside its own execution; equal lengths in another execution are unrelated.
        private static string SoleFileOfLength(string rootPath, RecordPrefix prefix)
        {
            var matched = new List<string>();
            string executionRoot = Path.Combine(rootPath, prefix.Binding.ExecutionId);
            foreach (string path in Directory.GetFiles(executionRoot, "*", SearchOption.AllDirectories))
                if (new FileInfo(path).Length == prefix.End) matched.Add(path);
            Assert.Single(matched);
            return matched[0];
        }

        //◆ Overwrite one real byte at an exact offset with its bitwise complement, so the file's length never
        //◆  changes and the damage is complete committed corruption rather than a torn tail.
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
