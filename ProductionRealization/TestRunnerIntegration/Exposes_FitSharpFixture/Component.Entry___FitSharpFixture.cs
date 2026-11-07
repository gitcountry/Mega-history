//◆ Maps pinned public FitSharp calls onto the runner-scoped execution boundary.
//◆ Best-known arts: boundary adapter; explicit startup configuration.
//◇ Minimal sufficiency: one fixture facade; unsupported calls fail visibly.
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
    //◆ FitNesse pins namespace, class, assembly and member names: Mega.Automation.RunnerIntegration.Mega.
    //◆ Visible refusals/failures throw ArgumentException naming the cause; FitSharp shows it on the row.
    //◆  DoTable is the one exception: it answers a typed code per row and throws only when the whole table is
    //◆  refused before anything is sent. Every other public member, including the packed row member kept until
    //◆  its callers migrate, throws as above.
    //◇ FitSharp offers no cancellation, so calls forward CancellationToken.None.
    public sealed partial class Mega : IDisposable
    {
        //◆ Not a setting: the host image comes from this deployment, so a refusal about it names the deployed
        //◆  image rather than a value an operator could set, and no environment name can replace it.
        internal const string DeployedHostImage = "the deployed Mega host image";
        //◆ This fixture's own selected profile: the finite transport budgets the runner side runs with, no
        //◆ longer read from the runner process environment. Each is the value the current supported setup
        //◆ already ran with; they are current source-derived finite values, NOT measured guarantees about any
        //◆ particular host. The row budget guards the channel round trip only, and stays wide enough for the
        //◆ legal 90-second authored operation maximum plus observed overhead; authored
        //◆ SetOperationTimeout/ResetOperationTimeout and BeginExecutionWithDuration remain the places that
        //◆ express test timing, so none of these is a duplicate knob for it.
        internal const int ProfileStartBudgetMs = 60000;
        internal const int ProfileActivateBudgetMs = 60000;
        internal const int ProfileReleaseBudgetMs = 60000;
        internal const int ProfileRowBudgetMs = 120000;
        internal const int ProfileRetireBudgetMs = 60000;
        private const string EndpointPrefix = "Mega.Fixture.";
        private const string RowsStopped = "Mega row refused: an earlier row was refused, so the script stopped; nothing was sent.";
        private const string UnsupportedFinalization = "FinalizationIdentity is not supported by this fixture; finalization runs separately from release.";
        //◆ The two lifecycle spellings a table authors and the one it ends with, as this entry's own public
        //◆  member names: a table row names the member it runs, so there is no second vocabulary here.
        private const string BeginName = "BeginExecution";
        private const string BeginWithDurationName = "BeginExecutionWithDuration";
        private const string EndName = "EndExecution";
        private const string TableRefused = "Mega table refused: ";
        private const string RetirementOwed = "Mega fixture retirement is owed: ";
        private const string NotReleased = "Mega end did not release: ";
        private const string AlreadyStarted = "Mega already started a runtime for this fixture; one start per fixture.";
        //◆ The pinned FitNesse table-table codes this adapter writes, on the first cell of a row only: bare
        //◆  pass leaves a green row reading as the author wrote it, report and fail replace that one cell with
        //◆  the message. Not a classification of its own: each comes from one existing typed answer.
        private const string PassCode = "pass";
        private const string ReportCode = "report:";
        private const string FailCode = "fail:";
        private const string UnchangedCode = "";

        private readonly FixtureBudgets _budgets;
        private readonly IFixtureRandomness _randomness;
        private bool _started;
        private bool _acknowledged;
        private bool _rowsRefused;
        private string _executionId;

        //◆ The one bootstrap every public constructor shares: binds this fixture object to
        //◆  RunnerComposition.CreateFixture(Root), the runner scope's one fixture execution, or throws the
        //◆  cached HostConfigurationRefusal (ArgumentException, ParamName = the refused subject, which is now
        //◆  only ever the deployed host image). Private so every caller reaches it through a public constructor's
        //◆  own chain, never a second acquisition path.
        private Mega(RootOrRefusal root)
        {
            if (root.Refusal != null) throw Refused(root.Refusal);
            _budgets = root.Budgets;
            _randomness = root.Composition.Randomness;
            Execution = RunnerComposition.CreateFixture(root.Composition);
        }

        public Mega() : this(Root.Value)
        {
        }

        internal IScriptExecution Execution { get; }

        //◆ the runner process's one root, created lazily on the first fixture construction from the startup
        //◆  input this entry locates (Locate), and kept for the AppDomain's life. An unusable deployment is
        //◆  cached as its specific HostConfigurationRefusal and every fixture constructor throws it visibly; never a
        //◆  type-initialization failure.
        //◆ Relies on the stock runner's AppDomain being process-wide, so this one root is shared by every
        //◆  fixture of that runner process. Externally observable as one frozen deployment for the runner's
        //◆  whole life: a discriminating case running two executions in one stock runner process observes both
        //◆  deriving the same host image. It does not observe Acquire itself, which is private and leaves no
        //◆  external trace but that answer.
        private static readonly Lazy<RootOrRefusal> Root = new Lazy<RootOrRefusal>(Acquire);

        //◆ selects the runner process's one clock, TimeProvider.System, for every participant, and the one
        //◆  deployment adapter that answers where this fixture package is.
        private static RootOrRefusal Acquire()
        {
            return Locate(TimeProvider.System, RunnerComposition.CreateDeployment());
        }

        //◆ Entry startup input: this fixture reads NO setting from the process environment, and nothing else
        //◆  either (no file, registry, PATH or current directory), and starts nothing. The private host image is
        //◆  this deployment's own (IFixtureDeployment), the channel frame bound is the channel box's own
        //◆  published value, which the host uses as the same number, and the five transport budgets are this
        //◆  entry's own profile above. No environment name, alias or legacy override reaches any of them.
        //◆ A deployment that reports no image refuses here exactly as a missing setting did, and one whose
        //◆  image is not an absolute drive path the host can be started from refuses as Malformed; neither is
        //◆  replaced by a default, a last-good value or any other location. That deployed-image refusal is now
        //◆  the only startup refusal this entry can raise, so no runner-side configuration can be wrong.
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
                    Milliseconds(ProfileRetireBudgetMs)), null);
        }

        private static TimeSpan Milliseconds(int value)
        {
            return new TimeSpan(value * TimeSpan.TicksPerMillisecond);
        }

        //◆ at its first Begin, acquire one fresh immutable per-fixture LaunchBootstrap (endpoint,
        //◆  credential and matching authentication digest) here. Retain it for this fixture's single
        //◆  StartRuntimeRequest; never expose it as script output/evidence. No native input acquisition occurs in a
        //◆  composition or product Protocol.
        //◆ Protocol: BeginExecution and BeginExecutionWithDuration map to
        //◆  IScriptExecution.StartOwnedRuntime then Activate; a startup failure throws its primary failure after the
        //◆  fixture's startup-failure delivery and connection close. EndExecution maps to
        //◆  IScriptExecution.EndExecution, which closes the connection after its delivery course. Dispose maps to
        //◆  IScriptExecution.Retire, the idempotent abandonment exit; whether the stock runner calls Dispose is an owed
        //◆  provider observation, and the completed end paths do not depend on it. A cleanup that is owed or fails
        //◆  never replaces the primary failure a member throws. DoTable runs those same members, and the same
        //◆  row port, for one authored table and retires at its own end, so a table does not rely on Dispose
        //◆  either; it adds no lifecycle of its own.
        //◆ Begin returns this fixture only on ScriptActivateStatus.Activated. A start other than Started,
        //◆  or any other activation status, throws naming it. One StartRuntimeRequest per fixture: a Begin after one
        //◆  was sent throws with nothing sent. A Begin refused by its parameters sends nothing and may be repeated.
        public Mega BeginExecution(string requestIdentity, string meaningFingerprint, string scriptInvocationIdentity, string runnerIdentity, string scriptIdentity, string requiredEvidenceSchema, string evidenceCapabilityFingerprint, string decisionProvenance)
        {
            return Begun(Began(Terms(requestIdentity, meaningFingerprint, scriptInvocationIdentity, runnerIdentity, scriptIdentity, requiredEvidenceSchema, evidenceCapabilityFingerprint, decisionProvenance), null));
        }

        //◆ executionDurationSeconds crosses unchanged as ScriptActivateRequest.DurationOverride; the
        //◆  fixture execution parses it and the runtime judges its range.
        public Mega BeginExecutionWithDuration(string requestIdentity, string meaningFingerprint, string scriptInvocationIdentity, string runnerIdentity, string scriptIdentity, string requiredEvidenceSchema, string evidenceCapabilityFingerprint, string decisionProvenance, string executionDurationSeconds)
        {
            return Begun(Began(Terms(requestIdentity, meaningFingerprint, scriptInvocationIdentity, runnerIdentity, scriptIdentity, requiredEvidenceSchema, evidenceCapabilityFingerprint, decisionProvenance), executionDurationSeconds));
        }

        //◆ This fixture on a begin that reached Activated; otherwise the visible refusal or failure, thrown
        //◆  with exactly the reason Began composed.
        private Mega Begun(string refusal)
        {
            if (refusal != null) throw new ArgumentException(refusal);
            return this;
        }

        //◆ true only after this fixture's Begin answered Activated.
        public bool Acknowledged { get { return _acknowledged; } }

        //◆ never throws: "Mega <execution id>" after an Activated answer, otherwise "Mega (no Activated
        //◆  answer)", which says nothing about an activation whose outcome stayed unknown.
        public override string ToString()
        {
            return _acknowledged ? "Mega " + _executionId : "Mega (no Activated answer)";
        }

        //◆ the Activated answer's execution identity; without an Activated answer it throws, claiming no
        //◆  activation outcome.
        public string ExecutionIdentity()
        {
            if (!_acknowledged) throw new ArgumentException("Mega has no Activated answer on this fixture.");
            return _executionId;
        }

        //◆ Returns only on Released; every other end throws visibly and leaves the runner gate closed.
        //◆  Both carry the status, the outcome when known, and the fixture execution's message.
        public string EndExecution()
        {
            bool released;
            string text = Ended(out released);
            if (!released) throw new ArgumentException(NotReleased + text);
            return text;
        }

        //◆ One End of this fixture's execution, its observed text, and whether it released: the one place that
        //◆  text is composed, so the thrown member and a table's End row report the same end from the same
        //◆  typed answer rather than one reading the other's exception.
        //◆ A local entry refusal never entered the execution, so its disclosure is added here.
        private string Ended(out bool released)
        {
            ScriptEndAnswer end = Execution.EndExecution(new ScriptEndRequest(_budgets.Release), CancellationToken.None);
            released = end.Status == ScriptEndStatus.Released;
            string message = end.Message;
            if (_rowsRefused && released && end.OutcomeKnown && end.Outcome == TerminalOutcome.Succeeded)
            {
                const string refusal = "entry refused an authored row before dispatch";
                message = string.IsNullOrEmpty(message) ? refusal : message + ". " + refusal;
            }
            return end.Status + ": " + (end.OutcomeKnown ? end.Outcome.ToString() : "outcome unknown")
                + (string.IsNullOrEmpty(message) ? "" : ": " + message);
        }

        //◆ Unsupported: this fixture does not offer the legacy finalization lookup and always throws
        //◆  exactly UnsupportedFinalization. Finalization runs off the release path (REQ-017) and this fixture observes
        //◆  none of it, so the refusal claims neither that a finalization exists nor that it does not. It never answers
        //◆  the execution identity or any other identity in its place, and End never waits for sealing. A company
        //◆  script that calls this member is an uncommissioned compatibility gap.
        public string FinalizationIdentity()
        {
            throw new ArgumentException(UnsupportedFinalization);
        }

        //◆ Returns the row answer's Message normally for typed Passed or Neutral; every other status
        //◆  throws with that Message, preserving visible failure/refusal/unknown. ScriptRowAnswer.ContinueScript is
        //◆  not surfaced: continuation is the fixture execution's own latch, which refuses every row after a stop.
        //◆ A row this entry refuses by its parameters (Row) throws with nothing sent and stops the script
        //◆  the same way: every later row of this fixture throws RowsStopped with nothing sent, so one authoring
        //◆  mistake halts the script whether this entry or the fixture execution detects it.
        public string ExecuteAuthoredRow(string sourcePage, string sourceRow, string sourceGroup, string originalCommand, string originalFields)
        {
            if (_rowsRefused) throw new ArgumentException(RowsStopped);
            int row;
            ImmutableArray<string> cells;
            string refusal = Row(sourceRow, originalCommand, originalFields, out row, out cells);
            if (refusal != null)
            {
                _rowsRefused = true;
                throw new ArgumentException("Mega row refused: " + refusal);
            }
            ScriptRowAnswer answer = Execution.Execute(new ScriptRowRequest(row, cells, sourceGroup, sourcePage, _budgets.Row), CancellationToken.None);
            if (answer.Status != ScriptRowStatus.Passed && answer.Status != ScriptRowStatus.Neutral) throw new ArgumentException(answer.Message);
            return answer.Message;
        }

        //◆ The one native table surface a FitNesse table table calls: the authored rows only, so the wiki's
        //◆  own fixture-name row is not row 0 here; Begin first and End last; and one answer row per received
        //◆  row with one cell per received cell, this row's code on its first cell.
        //◇ Jagged arrays, not List<List<string>>: the pinned binder fills either, and an Entry may not use a
        //◇  framework mutable collection (MEGA012).
        //◆ Adapter only: it runs this entry's own existing Begin, row port and End in authored order and
        //◆  writes one code per row from the answer each already returns. Structure and lifecycle cell counts
        //◆  are read BEFORE any runtime is started, so a wrong table costs no host process and sends nothing.
        //◆  Data cells cross verbatim to the existing ScriptRowRequest, whose vocabulary alone owns command
        //◆  spelling, field arity and meaning; a row's identity is its index in the received table, and a
        //◆  table carries no page or group, so both cross as absent rather than as an invented name.
        //◆ Stopping stays the fixture execution's own latch; this call only observes a row answering
        //◆  ContinueScript false and reports on the End row how many rows failed, how many the port then
        //◆  refused with nothing sent and which row stopped first, reading no message text to obtain them.
        //◆ Finally the existing typed Retire runs once when a Begin was attempted: a retirement left Owed
        //◆  becomes one additional failing row, never one in place of a result, and a confirmed Released gate
        //◆  is not closed again.
        //◆ One development authoring route, not a compatibility claim: the actual company PFBN front-end
        //◆  syntax is not established here, so no company script is assumed to take this shape and the packed
        //◆  row member above stays until a real inventory settles what those scripts need.
        public string[][] DoTable(string[][] rows)
        {
            if (_rowsRefused) throw new ArgumentException(RowsStopped);
            int last = Lifecycle(rows);
            string[][] results = new string[rows.Length][];
            bool attempted = false;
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
                results[last] = Coloured(rows[last].Length, EndCode(failed, notSent, firstStop));
            }
            finally
            {
                if (attempted)
                {
                    ScriptRetireAnswer retired = Execution.Retire(new ScriptRetireRequest(_budgets.Retire), CancellationToken.None);
                    if (retired != ScriptRetireAnswer.Retired) owed = FailCode + RetirementOwed + retired;
                }
            }
            return owed == null ? results : WithOwedRetirement(results, owed);
        }

        //◆ The End row's own cell: the same End this entry's EndExecution reports, then this one call's
        //◆  summary. The summary is appended to the released text and to the not-released reason alike, so
        //◆  neither the release fact nor the summary can replace the other.
        private string EndCode(int failed, int notSent, int firstStop)
        {
            bool released;
            string text = Ended(out released);
            string summary = "; failed " + Number(failed) + ", not sent " + Number(notSent)
                + ", first stop " + (firstStop < 0 ? "none" : "row " + Number(firstStop));
            return released ? ReportCode + text + summary : FailCode + NotReleased + text + summary;
        }

        //◆ The Begin row's own cell: this entry's existing Begin, with the row's cells as the pinned public
        //◆  parameters in their pinned order and the tenth cell as the duration only for the longer spelling.
        //◆  Its visible refusal or failure becomes this row's message rather than being thrown, so the rows
        //◆  after it still receive the port's own answers.
        private string BeginCode(string[] cells)
        {
            string refusal = Began(Terms(cells[1], cells[2], cells[3], cells[4], cells[5], cells[6], cells[7], cells[8]),
                cells.Length == 10 ? cells[9] : null);
            return refusal == null ? PassCode : FailCode + refusal;
        }

        //◆ The index of the End row once the table's structure is admitted, or the visible refusal naming the
        //◆  exact row that is wrong. Exactly one Begin row first and one End row last; each lifecycle row has
        //◆  exactly the cell count of the member it names, so the two Begin spellings are not interchangeable.
        //◆ Data rows are not inspected at all beyond being present: their command spelling and field arity
        //◆  belong to the existing vocabulary, which refuses them per row with nothing sent.
        //◇ A cell the binder could not carry is refused here by name rather than read as empty text, so a
        //◇  carriage limit can never silently become changed authored data.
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

        //◆ One result row as wide as the row that arrived: this row's code on its first cell and the no-change
        //◆  code on every other, so the author's own cells are never rewritten.
        private static string[] Coloured(int cells, string code)
        {
            var row = new string[cells];
            row[0] = code;
            for (int at = 1; at < cells; at++) row[at] = UnchangedCode;
            return row;
        }

        //◆ The same result rows with one more row carrying the owed-cleanup code: the supported geometry
        //◆  permits an extra row, so that fact is visible beside the row results instead of replacing one.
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

        //◆ Retired returns; Owed throws, and a later Dispose is a new Retire with its own budget.
        public void Dispose()
        {
            ScriptRetireAnswer retired = Execution.Retire(new ScriptRetireRequest(_budgets.Retire), CancellationToken.None);
            if (retired != ScriptRetireAnswer.Retired) throw new ArgumentException(RetirementOwed + retired);
        }

        //◆ null when this fixture's one start and its activation both succeeded; otherwise the visible reason,
        //◆  composed here alone from the typed answers so the thrown member and a table's Begin row show the
        //◆  same text without either reading the other's exception.
        private string Began(BeginTerms terms, string durationOverride)
        {
            if (_started) return AlreadyStarted;
            if (terms.Refusal != null) return "Mega begin refused: " + terms.Refusal;
            string credential = _randomness.DrawLaunchSecret();
            var bootstrap = new LaunchBootstrap(EndpointPrefix + _randomness.DrawLaunchSecret(), credential, ValueDigest.Of(ImmutableArray.Create(credential)));
            _started = true;
            StartRuntimeAnswer start = Execution.StartOwnedRuntime(new StartRuntimeRequest(terms.ScriptIdentity, _budgets.Start, bootstrap), CancellationToken.None);
            if (start.Status != StartRuntimeStatus.Started) return "Mega runtime did not start: " + start.Status;
            ScriptActivateAnswer activation = Execution.Activate(new ScriptActivateRequest(terms.InvocationId, terms.References, durationOverride, null, _budgets.Activate, _budgets.Release), CancellationToken.None);
            if (activation.Status != ScriptActivateStatus.Activated) return "Mega activation " + activation.Status + (string.IsNullOrEmpty(activation.Message) ? "" : ": " + activation.Message);
            _executionId = activation.ExecutionId;
            _acknowledged = true;
            return null;
        }

        //◆ The pinned Begin parameters as the box requests carry them: InvocationId is
        //◆  scriptInvocationIdentity, required non-empty; the start's script identity is scriptIdentity exactly as
        //◆  given (empty stays empty); the ExternalReferences are Run runnerIdentity, Test scriptIdentity, Attempt
        //◆  requestIdentity, each an empty value absent (null) and non-empty text kept exactly. They are caller labels
        //◆  only (REQ-001): never the runner's process identity, writer authority, idempotency or an aggregated
        //◆  execution. No request field carries meaningFingerprint, requiredEvidenceSchema,
        //◆  evidenceCapabilityFingerprint or decisionProvenance: a non-empty value is refused before launch, naming the
        //◆  parameter but never its value; none is dropped or folded into another field. This development mapping
        //◆  leaves company callers that pass them uncommissioned. SoftMaximumOverride has no pinned parameter and is
        //◆  always absent.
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

        //◆ The pinned row parameters as ScriptRowRequest carries them, a development serialization:
        //◆  Row is sourceRow as invariant ASCII decimal digits within Int32 (non-negative); Cells are originalCommand
        //◆  followed by originalFields split on every U+0009 TAB exactly, with no trimming, escaping or empty-field
        //◆  removal, all text kept as supplied. Null or empty originalFields gives the one empty Target cell; a null or
        //◆  empty originalCommand, or a malformed or overflowing sourceRow, is refused before anything is sent.
        //◆  sourcePage and sourceGroup cross unchanged. Bound: no field can carry a literal TAB; a commissioned
        //◆  serialization is a reviewed change here, never an inferred escape format.
        private static string Row(string sourceRow, string originalCommand, string originalFields, out int row, out ImmutableArray<string> cells)
        {
            row = 0;
            cells = default(ImmutableArray<string>);
            if (string.IsNullOrEmpty(originalCommand)) return "originalCommand is empty";
            long number = Digits(sourceRow, int.MaxValue);
            if (number < 0) return "sourceRow is not a decimal row number";
            string[] fields = (originalFields ?? "").Split('\t');
            var all = new string[fields.Length + 1];
            all[0] = originalCommand;
            for (int i = 0; i < fields.Length; i++) all[i + 1] = fields[i];
            row = (int)number;
            cells = ImmutableArray.Create(all);
            return null;
        }

        private static ArgumentException Refused(HostConfigurationRefusal refusal)
        {
            return new ArgumentException("Mega host configuration refused: " + refusal.Setting + " is " + refusal.Problem + " (" + refusal.Detail + ").", refusal.Setting);
        }

        private static RootOrRefusal Refuse(string setting, HostConfigurationProblem problem, string detail)
        {
            return new RootOrRefusal(null, null, new HostConfigurationRefusal(setting, problem, detail));
        }

        //◆ the value of non-empty ASCII decimal digits when at most bound; -1 for anything else.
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
            internal RootOrRefusal(RunnerComposition root, FixtureBudgets budgets, HostConfigurationRefusal refusal) { Composition = root; Budgets = budgets; Refusal = refusal; }
            internal RunnerComposition Composition { get; }
            internal FixtureBudgets Budgets { get; }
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
