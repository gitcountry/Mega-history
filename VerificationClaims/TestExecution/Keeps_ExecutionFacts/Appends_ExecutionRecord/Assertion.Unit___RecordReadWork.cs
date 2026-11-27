//◆ Scope: Verify bounded activation discovery and forward-only Record cursor reads.
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Xunit;

namespace Mega.Tests.TestExecution.Keeps_ExecutionFacts.Appends_ExecutionRecord
{
    public sealed class RecordReadWorkTest
    {
        //◆ Scope:
        //◆   Covers:     The recovery dispatch read authenticates the execution and host without walking later rows.
        //◆   Excludes:   Whole Commands discovery for Review and runtime consumers.
        [Fact]
        public void DispatchActivation_ReadsTheAuthenticatedHeadAndActivationOnly()
        {
            var arrangement = new RecordCourseArrangement("dispatch-activation");
            arrangement.Run(() =>
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl control, out IRecordCommands commands,
                    out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                var activation = arrangement.Activation("dispatch-host");
                Assert.Equal(FactWriteStatus.Committed, commands.Activate(activation, arrangement.Cut(),
                    CancellationToken.None).Status);
                long activationEnd = new FileInfo(arrangement.CommandsPath).Length;
                for (int i = 1; i <= 25; i++)
                {
                    CommandAdmission admission = arrangement.Admission("adm-" + i, i, "#command-" + i);
                    Assert.Equal(FactWriteStatus.Committed, commands.Admit(admission, arrangement.Cut(),
                        CancellationToken.None).Write.Status);
                    Assert.Equal(IssueStatus.FreshIssued, commands.Issue(admission.Reference,
                        arrangement.Operation("#command-" + i), "attempt-" + i, EffectReason.First,
                        "first", arrangement.Cut(), CancellationToken.None).Status);
                    Assert.Equal(FactWriteStatus.Committed, commands.RecordResult(admission.Reference,
                        "attempt-" + i, arrangement.Succeeded("provider-ok"), ContinuationKind.Continue, 0,
                        null, arrangement.Cut(), CancellationToken.None).Write.Status);
                }
                Assert.True(new FileInfo(arrangement.CommandsPath).Length > activationEnd * 5);
                ports.ForgetReads();
                ActivationRead found = read.DiscoverFirstActivation(arrangement.Root, arrangement.ExecutionId,
                    arrangement.Cut(), CancellationToken.None);

                Assert.Equal(RecordReadStatus.Read, found.Status);
                Assert.Equal(RecordFault.None, found.Fault);
                Assert.Equal(activation.Host.Pid, found.Activation.Host.Pid);
                Assert.Equal(activation.Host.StartTime, found.Activation.Host.StartTime);
                Assert.Equal(activation.Host.Role, found.Activation.Host.Role);
                Assert.Equal(activation.Binding.ExecutionId, found.Activation.Binding.ExecutionId);
                long bytes = 0;
                foreach (ObservedRead range in ports.Reads)
                {
                    Assert.Equal(bytes, range.Offset);
                    bytes += range.Returned;
                }
                Assert.Equal(activationEnd, bytes);
                Assert.Empty(ports.EvidenceReads);
                Assert.Null(found.Commands);
                Assert.Null(found.AcceptedTerminal);
                Assert.True(control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);
            });
        }

        [Fact]
        public void FirstActivation_DistinguishesDamagedActivationFromLaterRecordDamage()
        {
            var arrangement = new RecordCourseArrangement("dispatch-damaged-tail");
            arrangement.Run(() =>
            {
                arrangement.Course(out IRecordControl control, out IRecordCommands commands, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                var activation = arrangement.Activation("dispatch-damaged");
                Assert.Equal(FactWriteStatus.Committed, commands.Activate(activation, arrangement.Cut(), CancellationToken.None).Status);
                long activationEnd = new FileInfo(arrangement.CommandsPath).Length;
                Assert.Equal(FactWriteStatus.Committed, commands.Admit(arrangement.Admission("adm-1", 1, "#after"),
                    arrangement.Cut(), CancellationToken.None).Write.Status);
                Assert.True(control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);

                long afterActivation = new FileInfo(arrangement.CommandsPath).Length - 1;
                FlipByte(arrangement.CommandsPath, afterActivation);
                ActivationRead first = read.DiscoverFirstActivation(arrangement.Root, arrangement.ExecutionId,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, first.Status);
                Assert.Equal(RecordFault.None, first.Fault);
                Assert.Equal(activation.Host.Pid, first.Activation.Host.Pid);
                Assert.Null(first.Commands);
                ActivationRead extent = read.DiscoverActivation(arrangement.Root, arrangement.ExecutionId,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Unavailable, extent.Status);
                Assert.Equal(RecordFault.Corrupt, extent.Fault);
                Assert.Null(extent.Activation);

                FlipByte(arrangement.CommandsPath, afterActivation);
                FlipByte(arrangement.CommandsPath, activationEnd - 1);
                first = read.DiscoverFirstActivation(arrangement.Root, arrangement.ExecutionId, arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.Unavailable, first.Status);
                Assert.Equal(RecordFault.Corrupt, first.Fault);
                Assert.Null(first.Activation);
            });
        }

        private static void FlipByte(string path, long offset)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite))
            {
                stream.Position = offset;
                int original = stream.ReadByte();
                stream.Position = offset;
                stream.WriteByte((byte)(original ^ 1));
            }
        }

        [Fact]
        public void FirstActivation_PreservesReadExpiryAndCancellationOnBothFrames()
        {
            var arrangement = new RecordCourseArrangement("dispatch-cut");
            arrangement.Run(() =>
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl control, out IRecordCommands commands,
                    out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                ActivationRead empty = read.DiscoverFirstActivation(arrangement.Root, arrangement.ExecutionId,
                    arrangement.Cut(), CancellationToken.None);
                Assert.Equal(RecordReadStatus.NoActivation, empty.Status);
                Assert.Null(empty.Commands);
                Assert.Equal(FactWriteStatus.Committed, commands.Activate(arrangement.Activation("dispatch-cut"),
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.True(control.Close(arrangement.Cut(), CancellationToken.None).CommandsClosed);
                ports.ForgetReads();
                Assert.Equal(RecordReadStatus.Read, read.DiscoverFirstActivation(arrangement.Root, arrangement.ExecutionId,
                    arrangement.Cut(), CancellationToken.None).Status);
                var offsets = new List<long>();
                foreach (ObservedRead observed in ports.Reads) offsets.Add(observed.Offset);
                Assert.Equal(4, offsets.Count);

                foreach (long offset in offsets)
                {
                    ports.ExpireReadAt(RecordStream.Commands, offset);
                    Assert.Equal(RecordReadStatus.Expired, read.DiscoverFirstActivation(arrangement.Root, arrangement.ExecutionId,
                        arrangement.Cut(), CancellationToken.None).Status);
                    ports.CancelReadAt(RecordStream.Commands, offset);
                    Assert.Equal(RecordReadStatus.Cancelled, read.DiscoverFirstActivation(arrangement.Root, arrangement.ExecutionId,
                        arrangement.Cut(), CancellationToken.None).Status);
                }
                using (new FileStream(arrangement.CommandsPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
            });
        }

        //◆ Scope:
        //◆   Covers:     Measure ReadAt byte ranges through the opened Commands cursor across multiple pages.
        //◆   Excludes:   ReadSources and fixed-prefix authentication during OpenCommands.
        [Fact]
        public void ReadNext_DeliversEachAuthenticatedPrefixByteOnceAcrossManyCommandFacts()
        {
            var arrangement = new RecordCourseArrangement("read-work");
            arrangement.Run(() =>
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl control, out IRecordCommands commands,
                    out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-work"), arrangement.Cut(),
                    CancellationToken.None);
                const int Commands = 40;
                for (int i = 1; i <= Commands; i++)
                {
                    CommandAdmission admission = arrangement.Admission("adm-" + i.ToString(), i, "#f" + i.ToString());
                    Assert.Equal(FactWriteStatus.Committed, commands.Admit(admission, arrangement.Cut(),
                        CancellationToken.None).Write.Status);
                    Assert.Equal(IssueStatus.FreshIssued, commands.Issue(admission.Reference,
                        arrangement.Operation("#f" + i.ToString()), "attempt-" + i.ToString(), EffectReason.First,
                        "first", arrangement.Cut(), CancellationToken.None).Status);
                    Assert.Equal(FactWriteStatus.Committed, commands.RecordResult(admission.Reference,
                        "attempt-" + i.ToString(), arrangement.Succeeded("provider-ok"), ContinuationKind.Continue, 0,
                        null, arrangement.Cut(), CancellationToken.None).Write.Status);
                }

                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal(3L * Commands + 1L, sources.Commands.LastSequence);
                Assert.Equal(new FileInfo(arrangement.CommandsPath).Length, sources.Commands.End);

                Assert.Equal(RecordReadStatus.Read, read.OpenCommands(arrangement.Root, sources.Commands,
                    out ICommandFactReader reader, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                ports.ForgetReads();

                int delivered = 0;
                int pages = 0;
                long nextSequence = 1L;
                while (true)
                {
                    CommandPage page = reader.ReadNext(7, 64 * 1024, arrangement.Cut(), CancellationToken.None);
                    Assert.Equal(RecordFault.None, page.Fault);
                    if (page.Status == RecordReadStatus.End)
                    {
                        Assert.Empty(page.Facts);
                        break;
                    }
                    Assert.Equal(RecordReadStatus.Read, page.Status);
                    Assert.NotEmpty(page.Facts);
                    for (int i = 0; i < page.Facts.Length; i++)
                    {
                        Assert.Equal(nextSequence, page.Facts[i].Sequence);
                        nextSequence++;
                    }
                    Assert.Equal(nextSequence, page.NextSequence);
                    delivered = delivered + page.Facts.Length;
                    pages++;
                    Assert.True(pages <= 3 * Commands + 2, "paging did not advance");
                }
                Assert.Equal(3 * Commands + 1, delivered);
                Assert.True(pages > 10, "expected many bounded pages, saw " + pages.ToString());

                IReadOnlyList<ObservedRead> reads = ports.Reads;
                Assert.NotEmpty(reads);
                long cumulative = 0;
                long previousOffset = -1;
                for (int i = 0; i < reads.Count; i++)
                {
                    ObservedRead crossing = reads[i];
                    Assert.True(crossing.Offset >= previousOffset,
                        "read offset went backwards at " + i.ToString() + ": " + crossing.Offset.ToString()
                        + " after " + previousOffset.ToString());
                    previousOffset = crossing.Offset;
                    Assert.True(crossing.Offset + crossing.Returned <= sources.Commands.End,
                        "read ran past the bound prefix at " + i.ToString());
                    cumulative = cumulative + crossing.Returned;
                }
                //◆ Invariant:    The sum of returned bytes is the bound prefix extent. Genesis replay per page would
                //◆               exceed it.
                Assert.Equal(sources.Commands.End, cumulative);

                Assert.Equal(ReaderCloseStatus.Retired, reader.Close(arrangement.Cut(), CancellationToken.None).Status);
                RecordCloseAnswer retired = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed && retired.EvidenceClosed);
            });
        }

        //◆ Scope:
        //◆   Covers:     Measure ReadAt ranges through the opened Evidence cursor over mixed facts and dense windows.
        //◆   Excludes:   The authentication work before this cursor is opened.
        [Fact]
        public void ReadNext_UsesLinearForwardFileWorkAcrossManyEvidenceWindows()
        {
            var arrangement = new RecordCourseArrangement("evidence-read-work");
            arrangement.Run(() =>
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                arrangement.InstrumentedCourse(ports, out IRecordControl control, out IRecordCommands commands,
                    out IRecordCapture capture, out IRecordRead read);
                Assert.Equal(RecordOpenStatus.Opened, control.Open(arrangement.Binding, RecordOpenPurpose.Live,
                    arrangement.Cut(), CancellationToken.None).Status);
                commands.Activate(arrangement.Activation("meaning-window-work"), arrangement.Cut(),
                    CancellationToken.None);

                const int Windows = 12;
                const int FramesPerWindow = 20;
                const int Stills = 6;
                const int Samples = 8;
                const int Gaps = 5;
                CommandAdmission admission = arrangement.Admission("adm-80", 1L, "#capture");
                Assert.Equal(FactWriteStatus.Committed, commands.Admit(admission, arrangement.Cut(),
                    CancellationToken.None).Write.Status);

                var windowIds = new string[Windows];
                var stillIds = new string[Stills];
                var gapIds = new string[Gaps];
                for (int i = 0; i < Windows; i++)
                {
                    windowIds[i] = "window-" + i.ToString();
                    Assert.Equal(FactWriteStatus.Committed, capture.RecordWindow(
                        arrangement.Window(windowIds[i], admission.Reference, FramesPerWindow), arrangement.Cut(),
                        CancellationToken.None).Status);
                    if (i < Stills)
                    {
                        stillIds[i] = "still-" + i.ToString();
                        Assert.Equal(FactWriteStatus.Committed, capture.RecordStill(
                            arrangement.Still(stillIds[i], admission.Reference), arrangement.Cut(),
                            CancellationToken.None).Status);
                    }
                    if (i < Samples)
                        Assert.Equal(FactWriteStatus.Committed, capture.RecordSample(
                            arrangement.Sample("tick-" + i.ToString(), 20.5 + i), arrangement.Cut(),
                            CancellationToken.None).Status);
                    if (i < Gaps)
                    {
                        gapIds[i] = "gap-" + i.ToString();
                        Assert.Equal(FactWriteStatus.Committed, capture.RecordGap(
                            arrangement.Gap(gapIds[i], GapKind.Missing, "dropped interval " + i.ToString(),
                                admission.Reference), arrangement.Cut(), CancellationToken.None).Status);
                    }
                }
                FactWriteAnswer closed = capture.CloseCapture(arrangement.Closure("capture-work",
                    ImmutableArray.Create(windowIds), ImmutableArray.Create(stillIds),
                    ImmutableArray.Create(gapIds)), arrangement.Cut(), CancellationToken.None);
                Assert.Equal(FactWriteStatus.Committed, closed.Status);

                const int Facts = Windows + Stills + Samples + Gaps + 1;
                Assert.Equal((long)Facts, closed.Prefix.LastSequence);
                //◆ Invariant:    One append per accepted fact plus the head rejects a rewrite or duplicate frame.
                Assert.Equal(Facts + 1, ports.EvidenceAppends);

                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal((long)Facts, sources.Evidence.LastSequence);
                Assert.Equal(new FileInfo(arrangement.EvidencePath).Length, sources.Evidence.End);

                Assert.Equal(RecordReadStatus.Read, read.OpenEvidence(arrangement.Root, sources.Evidence,
                    out IEvidenceFactReader reader, out _, out _, arrangement.Cut(), CancellationToken.None));
                arrangement.Retain(reader);
                ports.ForgetReads();

                int delivered = 0;
                int pages = 0;
                int windowsSeen = 0;
                int framesSeen = 0;
                long nextSequence = 1L;
                while (true)
                {
                    EvidencePage page = reader.ReadNext(5, 64 * 1024, arrangement.Cut(), CancellationToken.None);
                    Assert.Equal(RecordFault.None, page.Fault);
                    if (page.Status == RecordReadStatus.End)
                    {
                        Assert.Empty(page.Facts);
                        break;
                    }
                    Assert.Equal(RecordReadStatus.Read, page.Status);
                    Assert.NotEmpty(page.Facts);
                    for (int i = 0; i < page.Facts.Length; i++)
                    {
                        RecordedEvidence fact = page.Facts[i];
                        Assert.Equal(nextSequence, fact.Sequence);
                        nextSequence++;
                        if (fact.Kind != EvidenceFactKind.Window) continue;
                        windowsSeen++;
                        Assert.Equal(FramesPerWindow, fact.Window.Frames.Length);
                        framesSeen = framesSeen + fact.Window.Frames.Length;
                    }
                    Assert.Equal(nextSequence, page.NextSequence);
                    delivered = delivered + page.Facts.Length;
                    pages++;
                    Assert.True(pages <= Facts + 1, "paging did not advance");
                }
                Assert.Equal(Facts, delivered);
                Assert.Equal(Windows, windowsSeen);
                Assert.Equal(Windows * FramesPerWindow, framesSeen);
                Assert.True(pages > 3, "expected many bounded pages, saw " + pages.ToString());

                IReadOnlyList<ObservedRead> reads = ports.EvidenceReads;
                Assert.NotEmpty(reads);
                long cumulative = 0;
                long previousOffset = -1;
                for (int i = 0; i < reads.Count; i++)
                {
                    ObservedRead crossing = reads[i];
                    Assert.True(crossing.Offset >= previousOffset,
                        "read offset went backwards at " + i.ToString() + ": " + crossing.Offset.ToString()
                        + " after " + previousOffset.ToString());
                    previousOffset = crossing.Offset;
                    Assert.True(crossing.Offset + crossing.Returned <= sources.Evidence.End,
                        "read ran past the bound prefix at " + i.ToString());
                    cumulative = cumulative + crossing.Returned;
                }
                Assert.Equal(sources.Evidence.End, cumulative);
                //◆ Invariant:    Serving the opened Evidence cursor reads no Commands bytes.
                Assert.Empty(ports.Reads);

                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
                RecordCloseAnswer retired = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed);
                Assert.True(retired.EvidenceClosed);
                Assert.Equal(RecordFault.None, retired.Fault);
            });
        }
    }
}
