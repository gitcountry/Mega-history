//◆ Proves one real cross-process Commands exclusion; declares the remaining exclusion, Evidence and cleanup cases.
//◆ Best-known arts: real-effect testing; explicit resource ownership; owned-Job process containment.
//◇ Minimal sufficiency: Two append streams need no grants, epoch store or producer registry.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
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

        //◆ Crash across flush/ack boundaries in both streams; each repaired tail has an explicit repair disclosure.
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
        [Fact]
        public void Write_ReportsElapsedOrUncertainAfterLateNativeReturnWithoutFalseCommit()
        { throw new System.NotImplementedException(); }

        //◆ Conflicting birth/session identity is never merged by PID, image name or ordinal coincidence.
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
