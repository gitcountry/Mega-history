//◆ Scope: Owns one isolated physical read root holding real payload files, and its confirmed removal.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    //◆ Invariant:    Place the payload at the physical read root, lowercased execution ID and accepted relative path.
    //◆               The logical binding root is deliberately different.
    internal sealed class QualifiedPayloadRoot : IDisposable
    {
        private readonly string owned;
        private readonly List<Func<ReaderCloseAnswer>> retirements = new List<Func<ReaderCloseAnswer>>();
        private bool retainOwnedInputs;
        private bool cleaned;

        internal QualifiedPayloadRoot(string caseName)
        {
            this.owned = Path.Combine(Path.GetTempPath(), "mi31-payload-read",
                caseName + "-" + Guid.NewGuid().ToString("N"));
            PhysicalPath = Path.Combine(this.owned, "copy");
            ExecutionId = "exec-payload-1";
            Directory.CreateDirectory(Path.Combine(PhysicalPath, ExecutionId.ToLowerInvariant()));
            Physical = new StorageRoot(PhysicalPath);
            Binding = new ExecutionBinding(new StorageRoot("C:/test-data/logical-not-physical"), ExecutionId, "act-1");
        }

        internal StorageRoot Physical { get; }
        internal string PhysicalPath { get; }
        internal string ExecutionId { get; }
        internal ExecutionBinding Binding { get; }
        internal string OwnedRoot { get { return this.owned; } }

        internal void RegisterRetirement(Func<ReaderCloseAnswer> retirement) { this.retirements.Add(retirement); }

        internal PayloadCutClock CutClock(string relativePath)
        {
            return new PayloadCutClock(Path.Combine(Path.Combine(PhysicalPath, ExecutionId.ToLowerInvariant()),
                relativePath.Replace('/', '\\')));
        }

        //◆ Duty:
        //◆   Actor:      The setup owner.
        //◆   Do:         Keep the case's input bytes when failure needs them as diagnostics.
        internal void RetainOwnedInputs() { this.retainOwnedInputs = true; }

        //◆ BoundInference:
        //◆   From:       The returned binding.
        //◆   Warrants:   It carries the digest of the payload written at its accepted relative path.
        internal ContentBinding WritePayload(string relativePath, byte[] bytes)
        {
            string path = Path.Combine(Path.Combine(PhysicalPath, ExecutionId.ToLowerInvariant()),
                relativePath.Replace('/', '\\'));
            string folder = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
            using (FileStream file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                file.Write(bytes, 0, bytes.Length);
                file.Flush();
            }
            return new ContentBinding(bytes.Length, Sha256Hex(bytes));
        }

        internal static byte[] Pattern(int length)
        {
            byte[] bytes = new byte[length];
            for (int i = 0; i < length; i++) bytes[i] = (byte)(i & 0xFF);
            return bytes;
        }

        internal static string Sha256Hex(byte[] bytes)
        {
            byte[] hash;
            using (SHA256Managed sha = new SHA256Managed())
            {
                hash = sha.ComputeHash(bytes);
            }
            const string Digits = "0123456789abcdef";
            char[] hex = new char[hash.Length * 2];
            for (int i = 0; i < hash.Length; i++)
            {
                hex[2 * i] = Digits[hash[i] >> 4];
                hex[2 * i + 1] = Digits[hash[i] & 0xF];
            }
            return new string(hex);
        }

        //◆ Invariant:    On assertion failure the original exception and the retained path travel together. A healthy
        //◆               case attempts removal.
        internal void Run(Action<QualifiedPayloadRoot> assertion)
        {
            Exception primary = null;
            Exception cleanup = null;
            try { assertion(this); }
            catch (Exception failure) { primary = failure; RetainOwnedInputs(); }
            try { Cleanup(); }
            catch (Exception failure) { cleanup = failure; }
            if (primary != null && cleanup != null)
                throw new AggregateException("payload read assertion and cleanup failed; owned root retained at "
                    + this.owned, primary, cleanup);
            if (primary != null)
                throw new InvalidOperationException("payload read assertion failed; owned root retained at "
                    + this.owned, primary);
            if (cleanup != null) throw cleanup;
        }

        public void Dispose() { Cleanup(); }

        //◆ BoundInference:
        //◆   From:       Successful removal after a real payload range.
        //◆   Warrants:   The fixture no longer holds a payload file handle that would block removal.
        private void Cleanup()
        {
            if (this.cleaned) return;
            List<string> failures = new List<string>();
            foreach (Func<ReaderCloseAnswer> retirement in this.retirements)
            {
                try
                {
                    ReaderCloseAnswer answer = retirement();
                    if (answer == null || answer.Status != ReaderCloseStatus.Retired)
                        failures.Add("payload retirement was not confirmed");
                }
                catch (Exception failure) { failures.Add("payload retirement failed: " + failure.Message); }
            }
            if (!this.retainOwnedInputs && failures.Count == 0)
            {
                try { Directory.Delete(this.owned, true); }
                catch (IOException failure)
                { failures.Add("owned root removal failed, retained at " + this.owned + ": " + failure.Message); }
                catch (UnauthorizedAccessException failure)
                { failures.Add("owned root removal failed, retained at " + this.owned + ": " + failure.Message); }
                if (failures.Count == 0 && Directory.Exists(this.owned))
                    failures.Add("the owned root still exists after removal at " + this.owned);
            }
            if (failures.Count > 0)
                throw new InvalidOperationException("payload read cleanup was not confirmed: "
                    + string.Join("; ", failures));
            this.cleaned = true;
        }
    }

    //◆ Scope: Advance controlled time upon observed real payload acquisition or release, without holding the handle.
    internal sealed class PayloadCutClock : TimeProvider
    {
        private readonly string path;
        private long timestamp;
        private bool expireOnAcquire, expireOnClose, expired;
        internal PayloadCutClock(string path) { this.path = path; }
        internal bool SawOpen { get; private set; }
        internal bool SawClose { get; private set; }
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        internal void Arm(bool onAcquire, bool onClose)
        {
            this.expireOnAcquire = onAcquire;
            this.expireOnClose = onClose;
            this.expired = false;
            SawOpen = false;
            SawClose = false;
        }
        public override long GetTimestamp()
        {
            bool open = false;
            try
            {
                using (FileStream probe = new FileStream(this.path, FileMode.Open, FileAccess.Read, FileShare.None)) { }
            }
            catch (IOException failure)
            {
                if ((failure.HResult & 0xFFFF) != 32) throw;
                open = true;
            }
            if (open) SawOpen = true;
            else if (SawOpen) SawClose = true;
            if (!this.expired && ((open && this.expireOnAcquire) || (SawClose && this.expireOnClose)))
            {
                this.timestamp += TimeSpan.FromSeconds(2).Ticks;
                this.expired = true;
            }
            return this.timestamp;
        }
    }
}
