//◆ Scope: Selects one runtime mode, admits deployment and dispatches to its exact composed root.
using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal static class RuntimeCommandEntry
    {
        //◆ BoundInference:
        //◆   From:       Exit 2 for startup admission.
        //◆   Warrants:   The invocation or required deployment was refused before root/native admission.
        private const int RefusedExit = 2;
        //◆ Invariant:    Refusal categories are fixed literals distinguishing argument admission, deployment admission
        //◆               and staged-output failure. They contain no supplied input.
        private const string InvalidInvocation = "invalid invocation";
        private const string DeploymentRefused = "deployment refused";
        private const string OutputRefused = "output refused";
        private const string PublishFailure = "the stdout document failed or is partial; no second document follows";
        private const int ReasonBound = 200;

        //◆ Invariant:    Malformed startup refuses before native admission and root construction.
        private static int Main(string[] arguments)
        {
            return Run(arguments, TimeProvider.System, usePreciseUtc: true);
        }

        //◆ Invariant:    A producing mode obtains one clock namespace from the native source.
        internal static int Run(string[] arguments, TimeProvider time, bool usePreciseUtc = false)
        {
            RuntimeInvocation invocation;
            try { invocation = RuntimeArguments.Parse(arguments); }
            catch (ArgumentException failure) { return Refuse(InvalidInvocation, failure.Message); }

            IStartupPaths paths = RuntimeHostComposition.CreateStartupPaths(time);
            RuntimeDeployment deployment;
            bool catalogue = invocation.Mode == RuntimeMode.Review && invocation.Operator.View == ReviewView.Catalogue;
            try { deployment = catalogue ? ReadCatalogueDeployment(paths) : ReadDeployment(invocation.Mode, paths); }
            catch (ArgumentException failure) { return Refuse(DeploymentRefused, failure.Message); }

            switch (invocation.Mode)
            {
                case RuntimeMode.Live:
                    return RunLive(invocation, deployment, time, RuntimeHostComposition.CreateClockContextSource().Acquire(), usePreciseUtc);
                case RuntimeMode.SharedWorker:
                    return RunWorker(invocation, deployment, paths, time,
                        RuntimeHostComposition.CreateClockContextSource().Acquire(), usePreciseUtc);
                case RuntimeMode.Recovery:
                    return RunRecovery(invocation, deployment, time, RuntimeHostComposition.CreateClockContextSource().Acquire(), usePreciseUtc);
                case RuntimeMode.Review:
                    return RunReview(invocation, deployment, time);
                case RuntimeMode.FinalWait:
                    return RunFinalWait(invocation, deployment, time);
                default:
                    return RefusedExit;
            }
        }

        //◆ Duty:
        //◆   Actor:      Runtime command entry.
        //◆   Do:         Write one bounded human line to stderr and return the selected exit 2, even if the diagnostic
        //◆               write fails. Write nothing to stdout. Omit input vectors, credentials, paths and exception
        //◆               stacks.
        private static int Refuse(string category, string reason)
        {
            string bounded = reason == null ? "" : reason;
            if (bounded.Length > ReasonBound) bounded = bounded.Substring(0, ReasonBound);
            try { Console.Error.WriteLine(category + ": " + bounded); }
            catch (IOException) { }
            catch (ObjectDisposedException) { }
            return RefusedExit;
        }

        //◆ Invariant:    The deployment table in Contract.Interface___RuntimeCommandLine.md limits the inputs.
        //◆               Read only those of the selected mode. Use the
        //◆               program's internal profile and derive stage locations through the startup port. Retired
        //◆               settings provide no override.
        private static RuntimeDeployment ReadDeployment(RuntimeMode mode, IStartupPaths paths)
        {
            bool live = mode == RuntimeMode.Live;
            bool recovery = mode == RuntimeMode.Recovery;
            bool sharedWorker = mode == RuntimeMode.SharedWorker;
            bool producing = live || recovery || sharedWorker;

            string dataRootPath = RequirePath(paths, RuntimeDeployment.DataRootSetting, true, true);
            StorageRoot dataRoot = new StorageRoot(dataRootPath);
            string publicationRoot = RequirePath(paths, RuntimeDeployment.PublicationRootSetting, true, producing);
            if (producing && publicationRoot != null
                && string.Equals(publicationRoot, dataRootPath, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException(RuntimeDeployment.PublicationRootSetting + " must be distinct from "
                    + RuntimeDeployment.DataRootSetting);
            if (producing) RequireProducingLength(RuntimeDeployment.DataRootSetting, dataRootPath,
                RuntimeDeployment.MaximumProducingDataRootLength, "local video work");
            if (producing) RequireProducingLength(RuntimeDeployment.PublicationRootSetting, publicationRoot,
                RuntimeDeployment.MaximumProducingPublicationRootLength, "staged video publication");
            //◆ Invariant:    Admit standard process TEMP for every mode. The review stage and live browser profiles use
            //◆               it. Read modes leave the optional PublicationRoot read-only.
            string operatorStageRoot = RequirePath(paths, RuntimeDeployment.OperatorStageRootSetting, true, true);
            //◆ Invariant:    Derive worker exclusions under canonical DataRoot and encoder exclusions under machine
            //◆               CommonApplicationData. Startup admits parents. Each mechanism owns its own directory and
            //◆               open, with Unavailable for an unwritable namespace.
            string workerExclusionDirectory = dataRootPath + "\\" + RuntimeDeployment.WorkerExclusionFolderName;
            string encoderExclusionDirectory = producing
                ? RequireCommonApplicationData(paths) + "\\" + RuntimeDeployment.EncoderExclusionFolderName
                : null;

            string runtimeExecutable = RequireOwnImage(paths, live || recovery);
            string browserExecutable = RequirePath(paths, RuntimeDeployment.BrowserExecutableSetting, false, live);
            string evidenceSettings = RequireOwnStageSettings(paths, live);
            //◆ Invariant:    Derive an optional profile folder from the already admitted own-stage sibling, never TEMP.
            //◆               Absence is allowed until a profile is selected; the reader admits actual opened handles.
            string responseProfiles = evidenceSettings != null
                && evidenceSettings.EndsWith(RuntimeDeployment.EvidenceSettingsSuffix, StringComparison.Ordinal)
                ? evidenceSettings.Substring(0, evidenceSettings.Length - RuntimeDeployment.EvidenceSettingsSuffix.Length)
                    + RuntimeDeployment.ResponseProfilesSuffix : null;

            return new RuntimeDeployment(dataRoot, dataRootPath, publicationRoot, operatorStageRoot,
                workerExclusionDirectory, encoderExclusionDirectory, runtimeExecutable,
                browserExecutable, evidenceSettings, responseProfiles);
        }

        //◆ Scope: Admit only the catalogue's optional configured Record root and required temporary output root.
        private static RuntimeDeployment ReadCatalogueDeployment(IStartupPaths paths)
        {
            bool dataRootConfigured = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable(RuntimeDeployment.DataRootSetting));
            string dataRootPath = RequirePath(paths, RuntimeDeployment.DataRootSetting, true, dataRootConfigured);
            StorageRoot dataRoot = dataRootPath == null ? null : new StorageRoot(dataRootPath);
            string operatorStageRoot = RequirePath(paths, RuntimeDeployment.OperatorStageRootSetting, true, true);
            string workerExclusionDirectory = dataRootPath == null ? null
                : dataRootPath + "\\" + RuntimeDeployment.WorkerExclusionFolderName;
            return new RuntimeDeployment(dataRoot, dataRootPath, null, operatorStageRoot,
                workerExclusionDirectory, null, null, null, null, null);
        }

        //◆ Duty:
        //◆   Actor:      Startup entry.
        //◆   Do:         Use the owned path mechanism to admit an existing canonical local path without installing,
        //◆               creating or repairing it.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Pass a cut with no effective limit.
        //◇   Because:    Deployment specifies no path-admission budget and MEGA016 excludes a clock read in this
        //◇               private helper.
        private static string RequirePath(IStartupPaths paths, string settingName, bool directory, bool required)
        {
            string raw = Environment.GetEnvironmentVariable(settingName);
            if (string.IsNullOrEmpty(raw))
            {
                if (required) throw new ArgumentException(settingName + " is missing");
                return null;
            }
            MonotonicCut cut = new MonotonicCut(0, TimeSpan.MaxValue);
            StartupPathAnswer answer = paths.Admit(raw, directory, cut, CancellationToken.None);
            if (!answer.Admitted)
            {
                if (required)
                    throw new ArgumentException(settingName + " is not an existing local physical path: " + answer.Reason);
                return null;
            }
            return answer.CanonicalPath;
        }

        //◆ Duty:
        //◆   Actor:      Startup entry.
        //◆   Do:         Refuse an admitted canonical root longer than its producing limit, counted without a
        //◆               trailing separator. Name the setting, the limit and the observed length, never the path.
        private static void RequireProducingLength(string settingName, string canonicalPath, int maximum,
            string purpose)
        {
            int length = canonicalPath.TrimEnd('\\').Length;
            if (length > maximum)
                throw new ArgumentException(settingName + " must be at most "
                    + maximum.ToString(CultureInfo.InvariantCulture) + " characters after normalization for "
                    + purpose + " (got " + length.ToString(CultureInfo.InvariantCulture) + ")");
        }

        //◆ Invariant:    Derive the worker image from this program's admitted deployment directory. Refuse an
        //◆               unadmitted deployment in modes that require a worker image.
        private static string RequireOwnImage(IStartupPaths paths, bool required)
        {
            StartupPathAnswer answer = paths.AdmitOwnDeployment(new MonotonicCut(0, TimeSpan.MaxValue),
                CancellationToken.None);
            if (!answer.Admitted)
            {
                if (required)
                    throw new ArgumentException("this program's own deployment directory is not an existing local "
                        + "physical path: " + answer.Reason);
                return null;
            }
            return answer.CanonicalPath.TrimEnd('\\') + "\\" + RuntimeDeployment.RuntimeImageName;
        }

        //◆ Invariant:    Resolve only this deployment's own editable evidence policy. Its absence refuses a mode that
        //◆               requires it. Entry supplies no file or fallback.
        private static string RequireOwnStageSettings(IStartupPaths paths, bool required)
        {
            StartupPathAnswer answer = paths.AdmitOwnStageSettings(new MonotonicCut(0, TimeSpan.MaxValue),
                CancellationToken.None);
            if (!answer.Admitted)
            {
                if (required)
                    throw new ArgumentException("this stage's own " + RuntimeDeployment.EvidenceSettingsSuffix
                        + " file is not an existing local physical file: " + answer.Reason);
                return null;
            }
            return answer.CanonicalPath;
        }

        //◆ Invariant:    An unavailable or unusable machine CommonApplicationData parent refuses startup without a
        //◆               per-user fallback.
        private static string RequireCommonApplicationData(IStartupPaths paths)
        {
            StartupPathAnswer answer = paths.AdmitCommonApplicationData(new MonotonicCut(0, TimeSpan.MaxValue),
                CancellationToken.None);
            if (!answer.Admitted)
                throw new ArgumentException("the machine CommonApplicationData folder is not an existing local "
                    + "physical path: " + answer.Reason);
            return answer.CanonicalPath;
        }

        //◆ Duty:
        //◆   Actor:      Live entry.
        //◆   Do:         Serve only the runner identified by the bootstrap PID, birth and credential digest. Keep the
        //◆               process alive until ProcessExit observes the server's closed admission, connection join and
        //◆               run retirement, then joins its siblings.
        //◆ BoundInference:
        //◆   From:       StartServing Refused or Unavailable.
        //◆   Warrants:   No peer was served within the exchange budget. Still join the constructed setup resources
        //◆               before exit 1.
        private static int RunLive(RuntimeInvocation invocation, RuntimeDeployment deployment, TimeProvider time,
            Guid clockContext, bool usePreciseUtc)
        {
            string endpoint = invocation.LiveBootstrap[LaunchBootstrap.ArgumentEndpoint];
            LiveRoot root = RuntimeHostComposition.CreateLive(deployment, endpoint, time, clockContext, usePreciseUtc);
            try
            {
                ProcessRef runner = new ProcessRef(
                    int.Parse(invocation.LiveBootstrap[LaunchBootstrap.ArgumentRunnerPid], CultureInfo.InvariantCulture),
                    new DateTimeOffset(long.Parse(
                        invocation.LiveBootstrap[LaunchBootstrap.ArgumentRunnerStartUtcTicks],
                        CultureInfo.InvariantCulture), TimeSpan.Zero),
                    new OwnedScope(endpoint, OwnedScopeKind.Execution));
                ServeAnswer serving = root.Server.StartServing(new ServeRequest(runner,
                    invocation.LiveBootstrap[LaunchBootstrap.ArgumentAuthenticationDigest]), CancellationToken.None);
                return serving == ServeAnswer.Serving ? 0 : 1;
            }
            finally { root.Exit.AwaitRetired(); }
        }

        //◆ Precondition: Admit ROOT using the same path owner as the configured origin. Compare canonical paths and
        //◆               return 2 before root construction if ROOT is not an existing local physical path or differs
        //◆               from that origin.
        //◆ Invariant:    IDLE_MS is the launch's own frozen value. Omission selects the operational default. Zero means
        //◆               census once more and stop.
        //◆ Duty:
        //◆   Actor:      Worker entry.
        //◆   Do:         Await retirement of all constructed owners. Confirmed shutdown failure yields 3. Otherwise
        //◆               unavailable work yields 1, and a drained or coalesced course yields 0.
        private static int RunWorker(RuntimeInvocation invocation, RuntimeDeployment deployment,
            IStartupPaths paths, TimeProvider time, Guid clockContext, bool usePreciseUtc)
        {
            StartupPathAnswer origin = paths.Admit(invocation.WorkerRootArgument, true,
                new MonotonicCut(0, TimeSpan.MaxValue), CancellationToken.None);
            if (!origin.Admitted || !string.Equals(origin.CanonicalPath, deployment.DataRootPath,
                StringComparison.OrdinalIgnoreCase))
                return RefusedExit;
            TimeSpan idleBound = invocation.WorkerIdleBound.HasValue
                ? invocation.WorkerIdleBound.Value
                : TimeSpan.FromSeconds(RuntimeDeployment.InitialWorkerIdleSeconds);
            WorkerRoot root = RuntimeHostComposition.CreateWorker(deployment,
                new ExecutionBinding(deployment.DataRoot, invocation.KickedExecution, invocation.KickedActivation),
                idleBound, time, clockContext, usePreciseUtc);
            WorkerDrain drained;
            bool retirementFailed;
            try { drained = root.Course.Drain(); }
            finally { retirementFailed = root.Exit.AwaitWorkerRetirementFailure(); }
            if (retirementFailed) return 3;
            return drained == WorkerDrain.Unavailable ? 1 : 0;
        }

        //◆ Duty:
        //◆   Actor:      Recovery entry.
        //◆   Do:         Kick only the exact requested execution. Omit an idle argument so the worker uses its
        //◆               documented default.
        //◆ BoundInference:
        //◆   From:       Exit 0 from the kick.
        //◆   Warrants:   One launch attempt was admitted or another worker already holds the work.
        //◆   LeavesOpen: Whether recovery, encoding, finalization or publication has completed.
        //◆ BoundInference:
        //◆   From:       Exit 2 from the kick.
        //◆   Warrants:   The exact request was refused.
        private static int RunRecovery(RuntimeInvocation invocation, RuntimeDeployment deployment, TimeProvider time,
            Guid clockContext, bool usePreciseUtc)
        {
            RecoveryRoot root = RuntimeHostComposition.CreateRecovery(deployment, time, clockContext, usePreciseUtc);
            try
            {
                KickAnswer answer = root.Kick.Kick(new KickRequest(new ExecutionBinding(deployment.DataRoot,
                    invocation.KickedExecution, invocation.KickedActivation), null));
                return answer.Status == KickStatus.Admitted || answer.Status == KickStatus.Busy ? 0 : RefusedExit;
            }
            finally { root.Exit.AwaitRetired(); }
        }

        //◆ Scope:
        //◆   Covers:     Read-only lookup, read, extraction and bounded rendering.
        //◆   Excludes:   Recovery, encoding or a producing clock.
        internal static int RunReview(RuntimeInvocation invocation, RuntimeDeployment deployment, TimeProvider time)
        {
            ReviewRoot root = invocation.Operator.View == ReviewView.Catalogue
                ? RuntimeHostComposition.CreateCatalogue(deployment, time) : RuntimeHostComposition.CreateReview(deployment, time);
            try
            {
                OperatorSelection selection = invocation.Operator;
                MonotonicCut readCut = new MonotonicCut(time.GetTimestamp(), deployment.ReadBudget);
                int exit;
                if (selection.View == ReviewView.Catalogue) exit = RunCatalogue(root, deployment, time, selection, readCut);
                else if (selection.View == ReviewView.Locate) exit = RunLocate(root, deployment, time, selection, readCut);
                else if (selection.View == ReviewView.Overview) exit = RunOverview(root, deployment, time, selection, readCut);
                else if (selection.View == ReviewView.Rows) exit = RunRows(root, deployment, time, selection, readCut);
                else if (selection.View == ReviewView.Series) exit = RunSeries(root, deployment, time, selection, readCut);
                else if (selection.View == ReviewView.Failures) exit = RunFailures(root, deployment, time, selection, readCut);
                else exit = RunEvidence(root, deployment, time, selection, readCut);
                return exit;
            }
            finally { root.Exit.AwaitRetired(); }
        }

        //◆ Invariant:    Start a fresh OutputBudget cut immediately before Begin, once the branch's source work has
        //◆               finished. It bounds rendering, readback and publication independently of the read cut and is
        //◆               never reused for a second attempt.
        internal static MonotonicCut OutputCut(RuntimeDeployment deployment, TimeProvider time)
        {
            return new MonotonicCut(time.GetTimestamp(), deployment.OutputBudget);
        }

        private static int RunCatalogue(ReviewRoot root, RuntimeDeployment deployment, TimeProvider time,
            OperatorSelection selection, MonotonicCut readCut)
        {
            var request = new TestCatalogueRequest(selection.HomesFile, selection.Home, selection.MaximumItems,
                selection.MaximumFiles, selection.MaximumBytes, readCut);
            TestCatalogueAnswer answer = root.Catalogue.Read(request, CancellationToken.None);
            int exit = answer.Status == CatalogueReadStatus.Established ? 0 : 2;
            root.Output.Begin(ViewName(selection.View), selection.Format, OutputCut(deployment, time), CancellationToken.None);
            root.Output.Catalogue(request, answer, exit);
            return FinishOutput(root, exit);
        }

        private static int RunLocate(ReviewRoot root, RuntimeDeployment deployment, TimeProvider time,
            OperatorSelection selection, MonotonicCut readCut)
        {
            ExecutionSelector selector = new ExecutionSelector(selection.ExecutionId, selection.ExternalReferences);
            LocateContinuation after = selection.After == null ? null
                : new LocateContinuation(selection.After.Substring(2), selection.After[0] == '1');
            LocateRequest request = new LocateRequest(deployment.DataRoot, selector, selection.MaximumItems,
                selection.MaximumBytes, after, readCut);
            LocateAnswer answer = root.Locate.LocateExecutions(request, CancellationToken.None);
            root.Output.Begin(ViewName(selection.View), selection.Format, OutputCut(deployment, time), CancellationToken.None);
            int exit = answer.Status == LocateStatus.Page || answer.Status == LocateStatus.Partial ? 0 : 2;
            root.Output.Locate(request, answer, exit);
            return FinishOutput(root, exit);
        }

        //◆ Duty:
        //◆   Actor:      Exact review and FinalWait.
        //◆   Do:         Resolve the requested execution and activation from their header at the physical DataRoot. Use
        //◆               the original binding, including for a copied source, and refuse a foreign match. Locate reads
        //◆               an exact execution ID's one folder through the same Record discovery.
        private static bool TryResolveBinding(ReviewRoot root, RuntimeDeployment deployment, string executionId,
            string activationId, MonotonicCut cut, out ExecutionBinding binding, out ActivationRead discovery)
        {
            binding = null;
            discovery = root.Record.DiscoverActivation(deployment.DataRoot, executionId, cut,
                CancellationToken.None);
            if (discovery.Status != RecordReadStatus.Read || discovery.Activation == null
                || discovery.Activation.Binding == null)
                return false;
            ExecutionBinding found = discovery.Activation.Binding;
            if (!string.Equals(found.ExecutionId, executionId, StringComparison.OrdinalIgnoreCase)
                || found.ActivationId != activationId)
            {
                discovery = new ActivationRead(RecordReadStatus.Refused, RecordFault.ForeignBinding, null, null);
                return false;
            }
            binding = found;
            return true;
        }

        private static ReviewFault DiscoveryFault(ActivationRead discovery)
        {
            return discovery.Fault == RecordFault.Corrupt ? ReviewFault.Corrupt : ReviewFault.Unknown;
        }

        private static string DiscoveryReason(ActivationRead discovery, string fallback)
        {
            if (discovery.UnsupportedFormat)
                return "the execution uses an unsupported Record format; use a fresh data root for this reader";
            return discovery.Fault == RecordFault.Corrupt ? "the execution record is damaged or unreadable" : fallback;
        }

        private static ReviewStatus ReviewStatusFor(RecordReadStatus status)
        {
            if (status == RecordReadStatus.Absent) return ReviewStatus.Absent;
            if (status == RecordReadStatus.Expired) return ReviewStatus.Expired;
            if (status == RecordReadStatus.Cancelled) return ReviewStatus.Cancelled;
            if (status == RecordReadStatus.Refused) return ReviewStatus.Refused;
            return ReviewStatus.Unavailable;
        }

        private static PayloadReadStatus PayloadStatusFor(RecordReadStatus status)
        {
            if (status == RecordReadStatus.Absent) return PayloadReadStatus.Absent;
            if (status == RecordReadStatus.Expired) return PayloadReadStatus.Expired;
            if (status == RecordReadStatus.Cancelled) return PayloadReadStatus.Cancelled;
            if (status == RecordReadStatus.Refused) return PayloadReadStatus.Refused;
            return PayloadReadStatus.Unavailable;
        }

        private static int RunOverview(ReviewRoot root, RuntimeDeployment deployment, TimeProvider time,
            OperatorSelection selection, MonotonicCut readCut)
        {
            ExecutionBinding binding;
            bool resolved = TryResolveBinding(root, deployment, selection.ExecutionId, selection.ActivationId,
                readCut, out binding, out ActivationRead discovery);
            if (!resolved)
            {
                ExecutionBinding requested = new ExecutionBinding(deployment.DataRoot, selection.ExecutionId, selection.ActivationId);
                ReviewAnswer unavailable = new ReviewAnswer(ReviewStatusFor(discovery.Status), DiscoveryFault(discovery),
                    DiscoveryReason(discovery, "the execution's original binding could not be discovered at the physical data root"), null,
                    null, null, false);
                root.Output.Begin(ViewName(selection.View), selection.Format, OutputCut(deployment, time),
                    CancellationToken.None);
                root.Output.Overview(new OpenReviewRequest(requested, readCut), unavailable, 2);
                return FinishOutput(root, 2);
            }
            OpenReviewRequest request = new OpenReviewRequest(binding, readCut);
            ReviewAnswer answer = root.Read.OpenReview(request, CancellationToken.None);
            root.Output.Begin(ViewName(selection.View), selection.Format, OutputCut(deployment, time), CancellationToken.None);
            int exit = answer.Status == ReviewStatus.Found || answer.Status == ReviewStatus.Partial ? 0 : 2;
            root.Output.Overview(request, answer, exit);
            return FinishOutput(root, exit);
        }

        private static int RunRows(ReviewRoot root, RuntimeDeployment deployment, TimeProvider time,
            OperatorSelection selection, MonotonicCut readCut)
        {
            ExecutionBinding binding;
            bool resolved = TryResolveBinding(root, deployment, selection.ExecutionId, selection.ActivationId,
                readCut, out binding, out ActivationRead discovery);
            if (!resolved)
            {
                ExecutionBinding requested = new ExecutionBinding(deployment.DataRoot, selection.ExecutionId, selection.ActivationId);
                ReviewSlice unavailable = new ReviewSlice(ReviewStatusFor(discovery.Status), DiscoveryFault(discovery),
                    DiscoveryReason(discovery, "the execution's original binding could not be discovered at the physical data root"), null,
                    selection.Filter, default, default, default, default, default, 0, null);
                root.Output.Begin(ViewName(selection.View), selection.Format, OutputCut(deployment, time),
                    CancellationToken.None);
                root.Output.Rows(new ReadReviewRequest(requested, selection.Filter, selection.MaximumItems,
                    selection.MaximumBytes, selection.After, readCut), unavailable, 2);
                return FinishOutput(root, 2);
            }
            ReadReviewRequest request = new ReadReviewRequest(binding, selection.Filter, selection.MaximumItems,
                selection.MaximumBytes, selection.After, readCut);
            ReviewSlice answer = root.Read.ReadReview(request, CancellationToken.None);
            root.Output.Begin(ViewName(selection.View), selection.Format, OutputCut(deployment, time), CancellationToken.None);
            int exit = answer.Status == ReviewStatus.Found || answer.Status == ReviewStatus.Partial ? 0 : 2;
            root.Output.Rows(request, answer, exit);
            return FinishOutput(root, exit);
        }

        //◆ BoundInference:
        //◆   From:       A refused source for Series or Failures.
        //◆   Warrants:   Refusal details remain and the answer establishes no partial page.
        private static int RunSeries(ReviewRoot root, RuntimeDeployment deployment, TimeProvider time,
            OperatorSelection selection, MonotonicCut readCut)
        {
            ExecutionBinding binding;
            bool resolved = TryResolveBinding(root, deployment, selection.ExecutionId, selection.ActivationId,
                readCut, out binding, out ActivationRead discovery);
            ExecutionBinding requested = resolved ? binding
                : new ExecutionBinding(deployment.DataRoot, selection.ExecutionId, selection.ActivationId);
            ReviewAnswer overview = resolved
                ? root.Read.OpenReview(new OpenReviewRequest(binding, readCut), CancellationToken.None) : null;
            ReviewSource source = overview?.Overview?.Source;
            if (source == null)
            {
                ReviewStatus status = overview?.Status ?? ReviewStatusFor(discovery.Status);
                SeriesAnswer unavailable = new SeriesAnswer(
                    status == ReviewStatus.Partial ? ReviewStatus.Unavailable : status,
                    overview?.Fault ?? DiscoveryFault(discovery),
                    overview == null ? DiscoveryReason(discovery, "the execution's source could not be established") : overview.Reason,
                    null, default, default, null);
                root.Output.Begin(ViewName(selection.View), selection.Format, OutputCut(deployment, time),
                    CancellationToken.None);
                root.Output.Series(new ReadSeriesRequest(requested, null, selection.MaximumItems, selection.MaximumBytes,
                    selection.After, readCut), unavailable, 2);
                return FinishOutput(root, 2);
            }
            ReadSeriesRequest request = new ReadSeriesRequest(binding, source, selection.MaximumItems,
                selection.MaximumBytes, selection.After, readCut);
            SeriesAnswer answer = root.Read.ReadSeries(request, CancellationToken.None);
            root.Output.Begin(ViewName(selection.View), selection.Format, OutputCut(deployment, time), CancellationToken.None);
            int exit = answer.Status == ReviewStatus.Found || answer.Status == ReviewStatus.Partial ? 0 : 2;
            root.Output.Series(request, answer, exit);
            return FinishOutput(root, exit);
        }

        private static int RunFailures(ReviewRoot root, RuntimeDeployment deployment, TimeProvider time,
            OperatorSelection selection, MonotonicCut readCut)
        {
            ExecutionBinding binding;
            bool resolved = TryResolveBinding(root, deployment, selection.ExecutionId, selection.ActivationId,
                readCut, out binding, out ActivationRead discovery);
            ExecutionBinding requested = resolved ? binding
                : new ExecutionBinding(deployment.DataRoot, selection.ExecutionId, selection.ActivationId);
            ReviewAnswer overview = resolved
                ? root.Read.OpenReview(new OpenReviewRequest(binding, readCut), CancellationToken.None) : null;
            ReviewSource source = overview?.Overview?.Source;
            if (source == null)
            {
                ReviewStatus status = overview?.Status ?? ReviewStatusFor(discovery.Status);
                ReviewFailureItemsPage unavailable = new ReviewFailureItemsPage(
                    status == ReviewStatus.Partial ? ReviewStatus.Unavailable : status,
                    overview?.Fault ?? DiscoveryFault(discovery),
                    overview == null ? DiscoveryReason(discovery, "the execution's source could not be established") : overview.Reason,
                    null, null, default, null);
                root.Output.Begin(ViewName(selection.View), selection.Format, OutputCut(deployment, time),
                    CancellationToken.None);
                root.Output.Failures(new ReadReviewFailureItemsRequest(requested, null, selection.MaximumItems,
                    selection.MaximumBytes, selection.After, readCut), unavailable, 2);
                return FinishOutput(root, 2);
            }
            ReadReviewFailureItemsRequest request = new ReadReviewFailureItemsRequest(binding, source,
                selection.MaximumItems, selection.MaximumBytes, selection.After, readCut);
            ReviewFailureItemsPage answer = root.Read.ReadFailureItems(request, CancellationToken.None);
            root.Output.Begin(ViewName(selection.View), selection.Format, OutputCut(deployment, time), CancellationToken.None);
            int exit = answer.Status == ReviewStatus.Found || answer.Status == ReviewStatus.Partial ? 0 : 2;
            root.Output.Failures(request, answer, exit);
            return FinishOutput(root, exit);
        }

        private static int RunEvidence(ReviewRoot root, RuntimeDeployment deployment, TimeProvider time,
            OperatorSelection selection, MonotonicCut readCut)
        {
            ExecutionBinding binding;
            bool resolved = TryResolveBinding(root, deployment, selection.ExecutionId, selection.ActivationId,
                readCut, out binding, out ActivationRead discovery);
            if (!resolved)
            {
                ExecutionBinding requested = new ExecutionBinding(deployment.DataRoot, selection.ExecutionId, selection.ActivationId);
                ArtifactReference requestedArtifact = new ArtifactReference(requested, selection.ArtifactRole,
                    selection.ArtifactIdentity, selection.Representation, selection.QualificationRule, selection.Content);
                ReviewEvidenceAnswer unavailable = new ReviewEvidenceAnswer(PayloadStatusFor(discovery.Status),
                    DiscoveryFault(discovery), default, null, selection.Offset, null,
                    DiscoveryReason(discovery, "the execution's original binding could not be discovered at the physical data root"));
                root.Output.Begin(ViewName(selection.View), selection.Format, OutputCut(deployment, time),
                    CancellationToken.None);
                root.Output.Evidence(new ReviewEvidenceRequest(requestedArtifact, selection.Offset,
                    selection.MaximumBytes, readCut), unavailable, selection.OutputPath, null, 2);
                return FinishOutput(root, 2);
            }
            ContentBinding content = selection.Content;
            ArtifactReference artifact = new ArtifactReference(binding, selection.ArtifactRole, selection.ArtifactIdentity,
                selection.Representation, selection.QualificationRule, content);
            ReviewEvidenceRequest request = new ReviewEvidenceRequest(artifact, selection.Offset, selection.MaximumBytes, readCut);
            ReviewEvidenceAnswer answer = root.Read.ReadEvidence(request, CancellationToken.None);
            MonotonicCut outputCut = OutputCut(deployment, time);
            root.Output.Begin(ViewName(selection.View), selection.Format, outputCut, CancellationToken.None);
            int exit = answer.Status == PayloadReadStatus.Read ? 0 : 2;
            OutputWriteStatus? written = null;
            if (exit == 0 && selection.OutputPath != null)
            {
                OutputWriteStatus status = root.OutputFile.CreateNew(DirectoryOf(selection.OutputPath),
                    FileNameOf(selection.OutputPath), answer.Bytes, outputCut, CancellationToken.None);
                written = status;
                if (status != OutputWriteStatus.Written) exit = 2;
            }
            root.Output.Evidence(request, answer, selection.OutputPath, written, exit);
            return FinishOutput(root, exit);
        }

        //◆ Duty:
        //◆   Actor:      Review entry.
        //◆   Do:         Publish once after Complete reports Verified. Return output-failure exit 2 on an unverified
        //◆               stage or failed or partial Publish, and name that failure on one bounded stderr line as
        //◆               Contract.Format___OfflineReviewJson.md requires. Publish a verified failure document through
        //◆               the same path, silently.
        private static int FinishOutput(ReviewRoot root, int exit)
        {
            long length;
            string digest;
            OutputStageStatus completed = root.Output.Complete(out length, out digest);
            if (completed != OutputStageStatus.Verified) return Refuse(OutputRefused, StageFailure(completed));
            OutputPublishStatus published = root.Output.Publish();
            if (published != OutputPublishStatus.Published) return Refuse(OutputRefused, PublishFailure);
            return exit;
        }

        //◆ Invariant:    Each unverified-stage answer keeps its own fixed reason. No byte reaches stdout for an
        //◆               unverified stage, so these reasons stay distinct from a publication's possible prefix.
        private static string StageFailure(OutputStageStatus completed)
        {
            if (completed == OutputStageStatus.Refused)
                return "the rendered document exceeded this command's output bound";
            if (completed == OutputStageStatus.Expired)
                return "the output budget ended before the document was verified";
            if (completed == OutputStageStatus.Cancelled)
                return "output was withdrawn before the document was verified";
            return "the output stage could not be opened, written or verified";
        }

        private static string ViewName(ReviewView view)
        {
            if (view == ReviewView.Locate) return "locate";
            if (view == ReviewView.Overview) return "overview";
            if (view == ReviewView.Rows) return "rows";
            if (view == ReviewView.Series) return "series";
            if (view == ReviewView.Failures) return "failures";
            if (view == ReviewView.Evidence) return "evidence";
            if (view == ReviewView.Catalogue) return "catalogue";
            throw new ArgumentException("unknown review view");
        }

        //◆ Duty:
        //◆   Actor:      Final wait entry.
        //◆   Do:         Use the composed read-only review stage, then stream the one verified report through
        //◆               PublishFile. Never write it to stdout.
        internal static int RunFinalWait(RuntimeInvocation invocation, RuntimeDeployment deployment, TimeProvider time)
        {
            ReviewRoot root = RuntimeHostComposition.CreateReview(deployment, time);
            try
            {
                //◇ JustifyNonobviousChoice:
                //◇   Choice:     Use the requested binding when discovery cannot establish the original.
                //◇   Because:    Wait owns the absent or foreign readiness classification.
                ExecutionBinding[] selectionArray = new ExecutionBinding[invocation.WaitSelection.Length];
                for (int at = 0; at < selectionArray.Length; at++)
                {
                    RequestedExecution requested = invocation.WaitSelection[at];
                    ExecutionBinding resolved;
                    bool found = TryResolveBinding(root, deployment, requested.ExecutionId, requested.ActivationId,
                        new MonotonicCut(time.GetTimestamp(), deployment.ReadBudget), out resolved, out _);
                    selectionArray[at] = found ? resolved
                        : new ExecutionBinding(deployment.DataRoot, requested.ExecutionId, requested.ActivationId);
                }
                FinalWaitRequest request = new FinalWaitRequest(ImmutableArray.Create(selectionArray),
                    invocation.WaitBudget, invocation.WaitPoll);
                //◆ Invariant:    WaitBudget and WaitPoll bound waiting. Start the output cut separately just before
                //◆               Begin.
                FinalWaitAnswer answer = root.Wait.Wait(request, CancellationToken.None);
                MonotonicCut outputCut = OutputCut(deployment, time);
                root.Output.Begin("final-wait", OutputFormat.Text, outputCut, CancellationToken.None);
                root.Output.FinalWait(request, answer);
                long length;
                string digest;
                OutputStageStatus completed = root.Output.Complete(out length, out digest);
                if (completed != OutputStageStatus.Verified) return 2;
                OutputWriteStatus status = root.Output.PublishFile(DirectoryOf(invocation.ReportFile),
                    FileNameOf(invocation.ReportFile));
                if (status != OutputWriteStatus.Written) return 2;
                return (int)answer.Exit;
            }
            finally { root.Exit.AwaitRetired(); }
        }

        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Keep the backslash of a drive-root parent.
        //◇   Because:    Without it, Path.Combine resolves a drive-relative output path.
        private static string DirectoryOf(string path)
        {
            int last = LastSeparator(path);
            if (last < 0) return path;
            int length = IsDriveSpecifier(path, last) ? last + 1 : last;
            return SubstringManual(path, 0, length);
        }

        private static string FileNameOf(string path)
        {
            int last = LastSeparator(path);
            return last < 0 ? path : SubstringManual(path, last + 1, path.Length - last - 1);
        }

        private static bool IsDriveSpecifier(string path, int length)
        {
            return length == 2 && IsDriveLetter(path[0]) && path[1] == ':';
        }

        private static bool IsDriveLetter(char c)
        {
            return (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z');
        }

        private static int LastSeparator(string path)
        {
            int last = -1;
            for (int at = 0; at < path.Length; at++)
                if (path[at] == '\\' || path[at] == '/') last = at;
            return last;
        }

        private static string SubstringManual(string text, int start, int length)
        {
            char[] chars = new char[length];
            for (int at = 0; at < length; at++) chars[at] = text[start + at];
            return new string(chars);
        }
    }
}
