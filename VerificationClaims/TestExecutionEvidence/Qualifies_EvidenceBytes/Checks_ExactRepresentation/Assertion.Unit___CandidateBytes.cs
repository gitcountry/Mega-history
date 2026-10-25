// ◆ Unit cases for CandidateBytes over real files on an owned root and inline values: containment, the ceiling
//   before any buffer, writer exclusion, admission before each step, and the handle closed after every answer.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    public sealed class CandidateBytesUnitTest
    {
        private static readonly MonotonicCut Cut = new MonotonicCut(0, TimeSpan.FromSeconds(5));

        // [Constraint] 200 KiB is four read steps of CandidateBytes.StepBytes (64, 64, 64, 8 KiB), so a locator read
        //   takes six clock readings: before opening, before each step and before the end-of-file read.
        private const int Large = 200 * 1024;
        private const long LargeReadings = 6;

        [Fact]
        public void Read_ReturnsTheExactFileBytes_AndClosesTheFile()
        {
            using (var root = new OwnedCandidateRoot())
            {
                byte[] content = Pattern(Large);
                string file = root.Write("candidate.bin", content);
                var clock = new ReadingClock(ReadingClock.Never);
                CandidateRead read = new CandidateBytes(root.Path, clock).Read(Locator(file), Large, Cut, CancellationToken.None);
                Assert.Equal(CandidateReadStatus.Read, read.Status);
                Assert.Equal(Large, read.Length);
                Assert.Equal(content, read.Bytes);
                Assert.Equal(LargeReadings, clock.Readings);
                AssertClosed(file);
            }
        }

        [Fact]
        public void Read_ReturnsEmptyBytes_ForAnEmptyFile()
        {
            using (var root = new OwnedCandidateRoot())
            {
                string file = root.Write("empty.bin", new byte[0]);
                CandidateRead read = new CandidateBytes(root.Path, new ReadingClock(ReadingClock.Never)).Read(Locator(file), 0, Cut, CancellationToken.None);
                Assert.Equal(CandidateReadStatus.Read, read.Status);
                Assert.Empty(read.Bytes);
            }
        }

        // [Constraint] the ceiling is compared with the open handle's length before any read step: one byte over is
        //   OverBound after the single admission reading, and exactly the ceiling is read.
        [Fact]
        public void Read_AnswersOverBound_BeforeAnyReadStep_OnlyAboveTheCeiling()
        {
            using (var root = new OwnedCandidateRoot())
            {
                string file = root.Write("candidate.bin", Pattern(Large));
                var clock = new ReadingClock(ReadingClock.Never);
                CandidateRead over = new CandidateBytes(root.Path, clock).Read(Locator(file), Large - 1, Cut, CancellationToken.None);
                Assert.Equal(CandidateReadStatus.OverBound, over.Status);
                Assert.Null(over.Bytes);
                Assert.Equal(1, clock.Readings);
                AssertClosed(file);
                Assert.Equal(CandidateReadStatus.Read, new CandidateBytes(root.Path, new ReadingClock(ReadingClock.Never)).Read(Locator(file), Large, Cut, CancellationToken.None).Status);
            }
        }

        // [Constraint] a read that fails after the open (a sharing reader holds a lock on the bytes) is Unavailable
        //   with no bytes, never empty or partial bytes, and the handle is closed.
        [Fact]
        public void Read_AnswersUnavailable_WhenTheReadFailsOnALockedRange()
        {
            using (var root = new OwnedCandidateRoot())
            {
                string file = root.Write("locked.bin", Pattern(Large));
                CandidateRead read;
                using (var holder = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    holder.Lock(0, Large);
                    read = new CandidateBytes(root.Path, new ReadingClock(ReadingClock.Never)).Read(Locator(file), Large, Cut, CancellationToken.None);
                    holder.Unlock(0, Large);
                }
                Assert.Equal(CandidateReadStatus.Unavailable, read.Status);
                Assert.Null(read.Bytes);
                Assert.Equal(0, read.Length);
                AssertClosed(file);
            }
        }

        // [Constraint] only a fully qualified path strictly beneath the allowed root is read; the same bytes in a
        //   sibling whose name extends the root's, a path that climbs out, a relative path, the root itself, a
        //   missing file, a directory, no locator or no root are Unavailable, never read.
        [Fact]
        public void Read_AnswersUnavailable_ForLocatorsOutsideTheRootOrUnreadable()
        {
            using (var root = new OwnedCandidateRoot())
            {
                byte[] content = Pattern(16);
                string inside = root.Write("candidate.bin", content);
                string sibling = root.WriteSibling("candidate.bin", content);
                Directory.CreateDirectory(Path.Combine(root.Path, "folder"));
                string[] refused =
                {
                    sibling,
                    Path.Combine(root.Path, "..", Path.GetFileName(root.Sibling), "candidate.bin"),
                    "candidate.bin",
                    root.Path,
                    root.Path + "\\",
                    Path.Combine(root.Path, "missing.bin"),
                    Path.Combine(root.Path, "folder"),
                    null,
                    "",
                };
                var reader = new CandidateBytes(root.Path, new ReadingClock(ReadingClock.Never));
                foreach (string locator in refused)
                {
                    CandidateRead read = reader.Read(Locator(locator), 1024, Cut, CancellationToken.None);
                    Assert.True(read.Status == CandidateReadStatus.Unavailable && read.Bytes == null, "locator " + (locator ?? "null") + " answered " + read.Status);
                }
                Assert.Equal(CandidateReadStatus.Read, reader.Read(Locator(inside), 1024, Cut, CancellationToken.None).Status);
                Assert.Equal(CandidateReadStatus.Read, reader.Read(Locator(inside.Replace('\\', '/')), 1024, Cut, CancellationToken.None).Status);
                Assert.Equal(CandidateReadStatus.Unavailable, new CandidateBytes(null, new ReadingClock(ReadingClock.Never)).Read(Locator(inside), 1024, Cut, CancellationToken.None).Status);
                Assert.Equal(CandidateReadStatus.Unavailable, reader.Read(null, 1024, Cut, CancellationToken.None).Status);
                Assert.Equal(CandidateReadStatus.Unavailable, reader.Read(Locator(inside), -1, Cut, CancellationToken.None).Status);
            }
        }

        // [Constraint] a holder whose access excludes a stable read is Changed: a writer already open, or a writable
        //   mapped view whose file handle was already closed; a reader that shares read access does not stop the read.
        [Fact]
        public void Read_AnswersChanged_WhileAWriterOrAWritableViewHoldsTheFile_AndReadsBesideAReader()
        {
            using (var root = new OwnedCandidateRoot())
            {
                byte[] content = Pattern(64);
                string file = root.Write("candidate.bin", content);
                var reader = new CandidateBytes(root.Path, new ReadingClock(ReadingClock.Never));
                using (new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
                {
                    CandidateRead held = reader.Read(Locator(file), 1024, Cut, CancellationToken.None);
                    Assert.Equal(CandidateReadStatus.Changed, held.Status);
                    Assert.Null(held.Bytes);
                }
                using (var mapped = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))
                using (var map = MemoryMappedFile.CreateFromFile(mapped, null, 0, MemoryMappedFileAccess.ReadWrite, HandleInheritability.None, false))
                using (map.CreateViewAccessor())
                {
                    mapped.Dispose();
                    CandidateRead view = reader.Read(Locator(file), 1024, Cut, CancellationToken.None);
                    Assert.Equal(CandidateReadStatus.Changed, view.Status);
                    Assert.Null(view.Bytes);
                }
                using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    CandidateRead beside = reader.Read(Locator(file), 1024, Cut, CancellationToken.None);
                    Assert.Equal(CandidateReadStatus.Read, beside.Status);
                    Assert.Equal(content, beside.Bytes);
                }
            }
        }

        // [Constraint] between two read steps an outside party tries to open the file for write, truncate it, map it
        //   writable, delete it and rename it: each is refused for the read's sharing, and the read returns the
        //   original bytes, still at their path.
        [Fact]
        public void Read_ExcludesWritersDeletionAndRenaming_WhileItReads()
        {
            using (var root = new OwnedCandidateRoot())
            {
                byte[] content = Pattern(Large);
                string file = root.Write("candidate.bin", content);
                string renamed = file + ".moved";
                var refused = new List<string>();
                var allowed = new List<string>();
                Action<string, Action> attempt = (name, effect) =>
                {
                    try
                    {
                        effect();
                        allowed.Add(name);
                    }
                    catch (IOException) { refused.Add(name); }
                    catch (UnauthorizedAccessException) { refused.Add(name); }
                };
                var clock = new ReadingClock(ReadingClock.Never, 3, () =>
                {
                    attempt("write", () => { using (var writer = new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.ReadWrite)) writer.WriteByte(0xEE); });
                    attempt("truncate", () => { using (var writer = new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.ReadWrite)) writer.SetLength(1); });
                    attempt("map", () => { using (MemoryMappedFile.CreateFromFile(file, FileMode.Open, null, 0, MemoryMappedFileAccess.ReadWrite)) { } });
                    attempt("delete", () => File.Delete(file));
                    attempt("rename", () => File.Move(file, renamed));
                });
                CandidateRead read = new CandidateBytes(root.Path, clock).Read(Locator(file), Large, Cut, CancellationToken.None);
                Assert.Equal(new[] { "write", "truncate", "map", "delete", "rename" }, refused.ToArray());
                Assert.Empty(allowed);
                Assert.Equal(CandidateReadStatus.Read, read.Status);
                Assert.Equal(content, read.Bytes);
                Assert.Equal(content, File.ReadAllBytes(file));
                Assert.False(File.Exists(renamed));
            }
        }

        // [Constraint] admission precedes the open: with the cut lapsed at the first reading the answer is Expired even
        //   while an exclusive holder would make the open answer Changed, which the unlapsed twin shows.
        [Fact]
        public void Read_AnswersExpired_WithoutOpening_WhenTheCutHasLapsed()
        {
            using (var root = new OwnedCandidateRoot())
            {
                string file = root.Write("candidate.bin", Pattern(64));
                using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    Assert.Equal(CandidateReadStatus.Expired, new CandidateBytes(root.Path, new ReadingClock(0)).Read(Locator(file), 1024, Cut, CancellationToken.None).Status);
                    Assert.Equal(CandidateReadStatus.Changed, new CandidateBytes(root.Path, new ReadingClock(ReadingClock.Never)).Read(Locator(file), 1024, Cut, CancellationToken.None).Status);
                }
            }
        }

        // [Constraint] a lapse found after any read step, the last one included, ends the read Expired with no bytes
        //   and the file closed; one reading more is the exactly sufficient twin and reads the file.
        [Fact]
        public void Read_AnswersExpired_AndCloses_WhenTheCutLapsesAfterAnyReadStep()
        {
            using (var root = new OwnedCandidateRoot())
            {
                string file = root.Write("candidate.bin", Pattern(Large));
                for (long lapseAfter = 1; lapseAfter < LargeReadings; lapseAfter++)
                {
                    CandidateRead read = new CandidateBytes(root.Path, new ReadingClock(lapseAfter)).Read(Locator(file), Large, Cut, CancellationToken.None);
                    Assert.True(read.Status == CandidateReadStatus.Expired && read.Bytes == null, "lapse after reading " + lapseAfter + " answered " + read.Status);
                    AssertClosed(file);
                }
                Assert.Equal(CandidateReadStatus.Read, new CandidateBytes(root.Path, new ReadingClock(LargeReadings)).Read(Locator(file), Large, Cut, CancellationToken.None).Status);
            }
        }

        // [Constraint] cancellation is checked with the cut, elapsed first: withdrawn before or between steps is
        //   Unavailable with the file closed; lapsed and cancelled together is Expired.
        [Fact]
        public void Read_AnswersUnavailable_WhenWithdrawn_AndExpiredWhenAlsoLapsed()
        {
            using (var root = new OwnedCandidateRoot())
            {
                string file = root.Write("candidate.bin", Pattern(Large));
                using (var cancelled = new CancellationTokenSource())
                {
                    cancelled.Cancel();
                    Assert.Equal(CandidateReadStatus.Unavailable, new CandidateBytes(root.Path, new ReadingClock(ReadingClock.Never)).Read(Locator(file), Large, Cut, cancelled.Token).Status);
                    Assert.Equal(CandidateReadStatus.Expired, new CandidateBytes(root.Path, new ReadingClock(0)).Read(Locator(file), Large, Cut, cancelled.Token).Status);
                }
                using (var midway = new CancellationTokenSource())
                {
                    var clock = new ReadingClock(ReadingClock.Never, 3, () => midway.Cancel());
                    CandidateRead read = new CandidateBytes(root.Path, clock).Read(Locator(file), Large, Cut, midway.Token);
                    Assert.Equal(CandidateReadStatus.Unavailable, read.Status);
                    Assert.Null(read.Bytes);
                    AssertClosed(file);
                }
            }
        }

        [Fact]
        public void Read_CopiesInlineBytes_WithinTheCeiling()
        {
            byte[] content = Pattern(Large);
            var clock = new ReadingClock(ReadingClock.Never);
            var reader = new CandidateBytes(null, clock);
            CandidateRead read = reader.Read(Inline(content), Large, Cut, CancellationToken.None);
            Assert.Equal(CandidateReadStatus.Read, read.Status);
            Assert.Equal(content, read.Bytes);
            Assert.Equal(4, clock.Readings);
            CandidateRead empty = reader.Read(Inline(new byte[0]), 0, Cut, CancellationToken.None);
            Assert.Equal(CandidateReadStatus.Read, empty.Status);
            Assert.Empty(empty.Bytes);
        }

        // [Constraint] inline bytes above the ceiling are OverBound without a reading; a missing (default) array is
        //   Unavailable, never empty bytes.
        [Fact]
        public void Read_RefusesInlineBytes_AboveTheCeilingOrMissing()
        {
            var clock = new ReadingClock(ReadingClock.Never);
            var reader = new CandidateBytes(null, clock);
            Assert.Equal(CandidateReadStatus.OverBound, reader.Read(Inline(Pattern(10)), 9, Cut, CancellationToken.None).Status);
            Assert.Equal(0, clock.Readings);
            Assert.Equal(CandidateReadStatus.Read, reader.Read(Inline(Pattern(10)), 10, Cut, CancellationToken.None).Status);
            CandidateRead missing = reader.Read(new CandidateSource(CandidateSourceKind.InlineBytes, default(ImmutableArray<byte>), null), 10, Cut, CancellationToken.None);
            Assert.Equal(CandidateReadStatus.Unavailable, missing.Status);
            Assert.Null(missing.Bytes);
        }

        // [Constraint] the controlled clock lapses the cut between two inline copy steps: Expired, no bytes.
        [Fact]
        public void Read_AnswersExpired_WhenTheCutLapsesDuringAnInlineCopy()
        {
            for (long lapseAfter = 0; lapseAfter < 4; lapseAfter++)
            {
                CandidateRead read = new CandidateBytes(null, new ReadingClock(lapseAfter)).Read(Inline(Pattern(Large)), Large, Cut, CancellationToken.None);
                Assert.True(read.Status == CandidateReadStatus.Expired && read.Bytes == null, "lapse after reading " + lapseAfter + " answered " + read.Status);
            }
            Assert.Equal(CandidateReadStatus.Read, new CandidateBytes(null, new ReadingClock(4)).Read(Inline(Pattern(Large)), Large, Cut, CancellationToken.None).Status);
        }

        internal static CandidateSource Locator(string locator)
        {
            return new CandidateSource(CandidateSourceKind.Locator, default(ImmutableArray<byte>), locator);
        }

        private static CandidateSource Inline(byte[] bytes)
        {
            return new CandidateSource(CandidateSourceKind.InlineBytes, ImmutableArray.Create(bytes), null);
        }

        private static byte[] Pattern(int length)
        {
            byte[] bytes = new byte[length];
            for (int i = 0; i < length; i++) bytes[i] = (byte)(i * 31 + (i >> 8));
            return bytes;
        }

        // [Constraint] an exclusive open succeeds only when no handle to the file remains.
        internal static void AssertClosed(string file)
        {
            using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
        }
    }

    // [Constraint] cases that measure this application domain's allocations run alone, never beside another case.
    [CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class CandidateAllocationCollection
    {
        internal const string Name = "candidate allocation";
    }

    [Collection(CandidateAllocationCollection.Name)]
    public sealed class CandidateBytesAllocationUnitTest
    {
        // [Constraint] a sparse candidate declaring 1.5 GiB against a 1 KiB ceiling is OverBound after the admission
        //   reading alone, and the read allocates less than 1 MiB: no buffer for the declared length, nor a capped
        //   first part of it, exists before the comparison. A warm-up read of the same path keeps one-time costs out
        //   of the measurement. Allocation monitoring is a diagnostic of this test host's domain and changes nothing
        //   the reader does.
        [Fact]
        public void Read_AnswersOverBound_ForALargeFile_WithoutAllocatingItsLength()
        {
            AppDomain.MonitoringIsEnabled = true;
            using (var root = new OwnedCandidateRoot())
            {
                string file = root.WriteSparse("declared.bin", 1536L << 20);
                var clock = new ReadingClock(ReadingClock.Never);
                var reader = new CandidateBytes(root.Path, clock);
                MonotonicCut cut = new MonotonicCut(0, TimeSpan.FromSeconds(5));
                Assert.Equal(CandidateReadStatus.OverBound, reader.Read(CandidateBytesUnitTest.Locator(file), 1024, cut, CancellationToken.None).Status);
                long before = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize;
                CandidateRead read = reader.Read(CandidateBytesUnitTest.Locator(file), 1024, cut, CancellationToken.None);
                long allocated = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize - before;
                Assert.Equal(CandidateReadStatus.OverBound, read.Status);
                Assert.Null(read.Bytes);
                Assert.Equal(2, clock.Readings);
                Assert.True(allocated < 1L << 20, "the over-bound read allocated " + allocated + " bytes");
                CandidateBytesUnitTest.AssertClosed(file);
            }
        }
    }
}
