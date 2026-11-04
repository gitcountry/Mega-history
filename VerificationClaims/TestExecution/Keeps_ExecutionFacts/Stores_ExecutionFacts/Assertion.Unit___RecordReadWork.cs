//◆ Proves forward reading delivers each authenticated prefix byte once, by measuring the actual read ranges.
//◆ Best-known arts: counted-work testing through the real port; dependency inversion; independent cost oracle.
//◇ Minimal sufficiency: observing the unit's own received file port replaces a production counter or benchmark.
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Xunit;

namespace Mega.Tests.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts
{
    public sealed class RecordReadWorkTest
    {
        //◆ Page through many accepted command facts and measure the actual IRecordFile.ReadAt traffic: offsets never
        //◆ go backwards, every range stays inside the bound prefix, and the cumulative delivered bytes equal that
        //◆ prefix exactly, so no byte is read twice across the whole paging sequence.
        //◇ A request count cannot detect an internal rescan: reopening at offset zero on each page can keep the same
        //◇ count. Byte ranges and an exact cumulative total do detect it, which is why this is the oracle.
        //◆ Physical read cost remains a separate selected course; Evidence windows and many-window paging are the
        //◆ second Fact below.
        [Fact]
        public void ReadNext_DeliversEachAuthenticatedPrefixByteOnceAcrossManyCommandFacts()
        {
            using (var arrangement = new RecordCourseArrangement("read-work"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                IRecordControl control;
                IRecordCommands commands;
                IRecordRead read;
                arrangement.InstrumentedCourse(ports, out control, out commands, out read);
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
                //◆ The bound prefix is the whole authenticated Commands stream, independently confirmed against the
                //◆ file the writer actually produced.
                Assert.Equal(new FileInfo(arrangement.CommandsPath).Length, sources.Commands.End);

                ICommandFactReader reader;
                Assert.Equal(RecordReadStatus.Read, read.OpenCommands(arrangement.Root, sources.Commands, out reader,
                    arrangement.Cut(), CancellationToken.None));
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
                //◆ Several pages, so the oracle really covers continuation and not one whole-stream read.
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
                //◆ Exactly the prefix: the reader took each frame's head once and its payload and digest once, so a
                //◆ repeated pass or a rescan from the genesis would exceed this total even at the same request count.
                Assert.Equal(sources.Commands.End, cumulative);

                Assert.Equal(ReaderCloseStatus.Retired, reader.Close(arrangement.Cut(), CancellationToken.None).Status);
                RecordCloseAnswer retired = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed && retired.EvidenceClosed);
            }
        }

        //◆ The same byte-range oracle across many Evidence windows with dense frames, mixed with stills, samples and
        //◆ gaps on the one Evidence stream: offsets never go backwards, every range stays inside the bound prefix,
        //◆ and the cumulative delivered bytes equal that prefix exactly, so reading many windows costs one forward
        //◆ pass over the accepted bytes rather than a reopen and rehash per window.
        //◇ A request count cannot detect a per-window rescan: reopening at offset zero for each window can keep the
        //◇ same count. Byte ranges and an exact cumulative total do detect it, which is why this is the oracle.
        //◆ Every expected fact count, sequence and page bound below is derived from this case's own writes, never
        //◆ read back from the prefix. No wall-clock duration is asserted and no clock ordinal is used.
        [Fact]
        public void ReadNext_UsesLinearForwardFileWorkAcrossManyEvidenceWindows()
        {
            using (var arrangement = new RecordCourseArrangement("evidence-read-work"))
            {
                var ports = new RecordFilePorts(arrangement.Clock);
                IRecordControl control;
                IRecordCommands commands;
                IRecordCapture capture;
                IRecordRead read;
                arrangement.InstrumentedCourse(ports, out control, out commands, out capture, out read);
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
                //◆ Written interleaved, so the forward pass below really crosses mixed families rather than three
                //◆ contiguous runs, and so no family's own ordering can be assumed by the reader.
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

                //◆ Independently counted committed Evidence facts: 12 windows, 6 stills, 8 samples, 5 gaps and the
                //◆ one capture closure, after the Evidence stream head at sequence 0.
                const int Facts = Windows + Stills + Samples + Gaps + 1;
                Assert.Equal((long)Facts, closed.Prefix.LastSequence);
                //◆ One append per committed fact plus the stream head, and no append more: a rewrite or a second
                //◆ copy of any row would move this count.
                Assert.Equal(Facts + 1, ports.EvidenceAppends);

                SourceRead sources = read.ReadSources(arrangement.Root, arrangement.Binding, arrangement.Cut(),
                    CancellationToken.None);
                Assert.Equal(RecordReadStatus.Read, sources.Status);
                Assert.Equal((long)Facts, sources.Evidence.LastSequence);
                //◆ The bound prefix is the whole authenticated Evidence stream, independently confirmed against the
                //◆ file the writer actually produced.
                Assert.Equal(new FileInfo(arrangement.EvidencePath).Length, sources.Evidence.End);

                IEvidenceFactReader reader;
                Assert.Equal(RecordReadStatus.Read, read.OpenEvidence(arrangement.Root, sources.Evidence, out reader, out _, out _,
                    arrangement.Cut(), CancellationToken.None));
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
                //◆ Several pages, so the oracle covers continuation and not one whole-stream read.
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
                //◆ Exactly the prefix: each frame's head once and its payload and digest once, across every window,
                //◆ still, sample and gap. A per-window reopen or a rehash of earlier bytes would exceed this total
                //◆ even at the same request count.
                Assert.Equal(sources.Evidence.End, cumulative);
                //◆ The Commands stream was never read to serve this Evidence pass.
                Assert.Empty(ports.Reads);

                //◆ Healthy follow-up after the whole read: the resource series and the generic gap family both
                //◆ continue past a sealed capture, and ordinary Commands still commits.
                Assert.Equal(FactWriteStatus.Committed, capture.RecordSample(arrangement.Sample("tick-after", 61.0),
                    arrangement.Cut(), CancellationToken.None).Status);
                Assert.Equal(FactWriteStatus.Committed, capture.RecordGap(arrangement.Gap("gap-after",
                    GapKind.Unavailable, "a resource sample was not taken after capture closed", null),
                    arrangement.Cut(), CancellationToken.None).Status);
                //◆ A new window promise is sealed, though, so the closure above still means what it said.
                Assert.Equal(RecordFault.Closed, capture.RecordWindow(
                    arrangement.Window("window-after", admission.Reference, 2), arrangement.Cut(),
                    CancellationToken.None).Fault);
                Assert.Equal(FactWriteStatus.Committed, commands.Admit(arrangement.Admission("adm-81", 2L, "#after"),
                    arrangement.Cut(), CancellationToken.None).Write.Status);

                Assert.Equal(ReaderCloseStatus.Retired,
                    reader.Close(arrangement.Cut(), CancellationToken.None).Status);
                RecordCloseAnswer retired = control.Close(arrangement.Cut(), CancellationToken.None);
                Assert.True(retired.CommandsClosed);
                Assert.True(retired.EvidenceClosed);
                Assert.Equal(RecordFault.None, retired.Fault);
            }
        }
    }
}
