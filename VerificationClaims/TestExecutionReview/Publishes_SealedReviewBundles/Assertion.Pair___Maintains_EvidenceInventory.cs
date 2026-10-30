//◆ Alias-FIRST publication over the actual inventory source and writer authority, followed by fresh durable reads.
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Xunit;
using Xunit.Abstractions;

namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles
{
    public sealed class PublicationSourceIdentityPairTest
    {
        private readonly ITestOutputHelper _output;
        public PublicationSourceIdentityPairTest(ITestOutputHelper output) { _output = output; }

        //◆ The actual inventory, publication and writer authority are the participants; closed empty ER and unused
        //◆  qualification are disclosed neighbours. Original source spelling/digest and whole source files stay
        //◆  unchanged; no schema/codec claim.
        [Fact]
        public void FirstAliasPublication_UsesTheStoredSealUnchanged_AfterActualAuthorityReacquisition()
        {
            PublicationAliasPairSetup.Run(s =>
            {
                ExecutionBinding original = s.Binding();
                WriterGrant live = s.Acquire(original, "live-alias", GrantPurpose.Live);
                EvidenceInventoryOffer inventory = s.Inventory(original, live.Epoch);
                HandoffAnswer handoff = inventory.Finalization.BindHandoff(new HandoffRequest(live, "normal-end", true, s.Cut()), CancellationToken.None);
                Assert.Equal(HandoffStatus.Bound, handoff.Status);
                SealAnswer seal = inventory.Finalization.SealEvidenceSource(new SealRequest(live, s.Cut()), CancellationToken.None);
                Assert.Equal(SealStatus.Sealed, seal.Status);
                SourceManifest source = seal.Manifest;
                Assert.Equal("exec-alias", source.ExecutionId);
                Assert.False(string.IsNullOrEmpty(source.ManifestDigest));
                _output.WriteLine("Actual case root: " + s.CaseRoot + "; stored execution: " + source.ExecutionId + "; source digest: " + source.ManifestDigest);
                s.Release(live);

                SealedReviewBundlesOffer publication = s.Publication(inventory.Read);
                var foreignActivation = s.Binding("EXEC-ALIAS", "activation-2");
                WriterGrant foreign = s.Acquire(foreignActivation, "foreign-activation", GrantPurpose.Recovery);
                Assert.Equal(SourceStatus.Refused, inventory.Read.OpenSource(new OpenSourceRequest(foreignActivation, source.ManifestDigest, s.Cut()), CancellationToken.None).Status);
                Assert.Equal(PublicationStatus.Unavailable, publication.Publish.PublishReview(new PublishRequest(foreign, source.ManifestDigest, s.Cut()), CancellationToken.None).Status);
                Assert.Empty(Directory.GetFileSystemEntries(s.PublicationRoot));
                s.Release(foreign);

                ExecutionBinding different = s.Binding("other-execution");
                WriterGrant other = s.Acquire(different, "different-execution", GrantPurpose.Recovery);
                Assert.Equal(SourceStatus.NotSealed, inventory.Read.OpenSource(new OpenSourceRequest(different, source.ManifestDigest, s.Cut()), CancellationToken.None).Status);
                Assert.Equal(PublicationStatus.Unavailable, publication.Publish.PublishReview(new PublishRequest(other, source.ManifestDigest, s.Cut()), CancellationToken.None).Status);
                Assert.Empty(Directory.GetFileSystemEntries(s.PublicationRoot));
                s.Release(other);

                ExecutionBinding alias = s.Binding("EXEC-ALIAS");
                WriterGrant recovery = s.Acquire(alias, "publish-alias", GrantPurpose.Recovery);
                Assert.Equal("EXEC-ALIAS", recovery.Binding.ExecutionId);
                Assert.NotEqual(source.ExecutionId, recovery.Binding.ExecutionId);
                Assert.Equal(PublicationReadStatus.Absent, publication.Read.ReadPublication(new ReadPublicationRequest(alias, s.Cut()), CancellationToken.None).Status);
                SourceAnswer opened = inventory.Read.OpenSource(new OpenSourceRequest(alias, source.ManifestDigest, s.Cut()), CancellationToken.None);
                Assert.Equal(SourceStatus.Opened, opened.Status);
                Assert.Equal(source.ExecutionId, opened.Manifest.ExecutionId);
                Assert.Equal(source.ManifestDigest, opened.Manifest.ManifestDigest);
                SortedDictionary<string, byte[]> before = s.SourceFiles();

                PublicationResult result = publication.Publish.PublishReview(new PublishRequest(recovery, source.ManifestDigest, s.Cut()), CancellationToken.None);
                Assert.Equal(PublicationStatus.Completed, result.Status);
                Assert.Equal(source.ManifestDigest, result.Publication.ManifestDigest);
                Assert.False(string.IsNullOrEmpty(result.Publication.FoundationDigest));
                _output.WriteLine("First publication: " + result.Status + "; grant execution: " + recovery.Binding.ExecutionId + "; foundation digest: " + result.Publication.FoundationDigest);
                SealedReviewBundlesOffer fresh = s.Publication(s.Inventory(original, live.Epoch).Read);
                foreach (ExecutionBinding binding in new[] { original, alias })
                {
                    PublicationAnswer read = fresh.Read.ReadPublication(new ReadPublicationRequest(binding, s.Cut()), CancellationToken.None);
                    Assert.Equal(PublicationReadStatus.Found, read.Status);
                    Assert.Equal(result.Publication.FoundationDigest, read.Publication.FoundationDigest);
                    FoundationAnswer foundation = fresh.Read.ReadFoundation(new ReadPublicationRequest(binding, s.Cut()), CancellationToken.None);
                    Assert.Equal(PublicationReadStatus.Found, foundation.Status);
                    Assert.Equal(source.ManifestDigest, foundation.Foundation.SourceManifestDigest);
                }
                Assert.Equal(PublicationStatus.Existing, fresh.Publish.PublishReview(new PublishRequest(recovery, source.ManifestDigest, s.Cut()), CancellationToken.None).Status);
                SourceAnswer reopened = s.Inventory(original, live.Epoch).Read.OpenSource(new OpenSourceRequest(alias, source.ManifestDigest, s.Cut()), CancellationToken.None);
                Assert.Equal(SourceStatus.Opened, reopened.Status);
                Assert.Equal("exec-alias", reopened.Manifest.ExecutionId);
                Assert.Equal(source.ManifestDigest, reopened.Manifest.ManifestDigest);
                SortedDictionary<string, byte[]> after = s.SourceFiles();
                Assert.Equal<string>(before.Keys, after.Keys);
                foreach (KeyValuePair<string, byte[]> file in before) Assert.Equal(file.Value, after[file.Key]);
                _output.WriteLine("Fresh lower/alias readback and unchanged whole source files: " + before.Count);
                s.Release(recovery);
            });
        }
    }
}
