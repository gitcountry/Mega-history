//◆ Select one runtime mode, read deployment and hand it to its exact composed root.
//◆ Best-known arts: composition root; explicit startup boundary.
//◇ Minimal sufficiency: one executable selects the required modes without another host service.
using System;
using System.Globalization;
using System.Threading;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Controls_LiveExecution;
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Settles_ExecutionObligations;
using Mega.TestExecution.Observes_HostMachine;
using Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples;
using Mega.TestExecutionEvidence.Encodes_EvidenceVideos;
using Mega.TestExecutionEvidence.Qualifies_EvidenceBytes;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;
using Mega.TestExecutionReview.Serves_ReviewReads;
using Mega.TestRunnerIntegration.Connects_FitSharpToRuntime;
using Mega.BrowserAutomation.Operates_BrowserSessions;
namespace Mega.TestExecution.Runs_RuntimeCommands
{
    internal static class RuntimeCommandEntry
    {
        //◆ Exit codes mirror COMMAND-LINE.md: 2 is every refusal before root/native admission.
        private const int RefusedExit = 2;

        //◆ Main selects TimeProvider.System once; malformed startup refuses before native admission or root
        //◆ construction.
        private static int Main(string[] arguments)
        {
            return Run(arguments, TimeProvider.System);
        }

        //◆ A producing mode acquires its clock namespace once through the native source, never from configuration.
        internal static int Run(string[] arguments, TimeProvider time)
        {
            RuntimeInvocation invocation;
            try { invocation = RuntimeArguments.Parse(arguments); }
            catch (ArgumentException) { return RefusedExit; }

            IStartupPaths paths = RuntimeHostComposition.CreateStartupPaths(time);
            RuntimeDeployment deployment;
            try { deployment = ReadDeployment(invocation.Mode, paths); }
            catch (ArgumentException) { return RefusedExit; }

            switch (invocation.Mode)
            {
                case RuntimeMode.Live:
                    return RunLive(invocation, deployment, time, RuntimeHostComposition.CreateClockContextSource().Acquire());
                case RuntimeMode.SharedWorker:
                    return RunWorker(invocation, deployment, paths, time,
                        RuntimeHostComposition.CreateClockContextSource().Acquire());
                case RuntimeMode.Recovery:
                    return RunRecovery(invocation, deployment, time, RuntimeHostComposition.CreateClockContextSource().Acquire());
                case RuntimeMode.Review:
                    return RunReview(invocation, deployment, time);
                case RuntimeMode.FinalWait:
                    return RunFinalWait(invocation, deployment, time);
                default:
                    return RefusedExit;
            }
        }

        //◆ Reads the selected mode's own required settings (COMMAND-LINE.md Deployment table) once; a field
        //◆ unused by this mode is read if present but never required and never defaulted into invented policy.
        private static RuntimeDeployment ReadDeployment(RuntimeMode mode, IStartupPaths paths)
        {
            bool live = mode == RuntimeMode.Live;
            bool recovery = mode == RuntimeMode.Recovery;
            bool sharedWorker = mode == RuntimeMode.SharedWorker;
            bool producing = live || recovery || sharedWorker;
            bool review = mode == RuntimeMode.Review;
            bool finalWait = mode == RuntimeMode.FinalWait;
            bool reviewOrWait = review || finalWait;

            string dataRootPath = RequirePath(paths, RuntimeDeployment.DataRootSetting, true, true);
            StorageRoot dataRoot = new StorageRoot(dataRootPath);
            string publicationRoot = RequirePath(paths, RuntimeDeployment.PublicationRootSetting, true, producing);
            if (producing && publicationRoot != null
                && string.Equals(publicationRoot, dataRootPath, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException(RuntimeDeployment.PublicationRootSetting + " must be distinct from "
                    + RuntimeDeployment.DataRootSetting);
            //◆ The standard process TEMP, never PublicationRoot (which stays optional for the read modes and is
            //◆ never written under) and never a new MEGA_* setting; already owned by the launcher environment,
            //◆ just validated like any other path. Every mode needs it: the read modes stage operator output
            //◆ there and Live parents its browser profiles there.
            string operatorStageRoot = RequirePath(paths, RuntimeDeployment.OperatorStageRootSetting, true, true);
            //◆ Both exclusion namespaces are derived, never configured: the worker's from the canonical
            //◆ DataRoot so every process of one DataRoot meets the same path, the encoder's from the standard
            //◆ machine CommonApplicationData so its machine-wide default scope is preserved. Only the
            //◆ already-admitted parents are validated here; each owning Mechanism does its own directory/open,
            //◆ and a physically unwritable namespace is that owner's Unavailable, never a silent fallback.
            string workerExclusionDirectory = dataRootPath + "\\" + RuntimeDeployment.WorkerExclusionFolderName;
            string encoderExclusionDirectory = producing
                ? RequireCommonApplicationData(paths) + "\\" + RuntimeDeployment.EncoderExclusionFolderName
                : null;

            string runtimeExecutable = RequireOwnImage(paths, live || recovery);
            string browserExecutable = RequirePath(paths, RuntimeDeployment.BrowserExecutableSetting, false, live);
            string evidenceSettings = RequirePath(paths, RuntimeDeployment.EvidenceSettingsSetting, false, live);

            int viewportWidth = RequirePositiveInt32(RuntimeDeployment.ViewportWidthSetting, live);
            int viewportHeight = RequirePositiveInt32(RuntimeDeployment.ViewportHeightSetting, live);
            int frameBytes = RequirePositiveInt32(RuntimeDeployment.MaximumFrameBytesSetting, live);
            if (live && (frameBytes < 1 || frameBytes > 65536))
                throw new ArgumentException(RuntimeDeployment.MaximumFrameBytesSetting + " must be 1..65536");

            TimeSpan exchangeBudget = RequireMilliseconds(RuntimeDeployment.ExchangeBudgetSetting, live);
            TimeSpan workerLaunchBudget = RequireMilliseconds(RuntimeDeployment.WorkerLaunchBudgetSetting, live || recovery);
            TimeSpan reconciliationBudget = RequireMilliseconds(RuntimeDeployment.ReconciliationBudgetSetting, sharedWorker);
            TimeSpan retirementBudget = RequireMilliseconds(RuntimeDeployment.RetirementBudgetSetting, true);
            TimeSpan readBudget = RequireMilliseconds(RuntimeDeployment.ReadBudgetSetting, review);
            TimeSpan outputBudget = RequireMilliseconds(RuntimeDeployment.OutputBudgetSetting, reviewOrWait);

            long maximumRowBytes = RequirePositive(RuntimeDeployment.MaximumRowBytesSetting, true);
            int maxConcurrentReads = RequirePositiveInt32(RuntimeDeployment.ReviewMaximumConcurrentReadsSetting, reviewOrWait);
            long foldRaw = ReadOptionalPositive(RuntimeDeployment.ReviewMaximumFoldEntriesSetting);
            int maxFoldEntries = foldRaw > 0 && foldRaw <= int.MaxValue ? (int)foldRaw : RuntimeDeployment.InitialReviewMaximumFoldEntries;
            int reviewPageItems = RequirePositiveInt32(RuntimeDeployment.ReviewPageItemsSetting, reviewOrWait);
            long reviewPageBytes = RequirePositive(RuntimeDeployment.ReviewPageBytesSetting, reviewOrWait);
            int sourcePageFacts = RequirePositiveInt32(RuntimeDeployment.ReviewSourcePageFactsSetting, reviewOrWait);
            long sourcePageBytes = RequirePositive(RuntimeDeployment.ReviewSourcePageBytesSetting, reviewOrWait);
            int dispatchWindowItems = RequirePositiveInt32(RuntimeDeployment.DispatchWindowItemsSetting, sharedWorker);
            int outputBufferBytes = RequirePositiveInt32(RuntimeDeployment.OutputBufferBytesSetting, reviewOrWait);
            long maximumOutputBytes = RequirePositive(RuntimeDeployment.MaximumOutputBytesSetting, reviewOrWait);

            ReviewReadLimits reviewLimits = new ReviewReadLimits(maxConcurrentReads, maxFoldEntries, reviewPageItems,
                reviewPageBytes, sourcePageFacts, sourcePageBytes);
            RuntimeResourceProfile resources = new RuntimeResourceProfile(maximumRowBytes, reviewLimits,
                dispatchWindowItems, outputBufferBytes, maximumOutputBytes);

            return new RuntimeDeployment(dataRoot, dataRootPath, publicationRoot, operatorStageRoot,
                workerExclusionDirectory, encoderExclusionDirectory, runtimeExecutable,
                browserExecutable, evidenceSettings, viewportWidth, viewportHeight, frameBytes, exchangeBudget,
                workerLaunchBudget, reconciliationBudget, retirementBudget, readBudget,
                outputBudget, resources);
        }

        //◆ Admits an existing local physical path, canonicalized once through the owned Mechanism; never creates,
        //◆ repairs or installs it (CONVENTIONS Admission).
        //◇ No deployment setting names a path-admission budget, so the cut carries no effective bound; a private
        //◇ helper cannot itself read the received clock (MEGA016 scopes that to a declared nonprivate operation).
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

        //◆ The image a worker of this program runs: this program's own file in its own admitted deployment
        //◆ directory, which no environment names. The port owns asking the platform where this program is; this
        //◆ derives only the fixed child. A mode that launches no worker keeps the same standing an absent
        //◆ configured image had, so an unadmitted deployment refuses only the modes that would run it.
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

        //◆ The machine CommonApplicationData parent, admitted through the port that owns asking the platform
        //◆ where it is; an unavailable or unusable answer refuses startup rather than falling back per user.
        private static string RequireCommonApplicationData(IStartupPaths paths)
        {
            StartupPathAnswer answer = paths.AdmitCommonApplicationData(new MonotonicCut(0, TimeSpan.MaxValue),
                CancellationToken.None);
            if (!answer.Admitted)
                throw new ArgumentException("the machine CommonApplicationData folder is not an existing local "
                    + "physical path: " + answer.Reason);
            return answer.CanonicalPath;
        }

        private static long RequirePositive(string settingName, bool required)
        {
            long value = ReadOptionalPositive(settingName);
            if (value <= 0)
            {
                if (required) throw new ArgumentException(settingName + " is missing or not a positive finite invariant decimal");
                return 0;
            }
            return value;
        }

        private static int RequirePositiveInt32(string settingName, bool required)
        {
            long value = RequirePositive(settingName, required);
            if (value <= int.MaxValue) return (int)value;
            if (required) throw new ArgumentException(settingName + " exceeds the supported Int32 range");
            return 0;
        }

        private static long ReadOptionalPositive(string settingName)
        {
            string raw = Environment.GetEnvironmentVariable(settingName);
            long value;
            if (string.IsNullOrEmpty(raw) || !long.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out value)
                || value <= 0)
                return 0;
            return value;
        }

        private static TimeSpan RequireMilliseconds(string settingName, bool required)
        {
            long milliseconds = RequirePositive(settingName, required);
            if (milliseconds <= long.MaxValue / TimeSpan.TicksPerMillisecond)
                return new TimeSpan(milliseconds * TimeSpan.TicksPerMillisecond);
            if (required) throw new ArgumentException(settingName + " overflows the supported duration range");
            return TimeSpan.Zero;
        }

        //◆ Serve exactly the runner that launched this host: its expected peer is that runner's own PID and
        //◆ birth from the bootstrap vector, and the credential is proved by the digest it also carries. There is
        //◆ no unauthenticated course and no stand-in principal: a peer that is not that exact process, or a
        //◆ credential that does not match, is refused by the transport and never served.
        //◆ StartServing returns once the authenticated connection is running, so the exit course below is what
        //◆ keeps this process alive: ProcessExit observes the server until its own admission closes and it has
        //◆ retired the run control and joined the connection itself, and only then joins the siblings.
        //◆ Refused or Unavailable means no peer was ever served within the exchange budget; that still joins the
        //◆ setup resources this root constructed before answering 1.
        private static int RunLive(RuntimeInvocation invocation, RuntimeDeployment deployment, TimeProvider time,
            Guid clockContext)
        {
            string endpoint = invocation.LiveBootstrap[LaunchBootstrap.ArgumentEndpoint];
            LiveRoot root = RuntimeHostComposition.CreateLive(deployment, endpoint, time, clockContext);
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

        //◆ ROOT must equal the configured canonical origin root before dispatch (COMMAND-LINE.md). It is
        //◆ admitted through the very port that canonicalized the configured root, so the comparison is canonical
        //◆ against canonical rather than raw text against a canonical path; a ROOT that is not an existing local
        //◆ physical path, or names a different root, refuses with exit 2 before any root is constructed. The
        //◆ argument never overrides the configured path: it is only ever compared with it.
        //◆ IDLE_MS is this launch's own frozen value; its absence selects the product's operational idle
        //◆ default, and a present zero means census once more and stop. It is not read from any setting.
        //◆ The paced loop itself belongs to the WorkerCourse Lifetime, because this kind may hold no
        //◆ asynchronous activity; this body makes one call and maps its answer. Unavailable and owed native
        //◆ custody are the two nonzero answers, and both are reported only after the exit course below joined
        //◆ every owner this root constructed, never instead of joining them.
        private static int RunWorker(RuntimeInvocation invocation, RuntimeDeployment deployment,
            IStartupPaths paths, TimeProvider time, Guid clockContext)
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
                idleBound, time, clockContext);
            WorkerDrain drained;
            bool retirementFailed;
            try { drained = root.Course.Drain(); }
            finally { retirementFailed = root.Exit.AwaitWorkerRetirementFailure(); }
            if (retirementFailed) return 3;
            return drained == WorkerDrain.Unavailable || drained == WorkerDrain.CustodyOwed ? 1 : 0;
        }

        //◆ One kick for the exact requested execution and nothing more: Admitted is one launch attempt, never a
        //◆ claim that anything was recovered, encoded, finalized or published, and Busy admits nothing at all.
        //◆ Exit 0 reports that this request was admitted or that another worker already holds the work; 2 reports
        //◆ a refused request. Readiness remains the observation route, not this answer.
        //◆ This mode freezes no per-execution idle linger: it resolves no evidence policy, and the requested
        //◆ execution's own frozen terms are not an input here, so the kick is given none and the worker it
        //◆ launches lingers for its documented operational default (COMMAND-LINE IDLE_MS). An omitted value is
        //◆ stated as one, never filled with a zero or another root's budget.
        private static int RunRecovery(RuntimeInvocation invocation, RuntimeDeployment deployment, TimeProvider time,
            Guid clockContext)
        {
            RecoveryRoot root = RuntimeHostComposition.CreateRecovery(deployment, time, clockContext);
            try
            {
                KickAnswer answer = root.Kick.Kick(new KickRequest(new ExecutionBinding(deployment.DataRoot,
                    invocation.KickedExecution, invocation.KickedActivation), null));
                return answer.Status == KickStatus.Admitted || answer.Status == KickStatus.Busy ? 0 : RefusedExit;
            }
            finally { root.Exit.AwaitRetired(); }
        }

        //◆ Read-only ReviewRoot lookup/read/extract and bounded rendering; no recovery, encoding or producing clock.
        internal static int RunReview(RuntimeInvocation invocation, RuntimeDeployment deployment, TimeProvider time)
        {
            ReviewRoot root = RuntimeHostComposition.CreateReview(deployment, time);
            try
            {
                OperatorSelection selection = invocation.Operator;
                MonotonicCut readCut = new MonotonicCut(time.GetTimestamp(), deployment.ReadBudget);
                int exit;
                if (selection.View == ReviewView.Locate) exit = RunLocate(root, deployment, time, selection, readCut);
                else if (selection.View == ReviewView.Overview) exit = RunOverview(root, deployment, time, selection, readCut);
                else if (selection.View == ReviewView.Rows) exit = RunRows(root, deployment, time, selection, readCut);
                else if (selection.View == ReviewView.Series) exit = RunSeries(root, deployment, time, selection, readCut);
                else if (selection.View == ReviewView.Failures) exit = RunFailures(root, deployment, time, selection, readCut);
                else exit = RunEvidence(root, deployment, time, selection, readCut);
                return exit;
            }
            finally { root.Exit.AwaitRetired(); }
        }

        //◆ A fresh cut from deployment.OutputBudget, started just before Begin and never reused across a
        //◆ second attempt: the read cut bounds the read, this one bounds only render/readback/publish.
        internal static MonotonicCut OutputCut(RuntimeDeployment deployment, TimeProvider time)
        {
            return new MonotonicCut(time.GetTimestamp(), deployment.OutputBudget);
        }

        private static int RunLocate(ReviewRoot root, RuntimeDeployment deployment, TimeProvider time,
            OperatorSelection selection, MonotonicCut readCut)
        {
            ExecutionSelector selector = new ExecutionSelector(selection.ExecutionId, selection.ExternalReferences);
            //◆ Decode the admitted "1:"/"0:" + folder continuation verbatim; never force CleanSoFar.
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

        //◆ The one shared binding resolution for every exact-execution view and FinalWait: DiscoverActivation
        //◆ reads the execution's own header at the physical DataRoot and returns its real original binding,
        //◆ since a copied source's logical root is never the current physical path (COMMAND-LINE.md). Resolved
        //◆ only when that header actually names the requested execution and activation; a foreign match is
        //◆ refused, never silently served. Locate is unaffected: it scans by folder, never resolves one binding.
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
            root.Output.Begin(ViewName(selection.View), selection.Format, OutputCut(deployment, time), CancellationToken.None);
            if (!resolved)
            {
                ExecutionBinding requested = new ExecutionBinding(deployment.DataRoot, selection.ExecutionId, selection.ActivationId);
                ReviewAnswer unavailable = new ReviewAnswer(ReviewStatusFor(discovery.Status), DiscoveryFault(discovery),
                    DiscoveryReason(discovery, "the execution's original binding could not be discovered at the physical data root"), null,
                    null, null, false);
                root.Output.Overview(new OpenReviewRequest(requested, readCut), unavailable, 2);
                return FinishOutput(root, 2);
            }
            OpenReviewRequest request = new OpenReviewRequest(binding, readCut);
            ReviewAnswer answer = root.Read.OpenReview(request, CancellationToken.None);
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
            root.Output.Begin(ViewName(selection.View), selection.Format, OutputCut(deployment, time), CancellationToken.None);
            if (!resolved)
            {
                ExecutionBinding requested = new ExecutionBinding(deployment.DataRoot, selection.ExecutionId, selection.ActivationId);
                ReviewSlice unavailable = new ReviewSlice(ReviewStatusFor(discovery.Status), DiscoveryFault(discovery),
                    DiscoveryReason(discovery, "the execution's original binding could not be discovered at the physical data root"), null,
                    selection.Filter, default, default, default, default, default, 0, null);
                root.Output.Rows(new ReadReviewRequest(requested, selection.Filter, selection.MaximumItems,
                    selection.MaximumBytes, selection.After, readCut), unavailable, 2);
                return FinishOutput(root, 2);
            }
            ReadReviewRequest request = new ReadReviewRequest(binding, selection.Filter, selection.MaximumItems,
                selection.MaximumBytes, selection.After, readCut);
            ReviewSlice answer = root.Read.ReadReview(request, CancellationToken.None);
            int exit = answer.Status == ReviewStatus.Found || answer.Status == ReviewStatus.Partial ? 0 : 2;
            root.Output.Rows(request, answer, exit);
            return FinishOutput(root, exit);
        }

        //◆ Series and Failures preserve source refusal details; without a source there is no partial page.
        private static int RunSeries(ReviewRoot root, RuntimeDeployment deployment, TimeProvider time,
            OperatorSelection selection, MonotonicCut readCut)
        {
            ExecutionBinding binding;
            bool resolved = TryResolveBinding(root, deployment, selection.ExecutionId, selection.ActivationId,
                readCut, out binding, out ActivationRead discovery);
            root.Output.Begin(ViewName(selection.View), selection.Format, OutputCut(deployment, time), CancellationToken.None);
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
                root.Output.Series(new ReadSeriesRequest(requested, null, selection.MaximumItems, selection.MaximumBytes,
                    selection.After, readCut), unavailable, 2);
                return FinishOutput(root, 2);
            }
            ReadSeriesRequest request = new ReadSeriesRequest(binding, source, selection.MaximumItems,
                selection.MaximumBytes, selection.After, readCut);
            SeriesAnswer answer = root.Read.ReadSeries(request, CancellationToken.None);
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
            root.Output.Begin(ViewName(selection.View), selection.Format, OutputCut(deployment, time), CancellationToken.None);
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
                root.Output.Failures(new ReadReviewFailureItemsRequest(requested, null, selection.MaximumItems,
                    selection.MaximumBytes, selection.After, readCut), unavailable, 2);
                return FinishOutput(root, 2);
            }
            ReadReviewFailureItemsRequest request = new ReadReviewFailureItemsRequest(binding, source,
                selection.MaximumItems, selection.MaximumBytes, selection.After, readCut);
            ReviewFailureItemsPage answer = root.Read.ReadFailureItems(request, CancellationToken.None);
            int exit = answer.Status == ReviewStatus.Found || answer.Status == ReviewStatus.Partial ? 0 : 2;
            root.Output.Failures(request, answer, exit);
            return FinishOutput(root, exit);
        }

        private static int RunEvidence(ReviewRoot root, RuntimeDeployment deployment, TimeProvider time,
            OperatorSelection selection, MonotonicCut readCut)
        {
            MonotonicCut outputCut = OutputCut(deployment, time);
            ExecutionBinding binding;
            bool resolved = TryResolveBinding(root, deployment, selection.ExecutionId, selection.ActivationId,
                readCut, out binding, out ActivationRead discovery);
            root.Output.Begin(ViewName(selection.View), selection.Format, outputCut, CancellationToken.None);
            if (!resolved)
            {
                ExecutionBinding requested = new ExecutionBinding(deployment.DataRoot, selection.ExecutionId, selection.ActivationId);
                ArtifactReference requestedArtifact = new ArtifactReference(requested, selection.ArtifactRole,
                    selection.ArtifactIdentity, selection.Representation, selection.QualificationRule, selection.Content);
                ReviewEvidenceAnswer unavailable = new ReviewEvidenceAnswer(PayloadStatusFor(discovery.Status),
                    DiscoveryFault(discovery), default, null, selection.Offset, null,
                    DiscoveryReason(discovery, "the execution's original binding could not be discovered at the physical data root"));
                root.Output.Evidence(new ReviewEvidenceRequest(requestedArtifact, selection.Offset,
                    selection.MaximumBytes, readCut), unavailable, selection.OutputPath, null, 2);
                return FinishOutput(root, 2);
            }
            ContentBinding content = selection.Content;
            ArtifactReference artifact = new ArtifactReference(binding, selection.ArtifactRole, selection.ArtifactIdentity,
                selection.Representation, selection.QualificationRule, content);
            ReviewEvidenceRequest request = new ReviewEvidenceRequest(artifact, selection.Offset, selection.MaximumBytes, readCut);
            ReviewEvidenceAnswer answer = root.Read.ReadEvidence(request, CancellationToken.None);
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

        //◆ Publish only once Complete actually reports Verified, and only once; an unverified stage or a
        //◆  failed/partial Publish becomes the process's own output-failure exit, never a silently successful 0,
        //◆  and is never retried with a second document. A rendered failure answer (exit already 2 from the
        //◆  content itself) still completes and publishes normally: that honest failure document is real output.
        private static int FinishOutput(ReviewRoot root, int exit)
        {
            long length;
            string digest;
            OutputStageStatus completed = root.Output.Complete(out length, out digest);
            if (completed != OutputStageStatus.Verified) return 2;
            OutputPublishStatus published = root.Output.Publish();
            if (published != OutputPublishStatus.Published) return 2;
            return exit;
        }

        private static string ViewName(ReviewView view)
        {
            if (view == ReviewView.Locate) return "locate";
            if (view == ReviewView.Overview) return "overview";
            if (view == ReviewView.Rows) return "rows";
            if (view == ReviewView.Series) return "series";
            if (view == ReviewView.Failures) return "failures";
            return "evidence";
        }

        //◆ Final wait is read-only like Review: it joins the same composed ReviewRoot, renders through the
        //◆ same Begin/FinalWait/Complete sequence as every other view, then streams that one verified stage
        //◆ to the operator's own report file through PublishFile; never stdout, never a second formatter.
        internal static int RunFinalWait(RuntimeInvocation invocation, RuntimeDeployment deployment, TimeProvider time)
        {
            ReviewRoot root = RuntimeHostComposition.CreateReview(deployment, time);
            try
            {
                //◆ Resolve each entry's real original binding the same way Review does; an entry that cannot be
                //◆ discovered keeps its naive binding, since Wait's own per-entry readiness classification
                //◆ already types an absent or foreign activation and Entry never duplicates that here.
                ExecutionBinding[] selectionArray = new ExecutionBinding[invocation.WaitSelection.Length];
                for (int at = 0; at < selectionArray.Length; at++)
                {
                    RequestedExecution requested = invocation.WaitSelection[at];
                    ExecutionBinding resolved;
                    bool found = TryResolveBinding(root, deployment, requested.ExecutionId, requested.ActivationId,
                        OutputCut(deployment, time), out resolved, out _);
                    selectionArray[at] = found ? resolved
                        : new ExecutionBinding(deployment.DataRoot, requested.ExecutionId, requested.ActivationId);
                }
                FinalWaitRequest request = new FinalWaitRequest(ImmutableArray.Create(selectionArray),
                    invocation.WaitBudget, invocation.WaitPoll);
                //◆ The wait itself is bounded by WaitBudget/WaitPoll only; the output cut starts fresh from
                //◆ OutputBudget just before Begin so waiting time is never charged against render/publish.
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

        //◆ Parse the parent without filesystem calls. A drive-root parent keeps its backslash ("C:\", never "C:").
        //◇ Path.Combine treats "C:" as drive-relative and can redirect output to that drive's current directory.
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
