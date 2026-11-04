//◆ Proves native writer exclusion across a lost acquisition answer and a retired writer's later append.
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

        //◆ Reach an actual native Commands acquisition, held inside the kernel by a real oplock, and lose its answer:
        //◆  the caller withdraws while that open is held. The returned handle is released as the operation's own
        //◆  cleanup, the withdrawal stays the one answer, and the lost reply grants no writer authority. The same
        //◆  course reconciles with nothing owed, a healthy contender then acquires and appends, and once that writer
        //◆  has actually retired it cannot append again.
        //◇ A held write on an already open handle needs a production fault hook, so the open is the native witness.
        //◇ A lapsed cut reaches the same check after the late return as this withdrawal does.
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

                //◆ The exact source is the one file of the published prefix's own length under this case's owned
                //◆  root, never a file name; a real oplock is granted only while no other handle holds it.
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

                        //◆ The semantic rendezvous: that unreturned acquisition still occupies this course's Commands
                        //◆  slot, so an append beside it is refused Busy. This attributes the kernel's hold to it.
                        CommandWriteAnswer beside = subject.Commands.Admit(
                            course.Admission("adm-beside", 2L, BrowserReadKind.TextContent), course.Cut(),
                            CancellationToken.None);
                        Assert.Equal(FactWriteStatus.Refused, beside.Write.Status);
                        Assert.Equal(RecordFault.Busy, beside.Write.Fault);

                        //◆ The caller withdraws while its native open is still inside the kernel, then it returns.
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

                //◆ The withdrawal is the one answer, with no fault from releasing the handle it acquired late, and
                //◆  nothing acquired is handed back: no prefix and no activation.
                Assert.Equal(RecordOpenStatus.Cancelled, lost.Status);
                Assert.Equal(RecordFault.None, lost.Fault);
                Assert.Null(lost.Commands);
                Assert.Null(lost.Activation);

                //◆ A lost reply grants no writer authority: this course refuses an append and no byte lands.
                CommandWriteAnswer unopened = subject.Commands.Admit(
                    course.Admission("adm-after-lost", 2L, BrowserReadKind.TextContent), course.Cut(),
                    CancellationToken.None);
                Assert.Equal(FactWriteStatus.Refused, unopened.Write.Status);
                Assert.Equal(RecordFault.Closed, unopened.Write.Fault);
                Assert.Equal(accepted, new FileInfo(commandsPath).Length);

                //◆ The same owned course reconciles with nothing owed: the late handle was never its custody.
                RecordCloseAnswer reconciled = subject.Control.Close(course.Cut(), CancellationToken.None);
                Assert.True(reconciled.CommandsClosed && reconciled.EvidenceClosed);
                Assert.Equal(RecordFault.None, reconciled.Fault);

                //◆ The release is observed by the real exclusion itself: a contender acquires the same file, recovers
                //◆  every accepted fact and appends a new one, which a handle still held by anyone would refuse Busy.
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

                //◆ After its actual release that writer cannot append again, and the source keeps exactly its bytes.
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
