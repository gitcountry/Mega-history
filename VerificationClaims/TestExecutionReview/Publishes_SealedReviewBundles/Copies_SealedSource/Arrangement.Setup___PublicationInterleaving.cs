// ◆ One held source call and its actual publication owner; release/join and both roots survive assertion failure.
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    internal sealed class PublicationInterleaving : IDisposable
    {
        private readonly ManualResetEventSlim _held = new ManualResetEventSlim();
        private readonly ManualResetEventSlim _release = new ManualResetEventSlim();
        private Task _acting;
        internal PublicationInterleaving()
        {
            First = new SourceCopy();
            try
            {
                Second = new SourceCopy();
                First.PayloadScripts[First.A.ItemId] = request =>
                {
                    _held.Set();
                    if (!_release.Wait(TimeSpan.FromSeconds(20))) throw new IOException("The case's release did not arrive.");
                    throw new IOException("The case's source failed after staging admission.");
                };
                _acting = Task.Run(() =>
                {
                    try { First.Copy.PublishReview(First.Request(), CancellationToken.None); }
                    catch (Exception failure) { Failure = failure; }
                });
            }
            catch { if (Second != null) Second.Dispose(); First.Dispose(); _held.Dispose(); _release.Dispose(); throw; }
        }
        internal SourceCopy First { get; }
        internal SourceCopy Second { get; }
        internal Exception Failure { get; private set; }
        internal bool WaitHeld() { return _held.Wait(TimeSpan.FromSeconds(20)); }
        internal bool ReleaseAndJoin() { _release.Set(); return _acting.Wait(TimeSpan.FromSeconds(20)); }
        public void Dispose()
        {
            if (!ReleaseAndJoin())
            {
                First.Root.Preserve(); Second.Root.Preserve();
                throw new IOException("The case's acting publication did not join; roots retained.");
            }
            try { First.Dispose(); }
            finally { try { Second.Dispose(); } finally { _held.Dispose(); _release.Dispose(); } }
        }
    }
}
