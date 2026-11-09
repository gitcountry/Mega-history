//◆ Checks whole settings versions, absence/unavailability, replacement, ceilings and closed handles.
//◆ Best-known arts: filesystem integration tests; admission boundary cases.
//◇ Minimal sufficiency: one owned root and real reader; no deployment service.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile;
using Mega.Tests.TestFacilities.Controls_TestTime;
using Xunit;

namespace Mega.Tests.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile
{
    public sealed class SettingsFileUnitTest
    {
        private static readonly MonotonicCut Cut = new MonotonicCut(0, TimeSpan.FromSeconds(5));

        //◆ 40 KiB is three read steps of SettingsFile.StepBytes (16, 16, 8 KiB), so a whole read takes six
        //◆  clock readings: before opening, before each step, before the end-of-file read, and the one
        //◆  centralized final answer taken after the handle closes.
        private const int Sized = 40 * 1024;
        private const long SizedReadings = 6;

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
                root.RequireExclusiveOpen(file);
                SettingsSnapshot empty = new SettingsFile(root.Write("empty.settings", new byte[0]), new CountingClock(CountingClock.Never)).Read(Cut, CancellationToken.None);
                Assert.Equal(SettingsReadStatus.Read, empty.Status);
                Assert.Empty(empty.Bytes);
            }
        }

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

        //◇ Twin: once the read ended, a replacement succeeds and the next read returns the new version.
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
                //◆ Before-open plus the one centralized final answer after the handle closes: the ceiling
                //◆  check itself still never reads a clock, covering the final boundary, not relaxing it.
                Assert.Equal(2, clock.Readings);
                root.RequireExclusiveOpen(over);
                string exact = root.Write("exact.settings", Pattern(SettingsFile.CeilingBytes));
                Assert.Equal(SettingsFile.CeilingBytes, new SettingsFile(exact, new CountingClock(CountingClock.Never)).Read(Cut, CancellationToken.None).Bytes.Length);
            }
        }

        //◇ an exclusive holder would make the open answer Unavailable, as the unlapsed twin shows, so Expired
        //◇  here shows that admission precedes the open.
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

        //◇ one reading more is the exactly sufficient twin and reads the file. The loop's own last iteration
        //◇  (SizedReadings - 1) now reaches the centralized final answer itself, not just the five admits
        //◇  Whole already made: Whole legitimately finishes and would return Read, and only the final check
        //◇  demotes it -- the omitted final boundary this correction closes, not a relaxed proof.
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
                    root.RequireExclusiveOpen(file);
                }
                Assert.Equal(SettingsReadStatus.Read, new SettingsFile(file, new CountingClock(SizedReadings)).Read(Cut, CancellationToken.None).Status);
            }
        }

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
                    root.RequireExclusiveOpen(file);
                }
            }
        }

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
                root.RequireExclusiveOpen(file);
            }
        }

        //◆ Isolates the centralized final answer from every earlier admission: a clock/token that never
        //◆  lapses or cancels through all five internal checks lets Whole legitimately finish and would
        //◆  return Read -- only the final check, immediately after the handle closes, ends the cut, first by
        //◆  expiry and then (on a fresh read) by withdrawal. Neither demoted answer leaves the handle held or
        //◆  any state behind: an unrelated healthy read of the same file afterward still returns the content.
        [Fact]
        public void Read_FinalAnswerOverridesAFullyReadVersion_WhenTheCutEndsOnlyAtThatLastCheck()
        {
            using (var root = new OwnedSettingsRoot())
            {
                byte[] content = Pattern(Sized);
                string file = root.Write("evidence.settings", content);

                SettingsSnapshot expired = new SettingsFile(file, new CountingClock(SizedReadings - 1)).Read(
                    Cut, CancellationToken.None);
                Assert.Equal(SettingsReadStatus.Expired, expired.Status);
                Assert.Null(expired.Bytes);
                root.RequireExclusiveOpen(file);

                using (var midway = new CancellationTokenSource())
                {
                    var clock = new CountingClock(CountingClock.Never, SizedReadings, () => midway.Cancel());
                    SettingsSnapshot withdrawn = new SettingsFile(file, clock).Read(Cut, midway.Token);
                    Assert.Equal(SettingsReadStatus.Unavailable, withdrawn.Status);
                    Assert.Null(withdrawn.Bytes);
                    root.RequireExclusiveOpen(file);
                }

                SettingsSnapshot healthy = new SettingsFile(file, new CountingClock(CountingClock.Never)).Read(
                    Cut, CancellationToken.None);
                Assert.Equal(SettingsReadStatus.Read, healthy.Status);
                Assert.Equal(content, healthy.Bytes);
            }
        }

        private static SettingsReadStatus Status(string location)
        {
            return new SettingsFile(location, new CountingClock(CountingClock.Never)).Read(Cut, CancellationToken.None).Status;
        }

        private static byte[] Pattern(int length)
        {
            byte[] bytes = new byte[length];
            for (int i = 0; i < length; i++) bytes[i] = (byte)(i * 29 + (i >> 9));
            return bytes;
        }

    }

    //◆ cases that measure this application domain's allocations run alone, never beside another case.
    [CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class SettingsAllocationCollection
    {
        internal const string Name = "settings allocation";
    }

    [Collection(SettingsAllocationCollection.Name)]
    public sealed class SettingsFileAllocationUnitTest
    {
        //◆ Sparse 1.5 GiB settings file: Unavailable after admission alone, allocating <1 MiB before any length-based
        //◆ buffer.
        //◇ Same-path warmup removes one-time costs; domain allocation monitoring changes no reader behavior.
        [Fact]
        public void Read_AnswersUnavailable_ForALargeFile_WithoutAllocatingItsLength()
        {
            AppDomain.MonitoringIsEnabled = true;
            using (var root = new OwnedSettingsRoot())
            {
                string file = root.WriteSparse("declared.settings", 1536L << 20);
                var clock = new CountingClock(CountingClock.Never);
                var reader = new SettingsFile(file, clock);
                var cut = new MonotonicCut(0, TimeSpan.FromSeconds(5));
                Assert.Equal(SettingsReadStatus.Unavailable, reader.Read(cut, CancellationToken.None).Status);
                long before = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize;
                SettingsSnapshot read = reader.Read(cut, CancellationToken.None);
                long allocated = AppDomain.CurrentDomain.MonitoringTotalAllocatedMemorySize - before;
                Assert.Equal(SettingsReadStatus.Unavailable, read.Status);
                Assert.Null(read.Bytes);
                //◆ Before-open plus the final answer, twice over for the two calls: the final check is a
                //◆  clock/token read only, so it adds no length-based allocation either.
                Assert.Equal(4, clock.Readings);
                Assert.True(allocated < 1L << 20, "the over-bound read allocated " + allocated + " bytes");
                root.RequireExclusiveOpen(file);
            }
        }
    }
}
