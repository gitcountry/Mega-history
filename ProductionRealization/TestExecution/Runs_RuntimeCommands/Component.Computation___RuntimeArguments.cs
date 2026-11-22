//◆ Scope: Parses mode-specific arguments without filesystem access or inferred policy.
using System;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal static class RuntimeArguments
    {
        private const string RecoverFlag = "--mega-recover";
        private const string ReviewFlag = "--mega-review";
        private const string FinalWaitFlag = "--mega-final-wait";
        private const int DefaultMaximumItems = 20;
        private const long DefaultMaximumBytes = 23592960;
        private const long DefaultWaitTimeoutSeconds = 600;
        private const long DefaultWaitPollMs = 1000;
        private const long MaximumRunnerStartUtcTicks = 3155378975999999999L;

        //◆ Invariant:    One mode per invocation. Refuse unknown reserved flags and undeclared positional shapes before
        //◆               root construction.
        public static RuntimeInvocation Parse(string[] arguments)
        {
            if (arguments == null) throw new ArgumentException("no arguments were supplied");
            for (int at = 0; at < arguments.Length; at++)
            {
                if (arguments[at] == null) throw new ArgumentException("a supplied argument is missing");
                if (HasNul(arguments[at])) throw new ArgumentException("a supplied argument contains a NUL character");
            }
            if (arguments.Length == 0) throw new ArgumentException("no runtime mode was selected");
            string first = arguments[0];
            if (first == WorkerLaunchTerms.SharedWorkerMode) return ParseSharedWorker(arguments);
            if (first == RecoverFlag) return ParseRecovery(arguments);
            if (first == ReviewFlag) return ParseReview(arguments);
            if (first == FinalWaitFlag) return ParseFinalWait(arguments);
            if (StartsWithDoubleDash(first)) throw new ArgumentException("unknown reserved mode");
            return ParseLive(arguments);
        }

        //◆ Precondition: Exactly LaunchBootstrap.ArgumentCount arguments carrying the endpoint, positive PID,
        //◆               nonnegative UTC start ticks and a 64-character lowercase hex digest. Preserve these values for
        //◆               the private host.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Use Int32 and the literal value of DateTimeOffset.MaxValue.Ticks.
        //◇   Because:    Bootstrap conversion uses those two ranges. The tick constant keeps this parser pure.
        private static RuntimeInvocation ParseLive(string[] arguments)
        {
            if (arguments.Length != LaunchBootstrap.ArgumentCount)
                throw new ArgumentException("the private live host requires exactly 4 positional arguments");
            string endpoint = arguments[LaunchBootstrap.ArgumentEndpoint];
            if (endpoint.Length == 0) throw new ArgumentException("the live endpoint is empty");
            long pid = Decimal(arguments[LaunchBootstrap.ArgumentRunnerPid], int.MaxValue);
            if (pid <= 0) throw new ArgumentException("the runner PID is not a positive invariant decimal");
            long ticks = Decimal(arguments[LaunchBootstrap.ArgumentRunnerStartUtcTicks], MaximumRunnerStartUtcTicks);
            if (ticks < 0) throw new ArgumentException("the runner start UTC ticks is not an invariant decimal");
            string digest = arguments[LaunchBootstrap.ArgumentAuthenticationDigest];
            if (!IsLowerHex64(digest)) throw new ArgumentException("the authentication digest is not 64 lowercase hex characters");
            ImmutableArray<string> bootstrap = ImmutableArray.Create(endpoint,
                arguments[LaunchBootstrap.ArgumentRunnerPid], arguments[LaunchBootstrap.ArgumentRunnerStartUtcTicks], digest);
            return new RuntimeInvocation(RuntimeMode.Live, bootstrap, null, null, null, null, null,
                ImmutableArray<RequestedExecution>.Empty, TimeSpan.Zero, TimeSpan.Zero, null);
        }

        //◆ Scope:
        //◆   Covers:     Shared-worker argument admission.
        //◆   Excludes:   Native path admission and configured-origin equality, which belong to RunWorker.
        private static RuntimeInvocation ParseSharedWorker(string[] arguments)
        {
            if (arguments.Length != 4 && arguments.Length != 5)
                throw new ArgumentException(WorkerLaunchTerms.SharedWorkerMode + " requires ROOT EXECUTION ACTIVATION and an optional IDLE_MS");
            string root = arguments[1];
            string execution = arguments[2];
            string activation = arguments[3];
            if (root.Length == 0) throw new ArgumentException("the shared-worker ROOT is empty");
            if (execution.Length == 0) throw new ArgumentException("the shared-worker EXECUTION is empty");
            if (activation.Length == 0) throw new ArgumentException("the shared-worker ACTIVATION is empty");
            TimeSpan? idle = null;
            if (arguments.Length == 5)
            {
                long ms = Decimal(arguments[4], long.MaxValue / TimeSpan.TicksPerMillisecond);
                if (ms < 0) throw new ArgumentException("the shared-worker IDLE_MS is not a nonnegative invariant decimal");
                idle = Milliseconds(ms);
            }
            return new RuntimeInvocation(RuntimeMode.SharedWorker, ImmutableArray<string>.Empty, execution, activation,
                root, idle, null, ImmutableArray<RequestedExecution>.Empty, TimeSpan.Zero, TimeSpan.Zero, null);
        }

        private static RuntimeInvocation ParseRecovery(string[] arguments)
        {
            if (arguments.Length != 3) throw new ArgumentException(RecoverFlag + " requires EXECUTION ACTIVATION");
            string execution = arguments[1];
            string activation = arguments[2];
            if (execution.Length == 0) throw new ArgumentException("the recovery EXECUTION is empty");
            if (activation.Length == 0) throw new ArgumentException("the recovery ACTIVATION is empty");
            return new RuntimeInvocation(RuntimeMode.Recovery, ImmutableArray<string>.Empty, execution, activation,
                null, null, null, ImmutableArray<RequestedExecution>.Empty, TimeSpan.Zero, TimeSpan.Zero, null);
        }

        //◆ Precondition: Supply the selection from Contract.Interface___RuntimeCommandLine.md for the chosen VIEW.
        //◆               Only Locate accepts an empty selection.
        //◆               Evidence restricts --role to AdmittedStill or VideoOutput.
        private static RuntimeInvocation ParseReview(string[] arguments)
        {
            if (arguments.Length < 2) throw new ArgumentException(ReviewFlag + " requires a VIEW");
            if (arguments[1] == "catalogue") return ParseCatalogue(arguments);
            ReviewView view = ParseView(arguments[1]);

            OutputFormat format = OutputFormat.Text;
            string executionId = null;
            string activationId = null;
            string run = null;
            string test = null;
            string attempt = null;
            int maximumItems = DefaultMaximumItems;
            long maximumBytes = DefaultMaximumBytes;
            string after = null;
            long fromSequence = 0;
            long toSequence = 0;
            ImmutableArray<int> counts = CountRepeatable(arguments, 2);
            ArtifactRole[] roles = new ArtifactRole[counts[0]];
            int roleAt = 0;
            bool gapsOnly = false;
            ArtifactAvailability[] availability = new ArtifactAvailability[counts[1]];
            int availabilityAt = 0;
            string[] windowIds = new string[counts[2]];
            int windowAt = 0;
            string[] triggerIds = new string[counts[3]];
            int triggerAt = 0;
            string[] sessionIds = new string[counts[4]];
            int sessionAt = 0;
            ObservationTime representedFrom = null;
            ObservationTime representedTo = null;
            string artifactIdentity = null;
            ArtifactRole artifactRole = ArtifactRole.VideoInput;
            bool sawArtifactRole = false;
            string representation = null;
            string qualificationRule = null;
            long length = -1;
            string sha256 = null;
            long offset = 0;
            string outFile = null;
            bool sawFormat = false, sawExecution = false, sawActivation = false, sawRun = false, sawTest = false,
                sawAttempt = false, sawMaxItems = false, sawMaxBytes = false, sawAfter = false, sawFrom = false,
                sawTo = false, sawGaps = false, sawFrom2 = false, sawTo2 = false, sawArtifact = false,
                sawRepresentation = false, sawRule = false, sawLength = false, sawSha = false, sawOffset = false,
                sawOutFile = false;

            int idx = 2;
            while (idx < arguments.Length)
            {
                string flag = arguments[idx];
                idx++;
                if (flag == "--format")
                {
                    if (sawFormat) ThrowDuplicate(flag);
                    string value = RequireNext(arguments, idx, flag); idx++;
                    if (value == "text") format = OutputFormat.Text;
                    else if (value == "json") format = OutputFormat.Json;
                    else throw new ArgumentException("unknown --format");
                    sawFormat = true;
                }
                else if (flag == "--execution")
                {
                    if (sawExecution) ThrowDuplicate(flag);
                    executionId = RequireNonEmpty(arguments, idx, flag); idx++;
                    sawExecution = true;
                }
                else if (flag == "--activation")
                {
                    if (sawActivation) ThrowDuplicate(flag);
                    activationId = RequireNonEmpty(arguments, idx, flag); idx++;
                    sawActivation = true;
                }
                else if (flag == "--run")
                {
                    if (sawRun) ThrowDuplicate(flag);
                    run = RequireNonEmpty(arguments, idx, flag); idx++;
                    sawRun = true;
                }
                else if (flag == "--test")
                {
                    if (sawTest) ThrowDuplicate(flag);
                    test = RequireNonEmpty(arguments, idx, flag); idx++;
                    sawTest = true;
                }
                else if (flag == "--attempt")
                {
                    if (sawAttempt) ThrowDuplicate(flag);
                    attempt = RequireNonEmpty(arguments, idx, flag); idx++;
                    sawAttempt = true;
                }
                else if (flag == "--max-items")
                {
                    if (sawMaxItems) ThrowDuplicate(flag);
                    long value = Decimal(RequireNext(arguments, idx, flag), int.MaxValue); idx++;
                    if (value <= 0) throw new ArgumentException("--max-items must be a positive invariant decimal");
                    maximumItems = (int)value;
                    sawMaxItems = true;
                }
                else if (flag == "--max-bytes")
                {
                    if (sawMaxBytes) ThrowDuplicate(flag);
                    long value = Decimal(RequireNext(arguments, idx, flag), long.MaxValue); idx++;
                    if (value <= 0) throw new ArgumentException("--max-bytes must be a positive invariant decimal");
                    maximumBytes = value;
                    sawMaxBytes = true;
                }
                else if (flag == "--after")
                {
                    if (sawAfter) ThrowDuplicate(flag);
                    after = RequireNonEmpty(arguments, idx, flag); idx++;
                    sawAfter = true;
                }
                else if (flag == "--from-sequence")
                {
                    if (sawFrom) ThrowDuplicate(flag);
                    long value = Decimal(RequireNext(arguments, idx, flag), long.MaxValue); idx++;
                    if (value < 0) throw new ArgumentException("--from-sequence must be a nonnegative invariant decimal");
                    fromSequence = value;
                    sawFrom = true;
                }
                else if (flag == "--to-sequence")
                {
                    if (sawTo) ThrowDuplicate(flag);
                    long value = Decimal(RequireNext(arguments, idx, flag), long.MaxValue); idx++;
                    if (value < 0) throw new ArgumentException("--to-sequence must be a nonnegative invariant decimal");
                    toSequence = value;
                    sawTo = true;
                }
                else if (flag == "--role")
                {
                    string value = RequireNonEmpty(arguments, idx, flag); idx++;
                    ArtifactRole role = ParseArtifactRole(value);
                    if (view == ReviewView.Evidence)
                    {
                        if (sawArtifactRole) ThrowDuplicate(flag);
                        if (role != ArtifactRole.AdmittedStill && role != ArtifactRole.VideoOutput)
                            throw new ArgumentException("evidence --role accepts only AdmittedStill or VideoOutput");
                        artifactRole = role;
                        sawArtifactRole = true;
                    }
                    else { roles[roleAt] = role; roleAt++; }
                }
                else if (flag == "--gaps-only")
                {
                    if (sawGaps) ThrowDuplicate(flag);
                    gapsOnly = true;
                    sawGaps = true;
                }
                else if (flag == "--availability")
                {
                    string value = RequireNonEmpty(arguments, idx, flag); idx++;
                    availability[availabilityAt] = ParseAvailability(value);
                    availabilityAt++;
                }
                else if (flag == "--window")
                {
                    windowIds[windowAt] = RequireNonEmpty(arguments, idx, flag); idx++; windowAt++;
                }
                else if (flag == "--trigger")
                {
                    triggerIds[triggerAt] = RequireNonEmpty(arguments, idx, flag); idx++; triggerAt++;
                }
                else if (flag == "--session")
                {
                    sessionIds[sessionAt] = RequireNonEmpty(arguments, idx, flag); idx++; sessionAt++;
                }
                else if (flag == "--represented-from")
                {
                    if (sawFrom2) ThrowDuplicate(flag);
                    representedFrom = ParseRepresented(RequireNonEmpty(arguments, idx, flag)); idx++;
                    sawFrom2 = true;
                }
                else if (flag == "--represented-to")
                {
                    if (sawTo2) ThrowDuplicate(flag);
                    representedTo = ParseRepresented(RequireNonEmpty(arguments, idx, flag)); idx++;
                    sawTo2 = true;
                }
                else if (flag == "--artifact")
                {
                    if (sawArtifact) ThrowDuplicate(flag);
                    artifactIdentity = RequireNonEmpty(arguments, idx, flag); idx++;
                    sawArtifact = true;
                }
                else if (flag == "--representation")
                {
                    if (sawRepresentation) ThrowDuplicate(flag);
                    representation = RequireNonEmpty(arguments, idx, flag); idx++;
                    sawRepresentation = true;
                }
                else if (flag == "--rule")
                {
                    if (sawRule) ThrowDuplicate(flag);
                    qualificationRule = RequireNonEmpty(arguments, idx, flag); idx++;
                    sawRule = true;
                }
                else if (flag == "--length")
                {
                    if (sawLength) ThrowDuplicate(flag);
                    long value = Decimal(RequireNext(arguments, idx, flag), long.MaxValue); idx++;
                    if (value < 0) throw new ArgumentException("--length must be a nonnegative invariant decimal");
                    length = value;
                    sawLength = true;
                }
                else if (flag == "--sha256")
                {
                    if (sawSha) ThrowDuplicate(flag);
                    string value = RequireNonEmpty(arguments, idx, flag); idx++;
                    if (!IsLowerHex64(value)) throw new ArgumentException("--sha256 is not 64 lowercase hex characters");
                    sha256 = value;
                    sawSha = true;
                }
                else if (flag == "--offset")
                {
                    if (sawOffset) ThrowDuplicate(flag);
                    long value = Decimal(RequireNext(arguments, idx, flag), long.MaxValue); idx++;
                    if (value < 0) throw new ArgumentException("--offset must be a nonnegative invariant decimal");
                    offset = value;
                    sawOffset = true;
                }
                else if (flag == "--out-file")
                {
                    if (sawOutFile) ThrowDuplicate(flag);
                    string value = RequireNonEmpty(arguments, idx, flag); idx++;
                    if (!LooksAbsolute(value)) throw new ArgumentException("--out-file must be an absolute path");
                    outFile = value;
                    sawOutFile = true;
                }
                else throw new ArgumentException("unknown review option");
            }

            if (view != ReviewView.Locate && (!sawExecution || !sawActivation))
                throw new ArgumentException(arguments[1] + " requires --execution and --activation");
            if (view == ReviewView.Evidence && (!sawArtifact || !sawArtifactRole || !sawRepresentation || !sawRule
                || !sawLength || !sawSha || !sawOutFile))
                throw new ArgumentException("evidence requires --artifact, --role, --representation, --rule, --length, --sha256 and --out-file");
            if (view == ReviewView.Locate && sawAfter && !IsLocateContinuationToken(after))
                throw new ArgumentException("--after for locate must be \"1:\" or \"0:\" followed by a nonempty folder key");

            ExternalReferences externalReferences = sawRun || sawTest || sawAttempt
                ? new ExternalReferences(run, test, attempt) : null;
            ReviewFilter filter = new ReviewFilter(fromSequence, toSequence, ImmutableArray.Create(roles), gapsOnly,
                representedFrom, representedTo, ImmutableArray.Create(availability), ImmutableArray.Create(windowIds),
                ImmutableArray.Create(triggerIds), ImmutableArray.Create(sessionIds));
            ContentBinding content = sawLength && sawSha ? new ContentBinding(length, sha256) : null;
            OperatorSelection selection = new OperatorSelection(view, format, executionId, activationId,
                externalReferences, filter, maximumItems, maximumBytes, after, artifactRole, artifactIdentity,
                representation, qualificationRule, content, offset, outFile);
            return new RuntimeInvocation(RuntimeMode.Review, ImmutableArray<string>.Empty, null, null, null, null,
                selection, ImmutableArray<RequestedExecution>.Empty, TimeSpan.Zero, TimeSpan.Zero, null);
        }

        private static RuntimeInvocation ParseCatalogue(string[] arguments)
        {
            string homes = null, home = null;
            OutputFormat format = OutputFormat.Text;
            int tests = 10000, files = 50000;
            long bytes = DefaultMaximumBytes;
            bool sawFormat = false, sawTests = false, sawFiles = false, sawBytes = false;
            for (int at = 2; at < arguments.Length; at++)
            {
                string flag = arguments[at];
                string value = RequireNonEmpty(arguments, ++at, flag);
                if (flag == "--homes")
                {
                    if (homes != null) ThrowDuplicate(flag);
                    if (!LooksAbsolute(value)) throw new ArgumentException("--homes must be an absolute path");
                    homes = value;
                }
                else if (flag == "--home") { if (home != null) ThrowDuplicate(flag); home = value; }
                else if (flag == "--format")
                {
                    if (sawFormat) ThrowDuplicate(flag);
                    if (value != "text" && value != "json") throw new ArgumentException("unknown --format");
                    format = value == "json" ? OutputFormat.Json : OutputFormat.Text;
                    sawFormat = true;
                }
                else if (flag == "--max-tests" || flag == "--max-files" || flag == "--max-bytes")
                {
                    long count = Decimal(value, flag == "--max-bytes" ? long.MaxValue : int.MaxValue);
                    if (count < 1) throw new ArgumentException("catalogue bounds must be positive invariant decimals");
                    if (flag == "--max-tests") { if (sawTests) ThrowDuplicate(flag); tests = (int)count; sawTests = true; }
                    else if (flag == "--max-files") { if (sawFiles) ThrowDuplicate(flag); files = (int)count; sawFiles = true; }
                    else { if (sawBytes) ThrowDuplicate(flag); bytes = count; sawBytes = true; }
                }
                else throw new ArgumentException("unknown catalogue option");
            }
            if (homes == null) throw new ArgumentException("catalogue requires --homes");
            var selection = new OperatorSelection(ReviewView.Catalogue, format, null, null, null, null, tests, bytes,
                null, ArtifactRole.VideoInput, null, null, null, null, 0, null, homes, home, files);
            return new RuntimeInvocation(RuntimeMode.Review, ImmutableArray<string>.Empty, null, null, null, null,
                selection, ImmutableArray<RequestedExecution>.Empty, TimeSpan.Zero, TimeSpan.Zero, null);
        }

        private static RuntimeInvocation ParseFinalWait(string[] arguments)
        {
            string reportFile = null;
            bool empty = false;
            RequestedExecution[] selection = new RequestedExecution[CountFinalWaitExecutions(arguments, 1)];
            int selectionAt = 0;
            long timeoutSeconds = DefaultWaitTimeoutSeconds;
            long pollMs = DefaultWaitPollMs;
            bool sawReport = false, sawEmpty = false, sawTimeout = false, sawPoll = false;

            int idx = 1;
            while (idx < arguments.Length)
            {
                string flag = arguments[idx];
                idx++;
                if (flag == "--report-file")
                {
                    if (sawReport) ThrowDuplicate(flag);
                    reportFile = RequireNonEmpty(arguments, idx, flag); idx++;
                    if (!LooksAbsolute(reportFile)) throw new ArgumentException("--report-file must be an absolute path");
                    sawReport = true;
                }
                else if (flag == "--empty")
                {
                    if (sawEmpty) ThrowDuplicate(flag);
                    empty = true;
                    sawEmpty = true;
                }
                else if (flag == "--execution")
                {
                    string execution = RequireNonEmpty(arguments, idx, flag); idx++;
                    string activation = RequireNonEmpty(arguments, idx, flag); idx++;
                    selection[selectionAt] = new RequestedExecution(execution, activation);
                    selectionAt++;
                }
                else if (flag == "--timeout-seconds")
                {
                    if (sawTimeout) ThrowDuplicate(flag);
                    long value = Decimal(RequireNext(arguments, idx, flag), 86400); idx++;
                    if (value < 0 || value > 86400) throw new ArgumentException("--timeout-seconds must be 0..86400");
                    timeoutSeconds = value;
                    sawTimeout = true;
                }
                else if (flag == "--poll-ms")
                {
                    if (sawPoll) ThrowDuplicate(flag);
                    long value = Decimal(RequireNext(arguments, idx, flag), 10000); idx++;
                    if (value < 50 || value > 10000) throw new ArgumentException("--poll-ms must be 50..10000");
                    pollMs = value;
                    sawPoll = true;
                }
                else throw new ArgumentException("unknown " + FinalWaitFlag + " option");
            }
            if (!sawReport) throw new ArgumentException(FinalWaitFlag + " requires --report-file");
            if (empty && selection.Length != 0) throw new ArgumentException("--empty cannot be combined with --execution");
            if (!empty && selection.Length == 0) throw new ArgumentException(FinalWaitFlag + " requires --empty or at least one --execution");
            return new RuntimeInvocation(RuntimeMode.FinalWait, ImmutableArray<string>.Empty, null, null, null, null,
                null, ImmutableArray.Create(selection), TimeSpan.FromSeconds(timeoutSeconds),
                TimeSpan.FromMilliseconds(pollMs), reportFile);
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Count repeatable Review values before allocating their arrays.
        //◇   Because:    The pure parser can fill fresh local arrays under its admitted mutation rules.
        private static ImmutableArray<int> CountRepeatable(string[] arguments, int from)
        {
            int roles = 0, availability = 0, windows = 0, triggers = 0, sessions = 0;
            int idx = from;
            while (idx < arguments.Length)
            {
                string flag = arguments[idx];
                idx++;
                if (flag == "--gaps-only") continue;
                if (flag == "--role") { roles++; idx++; continue; }
                if (flag == "--availability") { availability++; idx++; continue; }
                if (flag == "--window") { windows++; idx++; continue; }
                if (flag == "--trigger") { triggers++; idx++; continue; }
                if (flag == "--session") { sessions++; idx++; continue; }
                idx++;
            }
            return ImmutableArray.Create(roles, availability, windows, triggers, sessions);
        }

        private static int CountFinalWaitExecutions(string[] arguments, int from)
        {
            int count = 0;
            int idx = from;
            while (idx < arguments.Length)
            {
                string flag = arguments[idx];
                idx++;
                if (flag == "--execution") { count++; idx += 2; continue; }
                if (flag == "--empty") continue;
                idx++;
            }
            return count;
        }

        private static ReviewView ParseView(string text)
        {
            if (text == "locate") return ReviewView.Locate;
            if (text == "overview") return ReviewView.Overview;
            if (text == "rows") return ReviewView.Rows;
            if (text == "series") return ReviewView.Series;
            if (text == "failures") return ReviewView.Failures;
            if (text == "evidence") return ReviewView.Evidence;
            throw new ArgumentException("unknown review VIEW");
        }

        private static ArtifactRole ParseArtifactRole(string text)
        {
            if (text == "VideoInput") return ArtifactRole.VideoInput;
            if (text == "AdmittedStill") return ArtifactRole.AdmittedStill;
            if (text == "VideoOutput") return ArtifactRole.VideoOutput;
            throw new ArgumentException("unknown --role");
        }

        private static ArtifactAvailability ParseAvailability(string text)
        {
            if (text == "Retained") return ArtifactAvailability.Retained;
            if (text == "Removed") return ArtifactAvailability.Removed;
            if (text == "Missing") return ArtifactAvailability.Missing;
            if (text == "Unavailable") return ArtifactAvailability.Unavailable;
            if (text == "Unqualified") return ArtifactAvailability.Unqualified;
            if (text == "Unknown") return ArtifactAvailability.Unknown;
            throw new ArgumentException("unknown --availability");
        }

        //◆ BoundInference:
        //◆   From:       DOMAIN:TICK split on the last colon.
        //◆   Warrants:   This is a coordinate in the stated domain. It does not supply UTC.
        private static ObservationTime ParseRepresented(string text)
        {
            int lastColon = -1;
            for (int at = 0; at < text.Length; at++) if (text[at] == ':') lastColon = at;
            if (lastColon <= 0 || lastColon == text.Length - 1)
                throw new ArgumentException("a represented coordinate requires a nonempty DOMAIN:TICK");
            string domain = Slice(text, 0, lastColon);
            long tick = ParseSignedTicks(Slice(text, lastColon + 1, text.Length - lastColon - 1));
            return new ObservationTime(domain, true, tick, 0, Disposition.Unavailable, default(DateTimeOffset),
                default(DateTimeOffset), TimeShape.Point, new TimeSpan(1));
        }

        private static long ParseSignedTicks(string text)
        {
            if (text.Length == 0)
                throw new ArgumentException("a represented coordinate's TICK is not an invariant signed Int64");
            bool negative = text[0] == '-';
            int start = negative ? 1 : 0;
            if (start >= text.Length)
                throw new ArgumentException("a represented coordinate's TICK is not an invariant signed Int64");
            //◆ Invariant:    Accumulate negatively so the minimum signed value needs no positive magnitude.
            long limit = negative ? long.MinValue : -long.MaxValue;
            long value = 0;
            for (int at = start; at < text.Length; at++)
            {
                int digit = text[at] - '0';
                if (digit < 0 || digit > 9 || value < (limit + digit) / 10)
                    throw new ArgumentException("a represented coordinate's TICK is not an invariant signed Int64");
                value = value * 10 - digit;
            }
            return negative ? value : -value;
        }

        private static string RequireNext(string[] arguments, int idx, string flag)
        {
            if (idx >= arguments.Length) throw new ArgumentException(flag + " requires a value");
            return arguments[idx];
        }

        private static string RequireNonEmpty(string[] arguments, int idx, string flag)
        {
            string value = RequireNext(arguments, idx, flag);
            if (value.Length == 0) throw new ArgumentException(flag + " requires a nonempty value");
            return value;
        }

        private static void ThrowDuplicate(string flag)
        {
            throw new ArgumentException(flag + " is a singleton flag and cannot repeat");
        }

        //◆ BoundInference:
        //◆   From:       Decimal's nonnegative result.
        //◆   Warrants:   The token was ASCII digits within ceiling. Other tokens return -1.
        private static long Decimal(string text, long ceiling)
        {
            if (text.Length == 0) return -1;
            long value = 0;
            for (int at = 0; at < text.Length; at++)
            {
                char c = text[at];
                if (c < '0' || c > '9') return -1;
                int digit = c - '0';
                if (value > (ceiling - digit) / 10) return -1;
                value = value * 10 + digit;
            }
            return value;
        }

        private static TimeSpan Milliseconds(long milliseconds)
        {
            return new TimeSpan(milliseconds * TimeSpan.TicksPerMillisecond);
        }

        //◆ Invariant:    Locate --after begins with the 1: or 0: CleanSoFar prefix and a nonempty AfterFolder. Preserve
        //◆               the suffix verbatim, including further colons and non-ASCII text.
        private static bool IsLocateContinuationToken(string token)
        {
            return token.Length > 2 && (token[0] == '0' || token[0] == '1') && token[1] == ':';
        }

        private static bool IsLowerHex64(string text)
        {
            if (text.Length != 64) return false;
            for (int at = 0; at < text.Length; at++)
            {
                char c = text[at];
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return false;
            }
            return true;
        }

        private static bool HasNul(string text)
        {
            for (int at = 0; at < text.Length; at++) if (text[at] == '\0') return true;
            return false;
        }

        private static bool StartsWithDoubleDash(string text)
        {
            return text.Length >= 2 && text[0] == '-' && text[1] == '-';
        }

        //◆ Scope:
        //◆   Covers:     Pure drive-rooted or UNC spelling check.
        //◆   Excludes:   Filesystem admission.
        private static bool LooksAbsolute(string path)
        {
            if (path.Length >= 2 && path[0] == '\\' && path[1] == '\\') return true;
            if (path.Length >= 3 && IsDriveLetter(path[0]) && path[1] == ':' && (path[2] == '\\' || path[2] == '/'))
                return true;
            return false;
        }

        private static bool IsDriveLetter(char c)
        {
            return (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');
        }

        private static string Slice(string text, int start, int length)
        {
            char[] chars = new char[length];
            for (int at = 0; at < length; at++) chars[at] = text[start + at];
            return new string(chars);
        }
    }
}
