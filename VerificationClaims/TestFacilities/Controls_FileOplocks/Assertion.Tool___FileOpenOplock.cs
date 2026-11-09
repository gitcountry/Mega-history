//◆ Scope: Calibrates held file opens, no-open silence and refused oplock acquisition.
//◆ Best-known arts: positive and negative calibration; bounded real-effect tests.
//◇ Minimal sufficiency: One owned file and explicit threads avoid machine-wide blocking.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace Mega.Tests.TestFacilities.Controls_FileOplocks
{
    //◆ Invariant:    Each wait uses a watchdog independent of the facility, and the competing open has its own thread.
    public sealed class FileOpenOplockToolTest : IDisposable
    {
        private const int ErrorFileNotFound = 2;
        private const int ErrorOplockNotGranted = 300;
        private static readonly TimeSpan Watchdog = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(500);
        private static readonly byte[] Content = { 0x6f, 0x70, 0x6c, 0x6f, 0x63, 0x6b };
        private readonly string _directory;
        private readonly List<FileOpenOplock> _oplocks = new List<FileOpenOplock>();
        private readonly List<Task> _opens = new List<Task>();

        public FileOpenOplockToolTest()
        {
            _directory = Path.Combine(Path.GetTempPath(), "file-oplock-" + Guid.NewGuid().ToString("N").Substring(0, 12));
            if (Directory.Exists(_directory) || File.Exists(_directory)) throw new InvalidOperationException("owned directory already exists: " + _directory);
            Directory.CreateDirectory(_directory);
        }

        [Fact]
        public void FileOpenOplock_HoldsAnotherOpen_UntilClose()
        {
            string path = OwnedFile("held");
            FileOpenOplock oplock = Oplock(path);

            Task<long> opening = OpenElsewhere(path);
            Assert.True(oplock.WaitBreak(Watchdog), "the other open never broke the oplock");
            Assert.False(opening.Wait(Quiet), "the other open completed while the oplock was held");
            oplock.Close();

            Assert.True(opening.Wait(Watchdog), "the other open was not released by Close");
            Assert.Equal(Content.Length, opening.Result);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Observe silence before submitting the competing open.
        //◇   Because:    The same oplock subsequently signals its break.
        [Fact]
        public void FileOpenOplock_ReportsNoBreak_WhileNoOtherOpenArrives()
        {
            string path = OwnedFile("quiet");
            FileOpenOplock oplock = Oplock(path);

            Assert.False(oplock.WaitBreak(Quiet), "a break was reported although no other open arrived");

            Task<long> opening = OpenElsewhere(path);
            Assert.True(oplock.WaitBreak(Watchdog), "the first open after the quiet window never broke the oplock");
            oplock.Close();
            Assert.True(opening.Wait(Watchdog), "the other open was not released by Close");
            Assert.Equal(Content.Length, opening.Result);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Hold an extra file handle for the refused-grant case.
        //◇   Because:    Closing that handle lets the same file serve as a grant control.
        [Fact]
        public void FileOpenOplock_Open_FailsTheSetup_WhenARefusalPersists()
        {
            string path = OwnedFile("refused");
            Exception failure;
            var waited = Stopwatch.StartNew();
            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                Task<Exception> opening = Task.Factory.StartNew(() => Refusal(path), TaskCreationOptions.LongRunning);
                _opens.Add(opening);
                Assert.True(opening.Wait(Watchdog), "the setup did not end while the refusal persisted");
                failure = opening.Result;
            }
            waited.Stop();

            var refused = Assert.IsType<InvalidOperationException>(failure);
            var inner = Assert.IsType<Win32Exception>(refused.InnerException);
            Assert.Equal(ErrorOplockNotGranted, inner.NativeErrorCode);
            Assert.True(waited.Elapsed >= TimeSpan.FromSeconds(1), "the setup gave up without retrying, after " + waited.Elapsed);

            FileOpenOplock granted = Oplock(path);
            granted.Close();
        }

        [Fact]
        public void FileOpenOplock_Open_OfAMissingFile_FailsWithoutRetry_AndCreatesNothing()
        {
            string path = Path.Combine(_directory, "missing");

            var missing = Assert.Throws<Win32Exception>(() => FileOpenOplock.Open(path));

            Assert.Equal(ErrorFileNotFound, missing.NativeErrorCode);
            Assert.False(File.Exists(path));
            Assert.Empty(Directory.GetFileSystemEntries(_directory));
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Bound the deletion retries.
        //◇   Because:    Windows completes deletion after the last handle closes.
        public void Dispose()
        {
            var problems = new List<string>();
            foreach (FileOpenOplock oplock in _oplocks) oplock.Close();
            foreach (Task open in _opens)
            {
                try
                {
                    if (!open.Wait(Watchdog)) problems.Add("another open did not end after its oplock closed");
                }
                catch (AggregateException) { }
            }
            Exception refused = null;
            for (int attempt = 0; attempt < 40 && Directory.Exists(_directory); attempt++)
            {
                try { Directory.Delete(_directory, true); }
                catch (IOException failure) { refused = failure; Thread.Sleep(50); }
                catch (UnauthorizedAccessException failure) { refused = failure; Thread.Sleep(50); }
            }
            if (Directory.Exists(_directory)) problems.Add("owned directory was not removed: " + (refused == null ? "" : refused.Message));
            if (problems.Count > 0) throw new InvalidOperationException("cleanup refused: " + string.Join("; ", problems));
        }

        private string OwnedFile(string name)
        {
            string path = Path.Combine(_directory, name);
            File.WriteAllBytes(path, Content);
            return path;
        }

        private FileOpenOplock Oplock(string path)
        {
            FileOpenOplock oplock = FileOpenOplock.Open(path);
            _oplocks.Add(oplock);
            return oplock;
        }

        private Task<long> OpenElsewhere(string path)
        {
            Task<long> opening = Task.Factory.StartNew(() =>
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) return stream.Length;
            }, TaskCreationOptions.LongRunning);
            _opens.Add(opening);
            return opening;
        }

        //◆ Duty:
        //◆   Actor:      The calibration
        //◆   Do:         Close an unexpected grant immediately and report that the refusal did not occur.
        private static Exception Refusal(string path)
        {
            try
            {
                FileOpenOplock.Open(path).Close();
                return null;
            }
            catch (Exception failure) { return failure; }
        }
    }
}
