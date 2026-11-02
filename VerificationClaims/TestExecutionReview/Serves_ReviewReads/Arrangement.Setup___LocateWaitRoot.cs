//◆ Owns one isolated physical read root holding real execution folders, and its confirmed removal.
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
    //◆ Real folders only: no Record writer is wired at this scope, so each execution's own header answer is
    //◆  supplied through the controlled IRecordRead substitute beside this root, never read from disk here.
    //◆ A case that composes a real ReviewReadsOffer over this root also owns that offer's own retirements:
    //◆  register them here immediately after composition, and this owner's existing unconditional cleanup
    //◆  path attempts every one of them, alongside the folder removal it already owns.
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

        //◆ The exact retirements one composed offer actually returned; a case may register more than one
        //◆  composition (for instance a second offer composed over a different root) and every one registered
        //◆  is attempted on cleanup, regardless of which one a later assertion fails on.
        internal void RegisterRetirements(IEnumerable<IReviewRetirement> offered)
        {
            this.retirements.AddRange(offered);
        }

        //◆ One real, empty execution folder directly under the physical root, exactly as the native enumeration
        //◆  will see it: this call creates no file and writes no header.
        internal void Folder(string executionId)
        {
            Directory.CreateDirectory(Path.Combine(this.owned, executionId));
        }

        //◆ One real payload file, at the exact physical location the real QualifiedPayloadFiles mechanism
        //◆  resolves (owned root, lowercase execution id, accepted relative path), holding exactly the supplied
        //◆  bytes. Returns the real length and real SHA-256 of what was actually written, for a case to bind
        //◆  into its own accepted artifact; a case that wants a declared/actual mismatch adjusts that binding
        //◆  itself afterward, never this write.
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
            //◆ Every registered retirement is attempted, win or lose; the owned root is removed only below,
            //◆  and only once every attempt here is actually confirmed.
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
            //◆ The owned root is deleted only when retirement confirmed cleanly too: a retirement failure must
            //◆  not delete the root a failure diagnostic still needs to name.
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
