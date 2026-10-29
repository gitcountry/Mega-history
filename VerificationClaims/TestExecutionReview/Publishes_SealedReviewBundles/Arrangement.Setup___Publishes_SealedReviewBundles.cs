// ◆ The actual public SRB composition over one finite declared source; every root/cursor is owned by this case.
using System;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles
{
    internal sealed class PublishesSealedReviewBundlesSetup
    {
        private readonly TimeProvider _time = TimeProvider.System;
        private PublishesSealedReviewBundlesSetup()
        { Root = Path.Combine(Path.GetTempPath(), "sb-" + Guid.NewGuid().ToString("N").Substring(0, 16)); }
        internal string Root { get; }
        internal BoxSource Source { get; private set; }
        internal BoxPublicationTail Tail { get; private set; }
        internal SealedReviewBundlesOffer Subject { get; private set; }
        internal MonotonicCut Cut() { return new MonotonicCut(_time.GetTimestamp(), TimeSpan.FromSeconds(30)); }
        internal PublishRequest Request(bool alias = false)
        {
            var binding = alias ? new ExecutionBinding(Source.Binding.Root, "EXEC-BOX", Source.Binding.ActivationId) : Source.Binding;
            return new PublishRequest(new WriterGrant(binding, "box-holder", 1, "box-fence", GrantPurpose.Recovery), Source.Manifest.Reference.ManifestDigest, Cut());
        }
        internal static void Run(Action<PublishesSealedReviewBundlesSetup> body)
        {
            var setup = new PublishesSealedReviewBundlesSetup(); Exception verdict = null; bool created = false;
            try
            {
                if (Directory.Exists(setup.Root)) throw new IOException("The Box root already exists: " + setup.Root);
                Directory.CreateDirectory(setup.Root); created = true;
                setup.Source = new BoxSource(setup._time); setup.Tail = new BoxPublicationTail(setup.Source.Binding);
                setup.Subject = SealedReviewBundlesBox.Create(new SealedReviewBundlesOptions(setup.Root, setup._time,
                    new PublicationReadAdmissionLimits(2, 16 * 1024 * 1024, 32 * 1024 * 1024, 1024 * 1024, TimeSpan.FromMinutes(2)),
                    new Mega.TestExecutionEvidence.Maintains_EvidenceInventory.SourceReadPageBudget(2, 81920),
                    new Mega.TestExecutionEvidence.Maintains_EvidenceInventory.SourceReadWorkBudget(8 * 1024 * 1024),
                    BoxSource.ReturnedDecodedCeiling, 1, 16 * 1024 * 1024, 16 * 1024 * 1024, 2), setup.Source, setup.Tail);
                body(setup);
            }
            catch (Exception failure) { verdict = failure; }
            finally
            {
                try
                {
                    if (setup.Tail != null)
                    {
                        int unclosed = setup.Tail.Open;
                        setup.Tail.Dispose();
                        if (unclosed != 0) throw new InvalidOperationException("The Box left an acting tail.");
                    }
                    if (created && verdict == null) Directory.Delete(setup.Root, true);
                }
                catch (Exception cleanup) { verdict = verdict == null ? cleanup : new AggregateException("Primary Box failure and independent cleanup", verdict, cleanup); }
                if (verdict != null && created) verdict = new AggregateException("Box inputs retained at " + setup.Root, verdict);
            }
            if (verdict != null) ExceptionDispatchInfo.Capture(verdict).Throw();
        }
        internal FoundationAnswer Header()
        {
            PublicationReadCursor cursor = null; MonotonicCut cut = Cut();
            try
            {
                for (int call = 0; call < 128; call++)
                {
                    FoundationAnswer answer = Subject.Read.ReadFoundation(new ReadPublicationRequest(Source.Binding,
                        new PublicationReadWorkBudget(8 * 1024 * 1024), cursor, cut), CancellationToken.None);
                    cursor = answer?.Progress?.Continuation ?? cursor;
                    if (answer.Status != PublicationReadStatus.Scanning) return answer;
                    if (answer.Header != null || answer.Progress == null) throw new InvalidOperationException("A scan returned usable or invalid header facts.");
                }
                throw new InvalidOperationException("The Box header watchdog expired.");
            }
            finally { Subject.Read.ReleasePublicationRead(cursor); }
        }
        internal PublicationPageAnswer Page(PublicationRef publication, PublishedReviewList list, bool uses = false)
        {
            PublicationReadCursor cursor = null; MonotonicCut cut = Cut();
            try
            {
                for (int call = 0; call < 128; call++)
                {
                    var budget = new PublicationReadPageBudget(4, 1024 * 1024); var work = new PublicationReadWorkBudget(8 * 1024 * 1024);
                    var request = uses ? new ReadPublicationPageRequest(Source.Binding, publication, Source.Item, 0, budget, work, cursor, cut)
                        : new ReadPublicationPageRequest(Source.Binding, publication, list, 0, budget, work, cursor, cut);
                    PublicationPageAnswer answer = Subject.Read.ReadPublicationPage(request, CancellationToken.None);
                    cursor = answer?.Progress?.Continuation ?? answer?.Page?.Continuation ?? cursor;
                    if (answer.Status != PublicationPageStatus.Scanning) return answer;
                    if (answer.Page != null || answer.Progress == null) throw new InvalidOperationException("A scan returned usable or invalid page facts.");
                }
                throw new InvalidOperationException("The Box page watchdog expired.");
            }
            finally { Subject.Read.ReleasePublicationRead(cursor); }
        }
    }
}
