// ◆ Alias-FIRST publication over the actual inventory source and writer authority, followed by fresh durable reads.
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

        // [Constraint] Actual E1/B7/A1 are the participants; closed empty ER and unused qualification are disclosed
        //   neighbours. Original source spelling/digest and whole source files stay unchanged; no schema/codec claim.
        [Fact]
        public void FirstAliasPublication_UsesTheStoredSealUnchanged_AfterActualAuthorityReacquisition()
        {
            PublicationAliasPairSetup.Run(s =>
            {
                ExecutionBinding original = s.Binding();
                WriterGrant live = s.Acquire(original, "live-alias", GrantPurpose.Live);
                EvidenceInventoryOffer inventory = s.Inventory(original, live.Epoch);
                HandoffAnswer handoff = inventory.Finalization.BindHandoff(new HandoffRequest(live, "normal-end", false, s.Cut()), CancellationToken.None);
                Assert.Equal(HandoffStatus.Bound, handoff.Status);
                SealAnswer seal = inventory.Finalization.SealEvidenceSource(new SealRequest(live, s.Cut()), CancellationToken.None);
                Assert.Equal(SealStatus.Sealed, seal.Status);
                SourceManifest source = seal.Manifest;
                Assert.Equal("exec-alias", source.Reference.Binding.ExecutionId);
                Assert.False(string.IsNullOrEmpty(source.Reference.ManifestDigest));
                Assert.Equal(SealedSourceEncoding.PinnedManifest, source.Reference.ManifestEncoding);
                Assert.Equal(SealedExecutionStorage.PinnedHistory, source.Execution.Storage);
                Assert.Null(source.Execution.Legacy);
                Assert.NotNull(source.Execution.Pin);
                Assert.NotNull(source.Execution.Summary);
                Assert.Equal(original.Root.Identity, source.Execution.Pin.Binding.Root.Identity);
                Assert.Equal(original.ExecutionId, source.Execution.Pin.Binding.ExecutionId);
                Assert.Equal(original.ActivationId, source.Execution.Pin.Binding.ActivationId);
                Assert.Equal(3, source.Execution.Pin.Revision);
                Assert.Equal(512, source.Execution.Pin.CommittedEndOffset);
                Assert.Equal(new string('a', 64), source.Execution.Pin.TailDigest);
                Assert.Equal("normal-end", source.Execution.Summary.Terminal.Identity);
                _output.WriteLine("Actual case root: " + s.CaseRoot + "; stored execution: " + source.Reference.Binding.ExecutionId + "; source digest: " + source.Reference.ManifestDigest);
                s.Release(live);

                SealedReviewBundlesOffer publication = s.Publication(inventory.Read);
                var foreignActivation = s.Binding("EXEC-ALIAS", "activation-2");
                WriterGrant foreign = s.Acquire(foreignActivation, "foreign-activation", GrantPurpose.Recovery);
                Assert.Equal(SourceStatus.Refused, s.OpenSource(inventory.Read, foreignActivation, source.Reference.ManifestDigest).Status);
                Assert.Equal(PublicationStatus.Unavailable, publication.Publish.PublishReview(new PublishRequest(foreign, source.Reference.ManifestDigest, s.Cut()), CancellationToken.None).Status);
                Assert.Empty(Directory.GetFileSystemEntries(s.PublicationRoot));
                s.Release(foreign);

                ExecutionBinding different = s.Binding("other-execution");
                WriterGrant other = s.Acquire(different, "different-execution", GrantPurpose.Recovery);
                Assert.Equal(SourceStatus.NotSealed, s.OpenSource(inventory.Read, different, source.Reference.ManifestDigest).Status);
                Assert.Equal(PublicationStatus.Unavailable, publication.Publish.PublishReview(new PublishRequest(other, source.Reference.ManifestDigest, s.Cut()), CancellationToken.None).Status);
                Assert.Empty(Directory.GetFileSystemEntries(s.PublicationRoot));
                s.Release(other);

                ExecutionBinding alias = s.Binding("EXEC-ALIAS");
                WriterGrant recovery = s.Acquire(alias, "publish-alias", GrantPurpose.Recovery);
                Assert.Equal("EXEC-ALIAS", recovery.Binding.ExecutionId);
                Assert.NotEqual(source.Reference.Binding.ExecutionId, recovery.Binding.ExecutionId);
                Assert.Equal(PublicationReadStatus.Absent, s.ReadPublication(publication.Read, alias).Status);
                SourceAnswer opened = s.OpenSource(inventory.Read, alias, source.Reference.ManifestDigest);
                Assert.Equal(SourceStatus.Opened, opened.Status);
                Assert.Equal(source.Reference.Binding.ExecutionId, opened.Manifest.Reference.Binding.ExecutionId);
                Assert.Equal(source.Reference.ManifestDigest, opened.Manifest.Reference.ManifestDigest);
                SortedDictionary<string, byte[]> before = s.SourceFiles();

                PublicationResult result = publication.Publish.PublishReview(new PublishRequest(recovery, source.Reference.ManifestDigest, s.Cut()), CancellationToken.None);
                Assert.Equal(PublicationStatus.Completed, result.Status);
                Assert.Equal(source.Reference.ManifestDigest, result.Publication.ManifestDigest);
                Assert.False(string.IsNullOrEmpty(result.Publication.FoundationFile.Sha256));
                _output.WriteLine("First publication: " + result.Status + "; grant execution: " + recovery.Binding.ExecutionId + "; foundation digest: " + result.Publication.FoundationFile.Sha256);
                SealedReviewBundlesOffer fresh = s.Publication(s.Inventory(original, live.Epoch).Read);
                foreach (ExecutionBinding binding in new[] { original, alias })
                {
                    PublicationAnswer read = s.ReadPublication(fresh.Read, binding);
                    Assert.Equal(PublicationReadStatus.Found, read.Status);
                    Assert.Equal(result.Publication.FoundationFile.Sha256, read.Publication.FoundationFile.Sha256);
                    FoundationAnswer foundation = s.ReadFoundation(fresh.Read, binding);
                    Assert.Equal(PublicationReadStatus.Found, foundation.Status);
                    Assert.Equal(source.Reference.ManifestDigest, foundation.Header.Publication.ManifestDigest);
                }
                Assert.Equal(PublicationStatus.Existing, fresh.Publish.PublishReview(new PublishRequest(recovery, source.Reference.ManifestDigest, s.Cut()), CancellationToken.None).Status);
                SourceAnswer reopened = s.OpenSource(s.Inventory(original, live.Epoch).Read, alias, source.Reference.ManifestDigest);
                Assert.Equal(SourceStatus.Opened, reopened.Status);
                Assert.Equal("exec-alias", reopened.Manifest.Reference.Binding.ExecutionId);
                Assert.Equal(source.Reference.ManifestDigest, reopened.Manifest.Reference.ManifestDigest);
                SortedDictionary<string, byte[]> after = s.SourceFiles();
                Assert.Equal<string>(before.Keys, after.Keys);
                foreach (KeyValuePair<string, byte[]> file in before) Assert.Equal(file.Value, after[file.Key]);
                _output.WriteLine("Fresh lower/alias readback and unchanged whole source files: " + before.Count);
                s.Release(recovery);
            });
        }
    }
}
