// ◆ Owns native publication paths, fixed profile capacities, original-cut admission and scoped file operations.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Derives_ReviewFoundation;

namespace Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed partial class PublicationStore : IPublicationStore
    {
        private const string IndexName = ".bundle-index";
        private const string FailureName = ".failure-record";
        private const string StagingPrefix = ".staging-";
        private const string IndexHeader = "mega-bundle-index/1";
        private const int MaxPathLength = 240;
        internal const int MaxFilePath = 259;
        internal const int MaxDirectoryPath = 247;
        internal const int StagingOverhead = 1 + 9 + 1 + 32 + 1;
        internal const int MaxKeyLength = 96;
        private const int MaxSegmentLength = 100;
        private const int ChunkBytes = 81920;
        private const long FixedReadStateBytes = 16384;

        private readonly string _root;
        private readonly IExecutionWriteTail _writeTail;
        private readonly IProjectionRules _projection;
        private readonly TimeProvider _time;
        private readonly PublicationReadAdmissionLimits _readAdmission;
        private readonly int _maxActivePublications;
        private readonly long _maxPublicationResidentBytes;
        private readonly long _maxTotalPublicationResidentBytes;
        private readonly object _capacityGate = new object();
        private int _activePublications;
        private long _publicationResidentBytes;

        internal PublicationStore(string publicationRoot, IExecutionWriteTail writeTail, TimeProvider time, IProjectionRules projection,
            PublicationReadAdmissionLimits readAdmission, int maxActivePublications,
            long maxPublicationResidentBytes, long maxTotalPublicationResidentBytes)
        {
            _root = publicationRoot; _writeTail = writeTail; _time = time; _projection = projection; _readAdmission = readAdmission;
            _maxActivePublications = maxActivePublications; _maxPublicationResidentBytes = maxPublicationResidentBytes;
            _maxTotalPublicationResidentBytes = maxTotalPublicationResidentBytes;
        }

        // [Constraint] exact legacy producer/reader path grammar, present since the first publication body: relative
        //   segments contain only ASCII alnum/-_., length1–100, none starting '.', total<=240. This restriction does
        //   not apply to original fact strings (exact UTF16) or imply that the configured absolute root is ASCII.
        private static bool UsablePath(string path)
        {
            if (string.IsNullOrEmpty(path) || path.Length > MaxPathLength) return false;
            int segment = 0;
            for (int i = 0; i < path.Length; i++)
            {
                char value = path[i];
                if (value == '/')
                {
                    if (segment == 0) return false;
                    segment = 0; continue;
                }
                if (!(value >= 'a' && value <= 'z' || value >= 'A' && value <= 'Z'
                    || value >= '0' && value <= '9' || value == '-' || value == '_' || value == '.')) return false;
                if (segment == 0 && value == '.' || ++segment > MaxSegmentLength) return false;
            }
            return segment > 0;
        }

        private static string Native(string relativePath)
        { return relativePath.Replace('/', Path.DirectorySeparatorChar); }

        private bool WithinPathBudget(string key, string relativePath)
        {
            string staging = Path.Combine(_root, StagingPrefix + key + "-" + new string('0', 32));
            string full = Path.Combine(staging, Native(relativePath));
            return full.Length <= MaxFilePath && full.LastIndexOf(Path.DirectorySeparatorChar) <= MaxDirectoryPath;
        }

        private static string Key(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > MaxKeyLength || id[0] == '.' || id[id.Length - 1] == '.') return null;
            for (int i = 0; i < id.Length; i++)
            {
                char value = id[i];
                if (!(value >= 'a' && value <= 'z' || value >= 'A' && value <= 'Z'
                    || value >= '0' && value <= '9' || value == '-' || value == '_' || value == '.')) return null;
            }
            string folded = id.ToLowerInvariant();
            int dot = folded.IndexOf('.');
            string stem = dot < 0 ? folded : folded.Substring(0, dot);
            if (stem == "con" || stem == "prn" || stem == "aux" || stem == "nul") return null;
            if (stem.Length == 4 && (stem.StartsWith("com", StringComparison.Ordinal)
                || stem.StartsWith("lpt", StringComparison.Ordinal)) && stem[3] >= '0' && stem[3] <= '9') return null;
            return folded;
        }

        private static bool QualifiedRoot(string root)
        {
            if (string.IsNullOrEmpty(root) || root.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return false;
            return root.Length >= 3 && root[1] == ':' && (root[2] == '\\' || root[2] == '/')
                && (root[0] >= 'A' && root[0] <= 'Z' || root[0] >= 'a' && root[0] <= 'z');
        }

        private static bool PlainDirectory(string directory)
        {
            try
            {
                FileAttributes attributes = File.GetAttributes(directory);
                return (attributes & FileAttributes.Directory) != 0 && (attributes & FileAttributes.ReparsePoint) == 0;
            }
            catch (Exception failure) when (failure is IOException || failure is UnauthorizedAccessException) { return false; }
        }

        private void CheckCut(MonotonicCut cut, CancellationToken cancellation)
        {
            CutEnd end = cut.End(_time.GetElapsedTime(cut.EntryTimestamp), cancellation.IsCancellationRequested);
            if (end != CutEnd.None) throw new BundleReadEnded(end);
        }

        private static bool LowerHex(string text)
        {
            if (text == null || text.Length != 64) return false;
            for (int at = 0; at < text.Length; at++)
                if (!(text[at] >= '0' && text[at] <= '9' || text[at] >= 'a' && text[at] <= 'f')) return false;
            return true;
        }

        private static string Hex(byte[] hash)
        {
            const string Digits = "0123456789abcdef";
            var text = new char[hash.Length * 2];
            for (int at = 0; at < hash.Length; at++)
            { text[2 * at] = Digits[hash[at] >> 4]; text[2 * at + 1] = Digits[hash[at] & 15]; }
            return new string(text);
        }

        private static string FinishDigest(SHA256Managed digest)
        { digest.TransformFinalBlock(new byte[0], 0, 0); return Hex(digest.Hash); }

        private static bool SameBinding(ExecutionBinding left, ExecutionBinding right)
        {
            return left != null && right != null && (left.Root == null) == (right.Root == null)
                && string.Equals(left.Root == null ? null : left.Root.Identity,
                    right.Root == null ? null : right.Root.Identity, StringComparison.Ordinal)
                && string.Equals(left.ExecutionId, right.ExecutionId, StringComparison.Ordinal)
                && string.Equals(left.ActivationId, right.ActivationId, StringComparison.Ordinal);
        }

        private static bool SameFile(PublishedFile left, PublishedFile right)
        {
            return left != null && right != null && left.Length == right.Length
                && string.Equals(left.RelativePath, right.RelativePath, StringComparison.Ordinal)
                && string.Equals(left.Sha256, right.Sha256, StringComparison.Ordinal);
        }

        private static bool SameItem(Mega.TestExecutionEvidence.Maintains_EvidenceInventory.EvidenceReference left,
            Mega.TestExecutionEvidence.Maintains_EvidenceInventory.EvidenceReference right)
        {
            return left != null && right != null && left.InventoryRevision == right.InventoryRevision && left.Length == right.Length
                && SameExecution(left.ExecutionId, right.ExecutionId)
                && string.Equals(left.ItemId, right.ItemId, StringComparison.Ordinal)
                && string.Equals(left.Generation, right.Generation, StringComparison.Ordinal)
                && string.Equals(left.Sha256, right.Sha256, StringComparison.Ordinal);
        }
        private static bool SameExecution(string left, string right)
        {
            if (left == null || right == null || left.Length != right.Length) return false;
            for (int at = 0; at < left.Length; at++)
            {
                char first = left[at], second = right[at];
                if (first >= 'A' && first <= 'Z') first = (char)(first + ('a' - 'A'));
                if (second >= 'A' && second <= 'Z') second = (char)(second + ('a' - 'A'));
                if (first != second) return false;
            }
            return true;
        }
    }
}
