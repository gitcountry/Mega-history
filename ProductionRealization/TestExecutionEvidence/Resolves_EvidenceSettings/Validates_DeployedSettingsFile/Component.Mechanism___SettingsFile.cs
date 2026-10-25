// ◆ Reads the deployed file as one whole; reports a replacement in progress.
using System;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile
{
    // [Constraint] the location must be a fully qualified path, else Unavailable. The file is opened sharing read
    //   access only, so nothing can change it while it is read and the bytes are one whole version: an operator's
    //   rename-over, copy-over or delete is refused while a read holds the file, and the read returns the old version
    //   whole; a replacement made between reads gives the next read the new version whole. A holder whose access
    //   conflicts makes the open fail (Unavailable: a sharing conflict alone proves no replacement). A missing file
    //   in an existing directory is Absent; a missing directory or any other failed query is Unavailable, never
    //   Absent. The length from the open handle is compared with CeilingBytes before any buffer exists: over it is
    //   Unavailable, nothing read. Bytes that end before or continue past that length are TornReplacement. Every
    //   native step (the open, each read step, the final end-of-file read) is admitted against the original cut
    //   and cancellation, elapsed first; once either has ended nothing further is submitted, the handle is closed and
    //   the answer is Expired, or Unavailable when withdrawn. A storage call already admitted may return late
    //   (A32); the caller's final answer stays elapsed-first.
    internal sealed class SettingsFile : ISettingsFile
    {
        // [Constraint] the v1 read support limit for one settings snapshot (64 KiB); a complete file is a few
        //   kilobytes. It bounds the reader's allocation, not any evidence bound.
        internal const int CeilingBytes = 64 * 1024;
        internal const int StepBytes = 16 * 1024;

        private readonly string _location;
        private readonly TimeProvider _time;

        internal SettingsFile(string location, TimeProvider time)
        {
            _location = location;
            _time = time;
        }

        public SettingsSnapshot Read(MonotonicCut cut, CancellationToken cancellation)
        {
            SettingsSnapshot stop = Admit(cut, cancellation);
            if (stop != null) return stop;
            if (!Qualified(_location)) return Answer(SettingsReadStatus.Unavailable);
            FileStream stream;
            try
            {
                stream = new FileStream(_location, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.SequentialScan);
            }
            catch (FileNotFoundException)
            {
                return Answer(SettingsReadStatus.Absent);
            }
            catch (Exception e) when (Unreadable(e))
            {
                return Answer(SettingsReadStatus.Unavailable);
            }
            using (stream)
            {
                try
                {
                    return Whole(stream, cut, cancellation);
                }
                catch (Exception e) when (Unreadable(e))
                {
                    return Answer(SettingsReadStatus.Unavailable);
                }
            }
        }

        private SettingsSnapshot Whole(FileStream stream, MonotonicCut cut, CancellationToken cancellation)
        {
            long length = stream.Length;
            if (length > CeilingBytes) return Answer(SettingsReadStatus.Unavailable);
            byte[] bytes = new byte[length];
            int at = 0;
            while (at < bytes.Length)
            {
                SettingsSnapshot stop = Admit(cut, cancellation);
                if (stop != null) return stop;
                int got = stream.Read(bytes, at, Math.Min(StepBytes, bytes.Length - at));
                if (got == 0) return Answer(SettingsReadStatus.TornReplacement);
                at += got;
            }
            SettingsSnapshot last = Admit(cut, cancellation);
            if (last != null) return last;
            byte[] beyond = new byte[1];
            if (stream.Read(beyond, 0, 1) != 0) return Answer(SettingsReadStatus.TornReplacement);
            return new SettingsSnapshot(SettingsReadStatus.Read, bytes);
        }

        private SettingsSnapshot Admit(MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return Answer(SettingsReadStatus.Expired);
            if (end == CutEnd.Withdrawn) return Answer(SettingsReadStatus.Unavailable);
            return null;
        }

        private static bool Qualified(string location)
        {
            if (string.IsNullOrEmpty(location) || location.Length < 3) return false;
            return (location[1] == ':' && (location[2] == '\\' || location[2] == '/')) || location.StartsWith("\\\\", StringComparison.Ordinal);
        }

        private static bool Unreadable(Exception e)
        {
            return e is IOException || e is UnauthorizedAccessException || e is NotSupportedException || e is ArgumentException || e is System.Security.SecurityException;
        }

        private static SettingsSnapshot Answer(SettingsReadStatus status)
        {
            return new SettingsSnapshot(status, null);
        }
    }
}
