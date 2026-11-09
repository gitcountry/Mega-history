//◆ Scope: Owns one bounded candidate snapshot and its handle until the actual read returns.
//◆ Best-known arts: bounded streaming; exact resource ownership.
//◇ Minimal sufficiency: one rooted local file only; no handle crosses the port.
using System;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    internal sealed class CandidateBytes : ICandidateBytes
    {
        internal const int StepBytes = 64 * 1024;
        //◇ CiteReliedOnFact:
        //◇   Source:     .NET Framework byte-array limits.
        //◇   Fact:       A byte array cannot have more than 0x7FFFFFC7 elements.
        private const int MaximumByteArrayLength = 0x7FFFFFC7;
        private const int SharingViolation = unchecked((int)0x80070020);
        private const int LockViolation = unchecked((int)0x80070021);

        private readonly string _root;
        private readonly TimeProvider _time;

        internal CandidateBytes(string allowedRoot, TimeProvider time)
        {
            _root = Rooted(allowedRoot);
            _time = time;
        }

        //◆ Scope:
        //◆   Covers:     One fully qualified locator lexically beneath the allowed root.
        //◆   Excludes:   Resolution of reparse points inside the root.
        //◆ Duty:
        //◆   Actor:      The candidate reader.
        //◆   Do:         Check the original cut and cancellation, elapsed first, before opening, each bounded read and
        //◆               the end-of-file probe. Close any acquired handle before answering.
        public CandidateRead Read(string locator, long byteCeiling, MonotonicCut cut, CancellationToken cancellation)
        {
            if (byteCeiling < 0) return Answer(CandidateReadStatus.Unavailable);
            return Located(locator, byteCeiling, cut, cancellation);
        }

        //◆ BoundInference:
        //◆   From:       A sharing or lock violation on open, or bytes that end early or extend past the held length.
        //◆   Warrants:   Changed because stable exact bytes could not be established.
        //◆ BoundInference:
        //◆   From:       Other open failures or a read failure, including a locked range.
        //◆   Warrants:   Unavailable without bytes.
        //◇ CiteReliedOnFact:
        //◇   Source:     Observed local NTFS behavior with read sharing only.
        //◇   Fact:       The held handle denies writing, writable mapping, deletion and rename. An existing writable
        //◇               mapping prevents the stable open. Other file systems and redirectors remain unobserved.
        private CandidateRead Located(string locator, long ceiling, MonotonicCut cut, CancellationToken cancellation)
        {
            string path = Contained(locator);
            if (path == null) return Answer(CandidateReadStatus.Unavailable);
            CandidateRead stop = Admit(cut, cancellation);
            if (stop != null) return stop;
            FileStream stream;
            try
            {
                stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.SequentialScan);
            }
            catch (IOException e) when (e.HResult == SharingViolation || e.HResult == LockViolation)
            {
                return Answer(CandidateReadStatus.Changed);
            }
            catch (Exception e) when (Unreadable(e))
            {
                return Answer(CandidateReadStatus.Unavailable);
            }
            using (stream)
            {
                try
                {
                    return Drain(stream, ceiling, cut, cancellation);
                }
                catch (Exception e) when (Unreadable(e))
                {
                    return Answer(CandidateReadStatus.Unavailable);
                }
            }
        }

        //◆ BoundInference:
        //◆   From:       The held length exceeds the caller's byte ceiling or the runtime byte-array limit.
        //◆   Warrants:   OverBound before a candidate buffer is allocated.
        private CandidateRead Drain(FileStream stream, long ceiling, MonotonicCut cut, CancellationToken cancellation)
        {
            long length = stream.Length;
            if (length > ceiling || length > MaximumByteArrayLength) return Answer(CandidateReadStatus.OverBound);
            byte[] bytes = new byte[(int)length];
            int at = 0;
            while (at < bytes.Length)
            {
                CandidateRead stop = Admit(cut, cancellation);
                if (stop != null) return stop;
                int got = stream.Read(bytes, at, Math.Min(StepBytes, bytes.Length - at));
                if (got == 0) return Answer(CandidateReadStatus.Changed);
                at += got;
            }
            CandidateRead last = Admit(cut, cancellation);
            if (last != null) return last;
            byte[] beyond = new byte[1];
            if (stream.Read(beyond, 0, 1) != 0) return Answer(CandidateReadStatus.Changed);
            return new CandidateRead(CandidateReadStatus.Read, bytes, bytes.Length);
        }

        private CandidateRead Admit(MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end == CutEnd.Expired) return Answer(CandidateReadStatus.Expired);
            if (end == CutEnd.Withdrawn) return Answer(CandidateReadStatus.Unavailable);
            return null;
        }

        private string Contained(string locator)
        {
            if (_root == null || string.IsNullOrEmpty(locator) || locator.Length < 3) return null;
            bool qualified = (locator[1] == ':' && (locator[2] == '\\' || locator[2] == '/')) || locator.StartsWith("\\\\", StringComparison.Ordinal);
            if (!qualified) return null;
            string full;
            try
            {
                full = Path.GetFullPath(locator);
            }
            catch (Exception e) when (Unreadable(e))
            {
                return null;
            }
            if (full.Length <= _root.Length || !full.StartsWith(_root, StringComparison.OrdinalIgnoreCase)) return null;
            return full;
        }

        private static string Rooted(string allowedRoot)
        {
            if (string.IsNullOrEmpty(allowedRoot)) return null;
            try
            {
                return Path.GetFullPath(allowedRoot).TrimEnd('\\', '/') + "\\";
            }
            catch (Exception e) when (Unreadable(e))
            {
                return null;
            }
        }

        private static bool Unreadable(Exception e)
        {
            return e is IOException || e is UnauthorizedAccessException || e is NotSupportedException || e is ArgumentException || e is System.Security.SecurityException;
        }

        private static CandidateRead Answer(CandidateReadStatus status)
        {
            return new CandidateRead(status, null, 0);
        }
    }
}
