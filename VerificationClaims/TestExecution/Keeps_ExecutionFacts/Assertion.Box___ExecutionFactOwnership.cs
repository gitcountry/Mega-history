//◆ Proves one real cross-process Commands exclusion; declares the remaining exclusion, Evidence and cleanup cases.
//◆ Best-known arts: real-effect testing; explicit resource ownership; owned-Job process containment.
//◇ Minimal sufficiency: Two append streams need no grants, epoch store or producer registry.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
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
        [Fact]
        public void Open_KeepsCommandsAndEvidenceIndependentWhenEvidenceIoIsHeld()
        { throw new System.NotImplementedException(); }

        //◆ A stop request is not Join; revalidate exact process/handle identity before cleanup.
        [Fact]
        public void Close_RemainsOwedUntilNativeCustodyAndEvidenceEndBeforeCommands()
        { throw new System.NotImplementedException(); }

        //◆ Establish actual writer release; accepted activation cannot reopen.
        //◆ Worker/Product separately proves browser non-replay.
        [Fact]
        public void Open_RecoversAcceptedFactsWithoutReopeningActivationAfterVerifiedWriterEnd()
        { throw new System.NotImplementedException(); }

        //◆ Corrupt complete framing/digest bytes, not an uncommitted tail; preserve damaged evidence.
        [Fact]
        public void Open_ReportsCompleteCommittedDamageWithoutRepairingIt()
        { throw new System.NotImplementedException(); }

        //◆ Crash across flush/ack boundaries in both streams; each repaired tail has an explicit repair disclosure.
        [Fact]
        public void Open_HandlesATornUnacknowledgedTailWithoutLosingAcceptedFacts()
        { throw new System.NotImplementedException(); }

        //◆ Hold real I/O and check the original cut after return.
        //◆ A same-tenure uncertain retry must reflush before Existing.
        [Fact]
        public void Write_ReportsElapsedOrUncertainAfterLateNativeReturnWithoutFalseCommit()
        { throw new System.NotImplementedException(); }

        //◆ Conflicting birth/session identity is never merged by PID, image name or ordinal coincidence.
        [Fact]
        public void Record_KeepsExactExecutionAndBoundaryProcessBirthIdentity()
        { throw new System.NotImplementedException(); }

    }
}
