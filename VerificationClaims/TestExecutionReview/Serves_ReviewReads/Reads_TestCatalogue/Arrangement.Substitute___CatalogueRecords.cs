//◆ Scope: Supply counted native selection and overview answers beside real catalogue configuration and source files.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue;
using Xunit;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    internal sealed class CatalogueRecordCourse : IDisposable, ILocateExecutions, IReviewRead
    {
        private readonly CatalogueInputFiles files = new CatalogueInputFiles();
        private readonly List<LocatedExecution> executions = new List<LocatedExecution>();
        private readonly Dictionary<string, TerminalSnapshot> terminals = new Dictionary<string, TerminalSnapshot>();
        private readonly HashSet<string> unreadable = new HashSet<string>();
        private readonly StorageRoot root = new StorageRoot("native-root");
        private readonly ITestCatalogueRead reader;
        private readonly IReviewRetirement retirement;
        private readonly string homes;
        private readonly bool pages;
        internal int OverviewCalls;
        internal LocateRequest Selection;
        internal bool Partial;
        internal ReviewStatus OverviewStatus = ReviewStatus.Found;
        internal ReviewFault OverviewFault = ReviewFault.None;
        internal bool NullOverview;
        internal string OverrideExecution;

        internal CatalogueRecordCourse(params string[] members) : this(false, members) { }
        internal CatalogueRecordCourse(bool pages, params string[] members)
        {
            this.pages = pages;
            string definitions = "<testsuite name='checks'>";
            foreach (string member in members) definitions += "<testcase classname='Checks.Orders.Save' name='" + member
                + "' file='source.txt' line='2' endLine='3'/>";
            this.files.Text("home/definitions.xml", definitions + "</testsuite>");
            this.files.Text("home/source.txt", "// Scope: Save\n// Source: orders@1\nopaque body");
            if (pages) foreach (string member in members)
                this.files.Text("home/" + member + ".wiki", "---\nTest\n---\n// Scope: Save\n// Source: orders@1\n|table|");
            this.homes = this.files.Text("homes.json", "{\"version\":1,\"homes\":[{\"name\":\"unit\",\"root\":\"home\","
                + (pages ? "\"kind\":\"fitnesse\",\"prefix\":[],\"parts\":[0,1,2],\"nameSeparator\":\"_\","
                    : "\"kind\":\"junit\",\"prefix\":[\"Checks\"],\"parts\":[0,1,-1],")
                + "\"markers\":{\"prefix\":\"//\",\"scope\":\"Scope:\",\"source\":\"Source:\",\"costReason\":\"Because:\"},"
                + "\"levels\":[{\"prefix\":\"\",\"name\":\"unit\",\"cost\":0}],"
                + (pages ? "" : "\"definitions\":[\"definitions.xml\"],")
                + "\"result\":{\"kind\":\"record\",\"run\":\"selected run\",\"attempt\":\"z before a\"}}]}");
            UnitFactory.Create(this.root, this, this, TimeProvider.System, out this.reader, out this.retirement);
        }

        internal void Add(string id, string member, TerminalOutcome? outcome, bool running = false,
            bool unavailable = false, bool missingLabel = false)
        {
            var binding = new ExecutionBinding(this.root, id, "activation-" + id);
            var labels = new ExternalReferences("selected run",
                missingLabel ? null : this.pages ? member : "Checks.Orders.Save." + member, "z before a");
            var activation = new ActivationSnapshot(binding, "invocation", labels, null, null, null, null, null, null, 1, "digest");
            var readiness = new Readiness(running ? ReadinessKind.Running : ReadinessKind.TerminalPendingWork,
                ImmutableArray<PendingWorkReason>.Empty, ImmutableArray<PendingJob>.Empty, ReadinessUnavailable.None, null, null);
            this.executions.Add(new LocatedExecution(binding, activation, readiness));
            this.terminals.Add(id, outcome.HasValue ? new TerminalSnapshot("terminal-" + id, outcome.Value, 0, 2, null, null) : null);
            if (unavailable) this.unreadable.Add(id);
        }

        internal TestCatalogueAnswer Read(int files = 100)
        { return this.reader.Read(new TestCatalogueRequest(this.homes, null, 20, files, 65536, Cut()), CancellationToken.None); }

        public LocateAnswer LocateExecutions(LocateRequest request, CancellationToken cancellation)
        {
            Assert.Null(this.Selection);
            this.Selection = request;
            Assert.Same(this.root, request.Root);
            Assert.Equal("selected run", request.Selector.ExternalReferences.Run);
            Assert.Equal("z before a", request.Selector.ExternalReferences.Attempt);
            Assert.Null(request.Selector.ExternalReferences.Test);
            return new LocateAnswer(this.Partial ? LocateStatus.Partial : LocateStatus.Page,
                ImmutableArray.Create(this.executions.ToArray()), true, null,
                this.Partial ? ImmutableArray.Create("unreadable-folder") : ImmutableArray<string>.Empty);
        }

        public ReviewAnswer OpenReview(OpenReviewRequest request, CancellationToken cancellation)
        {
            this.OverviewCalls++;
            bool over = this.OverrideExecution == null || this.OverrideExecution == request.Binding.ExecutionId;
            if (over && this.NullOverview) return null;
            bool missing = this.unreadable.Contains(request.Binding.ExecutionId);
            TerminalSnapshot terminal = this.terminals[request.Binding.ExecutionId];
            return new ReviewAnswer(missing ? ReviewStatus.Unavailable : over ? this.OverviewStatus : ReviewStatus.Found,
                missing ? ReviewFault.Corrupt : over ? this.OverviewFault : ReviewFault.None, null, null,
                missing ? null : new ReviewOverview(null, terminal, null, null, null, null, null), null, false);
        }
        public ReviewSlice ReadReview(ReadReviewRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("catalogue selection must not read rows"); }
        public ReviewFailureItemsPage ReadFailureItems(ReadReviewFailureItemsRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("catalogue selection must not read failure pages"); }
        public SeriesAnswer ReadSeries(ReadSeriesRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("catalogue selection must not read resource series"); }
        public ReviewEvidenceAnswer ReadEvidence(ReviewEvidenceRequest request, CancellationToken cancellation)
        { throw new NotSupportedException("a binding pointer must not fetch artifacts"); }

        public void Dispose()
        {
            try { Assert.Equal(ReaderCloseStatus.Retired, this.retirement.Retire(Cut(), CancellationToken.None).Status); }
            finally { this.files.Dispose(); }
        }
        private static MonotonicCut Cut()
        { return new MonotonicCut(TimeProvider.System.GetTimestamp(), TimeSpan.FromSeconds(10)); }
    }
}
