//◆ Holds encoder exclusion through an exclusively opened lock file.
//◆ Best-known arts: OS-backed mutual exclusion; handle lifetime.
//◇ Minimal sufficiency: close or process exit releases custody; no lock service.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;

namespace Mega.TestExecutionEvidence.Encodes_EvidenceVideos.Admits_EncodingByHostCapacity
{
    //◆ One scope is one lock file, "encoder-<lower-case hex SHA-256 of the scope's UTF-8>.lock", in the
    //◆  configured directory, which must be fully qualified (a drive-relative or rooted-only path is Unavailable). Any
    //◆  nonempty settings text is a scope; equal text is the same file in every process. The file is opened for read
    //◆  with no sharing and is never inheritable, so Windows ends the hold when this handle closes or this process
    //◆  exits, and no child keeps it alive. The file itself is never deleted.
    //◆ Native admission: the cut and token are checked before creating the directory and before the open;
    //◆  once either has ended nothing further is submitted. The final answer reads elapsed time once, after the open:
    //◆  only when that reading is still inside the cut is the handle kept and Held answered; otherwise the handle is
    //◆  closed first and Expired (or Unavailable, withdrawn) answered, so no Held answer is lost and no hold is kept
    //◆  without one.
    //◆ One monitor guards only this memory and is never held across a native call. A scope this process
    //◆  holds answers Busy, and one it is opening or closing answers Unavailable, at once without a native call.
    internal sealed class EncoderExclusion : IEncoderExclusion
    {
        private const int SharingViolation = unchecked((int)0x80070020);
        private const int LockViolation = unchecked((int)0x80070021);

        private readonly string _directory;
        private readonly TimeProvider _time;
        private readonly object _gate = new object();
        private readonly Dictionary<string, Hold> _holds = new Dictionary<string, Hold>(StringComparer.Ordinal);

        internal EncoderExclusion(string exclusionDirectory, TimeProvider time)
        {
            _directory = exclusionDirectory;
            _time = time;
        }

        public ExclusionAnswer TryAcquire(string scope, MonotonicCut cut, CancellationToken cancellation)
        {
            if (string.IsNullOrEmpty(scope) || !FullyQualified(_directory)) return Final(scope, cut, cancellation, ExclusionStatus.Unavailable);
            var hold = new Hold();
            lock (_gate)
            {
                Hold existing;
                if (_holds.TryGetValue(scope, out existing)) return Final(scope, cut, cancellation, existing.Answer != null && !existing.Closing ? ExclusionStatus.Busy : ExclusionStatus.Unavailable);
                _holds.Add(scope, hold);
            }
            FileStream opened = null;
            bool kept = false;
            try
            {
                ExclusionStatus established = ExclusionStatus.Unavailable;
                try
                {
                    if (Admitted(cut, cancellation))
                    {
                        Directory.CreateDirectory(_directory);
                        if (Admitted(cut, cancellation)) opened = new FileStream(Path.Combine(_directory, LockFileName(scope)), FileMode.OpenOrCreate, FileAccess.Read, FileShare.None);
                    }
                }
                catch (IOException failure) when (failure.HResult == SharingViolation || failure.HResult == LockViolation)
                {
                    established = ExclusionStatus.Busy;
                }
                catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException || failure is ArgumentException || failure is NotSupportedException)
                {
                    established = ExclusionStatus.Unavailable;
                }
                CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
                if (opened == null || end != CutEnd.None) return Answer(scope, end, established);
                var answer = new ExclusionAnswer(ExclusionStatus.Held, scope);
                lock (_gate)
                {
                    hold.Stream = opened;
                    hold.Answer = answer;
                }
                kept = true;
                return answer;
            }
            finally
            {
                if (!kept)
                {
                    if (opened != null) opened.Dispose();
                    lock (_gate)
                    {
                        _holds.Remove(scope);
                    }
                }
            }
        }

        public void Release(ExclusionAnswer held)
        {
            if (held == null || held.Status != ExclusionStatus.Held || held.Scope == null) return;
            Hold hold;
            lock (_gate)
            {
                if (!_holds.TryGetValue(held.Scope, out hold) || !ReferenceEquals(hold.Answer, held) || hold.Closing) return;
                hold.Closing = true;
            }
            try
            {
                hold.Stream.Dispose();
            }
            finally
            {
                lock (_gate)
                {
                    _holds.Remove(held.Scope);
                }
            }
        }

        private bool Admitted(MonotonicCut cut, CancellationToken cancellation)
        {
            return cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested) == CutEnd.None;
        }

        private ExclusionAnswer Final(string scope, MonotonicCut cut, CancellationToken cancellation, ExclusionStatus established)
        {
            return Answer(scope, cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested), established);
        }

        private static ExclusionAnswer Answer(string scope, CutEnd end, ExclusionStatus established)
        {
            if (end == CutEnd.Expired) return new ExclusionAnswer(ExclusionStatus.Expired, scope);
            if (end == CutEnd.Withdrawn) return new ExclusionAnswer(ExclusionStatus.Unavailable, scope);
            return new ExclusionAnswer(established, scope);
        }

        private static bool FullyQualified(string directory)
        {
            if (string.IsNullOrEmpty(directory) || directory.Length < 3) return false;
            bool unc = (directory[0] == '\\' || directory[0] == '/') && (directory[1] == '\\' || directory[1] == '/');
            char drive = char.ToUpperInvariant(directory[0]);
            return unc || drive >= 'A' && drive <= 'Z' && directory[1] == ':' && (directory[2] == '\\' || directory[2] == '/');
        }

        private static string LockFileName(string scope)
        {
            const string Hex = "0123456789abcdef";
            byte[] digest;
            using (var sha = new SHA256Managed())
                digest = sha.ComputeHash(new UTF8Encoding(false, true).GetBytes(scope));
            var name = new StringBuilder("encoder-", 8 + 64 + 5);
            for (int i = 0; i < digest.Length; i++) name.Append(Hex[digest[i] >> 4]).Append(Hex[digest[i] & 0xF]);
            return name.Append(".lock").ToString();
        }

        //◆ Answer null: the open is in flight; Closing: Release is closing it. Either way the scope is not
        //◆  free for another call in this process yet.
        private sealed class Hold
        {
            internal FileStream Stream;
            internal ExclusionAnswer Answer;
            internal bool Closing;
        }
    }
}
