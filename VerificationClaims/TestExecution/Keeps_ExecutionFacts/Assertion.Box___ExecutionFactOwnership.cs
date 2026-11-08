//◆ Proves one real cross-process Commands exclusion; declares the remaining exclusion, Evidence and cleanup cases.
//◆ Best-known arts: real-effect testing; explicit resource ownership; owned-Job process containment.
//◇ Minimal sufficiency: Two append streams need no grants, epoch store or producer registry.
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
using Mega.Tests.TestFacilities.Controls_TestProcesses;
using Xunit;

namespace Mega.Tests.TestExecution.Keeps_ExecutionFacts
{
    public sealed class ExecutionFactOwnershipTest
    {
        //◆ One real cross-process Commands exclusion: the Box creates and opens its own source, an independently
        //◆  owned child holds exactly that file, a competing public writer is refused, a different execution keeps
        //◆  progressing, and after the child's observed exit the same execution opens, appends and reads again.
        //◇ Open before the hold, Busy during it and open after the observed release attribute the refusal to that
        //◇ handle. A second handle in this process would exercise share semantics only; this named claim needs
        //◇ another process, whose custody and end are the Job's own facts.
        [Fact]
        public void Open_IsBusyForARealCompetingWriterUntilItsOwnedHandleCloses()
        {
            //◆ Not a using block: a cleanup failure must not replace the body's failure, so the body's error and any
            //◆  cleanup error are combined and the retained input path is named. Cleanup still runs on every path,
            //◆  and the arrangement keeps its own ordering: holder release and join, then readers, then courses.
            var arrangement = new BoxArrangement("exclusion");
            try
            {
                ExecutionBinding held = arrangement.Bind("held");

                //◆ The real public Box creates and opens this execution's Commands source and answers with its own
                //◆  authenticated prefix; this case names no file and reads no internal name or codec.
                ExecutionFactsOffer owner = arrangement.Offer();
                RecordOpenAnswer opened = owner.Control.Open(held, RecordOpenPurpose.Live, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, opened.Status);
                Assert.Equal(FactWriteStatus.Committed, owner.Commands.Activate(arrangement.Snapshot(binding: held),
                    arrangement.Cut(), CancellationToken.None).Status);
                SourceRead published = owner.Read.ReadSources(arrangement.Root, held, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, published.Status);
                RecordCloseAnswer releasedByOwner = owner.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(releasedByOwner.CommandsClosed && releasedByOwner.EvidenceClosed);

                //◆ The exact source is derived from the Box's own published prefix end and this case's owned root,
                //◆  never from a file name; the child's own resolved path then confirms it reached that same file.
                string commandsPath = SoleFileOfLength(arrangement.RootPath, published.Commands.End);
                arrangement.HoldAcrossProcess(commandsPath);
                Assert.Equal(commandsPath, arrangement.HolderHeldPath, ignoreCase: true);

                //◆ A refused open acquires nothing: no prefix and no activation come back.
                ExecutionFactsOffer contender = arrangement.Offer();
                RecordOpenAnswer busy = contender.Control.Open(held, RecordOpenPurpose.Live, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Busy, busy.Status);
                Assert.Equal(RecordFault.Busy, busy.Fault);
                Assert.Null(busy.Commands);
                Assert.Null(busy.Activation);

                //◇ The holder mirrors the writer's share mode, which denies writers and admits readers, so the read
                //◇ path still reads at the same prefix end. A reader-denying hold, or no hold, cannot give this pair.
                SourceRead readWhileHeld = contender.Read.ReadSources(arrangement.Root, held, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, readWhileHeld.Status);
                Assert.Equal(published.Commands.End, readWhileHeld.Commands.End);

                //◆ A different execution under the same owned root keeps appending and reading while that file is
                //◆  held, through its own public binding and course.
                ExecutionBinding neighbour = arrangement.Bind("neighbour");
                ExecutionFactsOffer other = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, other.Control.Open(neighbour, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, other.Commands.Activate(
                    arrangement.Snapshot(meaningDigest: "meaning-neighbour", binding: neighbour), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, other.Commands.Admit(
                    arrangement.Admission("adm-n1", 1L, binding: neighbour), arrangement.Cut(),
                    CancellationToken.None).Write.Status);
                ImmutableArray<RecordedCommand> neighbourFacts = ReadBack(arrangement, other, neighbour);
                Assert.Equal(2, neighbourFacts.Length);
                Assert.Equal(CommandFactKind.Activation, neighbourFacts[0].Kind);
                Assert.Equal("meaning-neighbour", neighbourFacts[0].Activation.MeaningDigest);
                Assert.Equal("adm-n1", neighbourFacts[1].Command.Admission.Reference.AdmissionId);
                RecordCloseAnswer neighbourClosed = other.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(neighbourClosed.CommandsClosed && neighbourClosed.EvidenceClosed);

                //◆ Release is only a request: the end is taken from the Job's own observed root exit, no live member
                //◆  and confirmed cleanup, and the identity from the pid the child itself reported.
                //◇ Membership beyond the root is route-dependent (a console host joins a windowless launch), so
                //◇ total membership is deliberately not part of this oracle; the retained root's own exit is.
                arrangement.ReleaseHolder();
                JobLaunchResult holder = arrangement.JoinHolder();
                Assert.True(holder.RootExitEstablished, holder.Describe());
                Assert.Equal(0, holder.ExitCode);
                Assert.Equal(arrangement.HolderPid, holder.ChildPid);
                Assert.Equal(0, holder.LiveMembers);
                Assert.Null(holder.Unestablished);
                Assert.False(holder.ForcedCleanup, holder.Describe());
                Assert.False(holder.TimedOut, holder.Describe());
                Assert.True(holder.CleanupConfirmed, holder.Describe());
                Assert.True(holder.NormalCompletion, holder.Describe());

                //◆ The originally refused execution now opens, recovers the activation accepted before the hold,
                //◆  appends a further fact and reads both back; every reader and course closes observed.
                ExecutionFactsOffer successor = arrangement.Offer();
                RecordOpenAnswer reopened = successor.Control.Open(held, RecordOpenPurpose.Live, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, reopened.Status);
                Assert.Equal("meaning-A", reopened.Activation.MeaningDigest);
                Assert.Equal(1L, reopened.Commands.LastSequence);
                Assert.Equal(FactWriteStatus.Committed, successor.Commands.Admit(
                    arrangement.Admission("adm-h1", 1L, binding: held), arrangement.Cut(),
                    CancellationToken.None).Write.Status);
                ImmutableArray<RecordedCommand> heldFacts = ReadBack(arrangement, successor, held);
                Assert.Equal(2, heldFacts.Length);
                Assert.Equal(CommandFactKind.Activation, heldFacts[0].Kind);
                Assert.Equal("meaning-A", heldFacts[0].Activation.MeaningDigest);
                Assert.Equal(CommandFactKind.Admission, heldFacts[1].Kind);
                Assert.Equal("adm-h1", heldFacts[1].Command.Admission.Reference.AdmissionId);
                RecordCloseAnswer retired = successor.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed && retired.EvidenceClosed);
            }
            catch (Exception primary)
            {
                //◆ The body already failed, so its raw inputs are kept and both errors are reported together; the
                //◆  arrangement still releases and joins the real child and closes readers and courses first.
                arrangement.RetainOwnedInputs();
                var errors = new List<Exception> { primary };
                try { arrangement.Dispose(); }
                catch (Exception cleanup) { errors.Add(cleanup); }
                throw new AggregateException("the case failed; its owned inputs are retained at "
                    + arrangement.OwnedRoot, errors);
            }
            //◆ A cleanup failure on the healthy path is the only error there is, so it propagates as itself.
            arrangement.Dispose();
        }

        //◆ The single file of exactly this length beneath the case's own storage root. The real Box created it and
        //◆  the length is that Box's own published prefix end, so no file name is assumed; an absent or ambiguous
        //◆  match fails the case rather than selecting a file by guess.
        private static string SoleFileOfLength(string rootPath, long length)
        {
            var matched = new List<string>();
            foreach (string path in Directory.GetFiles(rootPath, "*", SearchOption.AllDirectories))
                if (new FileInfo(path).Length == length) matched.Add(path);
            Assert.Single(matched);
            return matched[0];
        }

        //◆ Every accepted fact of one execution, read through the public bounded reader over the prefix the public
        //◆  read path published, with that reader's own close answer observed.
        private static ImmutableArray<RecordedCommand> ReadBack(BoxArrangement arrangement,
            ExecutionFactsOffer offer, ExecutionBinding binding)
        {
            SourceRead sources = offer.Read.ReadSources(arrangement.Root, binding, arrangement.Cut(),
                CancellationToken.None);
            Assert.Equal(RecordReadStatus.Read, sources.Status);
            ICommandFactReader reader;
            Assert.Equal(RecordReadStatus.Read, offer.Read.OpenCommands(arrangement.Root, sources.Commands,
                out reader, arrangement.Cut(), CancellationToken.None));
            arrangement.Retain(reader);
            CommandPage page = reader.ReadNext(20, arrangement.MaximumRowBytes * 4, arrangement.Cut(),
                CancellationToken.None);
            Assert.Equal(RecordReadStatus.Read, page.Status);
            Assert.Equal(ReaderCloseStatus.Retired,
                reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            return page.Facts;
        }

        //◆ Establish the held Evidence boundary positively; Commands must still make healthy progress.
        //◆ A real Windows oplock holds this execution's own Evidence open inside the kernel, so the Evidence slot is
        //◆  occupied by an actual unreturned native submission: Open answers from Commands alone, two Commands facts
        //◆  are acknowledged durably meanwhile, a second Evidence fact is refused Busy, and the released open lands
        //◆  its own fact. No substitute port, scripted pause or clock reading takes part.
        [Fact]
        public void Open_KeepsCommandsAndEvidenceIndependentWhenEvidenceIoIsHeld()
        {
            using (var arrangement = new BoxArrangement("evidence-held"))
            {
                //◆ One earlier course creates both of this execution's sources and closes them: a real oplock is
                //◆  granted only on an existing file no other handle holds.
                ExecutionFactsOffer author = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, author.Control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, author.Commands.Activate(
                    arrangement.Snapshot(meaningDigest: "meaning-evidence-held"), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, author.Capture.RecordSample(
                    MinimalSample("tick-authored", arrangement.Observed(71100000L)), arrangement.Cut(),
                    CancellationToken.None).Status);
                SourceRead authored = author.Read.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, authored.Status);
                Assert.NotNull(authored.Evidence);
                RecordCloseAnswer authorClosed = author.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(authorClosed.CommandsClosed && authorClosed.EvidenceClosed);

                //◆ The exact source is derived from the Box's own published Evidence prefix end under this case's
                //◆  owned root, never from a file name, and before the hold: any later open of it would pend too.
                long evidenceBytes = authored.Evidence.End;
                arrangement.HoldNativeOpen(SoleFileOfLength(arrangement.RootPath, evidenceBytes));

                //◆ Open replays Commands and leaves lazy Evidence unacquired; the held operation below,
                //◆  rather than this null prefix, witnesses the pending Evidence open.
                ExecutionFactsOffer held = arrangement.Offer();
                RecordOpenAnswer opened = held.Control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, opened.Status);
                Assert.Equal("meaning-evidence-held", opened.Activation.MeaningDigest);
                Assert.Null(opened.Evidence);

                //◆ This course's first Evidence operation has to acquire the stream, so its own native open is the
                //◆  one Windows holds; it runs on the arrangement's one bounded activity.
                FactWriteAnswer heldSample = null;
                Task holding = arrangement.Begin(() => heldSample = held.Capture.RecordSample(
                    MinimalSample("tick-held", arrangement.Observed(71100001L)), arrangement.Cut(),
                    CancellationToken.None));
                arrangement.WaitNativeBreak();
                Assert.True(arrangement.StillOutstanding(holding), "the held Evidence operation already returned");

                //◆ The semantic rendezvous: that unreturned operation still occupies the Evidence slot, so a second
                //◆  Evidence fact is refused Busy. This, not the break notification alone, attributes the kernel's
                //◆  hold to this course's own I/O.
                FactWriteAnswer second = held.Capture.RecordSample(
                    MinimalSample("tick-second", arrangement.Observed(71100002L)), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, second.Status);
                Assert.Equal(RecordFault.Busy, second.Fault);

                //◆ Commands progresses on its own slot and its own handle meanwhile: both appends are acknowledged as
                //◆  durably flushed while that Evidence open is still inside the kernel.
                CommandWriteAnswer firstAdmission = held.Commands.Admit(arrangement.Admission("adm-held-1", 1L),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, firstAdmission.Write.Status);
                CommandWriteAnswer nextAdmission = held.Commands.Admit(arrangement.Admission("adm-held-2", 2L),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, nextAdmission.Write.Status);
                Assert.True(nextAdmission.Write.Prefix.End > firstAdmission.Write.Prefix.End);
                Assert.False(holding.IsCompleted, "the held Evidence operation returned before the hold was released");

                //◆ Released, the held open completes and its own fact lands: the hold delayed this operation and
                //◆  failed nothing.
                arrangement.ReleaseNativeHold();
                arrangement.Join(holding);
                Assert.Equal(FactWriteStatus.Committed, heldSample.Status);
                Assert.Equal(RecordStream.Evidence, heldSample.Prefix.Stream);
                Assert.True(heldSample.Prefix.End > evidenceBytes);

                //◆ Both streams read back their exact accepted facts: the refused second sample never landed, and the
                //◆  two Commands admissions stand beside the replayed activation.
                SourceRead after = held.Read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, after.Status);
                Assert.Equal(heldSample.Prefix.End, after.Evidence.End);
                IEvidenceFactReader evidenceReader;
                Assert.Equal(RecordReadStatus.Read, held.Read.OpenEvidence(arrangement.Root, after.Evidence,
                    out evidenceReader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(evidenceReader);
                EvidencePage samples = evidenceReader.ReadNext(20, arrangement.MaximumRowBytes * 4,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, samples.Status);
                Assert.Equal(2, samples.Facts.Length);
                Assert.Equal(EvidenceFactKind.ResourceSample, samples.Facts[0].Kind);
                Assert.Equal("tick-authored", samples.Facts[0].ResourceSample.TickId);
                Assert.Equal("tick-held", samples.Facts[1].ResourceSample.TickId);
                Assert.Equal(ReaderCloseStatus.Retired,
                    evidenceReader.Close(arrangement.Cut(), CancellationToken.None).Status);

                ImmutableArray<RecordedCommand> facts = ReadBack(arrangement, held, arrangement.Binding);
                Assert.Equal(3, facts.Length);
                Assert.Equal(CommandFactKind.Activation, facts[0].Kind);
                Assert.Equal("adm-held-1", facts[1].Command.Admission.Reference.AdmissionId);
                Assert.Equal("adm-held-2", facts[2].Command.Admission.Reference.AdmissionId);

                RecordCloseAnswer retired = held.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed && retired.EvidenceClosed);
            }
        }

        //◆ A stop request is not Join; revalidate exact process/handle identity before cleanup.
        //◆ Two real kernel-held opens of this execution's own sources: a Close meeting an unreturned Commands open
        //◆  reports neither stream closed, and a Close meeting an unreturned Evidence operation leaves the Commands
        //◆  exclusion a competing writer can still witness. The negative control is the same call on a quiescent
        //◆  course, which answers both streams closed.
        [Fact]
        public void Close_RemainsOwedUntilNativeCustodyAndEvidenceEndBeforeCommands()
        {
            using (var arrangement = new BoxArrangement("close-owed"))
            {
                ExecutionFactsOffer author = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, author.Control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, author.Commands.Activate(
                    arrangement.Snapshot(meaningDigest: "meaning-close-owed"), arrangement.Cut(),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, author.Capture.RecordSample(
                    MinimalSample("tick-close-owed", arrangement.Observed(72200000L)), arrangement.Cut(),
                    CancellationToken.None).Status);
                SourceRead authored = author.Read.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, authored.Status);
                Assert.NotNull(authored.Evidence);
                RecordCloseAnswer authorClosed = author.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(authorClosed.CommandsClosed && authorClosed.EvidenceClosed);
                string commandsPath = SoleFileOfLength(arrangement.RootPath, authored.Commands.End);
                string evidencePath = SoleFileOfLength(arrangement.RootPath, authored.Evidence.End);

                //◆ The negative control: with nothing held, this very call answers both streams closed, so the Owed
                //◆  answers below are the unreturned native work's doing and not something Close always says.
                RecordCloseAnswer quiescent = arrangement.Offer().Control.Close(arrangement.Cut(),
                    CancellationToken.None);
                Assert.True(quiescent.CommandsClosed && quiescent.EvidenceClosed);
                Assert.Equal(RecordFault.None, quiescent.Fault);

                //◆ A returned offer exists before Open, so the acquiring open itself can be the held native work: its
                //◆  own CreateFile is inside the kernel when Close arrives.
                arrangement.HoldNativeOpen(commandsPath);
                ExecutionFactsOffer subject = arrangement.Offer();
                RecordOpenAnswer acquired = null;
                Task opening = arrangement.Begin(() => acquired = subject.Control.Open(arrangement.Binding,
                    RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None));
                arrangement.WaitNativeBreak();
                Assert.True(arrangement.StillOutstanding(opening), "the held Commands open already returned");

                RecordCloseAnswer duringOpen = subject.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.False(duringOpen.CommandsClosed);
                Assert.False(duringOpen.EvidenceClosed);
                Assert.Equal(RecordFault.Busy, duringOpen.Fault);
                Assert.False(opening.IsCompleted, "the held Commands open returned before the hold was released");

                //◆ That stop request disarmed nothing: the open it met still answers Opened and the course it
                //◆  established keeps recording.
                arrangement.ReleaseNativeHold();
                arrangement.Join(opening);
                Assert.Equal(RecordOpenStatus.Opened, acquired.Status);
                Assert.Equal("meaning-close-owed", acquired.Activation.MeaningDigest);
                Assert.Equal(FactWriteStatus.Committed, subject.Commands.Admit(
                    arrangement.Admission("adm-close-owed", 1L), arrangement.Cut(),
                    CancellationToken.None).Write.Status);

                //◆ Now the same course's Evidence operation is held, under its own slot, with Commands exclusion
                //◆  already acquired.
                arrangement.HoldNativeOpen(evidencePath);
                FactWriteAnswer heldSample = null;
                Task holding = arrangement.Begin(() => heldSample = subject.Capture.RecordSample(
                    MinimalSample("tick-held-close", arrangement.Observed(72200001L)), arrangement.Cut(),
                    CancellationToken.None));
                arrangement.WaitNativeBreak();
                Assert.True(arrangement.StillOutstanding(holding), "the held Evidence operation already returned");

                RecordCloseAnswer duringEvidence = subject.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.False(duringEvidence.CommandsClosed);
                Assert.False(duringEvidence.EvidenceClosed);
                Assert.Equal(RecordFault.Busy, duringEvidence.Fault);

                //◆ Evidence ends before Commands exclusion is released, so a real competing writer still cannot open
                //◆  this execution while that Evidence custody is unsettled.
                RecordOpenAnswer blocked = arrangement.Offer().Control.Open(arrangement.Binding,
                    RecordOpenPurpose.Live, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Busy, blocked.Status);
                Assert.Equal(RecordFault.Busy, blocked.Fault);
                Assert.Null(blocked.Commands);
                Assert.False(holding.IsCompleted, "the held Evidence operation returned before the hold was released");

                arrangement.ReleaseNativeHold();
                arrangement.Join(holding);
                Assert.Equal(FactWriteStatus.Committed, heldSample.Status);

                RecordCloseAnswer retired = subject.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed && retired.EvidenceClosed);
                Assert.Equal(RecordFault.None, retired.Fault);

                //◆ Only an actually ended custody releases the exclusion: the same competing open now succeeds and
                //◆  recovers every fact both phases accepted.
                ExecutionFactsOffer successor = arrangement.Offer();
                RecordOpenAnswer reopened = successor.Control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, reopened.Status);
                Assert.Equal("meaning-close-owed", reopened.Activation.MeaningDigest);
                ImmutableArray<RecordedCommand> facts = ReadBack(arrangement, successor, arrangement.Binding);
                Assert.Equal(2, facts.Length);
                Assert.Equal(CommandFactKind.Activation, facts[0].Kind);
                Assert.Equal("adm-close-owed", facts[1].Command.Admission.Reference.AdmissionId);
                RecordCloseAnswer successorClosed = successor.Control.Close(arrangement.Cut(),
                    CancellationToken.None);
                Assert.True(successorClosed.CommandsClosed && successorClosed.EvidenceClosed);
            }
        }

        //◆ Establish actual writer release; accepted activation cannot reopen.
        //◆ Worker/Product separately proves browser non-replay.
        [Fact]
        public void Open_RecoversAcceptedFactsWithoutReopeningActivationAfterVerifiedWriterEnd()
        {
            using (var arrangement = new BoxArrangement("recovers-without-reopen"))
            {
                ExecutionFactsOffer owner = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, owner.Control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                ActivationSnapshot original = arrangement.Snapshot(meaningDigest: "meaning-verified-end");
                Assert.Equal(FactWriteStatus.Committed,
                    owner.Commands.Activate(original, arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, owner.Commands.Admit(arrangement.Admission("adm-v1", 1L),
                    arrangement.Cut(), CancellationToken.None).Write.Status);
                Assert.Equal(FactWriteStatus.Committed, owner.Commands.Admit(arrangement.Admission("adm-v2", 2L),
                    arrangement.Cut(), CancellationToken.None).Write.Status);

                //◆ The owner's own observed Close is the verified writer end this case relies on; nothing here
                //◆  claims a dropped handle or an OS crash.
                RecordCloseAnswer releasedByOwner = owner.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(releasedByOwner.CommandsClosed && releasedByOwner.EvidenceClosed);

                ExecutionFactsOffer successor = arrangement.Offer();
                RecordOpenAnswer reopened = successor.Control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, reopened.Status);
                Assert.Equal("meaning-verified-end", reopened.Activation.MeaningDigest);
                Assert.Equal(3L, reopened.Commands.LastSequence);

                //◆ The accepted activation cannot be reopened: a value-equal but distinct resubmission converges on
                //◆  the row Open already recovered, appending nothing.
                ActivationSnapshot retryIdentical = arrangement.Snapshot(meaningDigest: "meaning-verified-end");
                Assert.NotSame(original, retryIdentical);
                FactWriteAnswer retried = successor.Commands.Activate(retryIdentical, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, retried.Status);
                Assert.Equal(reopened.Commands.End, retried.Prefix.End);

                //◆ A changed resubmission under the same identity conflicts rather than silently replacing the
                //◆  activation this course recovered.
                FactWriteAnswer changed = successor.Commands.Activate(
                    arrangement.Snapshot(meaningDigest: "meaning-changed-after-reopen"), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, changed.Status);

                //◆ Both admissions accepted before the writer end are read back exactly, beside the recovered
                //◆  activation; nothing from either rejected resubmission above was ever appended.
                ImmutableArray<RecordedCommand> facts = ReadBack(arrangement, successor, arrangement.Binding);
                Assert.Equal(3, facts.Length);
                Assert.Equal(CommandFactKind.Activation, facts[0].Kind);
                Assert.Equal("meaning-verified-end", facts[0].Activation.MeaningDigest);
                Assert.Equal(CommandFactKind.Admission, facts[1].Kind);
                Assert.Equal("adm-v1", facts[1].Command.Admission.Reference.AdmissionId);
                Assert.Equal("adm-v2", facts[2].Command.Admission.Reference.AdmissionId);

                RecordCloseAnswer retired = successor.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed && retired.EvidenceClosed);
            }
        }

        //◆ Corrupt complete framing/digest bytes, not an uncommitted tail; preserve damaged evidence.
        [Fact]
        public void Open_ReportsCompleteCommittedDamageWithoutRepairingIt()
        {
            using (var arrangement = new BoxArrangement("committed-damage"))
            {
                ExecutionFactsOffer owner = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, owner.Control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                FactWriteAnswer activated = owner.Commands.Activate(
                    arrangement.Snapshot(meaningDigest: "meaning-damage"), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, activated.Status);
                long afterActivation = activated.Prefix.End;
                CommandWriteAnswer admitted = owner.Commands.Admit(arrangement.Admission("adm-d1", 1L),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, admitted.Write.Status);
                long afterAdmission = admitted.Write.Prefix.End;
                RecordCloseAnswer closed = owner.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);

                string commandsPath = SoleFileOfLength(arrangement.RootPath, afterAdmission);
                long healthyLength = new FileInfo(commandsPath).Length;

                //◆ Flip one real byte inside the admission's own already-flushed, acknowledged frame, well clear of
                //◆  the file end, so the damage is complete and committed, never an uncommitted tail.
                long inside = afterActivation + (afterAdmission - afterActivation) / 2;
                FlipByte(commandsPath, inside);

                ExecutionFactsOffer live = arrangement.Offer();
                RecordOpenAnswer liveOpen = live.Control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Refused, liveOpen.Status);
                Assert.Equal(RecordFault.Corrupt, liveOpen.Fault);
                Assert.Null(liveOpen.Activation);
                Assert.Equal(healthyLength, new FileInfo(commandsPath).Length);

                //◆ Not even an exclusive recovery open repairs committed damage: it answers precisely as the live
                //◆  open did, and the byte count on disk never moves.
                ExecutionFactsOffer recovery = arrangement.Offer();
                RecordOpenAnswer recoveryOpen = recovery.Control.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Refused, recoveryOpen.Status);
                Assert.Equal(RecordFault.Corrupt, recoveryOpen.Fault);
                Assert.Equal(healthyLength, new FileInfo(commandsPath).Length);

                //◆ An unrelated execution under the very same root is undisturbed: the refusal is this file's own
                //◆  damage, never a blanket refusal of every binding.
                ExecutionBinding neighbour = arrangement.Bind("undamaged");
                ExecutionFactsOffer other = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, other.Control.Open(neighbour, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                RecordCloseAnswer otherClosed = other.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(otherClosed.CommandsClosed && otherClosed.EvidenceClosed);

                //◆ The damage is a genuine byte fault rather than a stuck state: an external repair of the exact
                //◆  flipped byte (never this port) restores the accepted activation. FlipByte's own complement
                //◆  undoes itself, so this never decodes or hard-codes the frame it is restoring.
                FlipByte(commandsPath, inside);
                ExecutionFactsOffer restored = arrangement.Offer();
                RecordOpenAnswer reopened = restored.Control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, reopened.Status);
                Assert.Equal("meaning-damage", reopened.Activation.MeaningDigest);
                RecordCloseAnswer finalClose = restored.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(finalClose.CommandsClosed && finalClose.EvidenceClosed);
            }
        }

        //◆ Crash across a flush/ack boundary in the Commands stream; the repaired tail has an explicit repair
        //◆  disclosure.
        [Fact]
        public void Open_HandlesATornUnacknowledgedTailWithoutLosingAcceptedFacts()
        {
            using (var arrangement = new BoxArrangement("torn-tail"))
            {
                ExecutionFactsOffer owner = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, owner.Control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                FactWriteAnswer activated = owner.Commands.Activate(
                    arrangement.Snapshot(meaningDigest: "meaning-torn"), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, activated.Status);
                CommandWriteAnswer firstAdmission = owner.Commands.Admit(arrangement.Admission("adm-t1", 1L),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, firstAdmission.Write.Status);
                long trustedEnd = firstAdmission.Write.Prefix.End;
                CommandWriteAnswer secondAdmission = owner.Commands.Admit(arrangement.Admission("adm-t2", 2L),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, secondAdmission.Write.Status);
                long fullEnd = secondAdmission.Write.Prefix.End;

                //◆ The recovery purpose's own write exclusion must hold before any repair is even considered: a
                //◆  contender cannot bypass it merely by naming the recovery purpose while the owner still holds
                //◆  this real native handle.
                ExecutionFactsOffer contender = arrangement.Offer();
                RecordOpenAnswer busyRecovery = contender.Control.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Busy, busyRecovery.Status);
                Assert.Equal(RecordFault.Busy, busyRecovery.Fault);

                RecordCloseAnswer closed = owner.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);

                string commandsPath = SoleFileOfLength(arrangement.RootPath, fullEnd);
                byte[] healthy = File.ReadAllBytes(commandsPath);

                //◆ Append a real partial byte range past the last known accepted prefix end: fewer bytes than the
                //◆  next frame's own content, never decoded or hard-coded, so this is an actual unacknowledged
                //◆  append rather than a guessed or hard-coded frame boundary.
                long torn = trustedEnd + Math.Max(1L, (fullEnd - trustedEnd) / 2);
                var tornBytes = new byte[torn];
                Array.Copy(healthy, tornBytes, torn);
                File.WriteAllBytes(commandsPath, tornBytes);

                ExecutionFactsOffer live = arrangement.Offer();
                RecordOpenAnswer liveOpen = live.Control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Refused, liveOpen.Status);
                Assert.Equal(RecordFault.IncompleteTail, liveOpen.Fault);
                Assert.Equal(torn, new FileInfo(commandsPath).Length);

                //◆ The exclusive recovery open, now actually granted, drops exactly the proven unacknowledged
                //◆  fragment and keeps every already-accepted fact.
                ExecutionFactsOffer recovery = arrangement.Offer();
                RecordOpenAnswer repaired = recovery.Control.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, repaired.Status);
                Assert.Equal(RecordFault.None, repaired.Fault);
                Assert.Equal(trustedEnd, repaired.Commands.End);
                Assert.Equal(2L, repaired.Commands.LastSequence);
                Assert.Equal("meaning-torn", repaired.Activation.MeaningDigest);
                Assert.Equal(trustedEnd, new FileInfo(commandsPath).Length);

                //◆ The retained accepted admission replays as itself, never as a loss, and the record keeps
                //◆  recording: the admission the torn append never acknowledged lands as a fresh commit, not a
                //◆  replay of a row that was never actually accepted.
                Assert.Equal(FactWriteStatus.Existing, recovery.Commands.Admit(arrangement.Admission("adm-t1", 1L),
                    arrangement.Cut(), CancellationToken.None).Write.Status);
                CommandWriteAnswer resubmitted = recovery.Commands.Admit(arrangement.Admission("adm-t2", 2L),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, resubmitted.Write.Status);
                Assert.Equal(3L, resubmitted.Write.Prefix.LastSequence);

                ImmutableArray<RecordedCommand> facts = ReadBack(arrangement, recovery, arrangement.Binding);
                Assert.Equal(3, facts.Length);
                Assert.Equal(CommandFactKind.Activation, facts[0].Kind);
                Assert.Equal("meaning-torn", facts[0].Activation.MeaningDigest);
                Assert.Equal("adm-t1", facts[1].Command.Admission.Reference.AdmissionId);
                Assert.Equal("adm-t2", facts[2].Command.Admission.Reference.AdmissionId);

                RecordCloseAnswer retired = recovery.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed && retired.EvidenceClosed);
            }
        }

        //◆ Hold real I/O and check the original cut after return.
        //◆ A same-tenure uncertain retry must reflush before Existing.
        //◆ The held I/O is this course's own Evidence acquisition, stopped inside the kernel by a real oplock break;
        //◆  the elapsed quantity is spent on an injected reading while it is held, because Windows completes an
        //◆  unacknowledged break on its own and cannot be asked to block for a whole budget. The block is real and
        //◆  positively observed, the lapse is scheduled, and the two are asserted as the separate facts they are.
        [Fact]
        public void Write_ReportsElapsedOrUncertainAfterLateNativeReturnWithoutFalseCommit()
        {
            using (var arrangement = new BoxArrangement("late-native-return"))
            {
                ExecutionFactsOffer author = arrangement.ScheduledOffer();
                Assert.Equal(RecordOpenStatus.Opened, author.Control.Open(arrangement.Binding,
                    RecordOpenPurpose.Live, arrangement.ScheduledCut(TimeSpan.FromMinutes(2)),
                    CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, author.Commands.Activate(
                    arrangement.Snapshot(meaningDigest: "meaning-late-return"),
                    arrangement.ScheduledCut(TimeSpan.FromMinutes(2)), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, author.Capture.RecordSample(
                    MinimalSample("tick-before-late", arrangement.Observed(73300000L)),
                    arrangement.ScheduledCut(TimeSpan.FromMinutes(2)), CancellationToken.None).Status);
                SourceRead authored = author.Read.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.ScheduledCut(TimeSpan.FromMinutes(2)), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, authored.Status);
                Assert.NotNull(authored.Evidence);
                RecordCloseAnswer authorClosed = author.Control.Close(
                    arrangement.ScheduledCut(TimeSpan.FromMinutes(2)), CancellationToken.None);
                Assert.True(authorClosed.CommandsClosed && authorClosed.EvidenceClosed);

                //◆ The fixed prefix this case reads back afterwards: the exact byte length of the accepted Evidence
                //◆  source before anything was held.
                long fixedEvidenceEnd = authored.Evidence.End;
                string evidencePath = SoleFileOfLength(arrangement.RootPath, fixedEvidenceEnd);

                ExecutionFactsOffer subject = arrangement.ScheduledOffer();
                MonotonicCut original = arrangement.ScheduledCut(TimeSpan.FromMinutes(2));
                Assert.Equal(RecordOpenStatus.Opened, subject.Control.Open(arrangement.Binding,
                    RecordOpenPurpose.Live, original, CancellationToken.None).Status);

                arrangement.HoldNativeOpen(evidencePath);
                FactWriteAnswer late = null;
                Task holding = arrangement.Begin(() => late = subject.Capture.RecordSample(
                    MinimalSample("tick-late", arrangement.Observed(73300001L)), original, CancellationToken.None));
                arrangement.WaitNativeBreak();
                Assert.True(arrangement.StillOutstanding(holding), "the held Evidence acquisition already returned");

                //◆ The semantic rendezvous: the Evidence slot is still occupied by that unreturned submission.
                FactWriteAnswer meanwhile = subject.Capture.RecordSample(
                    MinimalSample("tick-meanwhile", arrangement.Observed(73300002L)),
                    arrangement.ScheduledCut(TimeSpan.FromMinutes(2)), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, meanwhile.Status);
                Assert.Equal(RecordFault.Busy, meanwhile.Fault);

                //◆ The whole budget of the original cut is spent while that open is genuinely still in the kernel, so
                //◆  the native submission returns to a cut that has already ended.
                arrangement.Advance(TimeSpan.FromMinutes(3));
                Assert.False(holding.IsCompleted, "the held Evidence acquisition returned before the release");
                arrangement.ReleaseNativeHold();
                arrangement.Join(holding);

                //◆ The original cut is read after that late return: one elapsed-first answer, no accepted prefix, and
                //◆  no acknowledgement of anything. A returned request is not a success.
                Assert.Equal(FactWriteStatus.Expired, late.Status);
                Assert.Equal(RecordFault.None, late.Fault);
                Assert.Null(late.Prefix);

                //◆ No false commit, in bytes: the Evidence source is exactly the fixed prefix it was before the hold,
                //◆  so neither the late acquisition nor the refused submission wrote a head frame or a row.
                Assert.Equal(fixedEvidenceEnd, new FileInfo(evidencePath).Length);

                //◆ That one operation's failure is its own: under a fresh cut the same tenure still establishes
                //◆  Evidence and commits, and the Commands course never stopped being usable.
                FactWriteAnswer committed = subject.Capture.RecordSample(
                    MinimalSample("tick-after-late", arrangement.Observed(73300003L)),
                    arrangement.ScheduledCut(TimeSpan.FromMinutes(2)), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, committed.Status);
                Assert.True(committed.Prefix.End > fixedEvidenceEnd);
                Assert.Equal(FactWriteStatus.Committed, subject.Commands.Admit(
                    arrangement.Admission("adm-after-late", 1L),
                    arrangement.ScheduledCut(TimeSpan.FromMinutes(2)), CancellationToken.None).Write.Status);

                //◆ The read back prefix carries exactly the two accepted samples: the elapsed one and the refused one
                //◆  are absent, in order, with their own identities.
                SourceRead after = subject.Read.ReadSources(arrangement.Root, arrangement.Binding,
                    arrangement.ScheduledCut(TimeSpan.FromMinutes(2)), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, after.Status);
                Assert.Equal(committed.Prefix.End, after.Evidence.End);
                IEvidenceFactReader reader;
                Assert.Equal(RecordReadStatus.Read, subject.Read.OpenEvidence(arrangement.Root, after.Evidence,
                    out reader, out _, out _, arrangement.ScheduledCut(TimeSpan.FromMinutes(2)), CancellationToken.None));
                arrangement.Retain(reader);
                EvidencePage samples = reader.ReadNext(20, arrangement.MaximumRowBytes * 4,
                    arrangement.ScheduledCut(TimeSpan.FromMinutes(2)), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, samples.Status);
                Assert.Equal(2, samples.Facts.Length);
                Assert.Equal("tick-before-late", samples.Facts[0].ResourceSample.TickId);
                Assert.Equal("tick-after-late", samples.Facts[1].ResourceSample.TickId);
                Assert.Equal(ReaderCloseStatus.Retired, reader.Close(
                    arrangement.ScheduledCut(TimeSpan.FromMinutes(2)), CancellationToken.None).Status);

                RecordCloseAnswer retired = subject.Control.Close(
                    arrangement.ScheduledCut(TimeSpan.FromMinutes(2)), CancellationToken.None);
                Assert.True(retired.CommandsClosed && retired.EvidenceClosed);
            }
        }

        //◆ Conflicting birth/session identity is never merged by PID or ordinal coincidence.
        [Fact]
        public void Record_KeepsExactExecutionAndBoundaryProcessBirthIdentity()
        {
            using (var arrangement = new BoxArrangement("boundary-birth"))
            {
                ExecutionFactsOffer offer = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, offer.Control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                offer.Commands.Activate(arrangement.Snapshot(), arrangement.Cut(), CancellationToken.None);

                DateTimeOffset firstBirth = arrangement.Moment(6);
                FactWriteAnswer recorded = offer.Commands.RecordLifecycle(
                    BoundaryFact("boundary-1", 9931, firstBirth, "runtime-host", arrangement.Observed(81100000L)),
                    null, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, recorded.Status);
                long afterRecorded = recorded.Prefix.End;

                //◆ An exact resubmission of the same objective birth converges and appends nothing.
                Assert.Equal(FactWriteStatus.Existing, offer.Commands.RecordLifecycle(
                    BoundaryFact("boundary-1", 9931, firstBirth, "runtime-host", arrangement.Observed(81100000L)),
                    null, arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(afterRecorded, new FileInfo(SoleFileOfLength(arrangement.RootPath, afterRecorded))
                    .Length);

                //◆ The same Pid reborn at a different StartTime is never the same identity: this resubmission under
                //◆  the same observation identity conflicts rather than being merged by Pid coincidence.
                DateTimeOffset secondBirth = arrangement.Moment(9);
                FactWriteAnswer conflicting = offer.Commands.RecordLifecycle(
                    BoundaryFact("boundary-1", 9931, secondBirth, "runtime-host", arrangement.Observed(81100001L)),
                    null, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, conflicting.Status);
                Assert.Equal(afterRecorded, new FileInfo(SoleFileOfLength(arrangement.RootPath, afterRecorded))
                    .Length);

                //◆ A lifecycle fact attributed to a command this course never admitted names an unestablished
                //◆  prerequisite; it is refused before any row lands, never invented as a completion of that
                //◆  command and never merged with the real boundary identity above by ordinal coincidence.
                var unattributed = new CommandReference(arrangement.Binding.ExecutionId, "adm-never-admitted", 1L);
                FactWriteAnswer foreignCommand = offer.Commands.RecordLifecycle(
                    BoundaryFact("boundary-2", 7000, arrangement.Moment(2), "runner", arrangement.Observed(81100002L),
                        unattributed), null, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, foreignCommand.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, foreignCommand.Fault);
                Assert.Equal(afterRecorded, new FileInfo(SoleFileOfLength(arrangement.RootPath, afterRecorded))
                    .Length);

                //◆ A real admitted command, so the lookup by AdmissionId actually succeeds this time: a lifecycle
                //◆  fact naming that same admission key but a foreign reference (an altered Sequence the course
                //◆  never admitted under that id) is refused as a foreign binding, never as a missing prerequisite
                //◆  and never merged with it by admission-id coincidence.
                CommandAdmission admitted = arrangement.Admission("adm-boundary-1", 1L);
                CommandWriteAnswer admittedWrite = offer.Commands.Admit(admitted, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, admittedWrite.Write.Status);
                long afterAdmitted = admittedWrite.Write.Prefix.End;

                var foreignReference = new CommandReference(admitted.Reference.ExecutionId,
                    admitted.Reference.AdmissionId, admitted.Reference.Sequence + 1L);
                FactWriteAnswer foreignBinding = offer.Commands.RecordLifecycle(
                    BoundaryFact("boundary-3", 8100, arrangement.Moment(4), "runner", arrangement.Observed(81100003L),
                        foreignReference), null, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, foreignBinding.Status);
                Assert.Equal(RecordFault.ForeignBinding, foreignBinding.Fault);
                Assert.Equal(afterAdmitted, new FileInfo(SoleFileOfLength(arrangement.RootPath, afterAdmitted))
                    .Length);

                //◆ The healthy own reference for that very admission still records and reads back its exact
                //◆  declared identity, so the refusal above was this foreign reference's own fault, never a
                //◆  blanket block on this admission key.
                FactWriteAnswer healthyBinding = offer.Commands.RecordLifecycle(
                    BoundaryFact("boundary-3", 8100, arrangement.Moment(4), "runner", arrangement.Observed(81100003L),
                        admitted.Reference), null, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, healthyBinding.Status);

                //◆ The accepted observations read back through the public reader with their exact Pid/StartTime/
                //◆  Role, never a value this test could only get from the same write it is checking.
                ImmutableArray<RecordedCommand> facts = ReadBack(arrangement, offer, arrangement.Binding);
                Assert.Equal(4, facts.Length);
                Assert.Equal(CommandFactKind.Activation, facts[0].Kind);
                Assert.Equal(CommandFactKind.Lifecycle, facts[1].Kind);
                Assert.Equal("boundary-1", facts[1].Lifecycle.Identity);
                Assert.Equal(9931, facts[1].Lifecycle.Participant.Pid);
                Assert.Equal(firstBirth, facts[1].Lifecycle.Participant.StartTime);
                Assert.Equal("runtime-host", facts[1].Lifecycle.Participant.Role);
                Assert.Equal(CommandFactKind.Admission, facts[2].Kind);
                Assert.Equal("adm-boundary-1", facts[2].Command.Admission.Reference.AdmissionId);
                Assert.Equal(CommandFactKind.Lifecycle, facts[3].Kind);
                Assert.Equal("boundary-3", facts[3].Lifecycle.Identity);
                Assert.Equal(8100, facts[3].Lifecycle.Participant.Pid);
                Assert.Equal(arrangement.Moment(4), facts[3].Lifecycle.Participant.StartTime);
                Assert.Equal("runner", facts[3].Lifecycle.Participant.Role);

                RecordCloseAnswer closed = offer.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);
            }
        }

        //◆ One minimal real resource-series fact, enough for the native cases above to establish and append to the
        //◆  Evidence stream through the public Capture port; the measured quantities are not this file's own claim.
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

        //◆ A boundary process observation naming its own objective Pid/StartTime/Role, with no command
        //◆  attribution unless the case explicitly supplies one.
        private static LifecycleFact BoundaryFact(string identity, int pid, DateTimeOffset startTime, string role,
            ObservationTime observed, CommandReference command = null)
        {
            var session = new ObservedSession("session-1", 2);
            return new LifecycleFact(identity, LifecycleFactKind.BoundaryObservation, BoundaryKind.RuntimeHost,
                BoundaryObservationKind.ProcessIdentityObserved, ObservedEffect.Observed,
                TerminalDeliveryStanding.Delivered, "participant-boundary",
                new ParticipantIdentity(pid, startTime, role), command, observed, observed, observed,
                OwnClosureScope.Execution, session, session, 6L);
        }

        //◆ Overwrite one real byte at an exact offset with its bitwise complement, so the file's length never
        //◆  changes and the damage is complete committed corruption rather than a torn tail. Calling it twice at
        //◆  the same offset restores the original byte without decoding or hard-coding the frame around it.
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
