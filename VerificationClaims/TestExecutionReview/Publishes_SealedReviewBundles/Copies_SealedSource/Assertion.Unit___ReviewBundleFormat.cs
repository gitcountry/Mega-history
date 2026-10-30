// ◆ Current staged codec field fidelity and independent original byte-grammar controls through qualified reads.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles;
using Mega.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource;
using Xunit;
namespace Mega.Tests.TestExecutionReview.Publishes_SealedReviewBundles.Copies_SealedSource
{
    public sealed class ReviewBundleFormatUnitTest
    {
        private const string FailureVector =
            "4D 42 4E 44 03 01 00 00 00 " +
            "01 01 00 00 00 " +
            "01 01 00 00 00 " +
            "01 01 01 00 00 00 65 00 01 01 00 00 00 69 00 03 00 00 00 00 00 00 00 01 01 00 00 00 67 00 05 00 00 00 00 00 00 00 01 02 00 00 00 61 00 62 00 " +
            "01 01 00 00 00 64 00";
        private const string SeriesVector =
            "4D 42 4E 44 02 01 00 00 00 " +
            "01 01 00 00 00 01 " +
            "00 00 00 00 00 00 00 00 00 00 29 40 " +
            "02 00 00 00 00 00 00 00 00 00 00 00 " +
            "01 00 00 00 0A 00 00 00 00 00 00 00 " +
            "00 00 00 00 00 01 00 00 00 00 00 00 " +
            "02 00 00 00 00 00 00 00 00 00 00 00 " +
            "00 00 00 00 01 00 00 00 00 00 00 00 " +
            "01 00 00 00 00 " +
            "01 01 01 00 00 00 63 00 01 01 00 00 00 00 00 00 00 02 00 00 00 00 00 00 00 00 00 00 00 " +
            "00 40 E4 47 02 22 C1 08 00 68 C4 61 08 00 00 00 " +
            "00 40 E4 47 02 22 C1 08 00 00 00 00 00 00 00 00 " +
            "01 00 00 00 0A 00 00 00 00 00 00 00";
        private const string FoundationVector =
            "4D 42 4E 44 01 01 00 00 00 " +
            "01 00 00 00 00 " +
            "01 01 01 00 00 00 78 00 00 00 " +
            "01 02 00 00 00 00 00 00 00 01 01 00 00 00 73 00 07 00 00 00 00 00 00 00 " +
            "01 01 00 00 00 00 00 00 00 00 00 " +
            "02 00 00 00 01 01 00 00 00 01 01 00 00 00 4C 00 " +
            "01 00 00 00 00 01 00 00 00 00 00 01 00 00 00 00 01 00 00 00 00 " +
            "01 01 00 00 00 64 00";
        [Fact]
        public void ProviderDiagnostics_RoundTripOpaquely_WithoutChangingHistoricalSpecimens()
        {
            using (var s = new SourceCopy())
            {
                CommandFact command = s.Commands[0]; CommandObservations old = command.Result.Observations;
                var diagnostics = ImmutableArray.Create<ResultDiagnostic>(null, new ResultDiagnostic("mega.http.response.v1", "{\"status\":500}", 0, null), new ResultDiagnostic("mega.http.v999", "雪\uD800", 13, SealedSourceValues.Time(17)));
                var observations = new CommandObservations(old.ProviderCode, old.Details, diagnostics, old.DiagnosticsCollection, old.Polls, old.Session, old.EffectStarted, old.EffectObserved, old.CompletionObserved, old.Elapsed, old.Observed);
                var changed = new CommandFact(command.Admission, command.Stage, command.Issuance, new ObjectiveResult(command.Result.Kind, observations), command.Uncertainty, command.Observations, command.Continuation, command.SoftFailureCount, command.Revision);
                s.Commands = ImmutableArray.Create(changed); PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None); Assert.Equal(PublicationStatus.Completed, result.Status);
                Assert.Equal<string>(ReviewFieldView.Of(new TimelineEntry(TimelineEntryKind.Command, changed, null)), ReviewFieldView.Of(s.Page(result.Publication, PublishedReviewList.Timeline).Page.Timeline[0]));
                Assert.Equal("45b69c5d404d6e94dbbc579c11c8a8e3f6fc9b139a5c334a663f1420a50fa225", SealedSourceValues.Sha(PriorReadSelectionBytes.Foundation()));
            }
        }

        [Fact]
        public void Foundation_ReadSelectionIsExplicitEvenForAZeroObservationExpiry_AndKeepsAllDescriptorFields()
        {
            foreach (BrowserReadSelection choice in new[] { null, BrowserReadSelection.None, new BrowserReadSelection(BrowserReadKind.TableRow, "雪\uD800", "", ImmutableArray.Create("Second", null, "First")) }) using (var s = new SourceCopy())
            {
                CommandFact command = s.Commands[0]; ProtectedCommandMeaning m = command.Admission.Meaning;
                var meaning = new ProtectedCommandMeaning(m.AuthoredId, m.Row, m.Intent, m.OriginalCommand, m.OriginalTarget, m.Group, m.SessionId, m.ProtectedInputDigest, m.WaitIntent, m.Page, m.OriginalFields, m.CollectionRowKey, m.EffectiveTimeout, m.TimeoutSource, choice);
                var admission = new CommandAdmission(command.Admission.Reference, meaning, command.Admission.Classification, command.Admission.Started, command.Admission.Revision);
                var changed = new CommandFact(admission, command.Stage, command.Issuance, command.Result, command.Uncertainty, command.Observations, command.Continuation, command.SoftFailureCount, command.Revision);
                s.Commands = ImmutableArray.Create(changed); PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None); Assert.Equal(PublicationStatus.Completed, result.Status);
                Assert.Equal<string>(ReviewFieldView.Of(new TimelineEntry(TimelineEntryKind.Command, changed, null)), ReviewFieldView.Of(s.Page(result.Publication, PublishedReviewList.Timeline).Page.Timeline[0]));
            }
        }

        [Fact]
        public void PriorVersion1Foundation_ReadsActualOldBytes_WithUnestablishedSelectors()
        {
            byte[] bytes = PriorReadSelectionBytes.Foundation();
            using (var f = new CodecBundle(bytes, PriorReadSelectionBytes.Series(), execution: "c989df3fac31e8104bbc03e27db3d546fc065d772adcc1fc6c2c0becd368034e"))
            {
                FoundationAnswer header = f.Header(); Assert.Equal(PublicationReadStatus.Found, header.Status); Assert.Null(header.Header.Source); Assert.Null(header.Header.Execution);
                Assert.Equal(SealedSourceValues.Sha(bytes), header.Header.Publication.FoundationFile.Sha256);
                PublicationPageAnswer jobs = f.Page(header.Header.Publication, PublishedReviewList.Jobs); Assert.Equal(PublicationPageStatus.Page, jobs.Status);
                foreach (SealedJob job in jobs.Page.Jobs) Assert.True(job == null || job.Attempts == null);
                PublicationPageAnswer timeline = f.Page(header.Header.Publication, PublishedReviewList.Timeline); Assert.Equal(PublicationPageStatus.Page, timeline.Status);
                foreach (TimelineEntry entry in timeline.Page.Timeline) if (entry != null && entry.Command != null) Assert.Null(entry.Command.Admission.Meaning.ReadSelection);
                Assert.Equal(bytes, PriorReadSelectionBytes.Foundation());
            }
        }

        [Fact]
        public void OriginalFailure_ReadsTheLiteralVector_AndRetainsItsHashAndItems()
        {
            byte[] bytes = Bytes(FailureVector);
            using (var f = new CodecBundle(null, failure: bytes))
            {
                PublicationAnswer answer = f.Read(); Assert.Equal(PublicationReadStatus.Failed, answer.Status); Assert.Equal(PublicationFailureReason.SourcePayloadMismatch, answer.Failure.Reason);
                Assert.Equal("d", answer.Failure.ManifestDigest); Assert.Equal(SealedSourceValues.Sha(bytes), answer.Failure.Record.Sha256);
                PublicationPageAnswer page = f.Store.ReadPublicationPage(new ReadPublicationPageRequest(f.Binding, answer.Failure, 0, new PublicationReadPageBudget(4, 4096), new PublicationReadWorkBudget(32768), null, f.Cut()), CancellationToken.None);
                Assert.Equal(PublicationPageStatus.Page, page.Status); EvidenceReference item = Assert.Single(page.Page.FailureItems); Assert.Equal("i", item.ItemId); Assert.Equal(3, item.InventoryRevision); Assert.Equal("g", item.Generation); Assert.Equal(5, item.Length); Assert.Equal("ab", item.Sha256);
            }
        }

        [Fact]
        public void OriginalSeries_ReadsTheLiteralVector_WithoutChangingItsEncoding()
        {
            byte[] foundation = SeriesFoundation();
            using (var f = new CodecBundle(foundation, Bytes(SeriesVector)))
            {
                FoundationAnswer header = f.Header(); Assert.Equal(PublicationReadStatus.Found, header.Status);
                SeriesAnswer answer = f.Store.ReadPublishedSeries(new ReadSeriesRequest(f.Binding, header.Header.Spine.Series, 0, 1, f.Cut()), CancellationToken.None);
                Assert.Equal(SeriesReadStatus.Read, answer.Status); MachineSample sample = Assert.Single(answer.Samples);
                Assert.Equal(12.5, sample.CpuPercent.Value); Assert.Equal(Disposition.Unavailable, sample.CpuBusyTime.Disposition); Assert.Equal(10, sample.CpuCapacityTime.Value.Ticks); Assert.Empty(sample.Own); Assert.Equal("c", sample.Observed.ClockDomain);
            }
        }

        [Fact]
        public void OriginalFoundation_ReadsTheLiteralVector_WithMissingAndEmptyDistinct()
        {
            using (var f = new CodecBundle(Bytes(FoundationVector)))
            {
                FoundationAnswer answer = f.Header();
                PublicationReadCursor issued = answer.Progress?.Continuation;
                try
                {
                    Assert.Equal(PublicationReadStatus.Found, answer.Status); Assert.Equal(ContentKind.Success, answer.Header.Content);
                    Assert.Equal("x", answer.Header.Spine.ExecutionId); Assert.Null(answer.Header.Spine.Terminal); Assert.Null(answer.Header.Counts.Jobs); Assert.Equal(0, answer.Header.Counts.Triggers);
                    PublicationPageAnswer jobs = f.Page(answer.Header.Publication, PublishedReviewList.Jobs);
                    issued = jobs.Progress?.Continuation ?? jobs.Page?.Continuation ?? issued;
                    Assert.Equal(PublicationPageStatus.Missing, jobs.Status);
                    PublicationPageAnswer triggers = f.Page(answer.Header.Publication, PublishedReviewList.Triggers);
                    issued = triggers.Progress?.Continuation ?? triggers.Page?.Continuation ?? issued;
                    Assert.Equal(PublicationPageStatus.Page, triggers.Status); Assert.Empty(triggers.Page.Triggers);
                }
                finally { f.Store.ReleasePublicationRead(issued); }
            }
            byte[] original = OriginalNullRows.Foundation();
            using (var f = new CodecBundle(original))
            {
                FoundationAnswer found = f.Header();
                PublicationReadCursor headerCursor = found.Progress?.Continuation;
                PublicationRef publication = null;
                try
                {
                    Assert.Equal(PublicationReadStatus.Found, found.Status);
                    publication = found.Header.Publication;
                    Assert.Equal(1, publication.BundleEncoding); Assert.Equal(OriginalNullRows.ManifestDigest, publication.ManifestDigest);
                    Assert.Equal(original.Length, publication.FoundationFile.Length); Assert.Equal(SealedSourceValues.Sha(original), publication.FoundationFile.Sha256);
                    Assert.Null(found.Header.Spine); Assert.Null(found.Header.Source); Assert.Null(found.Header.Execution);
                    Assert.Equal(1L, found.Header.Counts.Timeline); Assert.Equal(4L, found.Header.Counts.Index);
                    Assert.Equal(1L, found.Header.Counts.Jobs); Assert.Equal(1L, found.Header.Counts.Triggers); Assert.Equal(1L, found.Header.Counts.Gaps);
                    Assert.Null(found.Header.Counts.CoverageLimits);
                }
                finally { f.Store.ReleasePublicationRead(headerCursor); }
                foreach (PublishedReviewList list in new[] { PublishedReviewList.Timeline, PublishedReviewList.Jobs, PublishedReviewList.Triggers, PublishedReviewList.Gaps })
                {
                    PublicationPageAnswer page = f.Page(publication, list);
                    PublicationReadCursor issued = page.Progress?.Continuation ?? page.Page?.Continuation;
                    try
                    {
                        Assert.Equal(PublicationPageStatus.Page, page.Status); Assert.Equal(list, page.Page.List);
                        Assert.Equal(PublicationPageEnd.Complete, page.Page.End); Assert.Null(page.Page.Continuation);
                        switch (list)
                        {
                            case PublishedReviewList.Timeline: Assert.Null(Assert.Single(page.Page.Timeline)); break;
                            case PublishedReviewList.Jobs: Assert.Null(Assert.Single(page.Page.Jobs)); break;
                            case PublishedReviewList.Triggers: Assert.Null(Assert.Single(page.Page.Triggers)); break;
                            case PublishedReviewList.Gaps: Assert.Null(Assert.Single(page.Page.Gaps)); break;
                        }
                    }
                    finally { f.Store.ReleasePublicationRead(issued); }
                }
                PublicationPageAnswer index = f.Page(publication, PublishedReviewList.Index);
                PublicationReadCursor indexCursor = index.Progress?.Continuation ?? index.Page?.Continuation;
                try
                {
                    Assert.Equal(PublicationPageStatus.Page, index.Status); Assert.Equal(PublicationPageEnd.Complete, index.Page.End);
                    Assert.Equal(4, index.Page.Index.Length); Assert.Null(index.Page.Index[3]);
                    var identities = new[] { "uses-missing", "uses-empty", "uses-null" };
                    for (int at = 0; at < identities.Length; at++)
                    {
                        IndexEntry row = index.Page.Index[at];
                        Assert.Equal<string>(ReviewFieldView.Of(OriginalNullRows.Item(identities[at])), ReviewFieldView.Of(row.Item));
                        Assert.Null(row.Producer); Assert.Null(row.Occurrence); Assert.Equal(SealedPayload.Retired, row.Payload); Assert.False(row.ReviewCopy);
                        Assert.Equal(at == 0 ? ItemUseSetStanding.Missing : ItemUseSetStanding.Present, row.UseSummary.Standing);
                        Assert.Equal(at == 0 ? (long?)null : at - 1, row.UseSummary.Count);
                        Assert.Equal(at == 1 ? (bool?)false : null, row.UseSummary.HasAdmittedStill);
                        Assert.Equal(at == 1 ? (bool?)false : null, row.UseSummary.AllVideoInput);
                        PublicationPageAnswer uses = f.Store.ReadPublicationPage(new ReadPublicationPageRequest(f.Binding, publication, row.Item, 0,
                            new PublicationReadPageBudget(4, 8192), new PublicationReadWorkBudget(32768), null, f.Cut()), CancellationToken.None);
                        PublicationReadCursor usesCursor = uses.Progress?.Continuation ?? uses.Page?.Continuation;
                        try
                        {
                            if (at == 0) { Assert.Equal(PublicationPageStatus.Missing, uses.Status); Assert.Null(uses.Page); }
                            else
                            {
                                Assert.Equal(PublicationPageStatus.Page, uses.Status); Assert.Equal(PublicationPageEnd.Complete, uses.Page.End);
                                Assert.False(uses.Page.ItemUses.IsDefault); Assert.Null(uses.Page.Continuation);
                                if (at == 1) Assert.Empty(uses.Page.ItemUses); else Assert.Null(Assert.Single(uses.Page.ItemUses));
                            }
                        }
                        finally { f.Store.ReleasePublicationRead(usesCursor); }
                    }
                }
                finally { f.Store.ReleasePublicationRead(indexCursor); }
                PublicationAnswer reread = f.Read();
                PublicationReadCursor rereadCursor = reread.Progress?.Continuation;
                try { Assert.Equal(SealedSourceValues.Sha(original), reread.Publication.FoundationFile.Sha256); }
                finally { f.Store.ReleasePublicationRead(rereadCursor); }
            }
        }

        [Fact]
        public void Foundation_RoundTripsAJobWithMissingOrEmptyWindows_WithAndWithoutAnAttemptSummary()
        {
            foreach (bool missing in new[] { false, true }) foreach (bool summary in new[] { false, true }) using (var s = new SourceCopy())
            {
                SealedJob old = s.Jobs[0]; var job = new SealedJob(old.Job, old.Producer, old.TriggerClass, old.Disposition, old.VerifiedOutput, old.Failure, missing ? default(ImmutableArray<JobWindow>) : ImmutableArray<JobWindow>.Empty, summary ? SealedSourceValues.Attempts() : null);
                s.Jobs = s.Jobs.SetItem(0, job); PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None); Assert.Equal(PublicationStatus.Completed, result.Status);
                PublicationPageAnswer page = s.Page(result.Publication, PublishedReviewList.Jobs); Assert.Equal(PublicationPageStatus.Page, page.Status); Assert.Equal<string>(ReviewFieldView.Of(job), ReviewFieldView.Of(page.Page.Jobs[0]));
                Assert.Equal<string>(ReviewFieldView.Of(s.Triggers[1]), ReviewFieldView.Of(s.Page(result.Publication, PublishedReviewList.Triggers).Page.Triggers[1]));
            }
        }

        [Fact]
        public void Foundation_RoundTripsEveryFieldExactly()
        {
            using (var s = new SourceCopy(true))
            {
                s.Gaps = ImmutableArray.Create(s.Gaps[0],
                    new EvidenceGap("gap-2", new EvidenceObligation(EvidenceSourceKind.BrowserFrames, EvidenceRequirement.Optional, null), EvidenceRequirement.Optional,
                        GapKind.CaptureMissing, "second-stage", null, null, "second diagnostic"),
                    new EvidenceGap("gap-3", new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Required, TriggerClass.ExecutionTimeout), EvidenceRequirement.Required,
                        GapKind.ProducerLost, "third-stage", SealedSourceValues.Time(8), null, "third diagnostic \uD800"));
                var gapLimits = new[]
                {
                    "Gap ProducerLost source=FailureVideo requirement=Required from=clock-10\uD800/source=1010/receipt=2010/utc=Absent to=unavailable",
                    "Gap CaptureMissing source=BrowserFrames requirement=Optional from=unavailable to=unavailable",
                    "Gap ProducerLost source=FailureVideo requirement=Required from=clock-8\uD800/source=1008/receipt=2008/utc=Unavailable to=unavailable"
                };
                s.Projection.OnGap = gap => gap.GapId == "gap-1" ? gapLimits[0] : gap.GapId == "gap-2" ? gapLimits[1]
                    : gap.GapId == "gap-3" ? gapLimits[2] : throw new InvalidOperationException("The case did not arrange this gap.");
                SourceManifest source = s.Manifest;
                s.Manifest = new SourceManifest(source.Reference, new SealedSourceCounts(s.Commands.Length, s.Lifecycle.Length, s.Index.Length, s.Jobs.Length, s.Triggers.Length, s.Gaps.Length),
                    source.Policy, source.Series, source.Completeness, source.Execution);
                Assert.NotNull(s.Lifecycle[0].OwnClosureBegan); Assert.Null(s.Lifecycle[1].OwnClosureBegan);
                PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None); Assert.Equal(PublicationStatus.Completed, result.Status);
                ReviewHeader header = s.Header().Header;
                Assert.Equal((long)s.Jobs.Length, header.Counts.Jobs); Assert.Equal((long)s.Triggers.Length, header.Counts.Triggers); Assert.Equal(3L, header.Counts.Gaps); Assert.Equal(4L, header.Counts.CoverageLimits);
                PublicationPageAnswer coverage = s.Page(result.Publication, PublishedReviewList.CoverageLimits);
                Assert.Equal(PublicationPageStatus.Page, coverage.Status); Assert.Equal(PublicationPageEnd.Complete, coverage.Page.End); Assert.Null(coverage.Page.Continuation);
                Assert.Equal<string>(new[] { "Policy Invalid reason=OldFormat", gapLimits[0], gapLimits[1], gapLimits[2] }, coverage.Page.CoverageLimits);
                PublicationPageAnswer timeline = s.Page(result.Publication, PublishedReviewList.Timeline); Assert.Equal(PublicationPageStatus.Page, timeline.Status); Assert.Equal(3, timeline.Page.Timeline.Length);
                for (int at = 0; at < 3; at++) Assert.Equal<string>(ReviewFieldView.Of(s.Expected.Timeline[at]), ReviewFieldView.Of(timeline.Page.Timeline[at]));
                PublicationPageAnswer jobs = s.Page(result.Publication, PublishedReviewList.Jobs);
                Assert.Equal(PublicationPageStatus.Page, jobs.Status); Assert.Equal(PublicationPageEnd.Complete, jobs.Page.End); Assert.Null(jobs.Page.Continuation); Assert.Equal(s.Jobs.Length, jobs.Page.Jobs.Length);
                for (int at = 0; at < s.Jobs.Length; at++) Assert.Equal<string>(ReviewFieldView.Of(s.Jobs[at]), ReviewFieldView.Of(jobs.Page.Jobs[at]));
                PublicationPageAnswer triggers = s.Page(result.Publication, PublishedReviewList.Triggers);
                Assert.Equal(PublicationPageStatus.Page, triggers.Status); Assert.Equal(PublicationPageEnd.Complete, triggers.Page.End); Assert.Null(triggers.Page.Continuation); Assert.Equal(s.Triggers.Length, triggers.Page.Triggers.Length);
                for (int at = 0; at < s.Triggers.Length; at++) Assert.Equal<string>(ReviewFieldView.Of(s.Triggers[at]), ReviewFieldView.Of(triggers.Page.Triggers[at]));
                PublicationPageAnswer gaps = s.Page(result.Publication, PublishedReviewList.Gaps);
                Assert.Equal(PublicationPageStatus.Page, gaps.Status); Assert.Equal(PublicationPageEnd.Complete, gaps.Page.End); Assert.Null(gaps.Page.Continuation); Assert.Equal(3, gaps.Page.Gaps.Length);
                for (int at = 0; at < s.Gaps.Length; at++) Assert.Equal<string>(ReviewFieldView.Of(s.Gaps[at]), ReviewFieldView.Of(gaps.Page.Gaps[at]));
                PublicationPageAnswer uses = s.Page(result.Publication, PublishedReviewList.ItemUses, parent: s.A); Assert.Equal(PublicationPageStatus.Page, uses.Status);
                for (int at = 0; at < 3; at++) Assert.Equal<string>(ReviewFieldView.Of(SourceCopy.Uses()[at]), ReviewFieldView.Of(uses.Page.ItemUses[at]));
            }
        }

        [Fact]
        public void Foundation_KeepsTheKnownBoundaryProcess_InThePublishedTimeline()
        {
            using (var s = new SourceCopy())
            {
                PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None); Assert.Equal(PublicationStatus.Completed, result.Status);
                var rows = s.Page(result.Publication, PublishedReviewList.Timeline).Page.Timeline;
                Assert.Equal(321, rows[1].Lifecycle.Participant.Pid); Assert.Equal(s.Lifecycle[0].Participant.StartTime.Ticks, rows[1].Lifecycle.Participant.StartTime.Ticks); Assert.Equal(s.Lifecycle[0].Participant.StartTime.Offset, rows[1].Lifecycle.Participant.StartTime.Offset); Assert.Null(rows[2].Lifecycle.Participant);
                Assert.NotNull(rows[1].Lifecycle.OwnClosureBegan); Assert.Equal(OwnClosureScope.Session, rows[1].Lifecycle.ClosureScope);
                Assert.Equal("session-1", rows[1].Lifecycle.ClosureTarget.SessionId); Assert.Equal(2, rows[1].Lifecycle.ClosureTarget.Occurrence);
                Assert.Equal<string>(ReviewFieldView.Of(s.Expected.Timeline[1]), ReviewFieldView.Of(rows[1]));
                Assert.Null(rows[2].Lifecycle.OwnClosureBegan);
            }
        }

        [Fact]
        public void Series_RoundTripsEveryFieldExactly()
        {
            using (var s = new SourceCopy(true))
            {
                Assert.Equal(PublicationStatus.Completed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
                SeriesAnswer answer = s.RealStore.ReadPublishedSeries(new ReadSeriesRequest(s.Binding, s.Manifest.Series, 0, 5, s.Cut()), CancellationToken.None); Assert.Equal(SeriesReadStatus.Read, answer.Status); Assert.Equal(5, answer.Samples.Length);
                for (int at = 0; at < 5; at++) Assert.Equal<string>(ReviewFieldView.Of(s.Samples[at]), ReviewFieldView.Of(answer.Samples[at]));
            }
        }

        [Fact]
        public void Decode_RefusesEveryTruncationAndATrailingByte()
        {
            byte[] original = Bytes(FoundationVector);
            for (int length = 0; length < original.Length; length++) using (var f = new CodecBundle(ImmutableArray.Create(original, 0, length).ToArray())) { Assert.Equal(PublicationReadStatus.Incomplete, f.Header().Status); }
            var extended = new byte[original.Length + 1]; Array.Copy(original, extended, original.Length);
            using (var f = new CodecBundle(extended)) { Assert.Equal(PublicationReadStatus.Incomplete, f.Header().Status); }
        }

        [Fact]
        public void Decode_RefusesAnotherMagicKindOrVersion()
        {
            foreach (int offset in new[] { 0, 4, 5 }) { byte[] bytes = Bytes(FoundationVector); bytes[offset] = 255; using (var f = new CodecBundle(bytes)) { Assert.Equal(PublicationReadStatus.Incomplete, f.Header().Status); } }
        }

        [Fact]
        public void Decode_RefusesOutOfRangeEnumsPresenceBytesAndDateTimeOffsets()
        {
            foreach (int offset in new[] { 9, 10 }) { byte[] bytes = Bytes(FoundationVector); bytes[offset] = 255; using (var f = new CodecBundle(bytes)) { Assert.Equal(PublicationReadStatus.Incomplete, f.Header().Status); } }
            byte[] series = Bytes(SeriesVector); byte[] oldOffset = BitConverter.GetBytes(TimeSpan.FromHours(1).Ticks); bool changed = false;
            for (int at = 0; at <= series.Length - oldOffset.Length; at++) { bool match = true; for (int n = 0; n < oldOffset.Length; n++) match &= series[at + n] == oldOffset[n]; if (match) { Array.Copy(BitConverter.GetBytes(TimeSpan.FromHours(15).Ticks), 0, series, at, 8); changed = true; break; } }
            Assert.True(changed); byte[] foundation = SeriesFoundation();
            using (var f = new CodecBundle(foundation, series)) { FoundationAnswer header = f.Header(); Assert.Equal(PublicationReadStatus.Found, header.Status); Assert.Equal(SeriesReadStatus.Unavailable, f.Store.ReadPublishedSeries(new ReadSeriesRequest(f.Binding, header.Header.Spine.Series, 0, 1, f.Cut()), CancellationToken.None).Status); }
        }

        [Fact]
        public void Encode_RefusesAnEnumValueTheVersionDoesNotDefine()
        {
            using (var s = new SourceCopy())
            {
                IndexEntry old = s.Index[0]; s.Index = s.Index.SetItem(0, new IndexEntry(old.Item, old.Producer, old.Occurrence, old.UseSummary, (SealedPayload)900, true));
                Assert.Equal(PublicationStatus.Unavailable, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status); Assert.Empty(s.Root.Entries()); Assert.Empty(s.Tail.Begun);
                s.Index = s.Index.SetItem(0, old); Assert.Equal(PublicationStatus.Completed, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status);
            }
        }

        [Fact]
        public void Failure_RoundTripsEachDeclaredReason_AndRefusesAnUnknownDiscriminator()
        {
            for (int reason = 0; reason <= 4; reason++) { byte[] bytes = Bytes(FailureVector); bytes[10] = (byte)reason; using (var f = new CodecBundle(null, failure: bytes)) { PublicationAnswer answer = f.Read(); Assert.Equal(reason < 4 ? PublicationReadStatus.Failed : PublicationReadStatus.Incomplete, answer.Status); if (reason < 4) Assert.Equal((PublicationFailureReason)reason, answer.Failure.Reason); } }
        }

        [Fact]
        public void MemberCounts_MatchEveryEncodedEnum()
        {
            Members(typeof(PublicationFailureReason), ReviewBundleFormat.PublicationFailureReasonMembers, "PublicationFailureReason");
            Members(typeof(ContentKind), ReviewBundleFormat.ContentKindMembers, "ContentKind");
            Members(typeof(Completeness), ReviewBundleFormat.CompletenessMembers, "Completeness");
            Members(typeof(TerminalOutcome), ReviewBundleFormat.TerminalOutcomeMembers, "TerminalOutcome");
            Members(typeof(BasisKind), ReviewBundleFormat.BasisKindMembers, "BasisKind");
            Members(typeof(FrozenPolicyKind), ReviewBundleFormat.FrozenPolicyKindMembers, "FrozenPolicyKind");
            Members(typeof(InvalidSettingsReason), ReviewBundleFormat.InvalidSettingsReasonMembers, "InvalidSettingsReason");
            Members(typeof(EvidenceSourceKind), ReviewBundleFormat.EvidenceSourceKindMembers, "EvidenceSourceKind");
            Members(typeof(EvidenceRequirement), ReviewBundleFormat.EvidenceRequirementMembers, "EvidenceRequirement");
            Members(typeof(TriggerClass), ReviewBundleFormat.TriggerClassMembers, "TriggerClass");
            Members(typeof(TimelineEntryKind), ReviewBundleFormat.TimelineEntryKindMembers, "TimelineEntryKind");
            Members(typeof(EffectiveClassification), ReviewBundleFormat.EffectiveClassificationMembers, "EffectiveClassification");
            Members(typeof(CommandStage), ReviewBundleFormat.CommandStageMembers, "CommandStage");
            Members(typeof(EffectReason), ReviewBundleFormat.EffectReasonMembers, "EffectReason");
            Members(typeof(ObjectiveResultKind), ReviewBundleFormat.ObjectiveResultKindMembers, "ObjectiveResultKind");
            Members(typeof(UncertaintyKind), ReviewBundleFormat.UncertaintyKindMembers, "UncertaintyKind");
            Members(typeof(ContinuationKind), ReviewBundleFormat.ContinuationKindMembers, "ContinuationKind");
            Members(typeof(CommandIntent), ReviewBundleFormat.CommandIntentMembers, "CommandIntent");
            Members(typeof(BrowserReadKind), ReviewBundleFormat.BrowserReadKindMembers, "BrowserReadKind");
            Members(typeof(WaitIntent), ReviewBundleFormat.WaitIntentMembers, "WaitIntent");
            Members(typeof(DiagnosticsCollection), ReviewBundleFormat.DiagnosticsCollectionMembers, "DiagnosticsCollection");
            Members(typeof(Disposition), ReviewBundleFormat.DispositionMembers, "Disposition");
            Members(typeof(LifecycleFactKind), ReviewBundleFormat.LifecycleFactKindMembers, "LifecycleFactKind");
            Members(typeof(BoundaryKind), ReviewBundleFormat.BoundaryKindMembers, "BoundaryKind");
            Members(typeof(BoundaryObservationKind), ReviewBundleFormat.BoundaryObservationKindMembers, "BoundaryObservationKind");
            Members(typeof(ObservedEffect), ReviewBundleFormat.ObservedEffectMembers, "ObservedEffect");
            Members(typeof(TerminalDeliveryStanding), ReviewBundleFormat.TerminalDeliveryStandingMembers, "TerminalDeliveryStanding");
            Members(typeof(OwnClosureScope), ReviewBundleFormat.OwnClosureScopeMembers, "OwnClosureScope");
            Members(typeof(ItemRole), ReviewBundleFormat.ItemRoleMembers, "ItemRole");
            Members(typeof(SealedPayload), ReviewBundleFormat.SealedPayloadMembers, "SealedPayload");
            Members(typeof(JobDisposition), ReviewBundleFormat.JobDispositionMembers, "JobDisposition");
            Members(typeof(TriggerSourceKind), ReviewBundleFormat.TriggerSourceKindMembers, "TriggerSourceKind");
            Members(typeof(GapKind), ReviewBundleFormat.GapKindMembers, "GapKind");
            Members(typeof(OwnedScopeKind), ReviewBundleFormat.OwnedScopeKindMembers, "OwnedScopeKind");
            Members(typeof(TimeShape), ReviewBundleFormat.TimeShapeMembers, "TimeShape");
            Members(typeof(AttemptState), ReviewBundleFormat.AttemptStateMembers, "AttemptState");
        }
        [Fact]
        public void PayloadPath_IsAStableDigestPathPerSealedIdentity_AndSha256IsTheStandardDigest()
        {
            var item = new EvidenceReference("e", "item/../../x", 1, "g", 3, "aa");
            string path = ReviewBundleFormat.PayloadPath(item);

            Assert.StartsWith("payloads/", path);
            Assert.Equal(9 + 64, path.Length);
            for (int i = 9; i < path.Length; i++) Assert.True(path[i] >= '0' && path[i] <= '9' || path[i] >= 'a' && path[i] <= 'f');
            Assert.Equal(path, ReviewBundleFormat.PayloadPath(new EvidenceReference("other", "item/../../x", 1, "g", 4, "aa")));
            Assert.NotEqual(path, ReviewBundleFormat.PayloadPath(new EvidenceReference("e", "item/../../x", 2, "g", 3, "aa")));
            Assert.NotEqual(path, ReviewBundleFormat.PayloadPath(new EvidenceReference("e", "item/../../x", 1, "h", 3, "aa")));
            Assert.NotEqual(path, ReviewBundleFormat.PayloadPath(new EvidenceReference("e", "item/../../x", 1, "g", 3, "ab")));
            Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", ReviewBundleFormat.Sha256(Encoding.ASCII.GetBytes("abc")));
        }
        [Fact]
        public void Payload_HashesMultipleBytePagesAsOneSealedValue_AndRejectsAMissingPage()
        {
            using (var s = new SourceCopy())
            {
                s.PayloadScripts[s.A.ItemId] = request => new PayloadAnswer(PayloadStatus.Bytes, default(ImmutableArray<byte>), s.A.Length, s.A.Sha256, RetainedDataUnavailableReason.None);
                Assert.Equal(PublicationStatus.Unavailable, s.Copy.PublishReview(s.Request(), CancellationToken.None).Status); Assert.Empty(s.Root.Entries());
                s.PayloadScripts.Clear(); PublicationResult result = s.Copy.PublishReview(s.Request(), CancellationToken.None); Assert.Equal(PublicationStatus.Completed, result.Status);
                Assert.Equal(s.A.Sha256, SealedSourceValues.Sha(File.ReadAllBytes(Path.Combine(s.Root.Namespace("exec-1"), ReviewBundleFormat.PayloadPath(s.A)))));
            }
        }

        [Fact]
        public void Foundation_Version4PreservesNeutralProcesses_WhileOlderDomainsRejectThem()
        {
            for (int version = 1; version <= 4; version++)
            {
                foreach (int observation in new[] { 6, 7, 8 })
                using (var f = new CodecBundle(LegacyObservationFoundation(version, observation)))
                {
                    FoundationAnswer header = f.Header();
                    Assert.Equal(version == 4 ? PublicationReadStatus.Found : PublicationReadStatus.Incomplete, header.Status);
                    if (version == 4)
                    {
                        PublicationPageAnswer page = f.Page(header.Header.Publication, PublishedReviewList.Timeline);
                        Assert.Equal(PublicationPageStatus.Page, page.Status);
                        LifecycleFact fact = Assert.Single(page.Page.Timeline).Lifecycle;
                        Assert.Equal((BoundaryObservationKind)observation, fact.Observation);
                        Assert.Equal("neutral-雪\uD800", fact.Identity); Assert.Equal(7002, fact.Participant.Pid);
                        Assert.Equal(TimeSpan.FromMinutes(330), fact.Participant.StartTime.Offset);
                        Assert.Equal("BrowserMember", fact.Participant.Role); Assert.Null(fact.Source);
                    }
                }
                using (var healthy = new CodecBundle(LegacyObservationFoundation(version, 5)))
                    Assert.Equal(PublicationReadStatus.Found, healthy.Header().Status);
            }
        }

        [Fact]
        public void FieldView_DetectsANestedPayloadIdentityMismatch_AndKeepsMissingEmptyAndUnknownDistinct()
        {
            var item = SealedSourceValues.Item("item", new byte[] { 1 }); IndexEntry original = SealedSourceValues.Entry(item, SealedPayload.Present, true);
            var changed = new IndexEntry(new EvidenceReference(item.ExecutionId, item.ItemId, item.InventoryRevision + 1, item.Generation, item.Length, item.Sha256), original.Producer, original.Occurrence, original.UseSummary, original.Payload, original.ReviewCopy);
            Assert.NotEqual<string>(ReviewFieldView.Of(original), ReviewFieldView.Of(changed));
            var unknown = new IndexEntry(item, original.Producer, original.Occurrence, null, original.Payload, original.ReviewCopy); Assert.NotEqual<string>(ReviewFieldView.Of(original), ReviewFieldView.Of(unknown));
            Assert.NotEqual<string>(ReviewFieldView.Of((ItemUse)null), ReviewFieldView.Of(SourceCopy.Uses()[0]));
        }

        private static void Members(Type type, int count, string name)
        {
            var values = new List<int>();
            foreach (object value in Enum.GetValues(type)) values.Add(Convert.ToInt32(value));
            values.Sort();
            Assert.True(values.Count == count, name + " declares " + values.Count + " members; the format counts " + count + ".");
            for (int i = 0; i < values.Count; i++) Assert.True(values[i] == i, name + " is not numbered 0 to " + (count - 1) + ".");
        }
        // [Constraint] the original literal foundation's series arm starts at 25 and its next field at 48.
        //   This separate synthetic fixture has a valid sealed-reference digest and one sample, without retagging.
        private static byte[] SeriesFoundation()
        {
            byte[] original = Bytes(FoundationVector);
            using (var bytes = new MemoryStream()) using (var writer = new BinaryWriter(bytes))
            {
                writer.Write(original, 0, 25); writer.Write(1L); writer.Write(true); writer.Write(64);
                for (int at = 0; at < 64; at++) writer.Write((ushort)'a');
                writer.Write(7L); writer.Write(original, 48, original.Length - 48); writer.Flush(); return bytes.ToArray();
            }
        }
        // [Constraint] independent sparse original v1-v4 grammar. No version-dependent command/job fields exist
        //   in this fixture; the observation domain is the sole version-sensitive field. Genuine prior bytes are
        //   separate.
        private static byte[] LegacyObservationFoundation(int version, int observation)
        {
            byte[] literal = Bytes(FoundationVector);
            using (var bytes = new MemoryStream()) using (var writer = new BinaryWriter(bytes))
            {
                writer.Write(literal, 0, 5); writer.Write(version); writer.Write(literal, 9, 66);
                writer.Write(true); writer.Write(1); writer.Write(true); writer.Write((int)TimelineEntryKind.Lifecycle);
                writer.Write(false); writer.Write(true); RawText(writer, "neutral-雪\uD800");
                writer.Write((int)LifecycleFactKind.BoundaryObservation); writer.Write((int)BoundaryKind.Chrome);
                writer.Write(observation); writer.Write((int)ObservedEffect.None); writer.Write((int)TerminalDeliveryStanding.None);
                writer.Write(false); writer.Write(true); writer.Write(7002);
                var birth = new DateTimeOffset(2026, 10, 26, 12, 34, 56, TimeSpan.FromMinutes(330));
                writer.Write(birth.Ticks); writer.Write(birth.Offset.Ticks); RawText(writer, "BrowserMember");
                writer.Write(false); writer.Write(false); writer.Write(false); writer.Write(false);
                writer.Write((int)OwnClosureScope.None); writer.Write(false); writer.Write(false); writer.Write(false); writer.Write(1L);
                writer.Write(literal, 80, literal.Length - 80); writer.Flush(); return bytes.ToArray();
            }
        }
        private static void RawText(BinaryWriter writer, string value)
        { writer.Write(true); writer.Write(value.Length); foreach (char unit in value) writer.Write((ushort)unit); }
        private static byte[] Bytes(string hex)
        { string[] values = hex.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); var bytes = new byte[values.Length]; for (int at = 0; at < bytes.Length; at++) bytes[at] = Convert.ToByte(values[at], 16); return bytes; }
    }
}
