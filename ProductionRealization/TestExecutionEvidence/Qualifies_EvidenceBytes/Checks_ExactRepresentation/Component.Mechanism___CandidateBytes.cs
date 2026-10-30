// ◆ Scoped bounded local-file or inline read; decides nothing. Each call owns the file handle and buffer it opens and
//   closes them itself; a read still acting when the cut lapses keeps them inside this Mechanism until it returns, then
//   closes them. No handle crosses the port.
using System;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;

namespace Mega.TestExecutionEvidence.Qualifies_EvidenceBytes.Checks_ExactRepresentation
{
    // [Constraint] a read proceeds in steps of at most StepBytes. Before opening, before each step and before the
    //   final end-of-file read it checks the original cut and cancellation, elapsed first: Expired, or Unavailable
    //   when withdrawn; once either has ended nothing further is submitted, and an open handle is closed before the
    //   answer.
    // [Constraint] a locator is read only when it is a fully qualified path strictly beneath the allowed root
    //   (lexical containment; a reparse point inside the root is not resolved), else Unavailable. The file is opened
    //   sharing read access only, so no writer can change it while it is read: a holder whose access or sharing
    //   excludes that (a writer already open) answers Changed, since stable exact bytes could not be held; a missing,
    //   denied or failed open or read (a locked byte range included) answers Unavailable, never empty bytes. The
    //   length is read from the open handle and compared with the ceiling before any buffer exists (OverBound).
    //   Bytes that end early or continue past that length answer Changed; under the exclusion these two branches are
    //   unreachable and stay as a fail-closed guard. On local NTFS, while the handle is held, opening for write
    //   (which truncation and a writable mapped view need), delete and rename are refused, and a writable mapped
    //   view made before the read makes the open answer Changed; other file systems and redirectors are unobserved.
    // [Constraint] inline bytes are copied in the same steps; a missing (default) array is Unavailable, never empty.
    internal sealed class CandidateBytes : ICandidateBytes
    {
        internal const int StepBytes = 64 * 1024;
        private const int SharingViolation = unchecked((int)0x80070020);
        private const int LockViolation = unchecked((int)0x80070021);

        private readonly string _root;
        private readonly TimeProvider _time;

        internal CandidateBytes(string allowedRoot, TimeProvider time)
        {
            _root = Rooted(allowedRoot);
            _time = time;
        }

        public CandidateRead Read(CandidateSource source, long byteCeiling, MonotonicCut cut, CancellationToken cancellation)
        {
            if (source == null || byteCeiling < 0) return Answer(CandidateReadStatus.Unavailable);
            if (source.Kind == CandidateSourceKind.InlineBytes) return Inline(source.InlineBytes, byteCeiling, cut, cancellation);
            if (source.Kind == CandidateSourceKind.Locator) return Located(source.Locator, byteCeiling, cut, cancellation);
            return Answer(CandidateReadStatus.Unavailable);
        }

        private CandidateRead Inline(ImmutableArray<byte> inline, long ceiling, MonotonicCut cut, CancellationToken cancellation)
        {
            if (inline.IsDefault) return Answer(CandidateReadStatus.Unavailable);
            if (inline.Length > ceiling) return Answer(CandidateReadStatus.OverBound);
            byte[] copy = new byte[inline.Length];
            int at = 0;
            do
            {
                CandidateRead stop = Admit(cut, cancellation);
                if (stop != null) return stop;
                int step = Math.Min(StepBytes, copy.Length - at);
                inline.CopyTo(at, copy, at, step);
                at += step;
            }
            while (at < copy.Length);
            return new CandidateRead(CandidateReadStatus.Read, copy, copy.Length);
        }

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

        private CandidateRead Drain(FileStream stream, long ceiling, MonotonicCut cut, CancellationToken cancellation)
        {
            long length = stream.Length;
            if (length > ceiling) return Answer(CandidateReadStatus.OverBound);
            byte[] bytes = new byte[length];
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
