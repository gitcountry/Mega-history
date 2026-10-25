// ◆ Unit cases for SettingsFile over real files on an owned root: one whole version, absent versus unavailable,
//   replacement in progress, the ceiling before any buffer, admission before each step and the handle closed.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile
{
    public sealed class SettingsFileUnitTest
    {
        internal static readonly MonotonicCut Cut = new MonotonicCut(0, TimeSpan.FromSeconds(5));

        // [Constraint] 40 KiB is three read steps of SettingsFile.StepBytes (16, 16, 8 KiB), so a whole read takes five
        //   clock readings: before opening, before each step and before the end-of-file read.
        private const int Sized = 40 * 1024;
        private const long SizedReadings = 5;

        [Fact]
        public void Read_ReturnsTheWholeFileExactly_AndClosesIt()
        {
            using (var root = new OwnedSettingsRoot())
            {
                byte[] content = Pattern(Sized);
                string file = root.Write("evidence.settings", content);
                var clock = new CountingClock(CountingClock.Never);
                SettingsSnapshot read = new SettingsFile(file, clock).Read(Cut, CancellationToken.None);
                Assert.Equal(SettingsReadStatus.Read, read.Status);
                Assert.Equal(content, read.Bytes);
                Assert.Equal(SizedReadings, clock.Readings);
                AssertClosed(file);
                SettingsSnapshot empty = new SettingsFile(root.Write("empty.settings", new byte[0]), new CountingClock(CountingClock.Never)).Read(Cut, CancellationToken.None);
                Assert.Equal(SettingsReadStatus.Read, empty.Status);
                Assert.Empty(empty.Bytes);
            }
        }

        // [Constraint] absence is established only by a successful observation in an existing directory; a missing
        //   directory, a directory in place of the file, an unqualified location or none is Unavailable, never Absent.
        [Fact]
        public void Read_AnswersAbsent_OnlyForAMissingFileInAnExistingDirectory()
        {
            using (var root = new OwnedSettingsRoot())
            {
                Assert.Equal(SettingsReadStatus.Absent, Status(root.File("missing.settings")));
                Directory.CreateDirectory(root.File("folder"));
                string[] unavailable =
                {
                    Path.Combine(root.Path, "no-such-directory", "evidence.settings"),
                    root.File("folder"),
                    "evidence.settings",
                    null,
                    "",
                };
                foreach (string location in unavailable)
                {
                    Assert.True(Status(location) == SettingsReadStatus.Unavailable, "location " + (location ?? "null") + " answered " + Status(location));
                }
                string present = root.Write("present.settings", Pattern(8));
                Assert.Equal(SettingsReadStatus.Read, Status(present.Replace('\\', '/')));
            }
        }

        // [Constraint] a writer holding the file is Unavailable with no bytes (a sharing conflict alone proves no
        //   replacement); a reader that shares read access does not stop the read.
        [Fact]
        public void Read_AnswersUnavailable_WhileAWriterHoldsTheFile_AndReadsBesideAReader()
        {
            using (var root = new OwnedSettingsRoot())
            {
                byte[] content = Pattern(64);
                string file = root.Write("evidence.settings", content);
                using (new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
                {
                    SettingsSnapshot held = new SettingsFile(file, new CountingClock(CountingClock.Never)).Read(Cut, CancellationToken.None);
                    Assert.Equal(SettingsReadStatus.Unavailable, held.Status);
                    Assert.Null(held.Bytes);
                }
                using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    SettingsSnapshot beside = new SettingsFile(file, new CountingClock(CountingClock.Never)).Read(Cut, CancellationToken.None);
                    Assert.Equal(SettingsReadStatus.Read, beside.Status);
                    Assert.Equal(content, beside.Bytes);
                }
            }
        }

        // [Constraint] between two read steps a deployment tries to replace the file in place, overwrite it by copy,
        //   replace it by rename and delete it: each is refused while the read holds the file, and the read returns
        //   the old version whole; once the read ended, a replacement succeeds and the next read returns the new one.
        [Fact]
        public void Read_ReturnsOneWholeVersion_WhileADeploymentTriesToReplaceIt()
        {
            using (var root = new OwnedSettingsRoot())
            {
                byte[] older = Pattern(Sized);
                byte[] newer = Pattern(Sized + 7);
                newer[0] ^= 0x55;
                string file = root.Write("evidence.settings", older);
                string staged = root.Write("evidence.settings.new", newer);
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
                    attempt("in-place", () => { using (var writer = new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.ReadWrite)) writer.SetLength(1); });
                    attempt("copy", () => File.Copy(staged, file, true));
                    attempt("replace", () => File.Replace(staged, file, null));
                    attempt("delete", () => File.Delete(file));
                });
                SettingsSnapshot read = new SettingsFile(file, clock).Read(Cut, CancellationToken.None);
                Assert.Equal(new[] { "in-place", "copy", "replace", "delete" }, refused.ToArray());
                Assert.Empty(allowed);
                Assert.Equal(SettingsReadStatus.Read, read.Status);
                Assert.Equal(older, read.Bytes);
                File.Replace(staged, file, null);
                Assert.Equal(newer, new SettingsFile(file, new CountingClock(CountingClock.Never)).Read(Cut, CancellationToken.None).Bytes);
            }
        }

        // [Constraint] a file one byte over CeilingBytes is Unavailable after the admission reading alone, with no
        //   bytes (it cannot be read whole); a file of exactly CeilingBytes is read.
        [Fact]
        public void Read_AnswersUnavailable_BeforeAnyReadStep_OnlyAboveTheCeiling()
        {
            using (var root = new OwnedSettingsRoot())
            {
                string over = root.Write("over.settings", Pattern(SettingsFile.CeilingBytes + 1));
                var clock = new CountingClock(CountingClock.Never);
                SettingsSnapshot refused = new SettingsFile(over, clock).Read(Cut, CancellationToken.None);
                Assert.Equal(SettingsReadStatus.Unavailable, refused.Status);
                Assert.Null(refused.Bytes);
                Assert.Equal(1, clock.Readings);
                AssertClosed(over);
                string exact = root.Write("exact.settings", Pattern(SettingsFile.CeilingBytes));
                Assert.Equal(SettingsFile.CeilingBytes, new SettingsFile(exact, new CountingClock(CountingClock.Never)).Read(Cut, CancellationToken.None).Bytes.Length);
            }
        }

        // [Constraint] admission precedes the open: with the cut lapsed at the first reading the answer is Expired even
        //   while an exclusive holder would make the open answer Unavailable, which the unlapsed twin shows.
        [Fact]
        public void Read_AnswersExpired_WithoutOpening_WhenTheCutHasLapsed()
        {
            using (var root = new OwnedSettingsRoot())
            {
                string file = root.Write("evidence.settings", Pattern(64));
                using (new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    Assert.Equal(SettingsReadStatus.Expired, new SettingsFile(file, new CountingClock(0)).Read(Cut, CancellationToken.None).Status);
                    Assert.Equal(SettingsReadStatus.Unavailable, new SettingsFile(file, new CountingClock(CountingClock.Never)).Read(Cut, CancellationToken.None).Status);
                }
                Assert.Equal(SettingsReadStatus.Expired, new SettingsFile(root.File("missing.settings"), new CountingClock(0)).Read(Cut, CancellationToken.None).Status);
            }
        }

        // [Constraint] a lapse found after any read step, the last one included, ends the read Expired with no bytes
        //   and the file closed; one reading more is the exactly sufficient twin and reads the file.
        [Fact]
        public void Read_AnswersExpired_AndCloses_WhenTheCutLapsesAfterAnyReadStep()
        {
            using (var root = new OwnedSettingsRoot())
            {
                string file = root.Write("evidence.settings", Pattern(Sized));
                for (long lapseAfter = 1; lapseAfter < SizedReadings; lapseAfter++)
                {
                    SettingsSnapshot read = new SettingsFile(file, new CountingClock(lapseAfter)).Read(Cut, CancellationToken.None);
                    Assert.True(read.Status == SettingsReadStatus.Expired && read.Bytes == null, "lapse after reading " + lapseAfter + " answered " + read.Status);
                    AssertClosed(file);
                }
                Assert.Equal(SettingsReadStatus.Read, new SettingsFile(file, new CountingClock(SizedReadings)).Read(Cut, CancellationToken.None).Status);
            }
        }

        // [Constraint] cancellation is checked with the cut, elapsed first: withdrawn before or between steps is
        //   Unavailable with the file closed; lapsed and withdrawn together is Expired.
        [Fact]
        public void Read_AnswersUnavailable_WhenWithdrawn_AndExpiredWhenAlsoLapsed()
        {
            using (var root = new OwnedSettingsRoot())
            {
                string file = root.Write("evidence.settings", Pattern(Sized));
                using (var withdrawn = new CancellationTokenSource())
                {
                    withdrawn.Cancel();
                    Assert.Equal(SettingsReadStatus.Unavailable, new SettingsFile(file, new CountingClock(CountingClock.Never)).Read(Cut, withdrawn.Token).Status);
                    Assert.Equal(SettingsReadStatus.Expired, new SettingsFile(file, new CountingClock(0)).Read(Cut, withdrawn.Token).Status);
                }
                using (var midway = new CancellationTokenSource())
                {
                    var clock = new CountingClock(CountingClock.Never, 3, () => midway.Cancel());
                    SettingsSnapshot read = new SettingsFile(file, clock).Read(Cut, midway.Token);
                    Assert.Equal(SettingsReadStatus.Unavailable, read.Status);
                    Assert.Null(read.Bytes);
                    AssertClosed(file);
                }
            }
        }

        // [Constraint] a read that fails after the open (a sharing reader locks the bytes) is Unavailable with no
        //   bytes, never empty or partial bytes, and the handle is closed.
        [Fact]
        public void Read_AnswersUnavailable_WhenTheReadFailsOnALockedRange()
        {
            using (var root = new OwnedSettingsRoot())
            {
                string file = root.Write("evidence.settings", Pattern(Sized));
                SettingsSnapshot read;
                using (var holder = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    holder.Lock(0, Sized);
                    read = new SettingsFile(file, new CountingClock(CountingClock.Never)).Read(Cut, CancellationToken.None);
                    holder.Unlock(0, Sized);
                }
                Assert.Equal(SettingsReadStatus.Unavailable, read.Status);
                Assert.Null(read.Bytes);
                AssertClosed(file);
            }
        }

        private static SettingsReadStatus Status(string location)
        {
            return new SettingsFile(location, new CountingClock(CountingClock.Never)).Read(Cut, CancellationToken.None).Status;
        }

        internal static byte[] Pattern(int length)
        {
            byte[] bytes = new byte[length];
            for (int i = 0; i < length; i++) bytes[i] = (byte)(i * 29 + (i >> 9));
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
    public sealed class SettingsAllocationCollection
    {
        internal const string Name = "settings allocation";
    }

    [Collection(SettingsAllocationCollection.Name)]
    public sealed class SettingsFileAllocationUnitTest
    {
        // [Constraint] a sparse file declaring 1.5 GiB is Unavailable after the admission reading alone, and the read
        //   allocates less than 1 MiB: no buffer for the declared length, nor a capped first part of it, exists before
        //   the comparison. A warm-up read of the same path keeps one-time costs out of the measurement. Allocation
        //   monitoring is a diagnostic of this test host's domain and changes nothing the reader does.
        [Fact]
        public void Read_AnswersUnavailable_ForALargeFile_WithoutAllocatingItsLength()
        {
            AppDomain.MonitoringIsEnabled = true;
            using (var root = new OwnedSettingsRoot())
            {
                string file = root.WriteSparse("declared.settings", 1536L << 20);
                var clock = new CountingClock(CountingClock.Never);
                var reader = new SettingsFile(file, clock);
                Assert.Equal(SettingsReadStatus.Unavailable, reader.Read(SettingsFileUnitTest.Cut, CancellationToken.None).Status);
                long before = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize;
                SettingsSnapshot read = reader.Read(SettingsFileUnitTest.Cut, CancellationToken.None);
                long allocated = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize - before;
                Assert.Equal(SettingsReadStatus.Unavailable, read.Status);
                Assert.Null(read.Bytes);
                Assert.Equal(2, clock.Readings);
                Assert.True(allocated < 1L << 20, "the over-bound read allocated " + allocated + " bytes");
                SettingsFileUnitTest.AssertClosed(file);
            }
        }
    }
}
