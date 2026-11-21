//◆ Scope: Checks pending-read close custody and preservation of reader, observer and cleanup failures.
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts
{
    public sealed class RecordReaderRetirementTest
    {
        private readonly ITestOutputHelper _output;

        public RecordReaderRetirementTest(ITestOutputHelper output)
        {
            _output = output;
        }

        [Fact]
        public void ReaderObservation_KeepsTheObserverAndOwnedReaderFailures_AfterTheThreadJoins()
        {
            var primary = new InvalidOperationException("the reader observation failed");
            var readerFailure = new ApplicationException("the owned reader failed");
            Exception observed = Xunit.Record.Exception(() => RecordReadThread.Observe(
                () => { throw readerFailure; }, (pending, complete) =>
                {
                    var bound = Stopwatch.StartNew();
                    while (!complete() && bound.Elapsed < TimeSpan.FromSeconds(5)) Thread.Sleep(1);
                    Assert.True(complete(), "the arranged reader did not finish");
                    throw primary;
                }));
            AggregateException failures = Assert.IsType<AggregateException>(observed);
            Assert.Same(primary, failures.InnerExceptions[0]);
            Assert.Contains(readerFailure, failures.Flatten().InnerExceptions);
        }

        //◆ Scope:
        //◆   Covers:     Observe the same handle report Owed during a positively reached native data read, then Retired
        //◆               and exclusive reopen in both share modes.
        //◆   Excludes:   A race before native read admission.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Run a same-runtime metadata-only control.
        //◇   Because:    It distinguishes the measured native data-read interval from unrelated thread activity.
        [Fact]
        public void ReaderClose_RemainsOwedUntilItsOwnNativeCustodyEnds()
        {
            foreach (bool excludeWriters in new[] { true, false })
            {
                var arrangement = new RecordCourseArrangement("native-reader-close");
                arrangement.Run(() =>
                {
                    const int size = 16 * 1024 * 1024;
                    var block = new byte[1024 * 1024];
                    const int seed = 1194;
                    var fixture = new Random(seed);
                    string path = arrangement.CommandsPath;
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    using (var writer = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                        4096, FileOptions.SequentialScan | FileOptions.WriteThrough))
                    {
                        for (int offset = 0; offset < size; offset += block.Length)
                        {
                            fixture.NextBytes(block);
                            writer.Write(block, 0, block.Length);
                        }
                        writer.Flush(true);
                    }

                    FileShare share = excludeWriters ? FileShare.Read : FileShare.ReadWrite;
                    long metadataSamples = 0;
                    long metadataPending = 0;
                    long metadataOperations = 0;
                    int metadataStop = 0;
                    using (var metadata = new FileStream(path, FileMode.Open, FileAccess.Read, share))
                    {
                        RecordReadThread.Observe(() =>
                        {
                            var elapsed = Stopwatch.StartNew();
                            do
                            {
                                if (metadata.Length != size) throw new IOException("Wrong fixture length");
                                metadata.Position = 0;
                                Interlocked.Increment(ref metadataOperations);
                            } while (Volatile.Read(ref metadataStop) == 0 && elapsed.ElapsedMilliseconds < 5000);
                        }, (pending, complete) =>
                        {
                            try
                            {
                                var bound = Stopwatch.StartNew();
                                while (Interlocked.Read(ref metadataOperations) == 0 && !complete()
                                    && bound.ElapsedMilliseconds < 5000) Thread.Yield();
                                Assert.True(Interlocked.Read(ref metadataOperations) > 0,
                                    "The metadata-only operation did not start");
                                while (metadataSamples <= 1000 && !complete()
                                    && bound.ElapsedMilliseconds < 5000)
                                {
                                    metadataSamples++;
                                    if (pending()) metadataPending++;
                                }
                            }
                            finally { Volatile.Write(ref metadataStop, 1); }
                        });
                    }
                    Assert.True(metadataSamples > 1000, "The metadata-only control did not sample the reader");
                    Assert.Equal(0L, metadataPending);

                    var files = new RecordFiles(arrangement.Clock);
                    MonotonicCut cut = arrangement.Cut();
                    FileOpenAnswer opened = files.OpenRead(arrangement.Root, arrangement.Binding,
                        RecordStream.Commands, excludeWriters, cut, CancellationToken.None, out IRecordFile file);
                    Assert.Equal(FileIoStanding.Completed, opened.Standing);
                    ReaderCloseAnswer concurrent = null;
                    ReaderCloseAnswer retired;
                    FileReadAnswer read = null;
                    bool pendingAfterClose = false;
                    long pendingTicks = 0;
                    try
                    {
                        RecordReadThread.Observe(() => read = file.ReadAt(0, size, cut, CancellationToken.None),
                            (pending, complete) =>
                            {
                                var bound = Stopwatch.StartNew();
                                long first = 0;
                                while (!complete() && bound.ElapsedMilliseconds < 5000)
                                {
                                    if (!pending()) { first = 0; continue; }
                                    long now = Stopwatch.GetTimestamp();
                                    if (first == 0) first = now;
                                    if (now - first < Stopwatch.Frequency / 1000) continue;
                                    pendingTicks = now - first;
                                    concurrent = file.Close(cut, CancellationToken.None);
                                    pendingAfterClose = pending() && !complete();
                                    break;
                                }
                            });
                    }
                    finally
                    {
                        retired = file.Close(cut, CancellationToken.None);
                    }
                    Assert.Equal(ReaderCloseStatus.Retired, retired.Status);
                    Assert.True(concurrent != null, "The native pending-read interval was not observed");
                    Assert.Equal(ReaderCloseStatus.Owed, concurrent.Status);
                    Assert.Equal(RecordFault.Busy, concurrent.Fault);
                    Assert.True(pendingAfterClose, "The same reader did not remain pending through Close");
                    Assert.NotNull(read);
                    Assert.Equal(FileIoStanding.Completed, read.Standing);
                    Assert.Equal(RecordFault.None, read.Fault);
                    Assert.Equal((long)size, read.ObservedLength);
                    Assert.Equal(size, read.Bytes.Length);
                    var expected = new Random(seed);
                    for (int offset = 0; offset < size; offset += block.Length)
                    {
                        expected.NextBytes(block);
                        for (int i = 0; i < block.Length; i++)
                            if (read.Bytes[offset + i] != block[i])
                                throw new IOException("The read changed the fixture bytes at offset " + (offset + i).ToString());
                    }
                    using (var reopened = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                        Assert.Equal((long)size, reopened.Length);
                    _output.WriteLine("Native reader {0}: {1} metadata samples, zero pending; data pending {2:F3} ms before Owed/Busy and still pending after, {3} bytes, Retired and exclusive reopen; 64-bit host {4}.",
                        share, metadataSamples, 1000.0 * pendingTicks / Stopwatch.Frequency, size, Environment.Is64BitProcess);
                });
            }
        }
    }
}
