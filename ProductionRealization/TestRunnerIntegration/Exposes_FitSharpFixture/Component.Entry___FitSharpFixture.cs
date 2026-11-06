//◆ Maps pinned public FitSharp calls onto the runner-scoped execution boundary.
//◆ Best-known arts: boundary adapter; explicit startup configuration.
//◇ Minimal sufficiency: one fixture facade; unsupported calls fail visibly.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Computes_ValueDigests;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;


namespace Mega.Automation.RunnerIntegration
{
    //◆ FitNesse pins namespace, class, assembly and member names: Mega.Automation.RunnerIntegration.Mega.
    //◆ Visible refusals/failures throw ArgumentException naming the cause; FitSharp shows it on the row.
    //◇ FitSharp offers no cancellation, so calls forward CancellationToken.None.
    public sealed class Mega : IDisposable
    {
        //◆ Not a setting: the host image comes from this deployment, so a refusal about it names the deployed
        //◆  image rather than a value an operator could set, and no environment name can replace it.
        internal const string DeployedHostImage = "the deployed Mega host image";
        internal const string MaxFrameBytesSetting = "MEGA_CHANNEL_MAX_FRAME_BYTES";
        internal const string StartBudgetSetting = "MEGA_FIXTURE_START_TIMEOUT_MS";
        internal const string ActivateBudgetSetting = "MEGA_FIXTURE_ACTIVATE_TIMEOUT_MS";
        internal const string ReleaseBudgetSetting = "MEGA_FIXTURE_RELEASE_TIMEOUT_MS";
        internal const string RowBudgetSetting = "MEGA_FIXTURE_ROW_TIMEOUT_MS";
        internal const string RetireBudgetSetting = "MEGA_FIXTURE_RETIRE_TIMEOUT_MS";
        private const int MaxFrameBytesBound = 65536;
        private const string EndpointPrefix = "Mega.Fixture.";
        private const string RowsStopped = "Mega row refused: an earlier row was refused, so the script stopped; nothing was sent.";
        private const string UnsupportedFinalization = "FinalizationIdentity is not supported by this fixture; finalization runs separately from release.";

        private readonly FixtureBudgets _budgets;
        private readonly ILaunchSecrets _secrets;
        private bool _started;
        private bool _acknowledged;
        private bool _rowsRefused;
        private string _executionId;

        //◆ binds this fixture object to RunnerComposition.CreateFixture(Root), the runner scope's one
        //◆  fixture execution, or throws the cached HostConfigurationRefusal (ArgumentException, ParamName = the
        //◆  refused setting).
        public Mega()
        {
            RootOrRefusal root = Root.Value;
            if (root.Refusal != null) throw Refused(root.Refusal);
            _budgets = root.Budgets;
            _secrets = root.Composition.Secrets;
            Execution = RunnerComposition.CreateFixture(root.Composition);
        }

        internal IScriptExecution Execution { get; }

        //◆ the runner process's one root, created lazily on the first fixture construction from the startup
        //◆  input this entry acquires (ReadEnvironment), and kept for the AppDomain's life. A malformed configuration
        //◆  is cached as its specific HostConfigurationRefusal and every fixture constructor throws it visibly; never a
        //◆  type-initialization failure.
        //◆ Owed: a provider observation that the stock runner's AppDomain is process-wide, which this one root per
        //◆  runner process relies on; the discriminating case runs two tests in one stock runner process and observes
        //◆  a single Acquire.
        private static readonly Lazy<RootOrRefusal> Root = new Lazy<RootOrRefusal>(Acquire);

        //◆ selects the runner process's one clock, TimeProvider.System, for every participant, and the one
        //◆  deployment adapter that answers where this fixture package is.
        private static RootOrRefusal Acquire()
        {
            return ReadEnvironment(TimeProvider.System, RunnerComposition.CreateDeployment());
        }

        //◆ Entry startup input: the private host image is this deployment's own (IFixtureDeployment), which no
        //◆  environment name supplies; then it reads exactly these settings from the process environment, once, in
        //◆  this order, and refuses the first missing or malformed one with its specific HostConfigurationRefusal;
        //◆  reads nothing else (no file, registry, PATH or current directory) and starts nothing:
        //◆    MEGA_CHANNEL_MAX_FRAME_BYTES: the channel frame bound the host also reads, 1 to 65536.
        //◆    MEGA_FIXTURE_START_TIMEOUT_MS: StartRuntimeRequest.Budget.
        //◆    MEGA_FIXTURE_ACTIVATE_TIMEOUT_MS: ScriptActivateRequest.Budget.
        //◆    MEGA_FIXTURE_RELEASE_TIMEOUT_MS: the one release bound, ScriptActivateRequest.ReleaseBudget and
        //◆      ScriptEndRequest.Budget.
        //◆    MEGA_FIXTURE_ROW_TIMEOUT_MS: ScriptRowRequest.Budget.
        //◆    MEGA_FIXTURE_RETIRE_TIMEOUT_MS: ScriptRetireRequest.Budget.
        //◆  Numbers follow RuntimeDeployment's grammar: ASCII decimal digits only (no sign, space or separator),
        //◆  positive, overflow checked; budgets are whole milliseconds. No default: an absent or empty value is
        //◆  Missing, other text Malformed, zero or a value past its bound OutOfRange. A refusal names the setting,
        //◆  never its value.
        //◆ A deployment that reports no image refuses here exactly as a missing setting did, and one whose
        //◆  image is not an absolute drive path the host can be started from refuses as Malformed; neither is
        //◆  replaced by a default, a last-good value or any other location.
        private static RootOrRefusal ReadEnvironment(TimeProvider clock, IFixtureDeployment deployment)
        {
            string image = deployment.HostImage();
            if (string.IsNullOrEmpty(image)) return Refuse(DeployedHostImage, HostConfigurationProblem.Missing, "this deployment reports no package location");
            if (!AbsoluteDrivePath(image)) return Refuse(DeployedHostImage, HostConfigurationProblem.Malformed, "not an absolute drive path");
            HostConfigurationRefusal refusal;
            long frameBytes = Count(MaxFrameBytesSetting, MaxFrameBytesBound, out refusal);
            if (refusal != null) return new RootOrRefusal(null, null, refusal);
            TimeSpan start = Budget(StartBudgetSetting, out refusal);
            if (refusal != null) return new RootOrRefusal(null, null, refusal);
            TimeSpan activate = Budget(ActivateBudgetSetting, out refusal);
            if (refusal != null) return new RootOrRefusal(null, null, refusal);
            TimeSpan release = Budget(ReleaseBudgetSetting, out refusal);
            if (refusal != null) return new RootOrRefusal(null, null, refusal);
            TimeSpan row = Budget(RowBudgetSetting, out refusal);
            if (refusal != null) return new RootOrRefusal(null, null, refusal);
            TimeSpan retire = Budget(RetireBudgetSetting, out refusal);
            if (refusal != null) return new RootOrRefusal(null, null, refusal);
            var options = new RunnerOptions(new OwnedProcessesOptions(clock, null), new FixtureOptions(image, (int)frameBytes, clock));
            return new RootOrRefusal(RunnerComposition.Compose(options), new FixtureBudgets(start, activate, release, row, retire), null);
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
        //◆  never replaces the primary failure a member throws.
        //◆ Begin returns this fixture only on ScriptActivateStatus.Activated. A start other than Started,
        //◆  or any other activation status, throws naming it. One StartRuntimeRequest per fixture: a Begin after one
        //◆  was sent throws with nothing sent. A Begin refused by its parameters sends nothing and may be repeated.
        public Mega BeginExecution(string requestIdentity, string meaningFingerprint, string scriptInvocationIdentity, string runnerIdentity, string scriptIdentity, string requiredEvidenceSchema, string evidenceCapabilityFingerprint, string decisionProvenance)
        {
            return Begin(Terms(requestIdentity, meaningFingerprint, scriptInvocationIdentity, runnerIdentity, scriptIdentity, requiredEvidenceSchema, evidenceCapabilityFingerprint, decisionProvenance), null);
        }

        //◆ executionDurationSeconds crosses unchanged as ScriptActivateRequest.DurationOverride; the
        //◆  fixture execution parses it and the runtime judges its range.
        public Mega BeginExecutionWithDuration(string requestIdentity, string meaningFingerprint, string scriptInvocationIdentity, string runnerIdentity, string scriptIdentity, string requiredEvidenceSchema, string evidenceCapabilityFingerprint, string decisionProvenance, string executionDurationSeconds)
        {
            return Begin(Terms(requestIdentity, meaningFingerprint, scriptInvocationIdentity, runnerIdentity, scriptIdentity, requiredEvidenceSchema, evidenceCapabilityFingerprint, decisionProvenance), executionDurationSeconds);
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
            ScriptEndAnswer end = Execution.EndExecution(new ScriptEndRequest(_budgets.Release), CancellationToken.None);
            string text = end.Status + ": " + (end.OutcomeKnown ? end.Outcome.ToString() : "outcome unknown") + (string.IsNullOrEmpty(end.Message) ? "" : ": " + end.Message);
            if (end.Status != ScriptEndStatus.Released) throw new ArgumentException("Mega end did not release: " + text);
            return text;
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

        //◆ Retired returns; Owed throws, and a later Dispose is a new Retire with its own budget.
        public void Dispose()
        {
            ScriptRetireAnswer retired = Execution.Retire(new ScriptRetireRequest(_budgets.Retire), CancellationToken.None);
            if (retired != ScriptRetireAnswer.Retired) throw new ArgumentException("Mega fixture retirement is owed: " + retired);
        }

        private Mega Begin(BeginTerms terms, string durationOverride)
        {
            if (_started) throw new ArgumentException("Mega already started a runtime for this fixture; one start per fixture.");
            if (terms.Refusal != null) throw new ArgumentException("Mega begin refused: " + terms.Refusal);
            string credential = _secrets.Draw();
            var bootstrap = new LaunchBootstrap(EndpointPrefix + _secrets.Draw(), credential, ValueDigest.Of(ImmutableArray.Create(credential)));
            _started = true;
            StartRuntimeAnswer start = Execution.StartOwnedRuntime(new StartRuntimeRequest(terms.ScriptIdentity, _budgets.Start, bootstrap), CancellationToken.None);
            if (start.Status != StartRuntimeStatus.Started) throw new ArgumentException("Mega runtime did not start: " + start.Status);
            ScriptActivateAnswer activation = Execution.Activate(new ScriptActivateRequest(terms.InvocationId, terms.References, durationOverride, null, _budgets.Activate, _budgets.Release), CancellationToken.None);
            if (activation.Status != ScriptActivateStatus.Activated) throw new ArgumentException("Mega activation " + activation.Status + (string.IsNullOrEmpty(activation.Message) ? "" : ": " + activation.Message));
            _executionId = activation.ExecutionId;
            _acknowledged = true;
            return this;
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

        private static TimeSpan Budget(string setting, out HostConfigurationRefusal refusal)
        {
            long milliseconds = Count(setting, TimeSpan.MaxValue.Ticks / TimeSpan.TicksPerMillisecond, out refusal);
            return refusal != null ? TimeSpan.Zero : TimeSpan.FromTicks(milliseconds * TimeSpan.TicksPerMillisecond);
        }

        private static long Count(string setting, long bound, out HostConfigurationRefusal refusal)
        {
            string text = Environment.GetEnvironmentVariable(setting);
            refusal = null;
            if (string.IsNullOrEmpty(text)) { refusal = new HostConfigurationRefusal(setting, HostConfigurationProblem.Missing, "no value is set"); return 0; }
            for (int i = 0; i < text.Length; i++)
                if (text[i] < '0' || text[i] > '9') { refusal = new HostConfigurationRefusal(setting, HostConfigurationProblem.Malformed, "not ASCII decimal digits"); return 0; }
            long value = Digits(text, bound);
            if (value <= 0) { refusal = new HostConfigurationRefusal(setting, HostConfigurationProblem.OutOfRange, "zero or past its bound"); return 0; }
            return value;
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
