//◆ Scope: Checks rooted candidate reads, path containment, writer exclusion, byte ceilings and handle release.
//◆ Best-known arts: filesystem integration tests; allocation/admission boundary cases.
//◇ Minimal sufficiency: one owned candidate root; no whole-store simulation.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    public sealed class CandidateBytesUnitTest
    {
        private static readonly MonotonicCut Cut = new MonotonicCut(0, TimeSpan.FromSeconds(5));

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use 200 KiB to exercise four read steps, with an 8 KiB final step.
        //◇   Because:    Six clock observations cover the open, four data reads and end-of-file check.
        private const int Large = 200 * 1024;
        private const long LargeReadings = 6;

        [Fact]
        public void Read_ReturnsTheExactFileBytes_AndClosesTheFile()
        {
            using (var root = new OwnedCandidateRoot())
            {
                byte[] content = Pattern(Large);
                string file = root.Write("candidate.bin", content);
                var clock = new CountingClock(CountingClock.Never);
                CandidateRead read = new CandidateBytes(root.Path, clock).Read(file, Large, Cut, CancellationToken.None);
                Assert.Equal(CandidateReadStatus.Read, read.Status);
                Assert.Equal(Large, read.Length);
                Assert.Equal(content, read.Bytes);
                Assert.Equal(LargeReadings, clock.Readings);
                root.RequireExclusiveOpen(file);
            }
        }

        [Fact]
        public void Read_ReturnsEmptyBytes_ForAnEmptyFile()
        {
            using (var root = new OwnedCandidateRoot())
            {
                string file = root.Write("empty.bin", new byte[0]);
                CandidateRead read = new CandidateBytes(root.Path, new CountingClock(CountingClock.Never)).Read(file, 0, Cut, CancellationToken.None);
                Assert.Equal(CandidateReadStatus.Read, read.Status);
                Assert.Empty(read.Bytes);
            }
        }

        [Fact]
        public void Read_AnswersOverBound_BeforeAnyReadStep_OnlyAboveTheCeiling()
        {
            using (var root = new OwnedCandidateRoot())
            {
                string file = root.Write("candidate.bin", Pattern(Large));
                var clock = new CountingClock(CountingClock.Never);
                CandidateRead over = new CandidateBytes(root.Path, clock).Read(file, Large - 1, Cut, CancellationToken.None);
                Assert.Equal(CandidateReadStatus.OverBound, over.Status);
                Assert.Null(over.Bytes);
                Assert.Equal(1, clock.Readings);
                root.RequireExclusiveOpen(file);
                Assert.Equal(CandidateReadStatus.Read, new CandidateBytes(root.Path, new CountingClock(CountingClock.Never)).Read(file, Large, Cut, CancellationToken.None).Status);
            }
        }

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
                    read = new CandidateBytes(root.Path, new CountingClock(CountingClock.Never)).Read(file, Large, Cut, CancellationToken.None);
                    holder.Unlock(0, Large);
                }
                Assert.Equal(CandidateReadStatus.Unavailable, read.Status);
                Assert.Null(read.Bytes);
                Assert.Equal(0, read.Length);
                root.RequireExclusiveOpen(file);
            }
        }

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
                var reader = new CandidateBytes(root.Path, new CountingClock(CountingClock.Never));
                foreach (string locator in refused)
                {
                    CandidateRead read = reader.Read(locator, 1024, Cut, CancellationToken.None);
                    Assert.True(read.Status == CandidateReadStatus.Unavailable && read.Bytes == null, "locator " + (locator ?? "null") + " answered " + read.Status);
                }
                Assert.Equal(CandidateReadStatus.Read, reader.Read(inside, 1024, Cut, CancellationToken.None).Status);
                Assert.Equal(CandidateReadStatus.Read, reader.Read(inside.Replace('\\', '/'), 1024, Cut, CancellationToken.None).Status);
                Assert.Equal(CandidateReadStatus.Unavailable, new CandidateBytes(null, new CountingClock(CountingClock.Never)).Read(inside, 1024, Cut, CancellationToken.None).Status);
                Assert.Equal(CandidateReadStatus.Unavailable, reader.Read(null, 1024, Cut, CancellationToken.None).Status);
                Assert.Equal(CandidateReadStatus.Unavailable, reader.Read(inside, -1, Cut, CancellationToken.None).Status);
            }
        }

        [Fact]
        public void Read_AnswersChanged_WhileAWriterOrAWritableViewHoldsTheFile_AndReadsBesideAReader()
        {
            using (var root = new OwnedCandidateRoot())
            {
                byte[] content = Pattern(64);
                string file = root.Write("candidate.bin", content);
                var reader = new CandidateBytes(root.Path, new CountingClock(CountingClock.Never));
                using (new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
                {
                    CandidateRead held = reader.Read(file, 1024, Cut, CancellationToken.None);
                    Assert.Equal(CandidateReadStatus.Changed, held.Status);
                    Assert.Null(held.Bytes);
                }
                using (var mapped = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite))
                using (var map = MemoryMappedFile.CreateFromFile(mapped, null, 0, MemoryMappedFileAccess.ReadWrite, HandleInheritability.None, false))
                using (map.CreateViewAccessor())
                {
                    mapped.Dispose();
                    CandidateRead view = reader.Read(file, 1024, Cut, CancellationToken.None);
                    Assert.Equal(CandidateReadStatus.Changed, view.Status);
                    Assert.Null(view.Bytes);
                }
                using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    CandidateRead beside = reader.Read(file, 1024, Cut, CancellationToken.None);
                    Assert.Equal(CandidateReadStatus.Read, beside.Status);
                    Assert.Equal(content, beside.Bytes);
                }
            }
        }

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
                var clock = new CountingClock(CountingClock.Never, 3, () =>
                {
                    attempt("write", () => { using (var writer = new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.ReadWrite)) writer.WriteByte(0xEE); });
                    attempt("truncate", () => { using (var writer = new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.ReadWrite)) writer.SetLength(1); });
                    attempt("map", () => { using (MemoryMappedFile.CreateFromFile(file, FileMode.Open, null, 0, MemoryMappedFileAccess.ReadWrite)) { } });
                    attempt("delete", () => File.Delete(file));
                    attempt("rename", () => File.Move(file, renamed));
                });
                CandidateRead read = new CandidateBytes(root.Path, clock).Read(file, Large, Cut, CancellationToken.None);
                Assert.Equal(new[] { "write", "truncate", "map", "delete", "rename" }, refused.ToArray());
                Assert.Empty(allowed);
                Assert.Equal(CandidateReadStatus.Read, read.Status);
                Assert.Equal(content, read.Bytes);
                Assert.Equal(content, File.ReadAllBytes(file));
                Assert.False(File.Exists(renamed));
            }
        }

        //◆ BoundInference:
        //◆   From:       The expired call and a live twin under the same exclusive holder.
        //◆   Warrants:   Expired is observed before the open that would report Changed.
        [Fact]
        public void Read_AnswersExpired_WithoutOpening_WhenTheCutHasLapsed()
        {
            using (var root = new OwnedCandidateRoot())
            {
                string file = root.Write("candidate.bin", Pattern(64));
                using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    Assert.Equal(CandidateReadStatus.Expired, new CandidateBytes(root.Path, new CountingClock(0)).Read(file, 1024, Cut, CancellationToken.None).Status);
                    Assert.Equal(CandidateReadStatus.Changed, new CandidateBytes(root.Path, new CountingClock(CountingClock.Never)).Read(file, 1024, Cut, CancellationToken.None).Status);
                }
            }
        }

        [Fact]
        public void Read_AnswersOverBound_WhenTheAllowedFileCannotFitInAByteArray()
        {
            using (var root = new OwnedCandidateRoot())
            {
                const long unrepresentable = 0x7FFFFFC8;
                string file = root.WriteSparse("too-large.bin", unrepresentable);
                Assert.Equal(unrepresentable, new FileInfo(file).Length);
                CandidateRead read = new CandidateBytes(root.Path, new CountingClock(CountingClock.Never))
                    .Read(file, unrepresentable, Cut, CancellationToken.None);
                Assert.Equal(CandidateReadStatus.OverBound, read.Status);
                Assert.Null(read.Bytes);
                root.RequireExclusiveOpen(file);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Give the successful twin one more clock observation.
        //◇   Because:    It can read the same file with exactly enough budget to complete.
        [Fact]
        public void Read_AnswersExpired_AndCloses_WhenTheCutLapsesAfterAnyReadStep()
        {
            using (var root = new OwnedCandidateRoot())
            {
                string file = root.Write("candidate.bin", Pattern(Large));
                for (long lapseAfter = 1; lapseAfter < LargeReadings; lapseAfter++)
                {
                    CandidateRead read = new CandidateBytes(root.Path, new CountingClock(lapseAfter)).Read(file, Large, Cut, CancellationToken.None);
                    Assert.True(read.Status == CandidateReadStatus.Expired && read.Bytes == null, "lapse after reading " + lapseAfter + " answered " + read.Status);
                    root.RequireExclusiveOpen(file);
                }
                Assert.Equal(CandidateReadStatus.Read, new CandidateBytes(root.Path, new CountingClock(LargeReadings)).Read(file, Large, Cut, CancellationToken.None).Status);
            }
        }

        [Fact]
        public void Read_AnswersUnavailable_WhenWithdrawn_AndExpiredWhenAlsoLapsed()
        {
            using (var root = new OwnedCandidateRoot())
            {
                string file = root.Write("candidate.bin", Pattern(Large));
                using (var cancelled = new CancellationTokenSource())
                {
                    cancelled.Cancel();
                    Assert.Equal(CandidateReadStatus.Unavailable, new CandidateBytes(root.Path, new CountingClock(CountingClock.Never)).Read(file, Large, Cut, cancelled.Token).Status);
                    Assert.Equal(CandidateReadStatus.Expired, new CandidateBytes(root.Path, new CountingClock(0)).Read(file, Large, Cut, cancelled.Token).Status);
                }
                using (var midway = new CancellationTokenSource())
                {
                    var clock = new CountingClock(CountingClock.Never, 3, () => midway.Cancel());
                    CandidateRead read = new CandidateBytes(root.Path, clock).Read(file, Large, Cut, midway.Token);
                    Assert.Equal(CandidateReadStatus.Unavailable, read.Status);
                    Assert.Null(read.Bytes);
                    root.RequireExclusiveOpen(file);
                }
            }
        }


        private static byte[] Pattern(int length)
        {
            byte[] bytes = new byte[length];
            for (int i = 0; i < length; i++) bytes[i] = (byte)(i * 31 + (i >> 8));
            return bytes;
        }

    }

    //◇ JustifyNonobviousChoice:
    //◇   Choice:     Run the allocation cases without parallel tests.
    //◇   Because:    The measurement includes allocations throughout the test application domain.
    [CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class CandidateAllocationCollection
    {
        internal const string Name = "candidate allocation";
    }

    [Collection(CandidateAllocationCollection.Name)]
    public sealed class CandidateBytesAllocationUnitTest
    {
        //◆ BoundInference:
        //◆   From:       A sparse 1.5 GiB candidate, a 1 KiB ceiling and a warmed allocation measurement.
        //◆   Warrants:   The case expects OverBound with no returned bytes and less than 1 MiB allocated.
        //◆   LeavesOpen: Allocation for a large candidate that is within the caller's ceiling.
        [Fact]
        public void Read_AnswersOverBound_ForALargeFile_WithoutAllocatingItsLength()
        {
            AppDomain.MonitoringIsEnabled = true;
            using (var root = new OwnedCandidateRoot())
            {
                string file = root.WriteSparse("declared.bin", 1536L << 20);
                var clock = new CountingClock(CountingClock.Never);
                var reader = new CandidateBytes(root.Path, clock);
                MonotonicCut cut = new MonotonicCut(0, TimeSpan.FromSeconds(5));
                Assert.Equal(CandidateReadStatus.OverBound, reader.Read(file, 1024, cut, CancellationToken.None).Status);
                long before = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize;
                CandidateRead read = reader.Read(file, 1024, cut, CancellationToken.None);
                long allocated = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize - before;
                Assert.Equal(CandidateReadStatus.OverBound, read.Status);
                Assert.Null(read.Bytes);
                Assert.Equal(2, clock.Readings);
                Assert.True(allocated < 1L << 20, "the over-bound read allocated " + allocated + " bytes");
                root.RequireExclusiveOpen(file);
            }
        }
    }
}
