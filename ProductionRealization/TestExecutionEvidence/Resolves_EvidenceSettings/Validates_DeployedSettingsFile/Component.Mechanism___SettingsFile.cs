//◆ Reads one bounded, replacement-safe snapshot of deployed settings.
//◆ Best-known arts: snapshot isolation; bounded streaming; owned handles.
//◇ Minimal sufficiency: one handle holds a version; no settings cache.
using System;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Resolves_EvidenceSettings.Validates_DeployedSettingsFile
{
    internal sealed class SettingsFile : ISettingsFile
    {
        //◆ the v1 read support limit for one settings snapshot (64 KiB). It bounds the reader's allocation,
        //◆  not any evidence bound.
        //◇ A complete file is a few kilobytes.
        internal const int CeilingBytes = 64 * 1024;
        internal const int StepBytes = 16 * 1024;

        private readonly string _location;
        private readonly TimeProvider _time;

        internal SettingsFile(string location, TimeProvider time)
        {
            _location = location;
            _time = time;
        }

        //◆ Require an absolute path. Read-only sharing holds one version; conflicting holders mean Unavailable.
        //◆ Missing file means Absent only in an existing directory; other failed queries mean Unavailable.
        //◆ Admit open, each read and EOF against the original cut/token; final expiry precedes withdrawal.
        //◆ After every owned native call and the handle's own close, one centralized final answer is taken
        //◆  against the SAME cut/token: a native call that finishes late never hands back bytes, Absent or
        //◆  any other outcome the cut's own final word overrides. Close the handle on every path.
        public SettingsSnapshot Read(MonotonicCut cut, CancellationToken cancellation)
        {
            if (!Qualified(_location)) return Answer(SettingsReadStatus.Unavailable);
            SettingsSnapshot admission = Admit(cut, cancellation);
            if (admission != null) return admission;
            FileStream stream;
            try
            {
                stream = new FileStream(_location, FileMode.Open, FileAccess.Read, FileShare.Read);
            }
            catch (FileNotFoundException)
            {
                return FinalAnswer(Answer(SettingsReadStatus.Absent), cut, cancellation);
            }
            catch (Exception e) when (Unreadable(e))
            {
                return FinalAnswer(Answer(SettingsReadStatus.Unavailable), cut, cancellation);
            }
            SettingsSnapshot outcome;
            try
            {
                outcome = Whole(stream, cut, cancellation);
            }
            catch (Exception e) when (Unreadable(e))
            {
                outcome = Answer(SettingsReadStatus.Unavailable);
            }
            finally
            {
                stream.Dispose();
            }
            return FinalAnswer(outcome, cut, cancellation);
        }

        //◆ The one centralized final answer, taken after every owned native call and the handle's own close,
        //◆  against the SAME cut/token Admit already used: Expired outranks everything decided earlier, so a
        //◆  native call that finished late never hands back bytes, Absent or any other outcome this cut's own
        //◆  final word overrides. No further native work happens here: only the clock and the token are read.
        private SettingsSnapshot FinalAnswer(SettingsSnapshot outcome, MonotonicCut cut, CancellationToken cancellation)
        {
            SettingsSnapshot last = Admit(cut, cancellation);
            return last ?? outcome;
        }

        //◆ Check open-handle length before allocation; over CeilingBytes is Unavailable without reading.
        //◆ Short or excess bytes mean TornReplacement; bytes must belong to the one held version.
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
