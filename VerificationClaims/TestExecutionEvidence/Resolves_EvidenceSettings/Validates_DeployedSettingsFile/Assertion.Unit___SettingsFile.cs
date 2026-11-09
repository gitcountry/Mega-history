//◆ Scope: Checks whole settings versions, absence/unavailability, replacement, ceilings and closed handles.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Read 40 KiB in three known steps.
        //◇   Because:    The six clock readings cover open, each step, EOF and the post-close answer.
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
                Assert.Equal(2, clock.Readings);
                root.RequireExclusiveOpen(over);
                string exact = root.Write("exact.settings", Pattern(SettingsFile.CeilingBytes));
                Assert.Equal(SettingsFile.CeilingBytes, new SettingsFile(exact, new CountingClock(CountingClock.Never)).Read(Cut, CancellationToken.None).Bytes.Length);
            }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold an exclusive handle before the expired and healthy twins.
        //◇   Because:    The differing statuses distinguish pre-open admission from a refused open.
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

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Move lapse by one clock read.
        //◇   Because:    The healthy twin and final-boundary twin differ at the answer after close.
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

        //◆ Scope:        Expiry and withdrawal at the final check after close, with a healthy following read.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Leave all five admissions healthy.
        //◇   Because:    Only the post-close check can demote the observed complete read.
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

    //◆ Invariant:    Allocation cases run alone in their application domain.
    [CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class SettingsAllocationCollection
    {
        internal const string Name = "settings allocation";
    }

    [Collection(SettingsAllocationCollection.Name)]
    public sealed class SettingsFileAllocationUnitTest
    {
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Warm the same sparse 1.5 GiB file before measuring.
        //◇   Because:    One-time costs must not obscure refusal below the 1 MiB allocation bar.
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
                Assert.Equal(4, clock.Readings);
                Assert.True(allocated < 1L << 20, "the over-bound read allocated " + allocated + " bytes");
                root.RequireExclusiveOpen(file);
            }
        }
    }
}
