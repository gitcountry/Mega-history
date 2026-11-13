//◆ Scope: Maps pinned public FitSharp calls onto the runner-scoped execution boundary.
using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Threading;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;


namespace Mega.Automation.RunnerIntegration
{
    //◇ CiteReliedOnFact:
    //◇   Source:     The pinned stock FitSharp fixture binding.
    //◇   Fact:       The assembly, namespace, class and member names are pinned. FitSharp displays a thrown
    //◇               ArgumentException on its row and supplies no cancellation token.
    //◆ Duty:
    //◆   Actor:      Fixture entry.
    //◆   Do:         Forward CancellationToken.None. Report member refusals with their visible cause. DoTable reports
    //◆               typed row results and throws a whole-table structural refusal before dispatch.
    public sealed partial class Mega : IDisposable
    {
        //◆ Scope:
        //◆   Covers:     The deployed host image as the subject of a startup refusal.
        //◆   Excludes:   An operator setting or environment override.
        internal const string DeployedHostImage = "the deployed Mega host image";
        //◆ Scope:
        //◆   Covers:     Finite runner transport budgets, including the row round trip.
        //◆   Excludes:   Operator overrides, authored operation or execution timing, and measured timing guarantees for
        //◆               a host.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Allow more channel time than the authored 90-second operation maximum.
        //◇   Because:    A round trip includes overhead as well as the operation. SetOperationTimeout,
        //◇               ResetOperationTimeout and BeginExecutionWithDuration still express authored timing.
        internal const int ProfileStartBudgetMs = 60000;
        internal const int ProfileActivateBudgetMs = 60000;
        internal const int ProfileReleaseBudgetMs = 60000;
        internal const int ProfileRowBudgetMs = 120000;
        internal const int ProfileRetireBudgetMs = 60000;
        private const string EndpointPrefix = "Mega.Fixture.";
        private const string UnsupportedFinalization = "FinalizationIdentity is not supported by this fixture; finalization runs separately from release.";
        private const string BeginName = "BeginExecution";
        private const string BeginWithDurationName = "BeginExecutionWithDuration";
        private const string EndName = "EndExecution";
        private const string TableRefused = "Mega table refused: ";
        private const string RetirementOwed = "Mega fixture retirement is owed: ";
        private const string NotReleased = "Mega end did not release: ";
        private const string AlreadyStarted = "Mega already started a runtime for this fixture; one start per fixture.";
        //◆ Invariant:    The first result cell carries the existing typed answer as the pinned FitNesse table-table
        //◆               code. Bare pass leaves that cell as authored. report and fail replace it with the message.
        private const string PassCode = "pass";
        private const string ReportCode = "report:";
        private const string FailCode = "fail:";
        private const string UnchangedCode = "";

        private readonly FixtureBudgets _budgets;
        private readonly IFixtureRandomness _randomness;
        private readonly IFixtureDeployment _deployment;
        private TimeSpan? _releaseTimeout;
        private bool _started;
        private bool _acknowledged;
        private string _executionId;

        //◆ Duty:
        //◆   Actor:      Shared fixture constructor.
        //◆   Do:         Create one execution for this fixture in the runner scope. Throw a cached
        //◆               HostConfigurationRefusal as ArgumentException with the refused deployed image as ParamName.
        private Mega(RootOrRefusal root)
        {
            if (root.Refusal != null) throw Refused(root.Refusal);
            _budgets = root.Budgets;
            _randomness = root.Composition.Randomness;
            _deployment = root.Deployment;
            Execution = RunnerComposition.CreateFixture(root.Composition);
        }

        public Mega() : this(Root.Value)
        {
        }

        internal IScriptExecution Execution { get; }
        private TimeSpan ReleaseBudget => _releaseTimeout ?? _budgets.Release;

        //◆ Invariant:    The first valid construction lazily acquires the root or a typed deployment refusal for the
        //◆               AppDomain's life.
        //◇ CiteReliedOnFact:
        //◇   Source:     Stock FitSharp runner.
        //◇   Fact:       Its fixtures share a process-wide AppDomain.
        private static readonly Lazy<RootOrRefusal> Root = new Lazy<RootOrRefusal>(Acquire);

        private static RootOrRefusal Acquire()
        {
            return Locate(TimeProvider.System, RunnerComposition.CreateDeployment());
        }

        //◆ Scope:
        //◆   Covers:     The deployment-derived image, the channel's published frame limit and the runner transport
        //◆               profile.
        //◆   Excludes:   Environment, file, registry, PATH, current directory, legacy override or process start during
        //◆               location.
        //◆ Duty:
        //◆   Actor:      Fixture entry.
        //◆   Do:         Refuse Missing when deployment returns no image and Malformed when the path fails absolute
        //◆               drive-path validation. Substitute no fallback location.
        private static RootOrRefusal Locate(TimeProvider clock, IFixtureDeployment deployment)
        {
            string image = deployment.HostImage();
            if (string.IsNullOrEmpty(image)) return Refuse(DeployedHostImage, HostConfigurationProblem.Missing, "this deployment reports no package location");
            if (!AbsoluteDrivePath(image)) return Refuse(DeployedHostImage, HostConfigurationProblem.Malformed, "not an absolute drive path");
            var options = new RunnerOptions(new OwnedProcessesOptions(clock, null),
                new FixtureOptions(image, ChannelFraming.MaximumFrameBytes, clock));
            return new RootOrRefusal(RunnerComposition.Compose(options),
                new FixtureBudgets(Milliseconds(ProfileStartBudgetMs), Milliseconds(ProfileActivateBudgetMs),
                    Milliseconds(ProfileReleaseBudgetMs), Milliseconds(ProfileRowBudgetMs),
                    Milliseconds(ProfileRetireBudgetMs)), deployment, null);
        }

        private static TimeSpan Milliseconds(int value)
        {
            return new TimeSpan(value * TimeSpan.TicksPerMillisecond);
        }

        //◆ Duty:
        //◆   When:       On the first Begin with admitted parameters.
        //◆   Actor:      Fixture entry.
        //◆   Do:         Draw the endpoint and credential, compute its digest and send one immutable LaunchBootstrap
        //◆               with StartRuntimeRequest. Keep bootstrap material out of script output and evidence. On
        //◆               Started, ask Activate.
        //◆ BoundInference:
        //◆   From:       A Begin answer.
        //◆   Warrants:   Activated returns this fixture. Other start or activation answers throw their primary reason
        //◆               after the fixture's startup-failure exit. An already-sent Start is never repeated. Local
        //◆               parameter refusal sends nothing and permits a corrected Begin.
        //◆ Scope:
        //◆   Covers:     The public Begin, End and Dispose mapping to StartOwnedRuntime, Activate, EndExecution and
        //◆               Retire.
        //◆   Excludes:   Relying on stock FitSharp to call Dispose. Pinned FitSharp 2022.11.13 never disposes the
        //◆               fixture. Dispose runs only when a script authors it, as an explicit retirement that still
        //◆               waits for host retirement.
        public Mega BeginExecution(string requestIdentity, string meaningFingerprint, string scriptInvocationIdentity, string runnerIdentity, string scriptIdentity, string requiredEvidenceSchema, string evidenceCapabilityFingerprint, string decisionProvenance)
        {
            return Begun(Began(Terms(requestIdentity, meaningFingerprint, scriptInvocationIdentity, runnerIdentity, scriptIdentity, requiredEvidenceSchema, evidenceCapabilityFingerprint, decisionProvenance), null));
        }

        //◆ Invariant:    executionDurationSeconds crosses unchanged in DurationOverride. The fixture execution parses
        //◆               it and the runtime judges its range.
        public Mega BeginExecutionWithDuration(string requestIdentity, string meaningFingerprint, string scriptInvocationIdentity, string runnerIdentity, string scriptIdentity, string requiredEvidenceSchema, string evidenceCapabilityFingerprint, string decisionProvenance, string executionDurationSeconds)
        {
            return Begun(Began(Terms(requestIdentity, meaningFingerprint, scriptInvocationIdentity, runnerIdentity, scriptIdentity, requiredEvidenceSchema, evidenceCapabilityFingerprint, decisionProvenance), executionDurationSeconds));
        }

        private Mega Begun(string refusal)
        {
            if (refusal != null) throw new ArgumentException(refusal);
            return this;
        }

        //◆ BoundInference:
        //◆   From:       Acknowledged true.
        //◆   Warrants:   This fixture observed an Activated answer.
        public bool Acknowledged { get { return _acknowledged; } }

        //◆ BoundInference:
        //◆   From:       ToString without an Activated answer.
        //◆   Warrants:   The diagnostic says the acknowledgement is absent.
        //◆   LeavesOpen: A verdict on whether activation happened.
        public override string ToString()
        {
            return _acknowledged ? "Mega " + _executionId : "Mega (no Activated answer)";
        }

        //◆ BoundInference:
        //◆   From:       ExecutionIdentity returning an identity.
        //◆   Warrants:   The identity came from the Activated answer. Before that answer the call throws.
        public string ExecutionIdentity()
        {
            if (!_acknowledged) throw new ArgumentException("Mega has no Activated answer on this fixture.");
            return _executionId;
        }

        //◆ Duty:
        //◆   Actor:      Fixture entry.
        //◆   Do:         Present a known success and unconfirmed release separately. Unknown outcomes and known
        //◆               non-successes on an unreleased answer still throw. The endpoint alone confirms release.
        public string EndExecution()
        {
            string text = Ended(out bool reportFailure, out _, showReleasedTimeout: false);
            if (reportFailure) throw new ArgumentException(NotReleased + text);
            return text;
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Build one display from the typed End answer for the method and table.
        //◇   Because:    Both expose the same observed end facts independently of an exception.
        private string Ended(out bool reportFailure, out bool released, bool showReleasedTimeout)
        {
            TimeSpan budget = ReleaseBudget;
            ScriptEndAnswer end = Execution.EndExecution(new ScriptEndRequest(budget), CancellationToken.None);
            released = end.Status == ScriptEndStatus.Released;
            bool reportsKnownSuccess = end.OutcomeKnown && end.Outcome == TerminalOutcome.Succeeded
                && (end.Status == ScriptEndStatus.Expired || end.Status == ScriptEndStatus.ReleaseOwed
                    || end.Status == ScriptEndStatus.RuntimeGone);
            reportFailure = !released && !reportsKnownSuccess;
            string outcome = end.OutcomeKnown ? end.Outcome.ToString() : "outcome unknown";
            string text = !released && end.OutcomeKnown
                ? outcome + "; release owed (" + end.Status + ")"
                : end.Status + ": " + outcome;
            if (!string.IsNullOrEmpty(end.Message)) text += ": " + end.Message;
            if (_acknowledged && (_releaseTimeout.HasValue || !released || showReleasedTimeout))
                text += "; release timeout " + Number((int)(budget.Ticks / TimeSpan.TicksPerMillisecond))
                    + " ms (" + (_releaseTimeout.HasValue ? "settings" : "default") + ")";
            return text;
        }

        //◆ Scope:
        //◆   Covers:     Refusing the legacy FinalizationIdentity member with UnsupportedFinalization.
        //◆   Excludes:   Observing or claiming a finalization or substituting another identity. Finalization stays off
        //◆               the release path (REQ-017). Calls to this member remain an uncommissioned compatibility gap.
        public string FinalizationIdentity()
        {
            throw new ArgumentException(UnsupportedFinalization);
        }

        //◆ BoundInference:
        //◆   From:       The typed packed-row answer.
        //◆   Warrants:   Passed and Neutral return its message. Other answers throw its message. The execution owns the
        //◆               continuation latch.
        //◆ Duty:
        //◆   When:       Entry rejects packed-row parameters.
        //◆   Actor:      Fixture entry.
        //◆   Do:         Hand the refusal to the endpoint's row latch, then throw without dispatch.
        public string ExecuteAuthoredRow(string sourcePage, string sourceRow, string sourceGroup, string originalCommand, string originalFields)
        {
            ThrowIfEntryStopped(sourceRow);
            int? row;
            ImmutableArray<string> cells;
            string refusal = Row(sourceRow, originalCommand, originalFields, out row, out cells);
            if (refusal != null)
                throw new ArgumentException(Execution.RejectEntryRow("Mega row refused: " + refusal, row));
            ScriptRowAnswer answer = Execution.Execute(new ScriptRowRequest(row.Value, cells, sourceGroup, sourcePage, _budgets.Row), CancellationToken.None);
            if (answer.Status != ScriptRowStatus.Passed && answer.Status != ScriptRowStatus.Neutral) throw new ArgumentException(answer.Message);
            return answer.Message;
        }

        private void ThrowIfEntryStopped(string sourceRow = null)
        {
            string stopped = Execution.EntryRowStopMessage;
            if (stopped != null)
                throw new ArgumentException(Execution.RejectEntryRow(stopped, SourceRowNumber(sourceRow, optional: true)));
        }

        //◇ CiteReliedOnFact:
        //◇   Source:     The pinned FitNesse table-table binder.
        //◇   Fact:       The fixture-name row is excluded from the supplied rows. Jagged arrays are supported, and
        //◇               Entry cannot use framework mutable collections (MEGA012).
        //◆ Duty:
        //◆   Actor:      Table adapter.
        //◆   Do:         Validate the entire table structure before starting the runtime. Run Begin, the existing row
        //◆               port in author order and End. Forward raw data cells with their received indices and absent
        //◆               page and group. Build each result row to the incoming width with the typed code in the first
        //◆               cell.
        //◆ Duty:
        //◆   When:       The table course reaches End.
        //◆   Actor:      Table adapter.
        //◆   Do:         Use typed continuation to report failed count, undispatched count and first stop in the End
        //◆               row.
        //◆ Duty:
        //◆   When:       Begin was attempted and End did not confirm Released.
        //◆   Actor:      Table adapter.
        //◆   Do:         Retire once and append any Owed as an extra failing row. Leave a released gate unchanged.
        //◆ Scope:
        //◆   Covers:     One development table authoring route through the existing fixture lifecycle.
        //◆   Excludes:   A commissioned company PFBN table syntax. Keep the packed row route until real script
        //◆               inventory establishes compatibility.
        public string[][] DoTable(string[][] rows)
        {
            string stopped = Execution.EntryRowStopMessage;
            if (stopped != null) throw new ArgumentException(stopped);
            int last = Lifecycle(rows);
            string[][] results = new string[rows.Length][];
            bool attempted = false;
            bool released = false;
            string owed = null;
            try
            {
                attempted = true;
                results[0] = Coloured(rows[0].Length, BeginCode(rows[0]));
                int failed = 0, notSent = 0, firstStop = -1;
                for (int at = 1; at < last; at++)
                {
                    ScriptRowAnswer answer = Execution.Execute(new ScriptRowRequest(at, ImmutableArray.Create(rows[at]), null, null, _budgets.Row), CancellationToken.None);
                    if (firstStop >= 0) notSent++;
                    else if (answer.Status != ScriptRowStatus.Passed && answer.Status != ScriptRowStatus.Neutral) failed++;
                    if (firstStop < 0 && !answer.ContinueScript) firstStop = at;
                    results[at] = Coloured(rows[at].Length, answer.Status == ScriptRowStatus.Passed ? PassCode
                        : (answer.Status == ScriptRowStatus.Neutral ? ReportCode : FailCode) + answer.Message);
                }
                results[last] = Coloured(rows[last].Length, EndCode(failed, notSent, firstStop, out released));
            }
            finally
            {
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Skip automatic retirement when End confirmed Released.
                //◇   Because:    The host's exit cannot change that answer or the opened gate, and the launch keeps
                //◇               passive exact-pin release. Joining it here would turn a late exit into a failing row.
                if (attempted && !released)
                {
                    ScriptRetireAnswer retired = Execution.Retire(new ScriptRetireRequest(_budgets.Retire), CancellationToken.None);
                    if (retired != ScriptRetireAnswer.Retired) owed = FailCode + RetirementOwed + retired;
                }
            }
            return owed == null ? results : WithOwedRetirement(results, owed);
        }

        private string EndCode(int failed, int notSent, int firstStop, out bool released)
        {
            string text = Ended(out bool reportFailure, out released, showReleasedTimeout: true);
            string summary = "; failed " + Number(failed) + ", not sent " + Number(notSent)
                + ", first stop " + (firstStop < 0 ? "none" : "row " + Number(firstStop));
            return (reportFailure ? FailCode + NotReleased : ReportCode) + text + summary;
        }

        //◆ Duty:
        //◆   Actor:      Table adapter.
        //◆   Do:         Read Begin cells in the pinned parameter order. Use the tenth cell as duration only for
        //◆               BeginExecutionWithDuration. Report refusal or failure on the Begin row so later rows get their
        //◆               own port answers.
        private string BeginCode(string[] cells)
        {
            string refusal = Began(Terms(cells[1], cells[2], cells[3], cells[4], cells[5], cells[6], cells[7], cells[8]),
                cells.Length == 10 ? cells[9] : null);
            return refusal == null ? PassCode : FailCode + refusal;
        }

        //◆ Precondition:
        //◆   Requires:   A nonempty table with present rows and cells, one Begin first, one End last and the exact
        //◆               lifecycle arities.
        //◆   By:         Lifecycle before runtime start. Vocabulary owns command names and arity for data rows.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Refuse a null cell by position.
        //◇   Because:    A binder-carriage failure cannot stand in for empty authored text.
        private static int Lifecycle(string[][] rows)
        {
            if (rows == null || rows.Length == 0) throw TableRefusal("the table has no rows");
            for (int at = 0; at < rows.Length; at++)
            {
                string[] row = rows[at];
                if (row == null || row.Length == 0) throw TableRefusal("row " + Number(at) + " has no cells");
                for (int cell = 0; cell < row.Length; cell++)
                    if (row[cell] == null) throw TableRefusal("row " + Number(at) + " cell " + Number(cell) + " is absent");
            }
            string first = rows[0][0];
            bool duration = first == BeginWithDurationName;
            if (!duration && first != BeginName) throw TableRefusal("row 0 is neither " + BeginName + " nor " + BeginWithDurationName);
            int cells = duration ? 10 : 9;
            if (rows[0].Length != cells) throw TableRefusal("row 0 " + first + " needs exactly " + Number(cells) + " cells, not " + Number(rows[0].Length));
            int last = rows.Length - 1;
            for (int at = 1; at < rows.Length; at++)
            {
                string command = rows[at][0];
                if (command == BeginName || command == BeginWithDurationName) throw TableRefusal("row " + Number(at) + " is a second " + command);
                if (command == EndName && at != last) throw TableRefusal("row " + Number(at) + " is " + EndName + " but is not the last row");
            }
            if (rows[last][0] != EndName) throw TableRefusal("row " + Number(last) + " is not " + EndName);
            if (rows[last].Length != 1) throw TableRefusal("row " + Number(last) + " " + EndName + " needs exactly 1 cell, not " + Number(rows[last].Length));
            return last;
        }

        private static string[] Coloured(int cells, string code)
        {
            var row = new string[cells];
            row[0] = code;
            for (int at = 1; at < cells; at++) row[at] = UnchangedCode;
            return row;
        }

        private static string[][] WithOwedRetirement(string[][] results, string owed)
        {
            string[][] appended = new string[results.Length + 1][];
            for (int at = 0; at < results.Length; at++) appended[at] = results[at];
            appended[results.Length] = new[] { owed };
            return appended;
        }

        private static ArgumentException TableRefusal(string cause)
        {
            return new ArgumentException(TableRefused + cause);
        }

        private static string Number(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        //◆ BoundInference:
        //◆   From:       The typed Retire answer observed by Dispose.
        //◆   Warrants:   Retired returns. Owed throws. A later Dispose observes retirement under a new budget.
        public void Dispose()
        {
            ScriptRetireAnswer retired = Execution.Retire(new ScriptRetireRequest(_budgets.Retire), CancellationToken.None);
            if (retired != ScriptRetireAnswer.Retired) throw new ArgumentException(RetirementOwed + retired);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Compose Begin refusal from the typed start and activation answers here.
        //◇   Because:    The public Begin and its table row display the same reason. Null means both start and
        //◇               activation succeeded.
        private string Began(BeginTerms terms, string durationOverride)
        {
            if (_started) return AlreadyStarted;
            if (terms.Refusal != null) return "Mega begin refused: " + terms.Refusal;
            if (!_deployment.TryReadTiming(out TimeSpan? loginStepTimeout, out TimeSpan? releaseTimeout))
                return "Mega begin refused: the deployed .fixture.settings is unreadable or malformed.";
            _releaseTimeout = releaseTimeout;
            string credential = _randomness.DrawLaunchSecret();
            var bootstrap = new LaunchBootstrap(EndpointPrefix + _randomness.DrawLaunchSecret(), credential, ValueDigest.Of(ImmutableArray.Create(credential)));
            _started = true;
            StartRuntimeAnswer start = Execution.StartOwnedRuntime(new StartRuntimeRequest(terms.ScriptIdentity, _budgets.Start, bootstrap), CancellationToken.None);
            if (start.Status != StartRuntimeStatus.Started) return "Mega runtime did not start: " + start.Status;
            ScriptActivateAnswer activation = Execution.Activate(new ScriptActivateRequest(terms.InvocationId,
                terms.References, durationOverride, null, _budgets.Activate, ReleaseBudget, loginStepTimeout),
                CancellationToken.None);
            if (activation.Status != ScriptActivateStatus.Activated) return "Mega activation " + activation.Status + (string.IsNullOrEmpty(activation.Message) ? "" : ": " + activation.Message);
            _executionId = activation.ExecutionId;
            _acknowledged = true;
            return null;
        }

        //◆ Precondition:
        //◆   Requires:   A nonempty scriptInvocationIdentity and absent meaningFingerprint, requiredEvidenceSchema,
        //◆               evidenceCapabilityFingerprint and decisionProvenance.
        //◆   By:         Terms before launch. Refusals name the parameter and omit its value.
        //◆ Invariant:    Use scriptInvocationIdentity as InvocationId and preserve scriptIdentity for start. Run, Test
        //◆               and Attempt come from runnerIdentity, scriptIdentity and requestIdentity, with empty values
        //◆               absent and other text unchanged. SoftMaximumOverride stays absent.
        //◆ BoundInference:
        //◆   From:       The three caller labels (REQ-001).
        //◆   Warrants:   External lookup references only. They grant no writer authority and establish no process
        //◆               identity, request idempotency or aggregated execution.
        //◆ Scope:
        //◆   Covers:     The current development argument mapping.
        //◆   Excludes:   Commissioned compatibility for callers that supply the four refused fields.
        private static BeginTerms Terms(string requestIdentity, string meaningFingerprint, string scriptInvocationIdentity, string runnerIdentity, string scriptIdentity, string requiredEvidenceSchema, string evidenceCapabilityFingerprint, string decisionProvenance)
        {
            if (!string.IsNullOrEmpty(meaningFingerprint)) return BeginTerms.Refused("no contract carries meaningFingerprint");
            if (!string.IsNullOrEmpty(requiredEvidenceSchema)) return BeginTerms.Refused("no contract carries requiredEvidenceSchema");
            if (!string.IsNullOrEmpty(evidenceCapabilityFingerprint)) return BeginTerms.Refused("no contract carries evidenceCapabilityFingerprint");
            if (!string.IsNullOrEmpty(decisionProvenance)) return BeginTerms.Refused("no contract carries decisionProvenance");
            if (string.IsNullOrEmpty(scriptInvocationIdentity)) return BeginTerms.Refused("scriptInvocationIdentity is empty");
            var references = new ExternalReferences(Absent(runnerIdentity), Absent(scriptIdentity), Absent(requestIdentity));
            return new BeginTerms(null, scriptInvocationIdentity, references, scriptIdentity);
        }

        //◆ Precondition:
        //◆   Requires:   A nonempty originalCommand and a sourceRow of nonnegative ASCII decimal digits within Int32.
        //◆   By:         Row before any send.
        //◆ Invariant:    Preserve page and group. Put originalCommand first, then every field separated by U+0009 TAB
        //◆               without trimming, escapes or dropping empty fields. Null or empty originalFields supplies one
        //◆               empty Target.
        //◆ Scope:
        //◆   Covers:     This development serialization.
        //◆   Excludes:   Literal TAB within a field or a guessed escape format. A commissioned serialization needs
        //◆               review.
        private static string Row(string sourceRow, string originalCommand, string originalFields, out int? row, out ImmutableArray<string> cells)
        {
            bool missingCommand = string.IsNullOrEmpty(originalCommand);
            row = SourceRowNumber(sourceRow, optional: missingCommand);
            cells = default(ImmutableArray<string>);
            if (missingCommand) return "originalCommand is empty";
            if (!row.HasValue) return "sourceRow is not a decimal row number";
            string[] fields = (originalFields ?? "").Split('\t');
            var all = new string[fields.Length + 1];
            all[0] = originalCommand;
            for (int i = 0; i < fields.Length; i++) all[i + 1] = fields[i];
            cells = ImmutableArray.Create(all);
            return null;
        }

        private static int? SourceRowNumber(string text, bool optional)
        {
            if (optional && text != null && text.Length > 10) return null;
            long number = Digits(text, int.MaxValue);
            return number < 0 ? (int?)null : (int)number;
        }

        private static ArgumentException Refused(HostConfigurationRefusal refusal)
        {
            return new ArgumentException("Mega host configuration refused: " + refusal.Setting + " is " + refusal.Problem + " (" + refusal.Detail + ").", refusal.Setting);
        }

        private static RootOrRefusal Refuse(string setting, HostConfigurationProblem problem, string detail)
        {
            return new RootOrRefusal(null, null, null, new HostConfigurationRefusal(setting, problem, detail));
        }

        private static long Digits(string text, long bound)
        {
            if (string.IsNullOrEmpty(text)) return -1;
            long value = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c < '0' || c > '9') return -1;
                int digit = c - '0';
                if (value > (bound - digit) / 10) return -1;
                value = value * 10 + digit;
            }
            return value;
        }

        private static bool AbsoluteDrivePath(string path)
        {
            if (path.Length < 4 || path[1] != ':' || path[2] != '\\') return false;
            char drive = path[0];
            if (!(drive >= 'A' && drive <= 'Z' || drive >= 'a' && drive <= 'z')) return false;
            for (int i = 0; i < path.Length; i++) if (path[i] == '\0' || path[i] == '"') return false;
            return true;
        }

        private static string Absent(string value)
        {
            return string.IsNullOrEmpty(value) ? null : value;
        }

        private sealed class RootOrRefusal
        {
            internal RootOrRefusal(RunnerComposition root, FixtureBudgets budgets, IFixtureDeployment deployment,
                HostConfigurationRefusal refusal)
            { Composition = root; Budgets = budgets; Deployment = deployment; Refusal = refusal; }
            internal RunnerComposition Composition { get; }
            internal FixtureBudgets Budgets { get; }
            internal IFixtureDeployment Deployment { get; }
            internal HostConfigurationRefusal Refusal { get; }
        }

        private sealed class FixtureBudgets
        {
            internal FixtureBudgets(TimeSpan start, TimeSpan activate, TimeSpan release, TimeSpan row, TimeSpan retire) { Start = start; Activate = activate; Release = release; Row = row; Retire = retire; }
            internal TimeSpan Start { get; }
            internal TimeSpan Activate { get; }
            internal TimeSpan Release { get; }
            internal TimeSpan Row { get; }
            internal TimeSpan Retire { get; }
        }

        private sealed class BeginTerms
        {
            internal BeginTerms(string refusal, string invocationId, ExternalReferences references, string scriptIdentity) { Refusal = refusal; InvocationId = invocationId; References = references; ScriptIdentity = scriptIdentity; }
            internal static BeginTerms Refused(string refusal) { return new BeginTerms(refusal, null, null, null); }
            internal string Refusal { get; }
            internal string InvocationId { get; }
            internal ExternalReferences References { get; }
            internal string ScriptIdentity { get; }
        }
    }
}
