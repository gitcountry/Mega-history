//◆ Scope:        Check actual Commands exclusion, independent Evidence progress and native retirement.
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
        //◆ Scope:        Use a real independent process to hold the exact Commands file. Observe blocked same-source
        //◆               writer, admitted readers and unrelated progress before verified release.
        [Fact]
        public void Open_IsBusyForARealCompetingWriterUntilItsOwnedHandleCloses()
        {
            //◇ Reason:
            //◇   Choice:     Report the body failure together with a cleanup failure.
            //◇   Because:    The cleanup exception must not hide the original test failure.
            var arrangement = new BoxArrangement("exclusion");
            try
            {
                ExecutionBinding held = arrangement.Bind("held");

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

                string commandsPath = SoleFileOfLength(arrangement.RootPath, published.Commands.End);
                arrangement.HoldAcrossProcess(commandsPath);
                Assert.Equal(commandsPath, arrangement.HolderHeldPath, ignoreCase: true);

                ExecutionFactsOffer contender = arrangement.Offer();
                RecordOpenAnswer busy = contender.Control.Open(held, RecordOpenPurpose.Live, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Busy, busy.Status);
                Assert.Equal(RecordFault.Busy, busy.Fault);
                Assert.Null(busy.Commands);
                Assert.Null(busy.Activation);

                //◆ Invariant:    The independent holder mirrors production share mode, so a competing writer is denied
                //◆               while a reader remains admitted.
                SourceRead readWhileHeld = contender.Read.ReadSources(arrangement.Root, held, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, readWhileHeld.Status);
                Assert.Equal(published.Commands.End, readWhileHeld.Commands.End);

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

                //◆ Meaning:
                //◆   From:       Observed child release.
                //◆   Warrants:   The owned Job confirms actual root exit and no remaining members.
                //◆   Excludes:   The request to release alone.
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
                arrangement.RetainOwnedInputs();
                var errors = new List<Exception> { primary };
                try { arrangement.Dispose(); }
                catch (Exception cleanup) { errors.Add(cleanup); }
                throw new AggregateException("the case failed; its owned inputs are retained at "
                    + arrangement.OwnedRoot, errors);
            }
            arrangement.Dispose();
        }

        //◆ Invariant:    Resolve the subject file by the exact published extent inside the case-owned root.
        private static string SoleFileOfLength(string rootPath, long length)
        {
            var matched = new List<string>();
            foreach (string path in Directory.GetFiles(rootPath, "*", SearchOption.AllDirectories))
                if (new FileInfo(path).Length == length) matched.Add(path);
            Assert.Single(matched);
            return matched[0];
        }

        private static ImmutableArray<RecordedCommand> ReadBack(BoxArrangement arrangement,
            ExecutionFactsOffer offer, ExecutionBinding binding)
        {
            SourceRead sources = offer.Read.ReadSources(arrangement.Root, binding, arrangement.Cut(),
                CancellationToken.None);
            Assert.Equal(RecordReadStatus.Read, sources.Status);
            Assert.Equal(RecordReadStatus.Read, offer.Read.OpenCommands(arrangement.Root, sources.Commands,
                out ICommandFactReader reader, arrangement.Cut(), CancellationToken.None));
            arrangement.Retain(reader);
            CommandPage page = reader.ReadNext(20, arrangement.MaximumRowBytes * 4, arrangement.Cut(),
                CancellationToken.None);
            Assert.Equal(RecordReadStatus.Read, page.Status);
            Assert.Equal(ReaderCloseStatus.Retired,
                reader.Close(arrangement.Cut(), CancellationToken.None).Status);
            return page.Facts;
        }

        //◆ Scope:        Positively hold lazy Evidence acquisition with a real oplock while ordinary Commands appends
        //◆               progress.
        [Fact]
        public void Open_KeepsCommandsAndEvidenceIndependentWhenEvidenceIoIsHeld()
        {
            using (var arrangement = new BoxArrangement("evidence-held"))
            {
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

                long evidenceBytes = authored.Evidence.End;
                arrangement.HoldNativeOpen(SoleFileOfLength(arrangement.RootPath, evidenceBytes));

                ExecutionFactsOffer held = arrangement.Offer();
                RecordOpenAnswer opened = held.Control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, opened.Status);
                Assert.Equal("meaning-evidence-held", opened.Activation.MeaningDigest);
                Assert.Null(opened.Evidence);

                FactWriteAnswer heldSample = null;
                Task holding = arrangement.Begin(() => heldSample = held.Capture.RecordSample(
                    MinimalSample("tick-held", arrangement.Observed(71100001L)), arrangement.Cut(),
                    CancellationToken.None));
                arrangement.WaitNativeBreak();
                Assert.True(arrangement.StillOutstanding(holding), "the held Evidence operation already returned");

                //◆ Meaning:
                //◆   From:       A real native break with the activity still pending.
                //◆   Warrants:   The first Evidence operation occupies its slot. A second same-stream ask must refuse.
                FactWriteAnswer second = held.Capture.RecordSample(
                    MinimalSample("tick-second", arrangement.Observed(71100002L)), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, second.Status);
                Assert.Equal(RecordFault.Busy, second.Fault);

                //◆ Invariant:    The independent Commands slot continues to acknowledge real appends during the hold.
                CommandWriteAnswer firstAdmission = held.Commands.Admit(arrangement.Admission("adm-held-1", 1L),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, firstAdmission.Write.Status);
                CommandWriteAnswer nextAdmission = held.Commands.Admit(arrangement.Admission("adm-held-2", 2L),
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, nextAdmission.Write.Status);
                Assert.True(nextAdmission.Write.Prefix.End > firstAdmission.Write.Prefix.End);
                Assert.False(holding.IsCompleted, "the held Evidence operation returned before the hold was released");

                arrangement.ReleaseNativeHold();
                arrangement.Join(holding);
                Assert.Equal(FactWriteStatus.Committed, heldSample.Status);
                Assert.Equal(RecordStream.Evidence, heldSample.Prefix.Stream);
                Assert.True(heldSample.Prefix.End > evidenceBytes);

                SourceRead after = held.Read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, after.Status);
                Assert.Equal(heldSample.Prefix.End, after.Evidence.End);
                Assert.Equal(RecordReadStatus.Read, held.Read.OpenEvidence(arrangement.Root, after.Evidence,
                    out IEvidenceFactReader evidenceReader, out _, out _, arrangement.Cut(), CancellationToken.None));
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

        //◆ Scope:        Hold acquiring Commands and Evidence opens separately. Check Close remains owed and cannot
        //◆               release Commands exclusion before Evidence ends.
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

                RecordCloseAnswer quiescent = arrangement.Offer().Control.Close(arrangement.Cut(),
                    CancellationToken.None);
                Assert.True(quiescent.CommandsClosed && quiescent.EvidenceClosed);
                Assert.Equal(RecordFault.None, quiescent.Fault);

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

                arrangement.ReleaseNativeHold();
                arrangement.Join(opening);
                Assert.Equal(RecordOpenStatus.Opened, acquired.Status);
                Assert.Equal("meaning-close-owed", acquired.Activation.MeaningDigest);
                Assert.Equal(FactWriteStatus.Committed, subject.Commands.Admit(
                    arrangement.Admission("adm-close-owed", 1L), arrangement.Cut(),
                    CancellationToken.None).Write.Status);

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

                //◆ Invariant:    The competing Commands writer remains blocked while native Evidence custody is still
                //◆               held.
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

        //◆ Scope:        Observe actual Close and reopen before checking accepted activation convergence.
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

                RecordCloseAnswer releasedByOwner = owner.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(releasedByOwner.CommandsClosed && releasedByOwner.EvidenceClosed);

                ExecutionFactsOffer successor = arrangement.Offer();
                RecordOpenAnswer reopened = successor.Control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, reopened.Status);
                Assert.Equal("meaning-verified-end", reopened.Activation.MeaningDigest);
                Assert.Equal(3L, reopened.Commands.LastSequence);

                ActivationSnapshot retryIdentical = arrangement.Snapshot(meaningDigest: "meaning-verified-end");
                Assert.NotSame(original, retryIdentical);
                FactWriteAnswer retried = successor.Commands.Activate(retryIdentical, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Existing, retried.Status);
                Assert.Equal(reopened.Commands.End, retried.Prefix.End);

                FactWriteAnswer changed = successor.Commands.Activate(
                    arrangement.Snapshot(meaningDigest: "meaning-changed-after-reopen"), arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, changed.Status);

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

        //◆ Scope:        Mutate a byte inside a complete acknowledged frame. Both live and recovery must preserve the
        //◆               damaged extent.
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

                long inside = afterActivation + (afterAdmission - afterActivation) / 2;
                FlipByte(commandsPath, inside);

                ExecutionFactsOffer live = arrangement.Offer();
                RecordOpenAnswer liveOpen = live.Control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Refused, liveOpen.Status);
                Assert.Equal(RecordFault.Corrupt, liveOpen.Fault);
                Assert.Null(liveOpen.Activation);
                Assert.Equal(healthyLength, new FileInfo(commandsPath).Length);

                ExecutionFactsOffer recovery = arrangement.Offer();
                RecordOpenAnswer recoveryOpen = recovery.Control.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Refused, recoveryOpen.Status);
                Assert.Equal(RecordFault.Corrupt, recoveryOpen.Fault);
                Assert.Equal(healthyLength, new FileInfo(commandsPath).Length);

                ExecutionBinding neighbour = arrangement.Bind("undamaged");
                ExecutionFactsOffer other = arrangement.Offer();
                Assert.Equal(RecordOpenStatus.Opened, other.Control.Open(neighbour, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                RecordCloseAnswer otherClosed = other.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(otherClosed.CommandsClosed && otherClosed.EvidenceClosed);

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

        //◆ Scope:
        //◆   Owns:       Inject actual torn bytes and establish an exclusive recovery repair of only that tail.
        //◆   Excludes:   The timing of a terminated writer.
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

                ExecutionFactsOffer contender = arrangement.Offer();
                RecordOpenAnswer busyRecovery = contender.Control.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Busy, busyRecovery.Status);
                Assert.Equal(RecordFault.Busy, busyRecovery.Fault);

                RecordCloseAnswer closed = owner.Control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(closed.CommandsClosed && closed.EvidenceClosed);

                string commandsPath = SoleFileOfLength(arrangement.RootPath, fullEnd);
                byte[] healthy = File.ReadAllBytes(commandsPath);

                //◆ Invariant:    The injected byte range ends inside a real later frame while preserving the known
                //◆               accepted prefix.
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

                ExecutionFactsOffer recovery = arrangement.Offer();
                RecordOpenAnswer repaired = recovery.Control.Open(arrangement.Binding, RecordOpenPurpose.Recovery,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordOpenStatus.Opened, repaired.Status);
                Assert.Equal(RecordFault.None, repaired.Fault);
                Assert.Equal(trustedEnd, repaired.Commands.End);
                Assert.Equal(2L, repaired.Commands.LastSequence);
                Assert.Equal("meaning-torn", repaired.Activation.MeaningDigest);
                Assert.Equal(trustedEnd, new FileInfo(commandsPath).Length);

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

        //◆ Scope:        Hold a real native Evidence open, advance the original logical cut, then observe the answer
        //◆               and exact retained bytes after release.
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

                FactWriteAnswer meanwhile = subject.Capture.RecordSample(
                    MinimalSample("tick-meanwhile", arrangement.Observed(73300002L)),
                    arrangement.ScheduledCut(TimeSpan.FromMinutes(2)), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, meanwhile.Status);
                Assert.Equal(RecordFault.Busy, meanwhile.Fault);

                //◆ Invariant:    Spend the original budget while the open is positively still in flight.
                arrangement.Advance(TimeSpan.FromMinutes(3));
                Assert.False(holding.IsCompleted, "the held Evidence acquisition returned before the release");
                arrangement.ReleaseNativeHold();
                arrangement.Join(holding);

                Assert.Equal(FactWriteStatus.Expired, late.Status);
                Assert.Equal(RecordFault.None, late.Fault);
                Assert.Null(late.Prefix);

                Assert.Equal(fixedEvidenceEnd, new FileInfo(evidencePath).Length);

                FactWriteAnswer committed = subject.Capture.RecordSample(
                    MinimalSample("tick-after-late", arrangement.Observed(73300003L)),
                    arrangement.ScheduledCut(TimeSpan.FromMinutes(2)), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, committed.Status);
                Assert.True(committed.Prefix.End > fixedEvidenceEnd);
                Assert.Equal(FactWriteStatus.Committed, subject.Commands.Admit(
                    arrangement.Admission("adm-after-late", 1L),
                    arrangement.ScheduledCut(TimeSpan.FromMinutes(2)), CancellationToken.None).Write.Status);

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

        //◆ Scope:        Discriminate process birth and command attribution even when PID or ordinal coincides.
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

                Assert.Equal(FactWriteStatus.Existing, offer.Commands.RecordLifecycle(
                    BoundaryFact("boundary-1", 9931, firstBirth, "runtime-host", arrangement.Observed(81100000L)),
                    null, arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(afterRecorded, new FileInfo(SoleFileOfLength(arrangement.RootPath, afterRecorded))
                    .Length);

                DateTimeOffset secondBirth = arrangement.Moment(9);
                FactWriteAnswer conflicting = offer.Commands.RecordLifecycle(
                    BoundaryFact("boundary-1", 9931, secondBirth, "runtime-host", arrangement.Observed(81100001L)),
                    null, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Conflict, conflicting.Status);
                Assert.Equal(afterRecorded, new FileInfo(SoleFileOfLength(arrangement.RootPath, afterRecorded))
                    .Length);

                var unattributed = new CommandReference(arrangement.Binding.ExecutionId, "adm-never-admitted", 1L);
                FactWriteAnswer foreignCommand = offer.Commands.RecordLifecycle(
                    BoundaryFact("boundary-2", 7000, arrangement.Moment(2), "runner", arrangement.Observed(81100002L),
                        unattributed), null, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, foreignCommand.Status);
                Assert.Equal(RecordFault.PrerequisiteMissing, foreignCommand.Fault);
                Assert.Equal(afterRecorded, new FileInfo(SoleFileOfLength(arrangement.RootPath, afterRecorded))
                    .Length);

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

                FactWriteAnswer healthyBinding = offer.Commands.RecordLifecycle(
                    BoundaryFact("boundary-3", 8100, arrangement.Moment(4), "runner", arrangement.Observed(81100003L),
                        admitted.Reference), null, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, healthyBinding.Status);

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

        //◆ Invariant:    Flip one byte in place so the damage control preserves the file's length.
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
