//◆ Scope: Qualified artifact ranges, exact resource observations and bounded source-linked failure items.
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecutionReview.Serves_ReviewReads
{
    public enum PayloadReadStatus { Read, Absent, Unqualified, Changed, Unavailable, Expired, Cancelled, Refused }

    public sealed class ArtifactReference
    {
        public ArtifactReference(
            ExecutionBinding binding,
            ArtifactRole role,
            string identity,
            string representation,
            string qualificationRule,
            ContentBinding content)
        {
            Binding = binding;
            Role = role;
            Identity = identity;
            Representation = representation;
            QualificationRule = qualificationRule;
            Content = content;
        }
        public ExecutionBinding Binding { get; }
        public ArtifactRole Role { get; }
        public string Identity { get; }
        public string Representation { get; }
        public string QualificationRule { get; }
        public ContentBinding Content { get; }
    }
    public sealed class ReviewEvidenceRequest
    {
        public ReviewEvidenceRequest(
            ArtifactReference artifact,
            long offset,
            long maximumBytes,
            MonotonicCut cut)
        {
            Artifact = artifact;
            Offset = offset;
            MaximumBytes = maximumBytes;
            Cut = cut;
        }
        public ArtifactReference Artifact { get; }
        public long Offset { get; }
        public long MaximumBytes { get; }
        public MonotonicCut Cut { get; }
    }
    public sealed class ReviewEvidenceAnswer
    {
        public ReviewEvidenceAnswer(
            PayloadReadStatus status,
            ReviewFault fault,
            ImmutableArray<byte> bytes,
            ContentBinding content,
            long offset,
            bool? wholeDigestMatched,
            string reason)
        {
            Status = status;
            Fault = fault;
            Reason = reason;
            Bytes = bytes;
            Content = content;
            Offset = offset;
            WholeDigestMatched = wholeDigestMatched;
        }
        public PayloadReadStatus Status { get; }
        public ReviewFault Fault { get; }
        public ImmutableArray<byte> Bytes { get; }
        public ContentBinding Content { get; }
        public long Offset { get; }
        public bool? WholeDigestMatched { get; }
        public string Reason { get; }
    }
    public sealed class ReadSeriesRequest
    {
        public ReadSeriesRequest(
            ExecutionBinding binding,
            ReviewSource source,
            int maximumItems,
            long maximumBytes,
            string after,
            MonotonicCut cut)
        {
            Binding = binding;
            Source = source;
            MaximumItems = maximumItems;
            MaximumBytes = maximumBytes;
            After = after;
            Cut = cut;
        }
        public ExecutionBinding Binding { get; }
        public ReviewSource Source { get; }
        public int MaximumItems { get; }
        public long MaximumBytes { get; }
        public string After { get; }
        public MonotonicCut Cut { get; }
    }
    public sealed class SeriesAnswer
    {
        public SeriesAnswer(
            ReviewStatus status,
            ReviewFault fault,
            string reason,
            ReviewSource source,
            ImmutableArray<ResourceSample> samples,
            ImmutableArray<GapFact> gaps,
            string after)
        {
            Status = status;
            Fault = fault;
            Reason = reason;
            Source = source;
            Samples = samples;
            Gaps = gaps;
            After = after;
        }
        public ReviewStatus Status { get; }
        public ReviewFault Fault { get; }
        public string Reason { get; }
        public ReviewSource Source { get; }
        public ImmutableArray<ResourceSample> Samples { get; }
        public ImmutableArray<GapFact> Gaps { get; }
        public string After { get; }
    }
    public sealed class FailureItem
    {
        public FailureItem(
            CommandReference command,
            string lifecycleIdentity,
            string kind,
            string reason,
            ObservationTime observed)
        {
            Command = command;
            LifecycleIdentity = lifecycleIdentity;
            Kind = kind;
            Reason = reason;
            Observed = observed;
        }
        public CommandReference Command { get; }
        //◆ Invariant: A derived policy-End item names its lifecycle fact, with no fabricated command reference.
        public string LifecycleIdentity { get; }
        public string Kind { get; }
        public string Reason { get; }
        public ObservationTime Observed { get; }
    }
    public sealed class ReadReviewFailureItemsRequest
    {
        public ReadReviewFailureItemsRequest(
            ExecutionBinding binding,
            ReviewSource source,
            int maximumItems,
            long maximumBytes,
            string after,
            MonotonicCut cut)
        {
            Binding = binding;
            Source = source;
            MaximumItems = maximumItems;
            MaximumBytes = maximumBytes;
            After = after;
            Cut = cut;
        }
        public ExecutionBinding Binding { get; }
        public ReviewSource Source { get; }
        public int MaximumItems { get; }
        public long MaximumBytes { get; }
        public string After { get; }
        public MonotonicCut Cut { get; }
    }
    public sealed class ReviewFailureItemsPage
    {
        public ReviewFailureItemsPage(
            ReviewStatus status,
            ReviewFault fault,
            string reason,
            ReviewSource source,
            long? total,
            ImmutableArray<FailureItem> items,
            string after)
        {
            Status = status;
            Fault = fault;
            Reason = reason;
            Source = source;
            Total = total;
            Items = items;
            After = after;
        }
        public ReviewStatus Status { get; }
        public ReviewFault Fault { get; }
        public string Reason { get; }
        public ReviewSource Source { get; }
        public long? Total { get; }
        public ImmutableArray<FailureItem> Items { get; }
        public string After { get; }
    }
}
