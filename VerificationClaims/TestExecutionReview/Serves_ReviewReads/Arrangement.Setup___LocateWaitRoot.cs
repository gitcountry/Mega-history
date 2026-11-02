//◆ Owns one isolated physical read root holding real execution folders, and its confirmed removal.
//◆ Best-known arts: per-case resource isolation; owner-driven confirmed cleanup.
//◇ Minimal sufficiency: the assertion home holds no native call, so real folders and their root live here.
using System;
using System.Collections.Generic;
using System.IO;
using Mega.SharedPrimitives.Identifies_ExecutionSources;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads
{
    //◆ Real folders only: no Record writer is wired at this scope, so each execution's own header answer is
    //◆  supplied through the controlled IRecordRead substitute beside this root, never read from disk here.
    internal sealed class LocateWaitRoot : IDisposable
    {
        private readonly string owned;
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

        //◆ One real, empty execution folder directly under the physical root, exactly as the native enumeration
        //◆  will see it: this call creates no file and writes no header.
        internal void Folder(string executionId)
        {
            Directory.CreateDirectory(Path.Combine(this.owned, executionId));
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
            if (!this.retainOwnedInputs)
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
