//◆ Scope: Assemble declared inventories, selected results and located metadata within one bounded read course.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;

namespace Mega.TestExecutionReview.Serves_ReviewReads.Reads_TestCatalogue
{
    internal sealed partial class CatalogueRetrieval : ITestCatalogueRead, IReviewRetirement
    {
        private readonly ICatalogueInputs inputs;
        private readonly TimeProvider time;
        private readonly StorageRoot root;
        private readonly ILocateExecutions locate;
        private readonly IReviewRead review;
        internal CatalogueRetrieval(ICatalogueInputs inputs, TimeProvider time, StorageRoot root,
            ILocateExecutions locate, IReviewRead review)
        { this.inputs = inputs; this.time = time; this.root = root; this.locate = locate; this.review = review; }

        public TestCatalogueAnswer Read(TestCatalogueRequest request, CancellationToken cancellation)
        {
            if (request == null || string.IsNullOrEmpty(request.HomesFile) || request.MaximumTests < 1
                || request.MaximumFiles < 1 || request.MaximumBytes < 1)
                return new TestCatalogueAnswer(CatalogueReadStatus.Refused, "the catalogue request is invalid", null);
            return new Course(this.inputs, this.time, request, cancellation, this.root, this.locate, this.review).Read();
        }

        //◆ BoundInference:
        //◆   From: Retired.
        //◆   Warrants: Native input activity ended. A captured document may finish managed assembly later.
        public ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        { return this.inputs.Retire(cut, cancellation); }

        private sealed class Captured
        {
            internal Captured(CatalogueFile file, DateTimeOffset at) { File = file; At = at; }
            internal CatalogueFile File { get; }
            internal DateTimeOffset At { get; }
        }

        private sealed class Candidate
        {
            internal Candidate(CatalogueReportedCase declaration, bool definition = true)
            { Declaration = declaration; Definition = definition; }
            internal CatalogueReportedCase Declaration { get; }
            internal bool Definition { get; }
            internal CatalogueReportedCase Result;
            internal CatalogueParsedReport Report;
            internal CatalogueReportKind Kind;
            internal bool Conflict;
            internal CatalogueResult Native;
            internal CatalogueResultStanding NativeStanding;
            internal CataloguePath Source;
        }

        private sealed class Candidates
        {
            private readonly List<Candidate> items = new List<Candidate>();
            internal bool Partial;
            internal bool Unavailable;
            private readonly List<string> resultNotes = new List<string>();
            internal int NativeCount;
            internal string ResultNote
            {
                get
                {
                    string result = null;
                    foreach (string note in this.resultNotes) result = result == null ? note : result + "; " + note;
                    return result;
                }
            }
            internal void Note(string note) { if (!this.resultNotes.Contains(note)) this.resultNotes.Add(note); }
            internal int Count { get { return this.items.Count; } }
            internal Candidate At(int index) { return this.items[index]; }
            internal void Add(Candidate item) { this.items.Add(item); }
            internal Candidate Unique(CatalogueReportedCase test, CatalogueReportKind kind)
            {
                Candidate found = null;
                foreach (Candidate item in this.items)
                {
                    if (!Same(item.Declaration, test, kind)) continue;
                    if (found != null) return null;
                    found = item;
                }
                return found;
            }
            internal bool Contains(CatalogueReportedCase test, CatalogueReportKind kind)
            {
                foreach (Candidate item in this.items) if (Same(item.Declaration, test, kind)) return true;
                return false;
            }
            private static string NativeKey(Candidate item)
            { return string.IsNullOrEmpty(item.Declaration.ClassName) ? item.Declaration.Member
                : item.Declaration.ClassName + "." + item.Declaration.Member; }
            internal Candidate NativeTarget(string test, out bool multiple)
            {
                Candidate found = null;
                multiple = false;
                foreach (Candidate item in this.items)
                {
                    if (!string.Equals(NativeKey(item), test, StringComparison.Ordinal)) continue;
                    if (found != null) multiple = true;
                    else found = item;
                }
                return found;
            }
            internal void MarkNativeConflicts(string test)
            {
                foreach (Candidate item in this.items)
                    if (string.Equals(NativeKey(item), test, StringComparison.Ordinal)) item.Conflict = true;
            }
            internal ImmutableArray<CatalogueSpan> Spans(string file)
            {
                var spans = new List<CatalogueSpan>();
                var declarations = new List<CatalogueReportedCase>();
                foreach (Candidate item in this.items)
                    if (item.Source != null && string.Equals(file, item.Source.Path, StringComparison.Ordinal)
                        && !declarations.Contains(item.Declaration))
                    {
                        declarations.Add(item.Declaration);
                        spans.Add(new CatalogueSpan(item.Declaration.FirstLine, item.Declaration.LastLine));
                    }
                return ImmutableArray.Create(spans.ToArray());
            }
            private static bool Same(CatalogueReportedCase left, CatalogueReportedCase right, CatalogueReportKind kind)
            {
                return string.Equals(left.ClassName, right.ClassName, StringComparison.Ordinal)
                    && string.Equals(left.Member, right.Member, StringComparison.Ordinal)
                    && (kind == CatalogueReportKind.FitNesse || string.Equals(left.Container, right.Container, StringComparison.Ordinal));
            }
        }

        private sealed class PageFolder
        {
            internal PageFolder(string path, string key, string name, PageFolder parent)
            { Path = path; Key = key; Name = name; Parent = parent; }
            internal string Path { get; }
            internal string Key { get; }
            internal string Name { get; }
            internal PageFolder Parent { get; }
        }

        private sealed class PageItem
        {
            internal PageItem(string key, CataloguePage page, CatalogueFile file, string relative, PageFolder parent)
            { Key = key; Page = page; File = file; Relative = relative; Parent = parent; }
            internal string Key { get; }
            internal CataloguePage Page { get; }
            internal CatalogueFile File { get; }
            internal string Relative { get; }
            internal PageFolder Parent { get; }
        }

        private sealed class PageInventory
        {
            private readonly List<PageItem> pages = new List<PageItem>();
            private readonly Dictionary<string, PageItem> byName = new Dictionary<string, PageItem>();
            internal int Count { get { return this.pages.Count; } }
            internal PageItem At(int index) { return this.pages[index]; }
            internal PageItem Named(string name)
            { PageItem page; return this.byName.TryGetValue(name, out page) ? page : null; }
            internal bool Add(PageItem page)
            {
                this.pages.Add(page);
                if (this.byName.ContainsKey(page.Key)) { this.byName[page.Key] = null; return false; }
                this.byName.Add(page.Key, page);
                return true;
            }
        }

        private sealed partial class Course
        {
            private readonly ICatalogueInputs inputs;
            private readonly TimeProvider time;
            private readonly TestCatalogueRequest request;
            private readonly CancellationToken cancellation;
            private readonly StorageRoot root;
            private readonly ILocateExecutions locate;
            private readonly IReviewRead review;
            private readonly Dictionary<string, Captured> captured = new Dictionary<string, Captured>();
            private readonly Dictionary<string, ImmutableArray<CatalogueMarker>> markers = new Dictionary<string, ImmutableArray<CatalogueMarker>>();
            private readonly Dictionary<string, CatalogueText> inheritedScopes = new Dictionary<string, CatalogueText>();
            private readonly List<CatalogueInput> provenance = new List<CatalogueInput>();
            private readonly List<CatalogueHome> homes = new List<CatalogueHome>();
            private readonly List<CatalogueTest> tests = new List<CatalogueTest>();
            private readonly List<CatalogueFinding> findings = new List<CatalogueFinding>();
            private CatalogueReadStatus status = CatalogueReadStatus.Established;
            private string reason;
            private long bytes;
            private int entries;

            internal Course(ICatalogueInputs inputs, TimeProvider time, TestCatalogueRequest request,
                CancellationToken cancellation, StorageRoot root, ILocateExecutions locate, IReviewRead review)
            {
                this.inputs = inputs; this.time = time; this.request = request; this.cancellation = cancellation;
                this.root = root; this.locate = locate; this.review = review;
            }

            internal TestCatalogueAnswer Read()
            {
                if (!Check()) return Answer();
                CataloguePath path = Resolve(null, this.request.HomesFile, false);
                if (path == null || path.Path == null)
                { Stop(CatalogueReadStatus.Unavailable, "the homes location is unavailable"); return Answer(); }
                CatalogueFile source = File(null, CatalogueInputRole.Homes, path.Path, null, null, 262144);
                if (source == null) return Answer();
                if (source.Status != CatalogueReadStatus.Established) { Stop(source.Status, source.Reason); return Answer(); }
                CatalogueConfigurationAnswer configuration = this.inputs.Configuration(source.Text, source.Path);
                if (configuration.Reason != null) { Stop(CatalogueReadStatus.Refused, configuration.Reason); return Answer(); }
                bool selected = false;
                foreach (CatalogueHomeConfiguration home in configuration.Homes)
                {
                    if (!Check()) return Answer();
                    if (this.request.Home != null && !string.Equals(home.Name, this.request.Home, StringComparison.Ordinal)) continue;
                    selected = true;
                    ReadHome(home);
                }
                if (!selected) Stop(CatalogueReadStatus.Refused, "the selected home is not declared");
                if (!Check()) return Answer();
                for (int at = 0; at < this.tests.Count; at++)
                {
                    if (!Check()) return Answer();
                    CatalogueTest test = this.tests[at];
                    if (test.Metadata.Rule == null || test.Metadata.Level == null) continue;
                    foreach (CatalogueTest other in this.tests)
                        if (string.Equals(test.Metadata.Rule, other.Metadata.Rule, StringComparison.Ordinal)
                            && other.Metadata.Level != null && !string.Equals(test.Metadata.Level, other.Metadata.Level, StringComparison.Ordinal))
                        {
                            this.tests[at] = new CatalogueTest(test.Identity, test.Metadata, test.Result, test.Standing,
                                test.Filters | CatalogueFilter.MultipleLevels);
                            break;
                        }
                }
                if (!Check()) return Answer();
                return new TestCatalogueAnswer(CatalogueReadStatus.Established, null,
                    new TestCatalogueDocument(ImmutableArray.Create(this.homes.ToArray()), ImmutableArray.Create(this.tests.ToArray()),
                        ImmutableArray.Create(this.findings.ToArray()), ImmutableArray.Create(this.provenance.ToArray()),
                        ImmutableArray.Create(this.dimensionPages.ToArray()), ImmutableArray.Create(this.scenarios.ToArray())));
            }

            private void ReadHome(CatalogueHomeConfiguration home)
            {
                CatalogueMarkers markerSyntax = home.Markers;
                ImmutableArray<CatalogueLevel> levels = home.Levels;
                if (home.RulesFile != null && !ReadRules(home, out markerSyntax, out levels)) return;
                if (markerSyntax.Level != null && home.DefinitionsKind == CatalogueReportKind.Mega)
                { Stop(CatalogueReadStatus.Refused, "native MEGA definitions use path levels"); return; }
                int firstDimensionPage = this.dimensionPages.Count;
                Candidates candidates = home.Kind == CatalogueHomeKind.FitNesse ? PageDefinitions(home, markerSyntax) : new Candidates();
                if (!Check()) return;
                bool unavailable = candidates.Unavailable, partial = candidates.Partial;
                foreach (string path in home.Definitions)
                {
                    CatalogueParsedReport report = Report(home, path, home.DefinitionsKind, false);
                    if (!Check()) return;
                    if (report == null) { unavailable = true; continue; }
                    partial = partial || report.Scope == "project-closure";
                    foreach (CatalogueReportedCase test in report.Cases)
                    {
                        if (candidates.Contains(test, home.DefinitionsKind))
                            Finding(CatalogueFindingKind.DuplicateIdentity, home.Name, null, test.File, test.FirstLine,
                                "more than one declared definition has the same test identity");
                        candidates.Add(new Candidate(test));
                        if (candidates.Count > this.request.MaximumTests)
                        { Stop(CatalogueReadStatus.Refused, "the catalogue exceeds the test bound"); return; }
                    }
                }
                if (home.Result != null && home.Result.Kind == CatalogueReportKind.Record)
                {
                    NativeResults(home, candidates);
                    if (this.root != null) this.provenance.Add(new CatalogueInput(home.Name, CatalogueInputRole.Results,
                        this.root.Identity, null, null, null, this.time.GetUtcNow(),
                        ReportedOutcomes.NativeSourceNote(home.Result.Run, home.Result.Attempt, candidates.NativeCount)));
                }
                else if (home.Result != null)
                {
                    CataloguePath resultPath = Resolve(null, home.Result.Path, false);
                    if (!Check()) return;
                    if (resultPath == null || resultPath.Path == null)
                        Finding(CatalogueFindingKind.InputUnavailable, home.Name, null, home.Result.Path, 0,
                            "the selected result location is unavailable");
                    else if (resultPath.Directory == true)
                    {
                        CatalogueDirectory directory = Directory(resultPath.Path);
                        if (!Check()) return;
                        if (directory != null && directory.Status == CatalogueReadStatus.Established)
                            foreach (CatalogueDirectoryEntry entry in directory.Entries)
                                if (!entry.Directory && !entry.Reparse && entry.Name.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
                                { AddResults(home, Report(home, entry.Path, home.Result.Kind, true), candidates); if (!Check()) return; }
                    }
                    else AddResults(home, Report(home, home.Result.Path, home.Result.Kind, true), candidates);
                }
                if (!Check()) return;
                for (int at = 0; at < candidates.Count; at++)
                {
                    Candidate item = candidates.At(at);
                    item.Source = Resolve(home.Root, item.Declaration.File, true,
                        item.Declaration.ClassName, home.SourcePrefix, home.SourceExtension);
                    if (!Check()) return;
                }
                ApplySelection(home, candidates, firstDimensionPage);
                if (!Check()) return;
                int outside = 0;
                for (int at = 0; at < candidates.Count; at++)
                {
                    if (!Check()) return;
                    Candidate candidate = candidates.At(at);
                    CatalogueReportedCase declaration = candidate.Declaration;
                    string ruleLeaf;
                    ImmutableArray<string> tokens = this.inputs.Tokens(declaration.ClassName, declaration.Member,
                        candidate.Native != null && !candidate.Definition ? "." : home.NameSeparator, home.LeafSeparator, out ruleLeaf);
                    RuleResolution rule = RulePaths.Resolve(tokens, home.Prefix, home.Parts, ruleLeaf);
                    if (rule.Status == RuleResolutionStatus.OutsidePrefix) { outside++; continue; }
                    if (this.tests.Count >= this.request.MaximumTests)
                    { Stop(CatalogueReadStatus.Refused, "the catalogue exceeds the test bound"); return; }
                    var identity = new CatalogueIdentity(home.Name, declaration.Container, declaration.ClassName,
                        declaration.Member, declaration.File);
                    if (rule.Status != RuleResolutionStatus.Resolved)
                        Finding(CatalogueFindingKind.RuleName, home.Name, identity, declaration.File, declaration.FirstLine, rule.Reason);
                    CataloguePath location = candidate.Source;
                    if (!Check()) return;
                    CatalogueFile source = location != null && location.Path != null
                        ? File(home.Name, CatalogueInputRole.Source, location.Path, home.Root, null, this.request.MaximumBytes) : null;
                    if (!Check()) return;
                    CatalogueText scope, citation, sourceLevel = null;
                    string costReason = null;
                    if (source == null || source.Status != CatalogueReadStatus.Established)
                    { scope = Unknown(CatalogueTextStanding.Unavailable, declaration.File); citation = Unknown(CatalogueTextStanding.Unavailable, declaration.File); }
                    else if (declaration.SourceHash != null && !string.Equals(declaration.SourceHash, source.Sha256, StringComparison.OrdinalIgnoreCase))
                    { scope = Unknown(CatalogueTextStanding.Changed, declaration.File); citation = Unknown(CatalogueTextStanding.Changed, declaration.File); }
                    else
                    {
                        string key = home.Name + "\0" + source.Path;
                        ImmutableArray<CatalogueMarker> parsed;
                        if (!this.markers.TryGetValue(key, out parsed))
                        {
                            parsed = this.inputs.Markers(source.Text, markerSyntax, home.DefinitionsKind == CatalogueReportKind.Mega);
                            this.markers.Add(key, parsed);
                            if (home.DefinitionsKind != CatalogueReportKind.Mega)
                                foreach (CatalogueMarker unmatched in SourceMarkers.Unmatched(parsed, candidates.Spans(source.Path)))
                                    Finding(CatalogueFindingKind.UnmatchedMarker, home.Name, null, source.Path, unmatched.FirstLine,
                                        "the marker has no uniquely located test association in this inventory");
                        }
                        ImmutableArray<CatalogueSpan> spans = candidates.Spans(source.Path);
                        bool native = home.DefinitionsKind == CatalogueReportKind.Mega;
                        var own = new CatalogueSpan(declaration.FirstLine,
                            native ? declaration.DeclarationLine - 1 : declaration.LastLine);
                        scope = SourceMarkers.Select(parsed, CatalogueMarkerKind.Scope, source.Path, own, spans,
                            native);
                        if (scope.Standing == CatalogueTextStanding.Missing && home.Kind == CatalogueHomeKind.FitNesse)
                        {
                            CatalogueText inherited;
                            if (this.inheritedScopes.TryGetValue(home.Name + "\0" + declaration.Member, out inherited)) scope = inherited;
                        }
                        citation = SourceMarkers.Select(parsed, CatalogueMarkerKind.Source, source.Path, own, spans, native);
                        CatalogueText because = SourceMarkers.Select(parsed, CatalogueMarkerKind.CostReason, source.Path, own, spans, native);
                        if (because.Standing == CatalogueTextStanding.Present) costReason = because.Value;
                        if (markerSyntax.Level != null)
                            sourceLevel = SourceMarkers.Select(parsed, CatalogueMarkerKind.Level, source.Path, own, spans);
                    }
                    CatalogueLevel level;
                    if (markerSyntax.Level == null)
                    {
                        level = CatalogueLevels.Select(location == null ? null : location.Relative, levels);
                        if (level == null)
                            Finding(CatalogueFindingKind.LevelUnknown, home.Name, identity, declaration.File, 0,
                                "the test has no declared path level");
                    }
                    else level = MarkerLevel(identity, sourceLevel, levels);
                    if (CatalogueLevels.NeedsReason(level, levels) && string.IsNullOrEmpty(costReason))
                        Finding(CatalogueFindingKind.ExpensiveLevelReason, home.Name, identity, declaration.File, declaration.FirstLine,
                            "the most expensive declared level has no located reason for needing it");
                    var metadata = new CatalogueMetadata(rule.Rule, level == null ? null : level.Name,
                        scope, citation, declaration.Skeleton, costReason);
                    CatalogueResult result = null;
                    CatalogueResultStanding standing = candidate.Conflict ? CatalogueResultStanding.Contradictory
                        : CatalogueResultStanding.NoResult;
                    CatalogueFilter filters = declaration.Skeleton ? CatalogueFilter.Skeleton : CatalogueFilter.None;
                    if (citation.Standing != CatalogueTextStanding.Present) filters |= CatalogueFilter.Unsourced;
                    if (candidate.Result != null)
                    {
                        CatalogueProjection projection = ReportedOutcomes.Project(candidate.Result, candidate.Kind);
                        standing = candidate.Conflict ? CatalogueResultStanding.Contradictory : projection.Standing;
                        result = new CatalogueResult(candidate.Report.Run ?? home.Result.Run, candidate.Report.ObservedAt,
                            candidate.Result.RawOutcome, candidate.Conflict ? CatalogueOutcome.None : projection.Outcome,
                            candidate.Result.Message, candidate.Result.Attempts, null, null, null,
                            candidate.Conflict ? null : candidate.Result.ReportedPageElapsedMilliseconds);
                        if (result.Outcome == CatalogueOutcome.Fail || result.Outcome == CatalogueOutcome.Broken)
                            filters |= CatalogueFilter.Failing;
                    }
                    else if (candidate.Native != null)
                    {
                        standing = candidate.Conflict ? CatalogueResultStanding.Contradictory : candidate.NativeStanding;
                        result = candidate.Native;
                        if (candidate.Conflict) result = new CatalogueResult(result.Run, result.ObservedAt, result.RawOutcome,
                            CatalogueOutcome.None, result.Message, result.Attempts, result.Evidence, result.AttemptLabel, result.NativeTerminal);
                        if (result.Outcome == CatalogueOutcome.Fail) filters |= CatalogueFilter.Failing;
                    }
                    this.tests.Add(new CatalogueTest(identity, metadata, result, standing, filters));
                }
                string note = RulePaths.OutsideScopeReason(outside);
                if (partial) note = "project-closure definitions; " + note;
                if (unavailable) note = "a declared definitions input was unavailable; " + note;
                if (candidates.ResultNote != null) note = candidates.ResultNote + "; " + note;
                this.homes.Add(new CatalogueHome(home.Name, unavailable ? CatalogueInventory.Unavailable
                    : home.Definitions.Length == 0 && home.Kind != CatalogueHomeKind.FitNesse ? CatalogueInventory.ResultsOnly
                    : partial ? CatalogueInventory.PartialDefinitions : CatalogueInventory.Definitions, note));
            }

            //◆ Invariant: Run, test and attempt are labels. Neither their spelling nor time orders retries.
            //◆ Invariant: File bytes are counted separately. Native reads use entry, per-call and original cut limits.
            private void NativeResults(CatalogueHomeConfiguration home, Candidates candidates)
            {
                if (this.root == null || this.locate == null || this.review == null)
                {
                    string note = "native results unavailable: no data root and native read capabilities";
                    candidates.Note(note);
                    Finding(CatalogueFindingKind.InputUnavailable, home.Name, null, null, 0, note);
                    return;
                }
                LocateContinuation after = null;
                do
                {
                    if (!Check()) return;
                    int remaining = this.request.MaximumFiles - this.entries;
                    if (remaining < 1) { Stop(CatalogueReadStatus.Refused, "the catalogue exceeds the entry bound"); return; }
                    var selector = new ExecutionSelector(null, new ExternalReferences(home.Result.Run, null, home.Result.Attempt));
                    LocateAnswer page = this.locate.LocateExecutions(new LocateRequest(this.root, selector,
                        Math.Min(remaining, 255) + 1, this.request.MaximumBytes, after, this.request.Cut), this.cancellation);
                    if (!Check()) return;
                    if (page.Status == LocateStatus.Expired || page.Status == LocateStatus.Cancelled)
                    { Stop(page.Status == LocateStatus.Expired ? CatalogueReadStatus.Expired : CatalogueReadStatus.Cancelled,
                        "the native selection cut ended"); return; }
                    if (page.Status == LocateStatus.Refused)
                    { Stop(CatalogueReadStatus.Refused, "the native selection was refused"); return; }
                    if (page.Status != LocateStatus.Page && page.Status != LocateStatus.Partial)
                    {
                        string note = "native results unavailable: the locate read did not establish a page";
                        candidates.Note(note);
                        Finding(CatalogueFindingKind.InputUnavailable, home.Name, null, this.root.Identity, 0, note);
                        return;
                    }
                    if (page.Items.Length > remaining)
                    { Stop(CatalogueReadStatus.Refused, "the catalogue exceeds the entry bound"); return; }
                    this.entries += page.Items.Length;
                    candidates.NativeCount += page.Items.Length;
                    if (!page.UnreadableFolders.IsDefaultOrEmpty)
                    {
                        string note = "native result traversal is partial: unreadable execution folders";
                        candidates.Note(note);
                        foreach (string folder in page.UnreadableFolders)
                            Finding(CatalogueFindingKind.InputUnavailable, home.Name, null, folder, 0, note);
                    }
                    foreach (LocatedExecution item in page.Items)
                    {
                        if (!Check()) return;
                        ExternalReferences labels = item.Activation == null ? null : item.Activation.ExternalReferences;
                        if (labels == null || string.IsNullOrEmpty(labels.Test))
                        {
                            string note = "native result traversal contains an execution without a test label";
                            candidates.Note(note);
                            Finding(CatalogueFindingKind.UnmatchedResult, home.Name, null, null, 0, note);
                            continue;
                        }
                        TerminalSnapshot terminal = null;
                        string unavailable = null;
                        bool readable = item.Readiness != null && item.Readiness.Kind == ReadinessKind.Running;
                        if (!readable)
                        {
                            ReviewAnswer answer = this.review.OpenReview(new OpenReviewRequest(item.Binding, this.request.Cut),
                                this.cancellation);
                            if (!Check()) return;
                            if (answer != null && (answer.Status == ReviewStatus.Expired || answer.Status == ReviewStatus.Cancelled))
                            { Stop(answer.Status == ReviewStatus.Expired ? CatalogueReadStatus.Expired : CatalogueReadStatus.Cancelled,
                                "the native overview cut ended"); return; }
                            if (answer != null && answer.Status == ReviewStatus.Refused)
                            { Stop(CatalogueReadStatus.Refused, "the native overview refused the request"); return; }
                            readable = answer != null && answer.Overview != null && (answer.Status == ReviewStatus.Found
                                || answer.Status == ReviewStatus.Partial && answer.Overview.Terminal != null);
                            if (readable) terminal = answer.Overview.Terminal;
                            else
                            {
                                unavailable = answer == null ? "the native overview returned no answer"
                                    : answer.Reason ?? "the native overview is unavailable or partial without an established terminal";
                                Finding(CatalogueFindingKind.InputUnavailable, home.Name, null, item.Binding.ExecutionId, 0, unavailable);
                            }
                        }
                        bool conflict;
                        Candidate target = candidates.NativeTarget(labels.Test, out conflict);
                        if (target == null || conflict || target.Native != null)
                        {
                            if (target != null && target.Native != null) conflict = true;
                            CatalogueReportedCase declaration = target == null ? null : target.Declaration;
                            bool definition = target != null && target.Definition;
                            target = new Candidate(declaration ?? new CatalogueReportedCase("", "", labels.Test, null, 0, 0, null,
                                false, false, false, null, null, ImmutableArray<CatalogueAttempt>.Empty), definition) { Conflict = conflict };
                            candidates.Add(target);
                            Finding(conflict ? CatalogueFindingKind.DuplicateIdentity : CatalogueFindingKind.UnmatchedResult,
                                home.Name, null, null, 0, conflict ? "the native test label is not unique"
                                : "the native test label has no matching definition");
                        }
                        if (conflict) candidates.MarkNativeConflicts(labels.Test);
                        target.Native = ReportedOutcomes.Native(labels, terminal, item.Binding, unavailable);
                        target.NativeStanding = !readable ? CatalogueResultStanding.Unmapped
                            : terminal == null ? CatalogueResultStanding.Incomplete
                            : terminal.Outcome == TerminalOutcome.Interrupted ? CatalogueResultStanding.Unmapped
                            : CatalogueResultStanding.Established;
                        if (candidates.Count > this.request.MaximumTests)
                        { Stop(CatalogueReadStatus.Refused, "the catalogue exceeds the test bound"); return; }
                    }
                    if (page.TraversalComplete) return;
                    if (page.After == null || after != null && page.After.AfterFolder == after.AfterFolder)
                    {
                        candidates.Note("native result traversal is partial: no further continuation was established");
                        return;
                    }
                    after = page.After;
                } while (Check());
            }

            private CatalogueLevel MarkerLevel(CatalogueIdentity identity, CatalogueText marker,
                ImmutableArray<CatalogueLevel> levels)
            {
                if (marker == null || marker.Standing == CatalogueTextStanding.Unavailable)
                    Finding(CatalogueFindingKind.LevelUnavailable, identity.Home, identity, identity.File, 0,
                        "the catalogue could not locate readable source for this test's level");
                else if (marker.Standing == CatalogueTextStanding.Missing)
                    Finding(CatalogueFindingKind.LevelMissing, identity.Home, identity, identity.File, 0,
                        "the test has no level marker");
                else if (marker.Standing == CatalogueTextStanding.Ambiguous)
                    Finding(CatalogueFindingKind.LevelDuplicate, identity.Home, identity, identity.File, 0,
                        "the test declares more than one level marker");
                else
                {
                    CatalogueLevel level = CatalogueLevels.Named(marker.Value, levels);
                    if (level != null) return level;
                    Finding(CatalogueFindingKind.LevelUnknown, identity.Home, identity, marker.File, marker.FirstLine,
                        "the test's level marker names no declared level");
                }
                return null;
            }

            private bool ReadRules(CatalogueHomeConfiguration home, out CatalogueMarkers markers,
                out ImmutableArray<CatalogueLevel> levels)
            {
                markers = null;
                levels = ImmutableArray<CatalogueLevel>.Empty;
                CataloguePath path = Resolve(home.Root, home.RulesFile, true);
                if (!Check()) return false;
                if (path == null || path.Path == null || path.Directory == true)
                {
                    Stop(path != null && path.Status == CatalogueReadStatus.Refused ? CatalogueReadStatus.Refused
                        : CatalogueReadStatus.Unavailable, "the selected authoring rules file is unavailable inside its home");
                    return false;
                }
                const int maximumRulesBytes = 262144;
                CatalogueFile file = File(home.Name, CatalogueInputRole.Rules, path.Path, home.Root, null, maximumRulesBytes);
                if (file == null) return false;
                if (file.Status != CatalogueReadStatus.Established)
                { Stop(file.Status, "the selected authoring rules file is unreadable: " + file.Reason); return false; }
                if (file.Length > maximumRulesBytes)
                { Stop(CatalogueReadStatus.Refused, "the selected authoring rules file exceeds its byte bound"); return false; }
                string reason = this.inputs.Rules(file.Text, out markers, out levels);
                if (reason == null) return Check();
                Stop(CatalogueReadStatus.Refused, "invalid authoring rules: " + reason);
                return false;
            }

            private Candidates PageDefinitions(CatalogueHomeConfiguration home, CatalogueMarkers markerSyntax)
            {
                var candidates = new Candidates();
                var pages = new PageInventory();
                var pending = new List<PageFolder>();
                pending.Add(new PageFolder(home.Root, "", "", null));
                while (pending.Count > 0)
                {
                    if (!Check()) return candidates;
                    PageFolder folder = pending[pending.Count - 1];
                    pending.RemoveAt(pending.Count - 1);
                    CatalogueDirectory directory = Directory(folder.Path);
                    if (!Check()) return candidates;
                    if (directory == null || directory.Status != CatalogueReadStatus.Established)
                    {
                        if (folder.Parent == null) candidates.Unavailable = true;
                        else candidates.Partial = true;
                        Finding(CatalogueFindingKind.InputUnavailable, home.Name, null, folder.Path, 0,
                            directory == null ? "the page directory is unavailable" : directory.Reason);
                        continue;
                    }
                    string properties = null;
                    bool propertiesKnown = true;
                    bool hasContent = false;
                    foreach (CatalogueDirectoryEntry entry in directory.Entries)
                        if (!entry.Directory && !entry.Reparse && entry.Name == "content.txt") hasContent = true;
                    foreach (CatalogueDirectoryEntry entry in directory.Entries)
                        if (hasContent && !entry.Directory && !entry.Reparse && entry.Name == "properties.xml")
                        {
                            CatalogueFile value = File(home.Name, CatalogueInputRole.Definitions, entry.Path,
                                home.Root, home.DefinitionVersion, this.request.MaximumBytes);
                            if (!Check()) return candidates;
                            if (value == null || value.Status != CatalogueReadStatus.Established) propertiesKnown = false;
                            else properties = value.Text;
                        }
                    foreach (CatalogueDirectoryEntry entry in directory.Entries)
                    {
                        if (!Check()) return candidates;
                        if (entry.Reparse)
                        {
                            candidates.Partial = true;
                            Finding(CatalogueFindingKind.InputUnavailable, home.Name, null, entry.Path, 0,
                                "a reparse entry was not followed during page inventory");
                            continue;
                        }
                        if (entry.Directory)
                        {
                            pending.Add(new PageFolder(entry.Path, folder.Key.Length == 0 ? entry.Name : folder.Key + "." + entry.Name,
                                entry.Name, folder));
                            continue;
                        }
                        bool legacy = entry.Name == "content.txt";
                        if (!legacy && !entry.Name.EndsWith(".wiki", StringComparison.OrdinalIgnoreCase)) continue;
                        if (legacy && (folder.Key.Length == 0 || !propertiesKnown))
                        {
                            candidates.Partial = true;
                            Finding(CatalogueFindingKind.UnsupportedInput, home.Name, null, entry.Path, 0,
                                "the legacy page has no admitted name or readable properties");
                            continue;
                        }
                        CatalogueFile file = File(home.Name, CatalogueInputRole.Definitions, entry.Path,
                            home.Root, home.DefinitionVersion, this.request.MaximumBytes);
                        if (!Check()) return candidates;
                        if (file == null || file.Status != CatalogueReadStatus.Established)
                        {
                            candidates.Partial = true;
                            Finding(CatalogueFindingKind.InputUnavailable, home.Name, null, entry.Path, 0,
                                file == null ? "the page file is unavailable" : file.Reason);
                            continue;
                        }
                        CataloguePage page = this.inputs.Page(legacy ? folder.Name : entry.Name, file.Text,
                            legacy ? properties : null, markerSyntax);
                        if (page.Reason != null)
                        {
                            candidates.Partial = true;
                            Finding(CatalogueFindingKind.UnsupportedInput, home.Name, null, entry.Path, 0, page.Reason);
                            continue;
                        }
                        string key = legacy ? folder.Key : folder.Key.Length == 0 ? page.Name : folder.Key + "." + page.Name;
                        CataloguePath location = Resolve(home.Root, entry.Path, true);
                        if (!Check()) return candidates;
                        if (location == null || location.Path == null) { candidates.Partial = true; continue; }
                        var item = new PageItem(key, page, file, location.Relative, legacy ? folder.Parent : folder);
                        if (!pages.Add(item))
                        {
                            candidates.Partial = true;
                            Finding(CatalogueFindingKind.DuplicateIdentity, home.Name, null, file.Path, 0,
                                "more than one page file names the same page path");
                        }
                        if (page.Test)
                        {
                            candidates.Add(new Candidate(new CatalogueReportedCase("", "", key, location.Relative,
                                page.BodyFirstLine, page.BodyLastLine, file.Sha256, page.Skeleton, false, false,
                                null, null, ImmutableArray<CatalogueAttempt>.Empty)));
                            if (candidates.Count > this.request.MaximumTests)
                            { Stop(CatalogueReadStatus.Refused, "the catalogue exceeds the test bound"); return candidates; }
                        }
                    }
                }
                for (int at = 0; at < pages.Count; at++)
                {
                    PageItem item = pages.At(at);
                    if (!item.Page.Test) continue;
                    for (PageFolder parent = item.Parent; parent != null; parent = parent.Parent)
                    {
                        if (!Check()) return candidates;
                        PageItem suite = pages.Named(parent.Key);
                        if (suite == null || !suite.Page.Suite) continue;
                        ImmutableArray<CatalogueMarker> parsed = this.inputs.Markers(suite.File.Text, markerSyntax, false);
                        CatalogueText scope = SourceMarkers.Select(parsed, CatalogueMarkerKind.Scope, suite.File.Path,
                            new CatalogueSpan(0, 0), ImmutableArray<CatalogueSpan>.Empty);
                        if (scope.Standing == CatalogueTextStanding.Missing) continue;
                        this.inheritedScopes[home.Name + "\0" + item.Key] = scope;
                        break;
                    }
                }
                ReadAuthoring(home, pages);
                return candidates;
            }

            private void AddResults(CatalogueHomeConfiguration home, CatalogueParsedReport report, Candidates candidates)
            {
                if (report == null || !Check()) return;
                foreach (CatalogueReportedCase result in report.Cases)
                {
                    if (!Check()) return;
                    Candidate target = candidates.Unique(result, home.Result.Kind);
                    if (target == null || target.Result != null)
                    {
                        bool conflict = candidates.Contains(result, home.Result.Kind);
                        if (target != null) target.Conflict = true;
                        target = new Candidate(result, false) { Conflict = conflict };
                        candidates.Add(target);
                        Finding(conflict ? CatalogueFindingKind.DuplicateIdentity : CatalogueFindingKind.UnmatchedResult,
                            home.Name, null, result.File, result.FirstLine,
                            conflict ? "a selected result identity is not unique" : "the result has no matching definition");
                    }
                    target.Result = result; target.Report = report; target.Kind = home.Result.Kind;
                    if (candidates.Count > this.request.MaximumTests)
                    { Stop(CatalogueReadStatus.Refused, "the catalogue exceeds the test bound"); return; }
                }
            }

            private CatalogueParsedReport Report(CatalogueHomeConfiguration home, string path, CatalogueReportKind kind, bool results)
            {
                CatalogueInputRole role = results ? CatalogueInputRole.Results : CatalogueInputRole.Definitions;
                string declaredVersion = results ? home.Result.SourceVersion : home.DefinitionVersion;
                CatalogueFile file = File(home.Name, role, path, null, declaredVersion, this.request.MaximumBytes);
                if (file == null) return null;
                if (file.Status != CatalogueReadStatus.Established)
                { Finding(CatalogueFindingKind.InputUnavailable, home.Name, null, path, 0, file.Reason); return null; }
                CatalogueParsedReport report = this.inputs.Report(file.Text, kind, results, this.request.MaximumTests);
                if (report.Capacity) { Stop(CatalogueReadStatus.Refused, report.Reason); return null; }
                if (report.Reason != null)
                { Finding(CatalogueFindingKind.UnsupportedInput, home.Name, null, file.Path, 0, report.Reason); return null; }
                for (int at = 0; at < this.provenance.Count; at++)
                {
                    CatalogueInput input = this.provenance[at];
                    if (input.Home != home.Name || input.Role != role || input.Path != path) continue;
                    string note = report.Scope == null ? null : "reported scope: " + report.Scope;
                    if (declaredVersion != null && report.Version != null && declaredVersion != report.Version)
                        note = "declared source version differs from report: " + declaredVersion + "; " + note;
                    this.provenance[at] = new CatalogueInput(input.Home, input.Role, input.Path, input.Length, input.Sha256,
                        report.Version ?? declaredVersion, input.ObservedAt, note);
                    break;
                }
                return report;
            }

            private CataloguePath Resolve(string root, string path, bool contained, string sourceClass = null,
                string sourcePrefix = null, string sourceExtension = null)
            {
                if (!Check()) return null;
                CataloguePath resolved = this.inputs.Resolve(root, path, contained, this.request.Cut, this.cancellation,
                    sourceClass, sourcePrefix, sourceExtension);
                if (resolved.Status == CatalogueReadStatus.Expired || resolved.Status == CatalogueReadStatus.Cancelled
                    || !contained && resolved.Status == CatalogueReadStatus.Refused) Stop(resolved.Status, resolved.Reason);
                return resolved;
            }

            private CatalogueFile File(string home, CatalogueInputRole role, string path, string admittedRoot, string version, long maximum)
            {
                if (!Check()) return null;
                string key = (admittedRoot == null ? "declared" : "source:" + admittedRoot) + "\0" + path;
                Captured observed;
                if (!this.captured.TryGetValue(key, out observed))
                {
                    if (this.entries >= this.request.MaximumFiles)
                    { Stop(CatalogueReadStatus.Refused, "the catalogue exceeds the file bound"); return null; }
                    this.entries++;
                    long remaining = this.request.MaximumBytes - this.bytes;
                    if (remaining < 1) { Stop(CatalogueReadStatus.Refused, "the catalogue exceeds the byte bound"); return null; }
                    CatalogueFile file = this.inputs.Read(path, admittedRoot, Math.Min(Math.Min(maximum, remaining), int.MaxValue),
                        this.request.Cut, this.cancellation);
                    this.bytes += file.Length;
                    if (file.Status == CatalogueReadStatus.Refused || file.Status == CatalogueReadStatus.Expired || file.Status == CatalogueReadStatus.Cancelled)
                    { Stop(file.Status, file.Reason); return null; }
                    observed = new Captured(file, this.time.GetUtcNow());
                    this.captured.Add(key, observed);
                }
                bool known = false;
                foreach (CatalogueInput input in this.provenance)
                    if (input.Home == home && input.Role == role && input.Path == path) known = true;
                if (!known) this.provenance.Add(new CatalogueInput(home, role, path, observed.File.Length,
                    observed.File.Sha256, version, observed.At, observed.File.Reason));
                return Check() ? observed.File : null;
            }

            private CatalogueDirectory Directory(string path)
            {
                if (!Check()) return null;
                int remaining = this.request.MaximumFiles - this.entries;
                if (remaining < 1) { Stop(CatalogueReadStatus.Refused, "the catalogue exceeds the entry bound"); return null; }
                CatalogueDirectory directory = this.inputs.Enumerate(path, remaining, this.request.Cut, this.cancellation);
                this.entries += directory.Visited;
                if (directory.Status == CatalogueReadStatus.Refused || directory.Status == CatalogueReadStatus.Expired || directory.Status == CatalogueReadStatus.Cancelled)
                { Stop(directory.Status, directory.Reason); return null; }
                return Check() ? directory : null;
            }

            private bool Check()
            {
                if (this.status != CatalogueReadStatus.Established) return false;
                CutEnd end = this.request.Cut.End(this.time.GetElapsedTime(this.request.Cut.EntryTimestamp), this.cancellation.IsCancellationRequested);
                if (end != CutEnd.None) Stop(end == CutEnd.Expired ? CatalogueReadStatus.Expired : CatalogueReadStatus.Cancelled,
                    "the catalogue read cut ended");
                return this.status == CatalogueReadStatus.Established;
            }
            private void Stop(CatalogueReadStatus status, string reason)
            { if (this.status == CatalogueReadStatus.Established) { this.status = status; this.reason = reason; } }
            private TestCatalogueAnswer Answer() { return new TestCatalogueAnswer(this.status, this.reason, null); }
            private void Finding(CatalogueFindingKind kind, string home, CatalogueIdentity test, string file, int line, string message)
            { this.findings.Add(new CatalogueFinding(kind, home, test, file, line, message)); }
            private static CatalogueText Unknown(CatalogueTextStanding standing, string file)
            { return new CatalogueText(null, CatalogueTextOrigin.None, standing, file, 0, 0); }
        }
    }
}
