//◆ Scope: Owns one isolated physical read root holding real execution folders, and its confirmed removal.
//◆ Best-known arts: per-case resource isolation; owner-driven confirmed cleanup.
//◇ Minimal sufficiency: the assertion home holds no native call, so real folders and their root live here.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads
{
    //◆ Scope:        Create real folders, with headers supplied by a separate Record substitute.
    //◆ Duty:
    //◆   When:       The case composes ReviewReadsOffer.
    //◆   Actor:      The case.
    //◆   Do:         Register the retirements returned by its composed offer so cleanup attempts each one.
    internal sealed class LocateWaitRoot : IDisposable
    {
        private readonly string owned;
        private readonly List<IReviewRetirement> retirements = new List<IReviewRetirement>();
        private bool retainOwnedInputs;
        private bool cleaned;

        internal LocateWaitRoot(string caseName)
        {
            this.owned = Path.Combine(Path.GetTempPath(), "mi31-locate-wait", caseName + "-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(this.owned);
            Physical = new StorageRoot(this.owned);
        }

        internal StorageRoot Physical { get; }

        internal void RetainOwnedInputs() { this.retainOwnedInputs = true; }

        //◆ Invariant:    Cleanup attempts all registered retirements, including when multiple offers were composed and
        //◆               a later assertion fails.
        internal void RegisterRetirements(IEnumerable<IReviewRetirement> offered)
        {
            this.retirements.AddRange(offered);
        }

        //◆ Scope:        Create one empty execution folder directly under the physical root.
        internal void Folder(string executionId)
        {
            Directory.CreateDirectory(Path.Combine(this.owned, executionId));
        }

        //◆ BoundInference:
        //◆   From:       The returned content binding.
        //◆   Warrants:   Its length and SHA-256 come from the payload actually written. A mismatch case must alter its
        //◆               claimed binding separately.
        internal ContentBinding WriteArtifact(string executionId, string relativePath, byte[] bytes)
        {
            string folder = Path.Combine(this.owned, executionId.ToLowerInvariant());
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, relativePath.Replace('/', '\\'));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, bytes);
            return new ContentBinding(bytes.Length, Sha256Hex(bytes));
        }

        private static string Sha256Hex(byte[] bytes)
        {
            byte[] hash;
            using (SHA256 sha = SHA256.Create()) { hash = sha.ComputeHash(bytes); }
            StringBuilder hex = new StringBuilder(hash.Length * 2);
            for (int i = 0; i < hash.Length; i++) hex.Append(hash[i].ToString("x2"));
            return hex.ToString();
        }

        internal void Run(Action<LocateWaitRoot> assertion)
        {
            Exception primary = null;
            Exception cleanup = null;
            try { assertion(this); }
            catch (Exception failure) { primary = failure; RetainOwnedInputs(); }
            try { Cleanup(); }
            catch (Exception failure) { cleanup = failure; }
            if (primary != null && cleanup != null)
                throw new AggregateException("locate/wait assertion and cleanup failed; owned root retained at "
                    + this.owned, primary, cleanup);
            if (primary != null)
                throw new InvalidOperationException("locate/wait assertion failed; owned root retained at " + this.owned, primary);
            if (cleanup != null) throw cleanup;
        }

        public void Dispose() { Cleanup(); }

        private void Cleanup()
        {
            if (this.cleaned) return;
            List<string> failures = new List<string>();
            MonotonicCut cut = new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(30));
            foreach (IReviewRetirement retirement in this.retirements)
            {
                ReaderCloseAnswer closed;
                try { closed = retirement.Retire(cut, CancellationToken.None); }
                catch (Exception failure)
                {
                    failures.Add("a registered retirement threw, owned root retained at " + this.owned + ": " + failure.Message);
                    continue;
                }
                if (closed == null || closed.Status != ReaderCloseStatus.Retired)
                    failures.Add("a registered retirement did not answer Retired, owned root retained at " + this.owned + ": "
                        + (closed == null ? "null" : closed.Status.ToString()));
            }
            //◆ Invariant:    Remove the owned root only after retirement is confirmed. Preserve it as a diagnostic if
            //◆               retirement fails.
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
                throw new InvalidOperationException("locate/wait cleanup was not confirmed: " + string.Join("; ", failures));
            this.cleaned = true;
        }
    }
}
