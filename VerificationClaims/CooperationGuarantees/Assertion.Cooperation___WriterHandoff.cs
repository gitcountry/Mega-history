//◆ Scope: Proves native writer exclusion across a lost acquisition answer and a retired writer's later append.
//◆ Best-known arts: causal resource rendezvous; real-owner integration.
//◇ Minimal sufficiency: One Commands lifetime replaces grant epochs and a separate authority ledger.
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.Tests.TestFacilities.Controls_FileOplocks;
using Xunit;

namespace Mega.Tests.CooperationGuarantees
{
    public sealed class WriterHandoffCooperationTest
    {
        private static readonly TimeSpan NativeBreakBound = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan NativeQuiet = TimeSpan.FromMilliseconds(500);
        private static readonly TimeSpan ActivityJoinBound = TimeSpan.FromSeconds(120);

        //◆ Scope:        Uses a real file oplock to hold native Commands acquisition past the caller’s withdrawal.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold the native open.
        //◇   Because:    An already-open write would need a production fault hook.
        [Fact]
        public void WriterHandoff_LostAcquisitionAnswerHoldsNoExclusionAndARetiredWriterCannotAppend()
        {
            new ReadSelectionRecordCourse("writer-handoff").Run(course =>
            {
                ExecutionFactsOffer author = course.Records();
                Assert.Equal(RecordOpenStatus.Opened, course.Open(author).Status);
                Assert.Equal(FactWriteStatus.Committed, author.Commands.Activate(course.Activation(), course.Cut(),
                    CancellationToken.None).Status);
                CommandWriteAnswer authored = author.Commands.Admit(
                    course.Admission("adm-before", 1L, BrowserReadKind.TextContent), course.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, authored.Write.Status);
                RecordCloseAnswer authorClosed = author.Control.Close(course.Cut(), CancellationToken.None);
                Assert.True(authorClosed.CommandsClosed && authorClosed.EvidenceClosed);

                long accepted = authored.Write.Prefix.End;
                string commandsPath = Assert.Single(Directory.GetFiles(course.RootPath, "*",
                    SearchOption.AllDirectories).Where(path => new FileInfo(path).Length == accepted));

                ExecutionFactsOffer subject = course.Records();
                RecordOpenAnswer lost = null;
                Task opening = null;
                using (var withdrawn = new CancellationTokenSource())
                using (FileOpenOplock hold = FileOpenOplock.Open(commandsPath))
                {
                    try
                    {
                        opening = Task.Factory.StartNew(() => lost = subject.Control.Open(course.Binding,
                            RecordOpenPurpose.Live, course.Cut(), withdrawn.Token), TaskCreationOptions.LongRunning);
                        Assert.True(hold.WaitBreak(NativeBreakBound), "no real open reached " + commandsPath);
                        Assert.False(opening.Wait(NativeQuiet), "the held Commands open already returned");

                        //◆ BoundInference:
                        //◆   From:       The positively observed kernel-held open.
                        //◆   Warrants:   The unreturned acquisition occupies the Commands reservation.
                        CommandWriteAnswer beside = subject.Commands.Admit(
                            course.Admission("adm-beside", 2L, BrowserReadKind.TextContent), course.Cut(),
                            CancellationToken.None);
                        Assert.Equal(FactWriteStatus.Refused, beside.Write.Status);
                        Assert.Equal(RecordFault.Busy, beside.Write.Fault);

                        withdrawn.Cancel();
                        hold.Close();
                        Assert.True(opening.Wait(ActivityJoinBound), "the released Commands open did not return");
                    }
                    finally
                    {
                        hold.Close();
                        if (opening != null) opening.Wait(ActivityJoinBound);
                    }
                }

                Assert.Equal(RecordOpenStatus.Cancelled, lost.Status);
                Assert.Equal(RecordFault.None, lost.Fault);
                Assert.Null(lost.Commands);
                Assert.Null(lost.Activation);

                //◆ Invariant:    A lost acquisition reply grants no writer authority. The append returns
                //◆               Closed, and the Commands length is unchanged.
                CommandWriteAnswer unopened = subject.Commands.Admit(
                    course.Admission("adm-after-lost", 2L, BrowserReadKind.TextContent), course.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, unopened.Write.Status);
                Assert.Equal(RecordFault.Closed, unopened.Write.Fault);
                Assert.Equal(accepted, new FileInfo(commandsPath).Length);

                RecordCloseAnswer reconciled = subject.Control.Close(course.Cut(), CancellationToken.None);
                Assert.True(reconciled.CommandsClosed && reconciled.EvidenceClosed);
                Assert.Equal(RecordFault.None, reconciled.Fault);

                //◆ BoundInference:
                //◆   From:       A separate contender acquiring the same Commands file.
                //◆   Warrants:   The real exclusion was released. The lost reply alone cannot establish release.
                ExecutionFactsOffer contender = course.Records();
                RecordOpenAnswer acquired = course.Open(contender);
                Assert.Equal(RecordOpenStatus.Opened, acquired.Status);
                Assert.Equal("meaning-coop", acquired.Activation.MeaningDigest);
                Assert.Equal(2L, acquired.Commands.LastSequence);
                CommandWriteAnswer progressed = contender.Commands.Admit(
                    course.Admission("adm-contender", 2L, BrowserReadKind.TextContent), course.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, progressed.Write.Status);
                Assert.Equal(3L, progressed.Write.Prefix.LastSequence);
                RecordCloseAnswer retired = contender.Control.Close(course.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed && retired.EvidenceClosed);
                Assert.Equal(RecordFault.None, retired.Fault);

                //◆ BoundInference:
                //◆   From:       The retired writer's Closed refusal and the unchanged Commands length.
                //◆   Warrants:   The stale request did not extend Commands.
                //◆   LeavesOpen: Whether same-length source bytes changed.
                long released = progressed.Write.Prefix.End;
                CommandWriteAnswer stale = contender.Commands.Admit(
                    course.Admission("adm-stale", 3L, BrowserReadKind.TextContent), course.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, stale.Write.Status);
                Assert.Equal(RecordFault.Closed, stale.Write.Fault);
                Assert.Equal(released, new FileInfo(commandsPath).Length);
            });
        }
    }
}
