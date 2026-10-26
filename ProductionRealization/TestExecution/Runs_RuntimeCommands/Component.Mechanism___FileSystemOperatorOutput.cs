// ◆ Creates one new report or verified extraction file and owns its physical native write/close exit.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecution.Runs_RuntimeCommands
{
    // [Constraint] Native course of the one admitted write, each step preceded by the elapsed-first check of the
    //   original cut and by closure: destination queries (drive kind, drive substitution, every ancestor's attributes),
    //   a CreateNew open with write-through, writes in steps of at most StepBytes, a durable flush, then close. A file
    //   this call created but did not finish writing and closing is deleted by this call before it answers; a
    //   finished, closed file is kept even when the answer is not Written. An existing name is AlreadyExists and is
    //   never opened for writing. The work runs on the caller's thread, so a returned CreateNew has no native tail.
    internal sealed class FileSystemOperatorOutput : IOperatorOutputFile
    {
        private const int StepBytes = 64 * 1024;
        private const int FileExists = unchecked((int)0x80070050);
        private const int AlreadyExists = unchecked((int)0x800700B7);
        // [Constraint] Private wake pace of Retire's bounded wait, so a withdrawn caller is observed; not a product
        //   setting.
        private static readonly TimeSpan RetireWake = TimeSpan.FromMilliseconds(50);
        private readonly TimeProvider _time;
        private readonly object _gate = new object();
        private bool _admitted;
        private bool _closed;
        private bool _acting;

        internal FileSystemOperatorOutput(TimeProvider time) { _time = time; }

        public OperatorOutputWrite CreateNew(string directory, string fileName, byte[] content, MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate)
            {
                if (Ended(cut, cancellation)) return OperatorOutputWrite.Expired;
                if (_closed || _admitted) return OperatorOutputWrite.Unavailable;
                if (content == null || !LocalPathText.Canonical(directory) || !LocalPathText.SafeLeaf(fileName)) return OperatorOutputWrite.Invalid;
                _admitted = true;
                _acting = true;
            }
            try
            {
                return Write(directory, fileName, content, cut, cancellation);
            }
            finally
            {
                lock (_gate)
                {
                    _acting = false;
                    Monitor.PulseAll(_gate);
                }
            }
        }

        public OperatorOutputRetire Retire(MonotonicCut cut, CancellationToken cancellation)
        {
            lock (_gate)
            {
                _closed = true;
                while (_acting)
                {
                    TimeSpan elapsed = _time.GetElapsedTime(cut.EntryTimestamp);
                    if (cut.End(elapsed, cancellation.IsCancellationRequested) != CutEnd.None) return OperatorOutputRetire.Owed;
                    TimeSpan remaining = cut.Remaining(elapsed);
                    Monitor.Wait(_gate, MonotonicCut.ArmInterval(remaining < RetireWake ? remaining : RetireWake));
                }
                return OperatorOutputRetire.Retired;
            }
        }

        private OperatorOutputWrite Write(string directory, string fileName, byte[] content, MonotonicCut cut, CancellationToken cancellation)
        {
            OperatorOutputWrite? refused = Destination(directory, cut, cancellation);
            if (refused.HasValue) return Final(cut, cancellation, refused.Value);
            string path = directory[directory.Length - 1] == '\\' ? directory + fileName : directory + "\\" + fileName;
            if (Stopped(cut, cancellation)) return Final(cut, cancellation, OperatorOutputWrite.Unavailable);
            FileStream stream;
            try { stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough); }
            catch (IOException failure) when (failure.HResult == FileExists || failure.HResult == AlreadyExists) { return Final(cut, cancellation, OperatorOutputWrite.AlreadyExists); }
            catch (Exception failure) when (Storage(failure)) { return Final(cut, cancellation, OperatorOutputWrite.Unavailable); }
            OperatorOutputWrite outcome = OperatorOutputWrite.Unavailable;
            bool finished = false;
            try
            {
                bool stopped = false;
                for (int offset = 0; offset < content.Length && !stopped; offset += StepBytes)
                {
                    stopped = Stopped(cut, cancellation);
                    if (!stopped) stream.Write(content, offset, Math.Min(StepBytes, content.Length - offset));
                }
                if (!stopped && !Stopped(cut, cancellation))
                {
                    stream.Flush(true);
                    stream.Dispose();
                    finished = true;
                    if (!Closing()) outcome = OperatorOutputWrite.Written;
                }
            }
            catch (Exception failure) when (Storage(failure)) { outcome = OperatorOutputWrite.Unavailable; }
            if (!finished)
            {
                try { stream.Dispose(); } catch (Exception failure) when (Storage(failure)) { }
                try { File.Delete(path); } catch (Exception failure) when (Storage(failure)) { }
            }
            return Final(cut, cancellation, outcome);
        }

        // [Constraint] null when the destination directory is admitted; otherwise the refusal or stop.
        private OperatorOutputWrite? Destination(string directory, MonotonicCut cut, CancellationToken cancellation)
        {
            try
            {
                if (Stopped(cut, cancellation)) return OperatorOutputWrite.Unavailable;
                string drive = directory.Substring(0, 2);
                DriveType type = new DriveInfo(drive).DriveType;
                if (type != DriveType.Fixed && type != DriveType.Removable && type != DriveType.Ram) return OperatorOutputWrite.Invalid;
                if (Stopped(cut, cancellation)) return OperatorOutputWrite.Unavailable;
                var target = new StringBuilder(1024);
                if (QueryDosDevice(drive, target, target.Capacity) == 0) return OperatorOutputWrite.Unavailable;
                if (target.ToString().StartsWith("\\??\\", StringComparison.Ordinal)) return OperatorOutputWrite.Invalid;
                for (int end = 4; end <= directory.Length; end++)
                {
                    if (end < directory.Length && directory[end] != '\\') continue;
                    if (Stopped(cut, cancellation)) return OperatorOutputWrite.Unavailable;
                    FileAttributes attributes = File.GetAttributes(directory.Substring(0, end));
                    if ((attributes & FileAttributes.ReparsePoint) != 0 || (attributes & FileAttributes.Directory) == 0) return OperatorOutputWrite.Invalid;
                }
                return null;
            }
            catch (FileNotFoundException) { return OperatorOutputWrite.Invalid; }
            catch (DirectoryNotFoundException) { return OperatorOutputWrite.Invalid; }
            catch (Exception failure) when (Storage(failure)) { return OperatorOutputWrite.Unavailable; }
        }

        private static bool Storage(Exception failure)
        {
            return failure is IOException || failure is UnauthorizedAccessException || failure is SecurityException || failure is ArgumentException || failure is NotSupportedException;
        }

        private bool Stopped(MonotonicCut cut, CancellationToken cancellation)
        {
            return Ended(cut, cancellation) || Closing();
        }

        private bool Closing()
        {
            lock (_gate) return _closed;
        }

        private bool Ended(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested) != CutEnd.None;
        }

        // [Constraint] The one final answer, elapsed first and then withdrawal, after this call's own cleanup.
        private OperatorOutputWrite Final(MonotonicCut cut, CancellationToken cancellation, OperatorOutputWrite outcome)
        {
            return Ended(cut, cancellation) ? OperatorOutputWrite.Expired : outcome;
        }

        [DllImport("kernel32.dll", EntryPoint = "QueryDosDeviceW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern int QueryDosDevice(string deviceName, StringBuilder targetPath, int maximum);
    }
}
