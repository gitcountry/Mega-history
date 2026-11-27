//◆ Scope: Own one isolated Record root, its courses, readers and raw files through confirmed cleanup.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Threading;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecution.Keeps_ExecutionFacts.Appends_ExecutionRecord;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecution.Keeps_ExecutionFacts.Appends_ExecutionRecord
{
    internal sealed class RecordCourseArrangement : IDisposable
    {
        private readonly List<IRecordControl> _courses = new List<IRecordControl>();
        private readonly List<ICommandFactReader> _commandReaders = new List<ICommandFactReader>();
        private readonly List<IEvidenceFactReader> _evidenceReaders = new List<IEvidenceFactReader>();
        private readonly List<IRecordFile> _files = new List<IRecordFile>();
        private readonly string _base;
        private bool _retainOwnedInputs;

        internal RecordCourseArrangement(string caseName)
        {
            _base = Path.Combine(Path.GetTempPath(), "mi31-record", caseName + "-" + Token());
            RootPath = Path.Combine(_base, "origin");
            Directory.CreateDirectory(RootPath);
            Root = new StorageRoot(RootPath);
            ExecutionId = "exec-" + Token();
            Binding = new ExecutionBinding(Root, ExecutionId, "activation-" + Token());
        }

        internal string RootPath { get; }
        internal StorageRoot Root { get; }
        internal string ExecutionId { get; }
        internal ExecutionBinding Binding { get; }
        //◆ Invariant:    The row limit admits the fixture's ordinary facts and gives larger rows a reachable capacity
        //◆               boundary.
        internal long MaximumRowBytes { get { return 256 * 1024; } }
        internal TimeProvider Clock { get { return TimeProvider.System; } }

        internal string CommandsPath { get { return Path.Combine(RootPath, ExecutionId, "commands.mrf"); } }
        internal string EvidencePath { get { return Path.Combine(RootPath, ExecutionId, "evidence.mrf"); } }

        internal string OwnedRoot { get { return _base; } }

        //◆ Duty:
        //◆   Actor:      The case.
        //◆   Do:         Request diagnostic retention when it observes a failure the arrangement cannot see.
        internal void RetainOwnedInputs() { _retainOwnedInputs = true; }

        //◆ Duty:
        //◆   Actor:      The arrangement.
        //◆   Do:         Run the case body and then dispose. On a body failure retain the owned Record bytes, and
        //◆               report the body failure together with a cleanup failure rather than letting either
        //◆               replace the other.
        //◇ JustifyNonobviousChoice:
        //◇   Choice:     Rethrow the body failure unchanged when cleanup did confirm.
        //◇   Because:    Combining unconditionally would bury every ordinary assertion failure in this lane one
        //◇               level deeper, while the hazard is only the double failure.
        internal void Run(Action body)
        {
            try { body(); }
            catch (Exception primary)
            {
                RetainOwnedInputs();
                try { Dispose(); }
                catch (Exception cleanup)
                {
                    throw new AggregateException("the case failed and its owned cleanup was not confirmed; its "
                        + "owned inputs are retained at " + _base, primary, cleanup);
                }
                throw;
            }
            Dispose();
        }

        internal FileStream HoldAppendRange(RecordStream stream, long end, long length)
        {
            string path = stream == RecordStream.Commands ? CommandsPath : EvidencePath;
            var reader = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            try
            {
                reader.Lock(end, length);
                return reader;
            }
            catch
            {
                reader.Dispose();
                throw;
            }
        }

        internal MonotonicCut Cut() { return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.FromMinutes(2)); }

        //◆ Invariant:    A zero cut lapses on its first observation without waiting for real time.
        internal MonotonicCut Lapsed() { return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.Zero); }

        internal void Course(out IRecordControl control, out IRecordCommands commands, out IRecordRead read)
        {
            IRecordCapture capture;
            Course(out control, out commands, out capture, out read);
        }

        internal void Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
            out IRecordRead read)
        {
            IRecordWork work;
            Course(out control, out commands, out capture, out work, out read);
        }

        internal void Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
            out IRecordWork work, out IRecordRead read)
        {
            UnitFactory.Create(Clock, MaximumRowBytes, out control, out commands, out capture, out work, out read);
            _courses.Add(control);
        }

        //◆ Scope:        Place the instrumented file port in the same position as the real RecordFiles owner.
        internal void InstrumentedCourse(RecordFilePorts ports, out IRecordControl control,
            out IRecordCommands commands, out IRecordRead read)
        {
            IRecordCapture capture;
            InstrumentedCourse(ports, out control, out commands, out capture, out read);
        }

        internal void InstrumentedCourse(RecordFilePorts ports, out IRecordControl control,
            out IRecordCommands commands, out IRecordCapture capture, out IRecordRead read)
        {
            IRecordWork work;
            InstrumentedCourse(ports, out control, out commands, out capture, out work, out read);
        }

        internal void InstrumentedCourse(RecordFilePorts ports, out IRecordControl control,
            out IRecordCommands commands, out IRecordCapture capture, out IRecordWork work, out IRecordRead read)
        {
            var course = new ExecutionFactRecord(ports, new RecordCourseState(), Clock, MaximumRowBytes);
            control = course;
            commands = course;
            capture = course;
            work = course;
            read = course;
            _courses.Add(control);
        }

        //◆ Duty:
        //◆   Actor:      The arrangement.
        //◆   Do:         Retain every opened reader and observe its actual close during cleanup, including failed
        //◆               cases.
        internal void Retain(IRecordFile file)
        {
            if (file != null) _files.Add(file);
        }

        internal ICommandFactReader Retain(ICommandFactReader reader)
        {
            if (reader != null) _commandReaders.Add(reader);
            return reader;
        }

        internal IEvidenceFactReader Retain(IEvidenceFactReader reader)
        {
            if (reader != null) _evidenceReaders.Add(reader);
            return reader;
        }

        //◆ Invariant:    Copy accepted bytes to an isolated physical root without rewriting the persisted origin
        //◆               binding.
        internal StorageRoot CopiedRoot(string label, bool includeEvidence)
        {
            string copy = Path.Combine(_base, "copy-" + label);
            string folder = Path.Combine(copy, ExecutionId);
            Directory.CreateDirectory(folder);
            File.Copy(CommandsPath, Path.Combine(folder, "commands.mrf"));
            if (includeEvidence) File.Copy(EvidencePath, Path.Combine(folder, "evidence.mrf"));
            return new StorageRoot(copy);
        }

        //◆ Invariant:    The stage path is named without creating it so a successful copy must establish its own files.
        internal StorageRoot StageRoot(string label)
        {
            return new StorageRoot(Path.Combine(_base, "stage-" + label));
        }

        internal string StagedPath(StorageRoot stage, string fileName)
        {
            return Path.Combine(stage.Identity, ExecutionId, fileName);
        }

        internal string CopiedEvidencePath(StorageRoot copied)
        {
            return Path.Combine(copied.Identity, ExecutionId, "evidence.mrf");
        }

        //◆ Invariant:    Vary activation while holding physical root and execution ID fixed for the foreign-binding
        //◆               control.
        internal ExecutionBinding ForeignActivationBinding()
        {
            return new ExecutionBinding(Root, ExecutionId, "activation-" + Token());
        }

        //◆ Invariant:    Place an ordinary file where the execution directory belongs to reach native directory
        //◆               creation failure.
        internal ExecutionBinding BlockedFolderBinding(string label)
        {
            string root = Path.Combine(_base, "blocked-" + label);
            Directory.CreateDirectory(root);
            File.WriteAllBytes(Path.Combine(root, ExecutionId.ToLowerInvariant()), new byte[] { 1 });
            return new ExecutionBinding(new StorageRoot(root), ExecutionId, Binding.ActivationId);
        }

        //◆ Invariant:    Occupy the exact Evidence file path with a directory while leaving Commands available.
        internal void BlockThisExecutionsEvidenceFilePath()
        {
            Directory.CreateDirectory(EvidencePath);
        }

        internal ExecutionBinding SiblingBinding()
        {
            return new ExecutionBinding(Root, "exec-" + Token(), "activation-" + Token());
        }

        internal ActivationSnapshot Activation(string meaningDigest, TimeSpan failureTail = default)
        {
            var obligations = ImmutableArray.Create(
                new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null),
                new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional,
                    TriggerClass.BlockingFailure));
            var terms = new PolicyTerms(EvidenceSettingsSchema.Current, obligations,
                new CaptureTerms(TimeSpan.FromMilliseconds(250), 1280, 720, 70, 400000L, TimeSpan.FromSeconds(10),
                    TimeSpan.FromSeconds(90), 400, 50, 9000, 4000000000L, 0L, TimeSpan.FromSeconds(5), 64,
                    failureTail),
                new VideoSpecification(1280, 720, 4, 1200000, 300000000L),
                new AdmissionTerms(55, 85, "mega-video", TimeSpan.FromSeconds(30)));
            return new ActivationSnapshot(Binding, "invocation-1",
                new ExternalReferences("run-7", "SuiteA.PageB", "attempt-2"),
                new LifecycleSettings(TimeSpan.FromMinutes(20), false, 3, true),
                new FrozenPolicyResolution(FrozenPolicyKind.Resolved, "policy-digest-1", terms,
                    InvalidSettingsReason.None),
                new DeadlineCoordinates(880000000L, "clock-domain-1", TimeSpan.FromMinutes(20)),
                new ParticipantIdentity(4120, Moment(11), "runtime-host"),
                new ParticipantIdentity(915, Moment(3), "runner"),
                Observed(12345678L), 1L, meaningDigest);
        }

        internal CommandAdmission Admission(string admissionId, long sequence, string target, string word = "enter text")
        {
            var meaning = new ProtectedCommandMeaning("authored-" + admissionId, 14, CommandIntent.EnterText,
                word, target, "group-A", "session-1", "input-digest-9", WaitIntent.NotAWait, "LoginPage",
                ImmutableArray.Create("field-one", null, ""), null, TimeSpan.FromSeconds(30), "authored",
                new BrowserReadSelection(BrowserReadKind.TableRow, "Id", "row-3",
                    ImmutableArray.Create("Id", "Name")));
            return new CommandAdmission(new CommandReference(ExecutionId, admissionId, sequence), meaning,
                EffectiveClassification.Blocking, Observed(22345678L), 4L);
        }

        internal CommandAdmission ObservingAdmission(string admissionId, long sequence, string target,
            string attributeName)
        {
            var meaning = new ProtectedCommandMeaning("authored-" + admissionId, 15,
                CommandIntent.ObserveValue, "ObserveValue", target, "group-A", "session-1", "input-digest-9",
                WaitIntent.NotAWait, "LoginPage", ImmutableArray.Create("ObserveValue", target, attributeName),
                null, TimeSpan.FromSeconds(30), "authored",
                new BrowserReadSelection(BrowserReadKind.Attribute, null, null, ImmutableArray<string>.Empty,
                    attributeName), true);
            return new CommandAdmission(new CommandReference(ExecutionId, admissionId, sequence), meaning,
                EffectiveClassification.ContinuationPermitted, Observed(22345679L), 4L);
        }

        internal CommandAdmission VerifyingAdmission(string admissionId, long sequence, string target,
            string attributeName, MatchRule match, bool negated)
        {
            var meaning = new ProtectedCommandMeaning("authored-" + admissionId, 16,
                CommandIntent.VerifyProperty, "VerifyProperty", target, "group-A", "session-1", "input-digest-9",
                WaitIntent.NotAWait, "LoginPage",
                ImmutableArray.Create("VerifyProperty", target, attributeName), null, TimeSpan.FromSeconds(30),
                "authored",
                new BrowserReadSelection(BrowserReadKind.Attribute, null, null, ImmutableArray<string>.Empty,
                    attributeName), true, match, negated);
            return new CommandAdmission(new CommandReference(ExecutionId, admissionId, sequence), meaning,
                EffectiveClassification.ContinuationPermitted, Observed(22345680L), 4L);
        }

        //◆ Invariant:    The pattern vector aligns with expected values. Raw authored cells also contain the command
        //◆               and target.
        internal CommandAdmission PatterningAdmission(string admissionId, long sequence, string target,
            string attributeName, string pattern)
        {
            var meaning = new ProtectedCommandMeaning("authored-" + admissionId, 18,
                CommandIntent.VerifyProperty, "VerifyProperty", target, "group-A", "session-1", "input-digest-9",
                WaitIntent.NotAWait, "LoginPage",
                ImmutableArray.Create("VerifyProperty", target, attributeName, "Matches", pattern), null,
                TimeSpan.FromSeconds(30), "authored",
                new BrowserReadSelection(BrowserReadKind.Attribute, null, null, ImmutableArray<string>.Empty,
                    attributeName), true, MatchRule.OrdinalEquals, false, ImmutableArray.Create(true));
            return new CommandAdmission(new CommandReference(ExecutionId, admissionId, sequence), meaning,
                EffectiveClassification.ContinuationPermitted, Observed(22345682L), 4L);
        }

        //◆ Invariant:    The text-probe fixture supplies both sides explicitly, independently of the older layout
        //◆               controls.
        internal CommandAdmission ProbingAdmission(string admissionId, long sequence, string target,
            BrowserReadKind kind, string probeValue, string probeText)
        {
            var meaning = new ProtectedCommandMeaning("authored-" + admissionId, 17,
                CommandIntent.VerifyProperty, "VerifyProperty", target, "group-A", "session-1", "input-digest-9",
                WaitIntent.NotAWait, "LoginPage",
                ImmutableArray.Create("VerifyProperty", target, kind.ToString(), probeValue, probeText), null,
                TimeSpan.FromSeconds(30), "authored",
                new BrowserReadSelection(kind, null, null, ImmutableArray<string>.Empty, null, probeValue,
                    probeText));
            return new CommandAdmission(new CommandReference(ExecutionId, admissionId, sequence), meaning,
                EffectiveClassification.ContinuationPermitted, Observed(22345681L), 4L);
        }

        internal CommandAdmission CollectingAdmission(string admissionId, long sequence, string target,
            BrowserReadSelection selection)
        {
            var meaning = new ProtectedCommandMeaning("authored-" + admissionId, 18,
                CommandIntent.VerifyCollection, "VerifyCollectionByKeyElement", target, "group-A", "session-1",
                "input-digest-9", WaitIntent.NotAWait, "LoginPage",
                ImmutableArray.Create("VerifyCollectionByKeyElement", target, "Id", "text=\"Ada\"", "Name", "Ada"),
                null, TimeSpan.FromSeconds(30), "authored", selection);
            return new CommandAdmission(new CommandReference(ExecutionId, admissionId, sequence), meaning,
                EffectiveClassification.ContinuationPermitted, Observed(22345682L), 4L);
        }

        internal CommandAdmission DeclaringAdmission(string admissionId, long sequence, string target,
            ExpectedRequest declared, CommandIntent intent = CommandIntent.ActivateTarget)
        {
            var meaning = new ProtectedCommandMeaning("authored-" + admissionId, 19, intent, "ActivateTarget",
                target, "group-A", "session-1", "input-digest-9", WaitIntent.NotAWait, "LoginPage",
                ImmutableArray.Create("ActivateTarget", target, "expectRequest", "POST",
                    "http://127.0.0.1:4100/api/save", "201", "1500"),
                null, TimeSpan.FromSeconds(30), "authored", BrowserReadSelection.None,
                expectedRequest: declared);
            return new CommandAdmission(new CommandReference(ExecutionId, admissionId, sequence), meaning,
                EffectiveClassification.Blocking, Observed(22345683L), 4L);
        }

        internal CommandAdmission CheckingAdmission(string admissionId, long sequence, string path,
            CommandIntent intent = CommandIntent.CheckHttpStatus)
        {
            var meaning = new ProtectedCommandMeaning("authored-" + admissionId, 21, intent, "CheckHttpStatus", path,
                "group-A", "session-1", "input-digest-9", WaitIntent.NotAWait, "LoginPage",
                ImmutableArray.Create("CheckHttpStatus", path, "200"), null, TimeSpan.FromSeconds(30), "authored",
                BrowserReadSelection.None);
            return new CommandAdmission(new CommandReference(ExecutionId, admissionId, sequence), meaning,
                EffectiveClassification.ContinuationPermitted, Observed(22345684L), 4L);
        }

        internal OperationBinding Operation(string target)
        {
            return new OperationBinding(Binding, CommandIntent.EnterText, "session-1", target, "input-digest-9");
        }

        internal ObjectiveResult Succeeded(string providerCode)
        {
            var cells = ImmutableArray.Create(
                new ComparisonCell(3, "Name", "expected-name", Disposition.Observed, "observed-name", "equals", true));
            var details = ImmutableArray.Create(new CommandDetail("detail-1", null, "verify", Disposition.Observed,
                Observed(32345678L), cells));
            var diagnostics = ImmutableArray.Create(new ResultDiagnostic("console", "a warning line", 17,
                Observed(32345679L)));
            var polls = ImmutableArray.Create(new ResultPoll(0, false, Observed(32345680L)),
                new ResultPoll(1, true, Observed(32345681L)));
            var observations = new CommandObservations(providerCode, details, diagnostics,
                DiagnosticsCollection.Observed, polls, new ObservedSession("session-1", 2), Observed(32345670L), true,
                true, TimeSpan.FromMilliseconds(1234), Observed(32345682L));
            return new ObjectiveResult(ObjectiveResultKind.Succeeded, observations);
        }

        internal ObjectiveResult LocallyFailed(string message)
        {
            var diagnostics = ImmutableArray.Create(new ResultDiagnostic("validation", message, 0,
                Observed(42345670L)));
            var observations = new CommandObservations(null, ImmutableArray.Create(new CommandDetail[0]), diagnostics,
                DiagnosticsCollection.NotApplicable, ImmutableArray.Create(new ResultPoll[0]), null, null, false,
                false, null, Observed(42345671L));
            return new ObjectiveResult(ObjectiveResultKind.Failed, observations);
        }

        internal ObjectiveResult ReadOnlySucceeded(string providerCode)
        {
            var cells = ImmutableArray.Create(
                new ComparisonCell(1, "Status", "Active", Disposition.Observed, "Active", "equals", true),
                new ComparisonCell(2, "Owner", "ops", Disposition.Observed, "ops", "equals", true));
            var details = ImmutableArray.Create(new CommandDetail("verify-1", null, "verifyCollection",
                Disposition.Observed, Observed(52345670L), cells));
            var polls = ImmutableArray.Create(new ResultPoll(0, false, Observed(52345671L)),
                new ResultPoll(1, false, Observed(52345672L)),
                new ResultPoll(2, true, Observed(52345673L)));
            var observations = new CommandObservations(providerCode, details,
                ImmutableArray.Create(new ResultDiagnostic[0]), DiagnosticsCollection.Observed, polls,
                new ObservedSession("session-1", 2), Observed(52345669L), false, true,
                TimeSpan.FromMilliseconds(860), Observed(52345674L));
            return new ObjectiveResult(ObjectiveResultKind.Succeeded, observations);
        }

        internal CommandObservations LostObservations(string providerCode)
        {
            var polls = ImmutableArray.Create(new ResultPoll(0, false, Observed(62345670L)));
            return new CommandObservations(providerCode, ImmutableArray.Create(new CommandDetail[0]),
                ImmutableArray.Create(new ResultDiagnostic("transport", "no reply observed", 0, Observed(62345671L))),
                DiagnosticsCollection.Interrupted, polls, new ObservedSession("session-1", 2), Observed(62345669L),
                true, false, null, Observed(62345672L));
        }

        internal LifecycleFact Lifecycle(string identity, LifecycleFactKind kind, CommandReference command)
        {
            return new LifecycleFact(identity, kind, BoundaryKind.RuntimeHost,
                BoundaryObservationKind.ProcessExitObserved, ObservedEffect.Observed,
                TerminalDeliveryStanding.Delivered, "participant-3", new ParticipantIdentity(7731, Moment(9),
                    "runtime-host"), command, Observed(72345670L), Observed(72345669L), Observed(72345668L),
                OwnClosureScope.Execution, new ObservedSession("session-1", 2), new ObservedSession("session-1", 2),
                6L);
        }

        //◆ Invariant:    Use explicit nonzero observer-wide totals and acting gauge so persisted coverage cannot pass
        //◆               by defaulting them.
        internal UnassignedDiagnostics Unassigned(string identity, string message)
        {
            return Unassigned(identity, message, 57L, 3L, 1536L, true, 2);
        }

        internal UnassignedDiagnostics Unassigned(string identity, string message, long received, long dropped,
            long droppedBytes, bool countsExact, int callbacksActing)
        {
            return new UnassignedDiagnostics(identity, new ObservedSession("session-1", 3),
                ImmutableArray.Create(new ResultDiagnostic("console", message, 42, Observed(82345670L))),
                DiagnosticsCollection.Observed, received, dropped, droppedBytes, countsExact, callbacksActing,
                Observed(82345671L));
        }

        //◆ Invariant:    An attached observer can record an established zero-event batch.
        internal UnassignedDiagnostics UnassignedCoverageOnly(string identity, long received, long dropped,
            long droppedBytes, bool countsExact, int callbacksActing)
        {
            return new UnassignedDiagnostics(identity, null, default(ImmutableArray<ResultDiagnostic>),
                DiagnosticsCollection.Observed, received, dropped, droppedBytes, countsExact, callbacksActing,
                Observed(82345672L));
        }

        internal HandoffFact Handoff(string identity, RecordPrefix evidence, RecordFault evidenceFault)
        {
            var capture = new CaptureClosure("capture-1", 4L, Observed(92345669L), CaptureClosureReason.Ended,
                ImmutableArray.Create("window-1", "window-2"), ImmutableArray.Create("still-1"),
                ImmutableArray.Create(new string[0]));
            return Handoff(identity, evidence, evidenceFault, capture, 7731, Observed(92345670L));
        }

        internal HandoffFact Handoff(string identity, RecordPrefix evidence, RecordFault evidenceFault,
            CaptureClosure capture, int hostPid, ObservationTime observed)
        {
            return new HandoffFact(identity, new TerminalBasis(BasisKind.Command, "adm-30"), ObservedEffect.Observed,
                TerminalDeliveryStanding.Delivered, capture, evidence, evidenceFault,
                new ParticipantIdentity(hostPid, Moment(9), "runtime-host"), observed);
        }

        internal ResourceSample Sample(string tickId, double cpuPercent)
        {
            var own = ImmutableArray.Create(
                new ProcessResources(new ParticipantIdentity(4120, Moment(11), "runtime-host"),
                    new Measured<double>(Disposition.Observed, 12.5),
                    new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromMilliseconds(2345)),
                    new Measured<long>(Disposition.Observed, 734003200L),
                    new Measured<long>(Disposition.Observed, 51200L),
                    new Measured<long>(Disposition.Unavailable, -7L)),
                new ProcessResources(new ParticipantIdentity(915, Moment(3), "runner"),
                    new Measured<double>(Disposition.Absent, -273.5),
                    new Measured<TimeSpan>(Disposition.Absent, TimeSpan.FromTicks(-99L)),
                    new Measured<long>(Disposition.Observed, 10485760L),
                    new Measured<long>(Disposition.Unavailable, -13L),
                    new Measured<long>(Disposition.Unavailable, -17L)));
            return new ResourceSample(tickId,
                new Measured<double>(Disposition.Observed, cpuPercent),
                new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromMilliseconds(8750)),
                new Measured<TimeSpan>(Disposition.Observed, TimeSpan.FromMilliseconds(32000)),
                new Measured<long>(Disposition.Observed, 6442450944L),
                new Measured<long>(Disposition.Observed, 2147483648L),
                new Measured<long>(Disposition.Unavailable, -1L),
                own, Observed(102345670L));
        }

        //◆ Invariant:    Use a real required resource gap with an explicit typed origin or unestablished origin chosen
        //◆               by the case.
        internal GapFact Gap(string identity, GapKind kind, string reason, CommandReference command,
            EvidenceSourceKind? origin = EvidenceSourceKind.ResourceSeries)
        {
            return new GapFact(identity, "ResourceSeries", origin, kind, reason,
                command, "window-3",
                new MissingExtent(Observed(112345670L), Observed(112345680L), "the sampler did not run"),
                new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null),
                Observed(112345690L));
        }

        internal string FrameDigest(string identity)
        {
            return identity + "-0123456789abcdef0123456789abcdef0123456789abcdef";
        }

        internal FrameReference Frame(string identity, long sequence)
        {
            return new FrameReference(identity, "frames/" + identity + ".jpg",
                new ContentBinding(40960L + sequence, FrameDigest(identity)),
                new ObservedSession("session-1", 2), Observed(122345670L + sequence),
                Observed(122345600L + sequence),
                sequence % 2 == 0 ? FrameRepresentation.Observed : FrameRepresentation.Held, sequence);
        }

        internal WindowFact Window(string windowId, CommandReference command, int frameCount)
        {
            return Window(windowId, command, frameCount, null);
        }

        internal WindowFact Window(string windowId, CommandReference command, int frameCount,
            string lifecycleFactIdentity)
        {
            var frames = new FrameReference[frameCount];
            for (int i = 0; i < frameCount; i++)
                frames[i] = Frame(windowId + "-f" + i.ToString(), (long)i);
            var missing = ImmutableArray.Create(
                new MissingExtent(Observed(132345670L), Observed(132345680L), "the provider dropped this interval"),
                new MissingExtent(Observed(132345690L), Observed(132345700L), "the encoder was not yet ready"));
            return new WindowFact(windowId, command, TriggerClass.BlockingFailure,
                new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional,
                    TriggerClass.BlockingFailure),
                "profile-digest-7", Observed(142345670L), Observed(142345680L), true, Observed(142345675L),
                ImmutableArray.Create(frames), missing, lifecycleFactIdentity);
        }

        internal StillFact Still(string stillId, CommandReference command)
        {
            return new StillFact(stillId, command,
                new EvidenceObligation(EvidenceSourceKind.VerificationStills, EvidenceRequirement.Required, null),
                Frame(stillId + "-frame", 1L));
        }

        internal CaptureClosure Closure(string identity, ImmutableArray<string> windowIds,
            ImmutableArray<string> stillIds, ImmutableArray<string> gapIds)
        {
            return new CaptureClosure(identity, 9L, Observed(152345670L), CaptureClosureReason.Ended, windowIds,
                stillIds, gapIds);
        }

        internal VideoJob Job(string jobId, ImmutableArray<string> windowIds, long firstTick, long lastTick)
        {
            return new VideoJob(jobId, "profile-digest-7", "clock-domain-1", firstTick, lastTick, windowIds);
        }

        //◆ Invariant:    Keep observation time fixed so distinct progress follows changed fields rather than
        //◆               timestamps.
        internal JobProgress Progress(string jobId, string attemptId, JobStanding standing, string reason,
            QualifiedArtifact output)
        {
            return new JobProgress(jobId, attemptId, standing,
                new ParticipantIdentity(5150, Moment(7), "video-worker"),
                new ParticipantIdentity(6271, Moment(5), "encoder"), reason, output, Observed(172345670L));
        }

        internal QualifiedArtifact Artifact(string artifactId, string jobId, CommandReference command)
        {
            return new QualifiedArtifact(artifactId, jobId, command, "mp4-h264", "qualification-rule-7",
                "media/" + artifactId + ".mp4", new ContentBinding(9437184L, FrameDigest(artifactId)),
                "source-digest-3", Observed(182345670L));
        }

        internal FinalizedFact Finalized(string identity, TerminalBasis terminal, RecordPrefix evidence,
            EvidenceCompleteness completeness)
        {
            return new FinalizedFact(identity, terminal, evidence, completeness, ObservedEffect.Observed,
                Observed(212345670L));
        }

        internal PublicationFact Publication(string identity, RecordPrefix commands, RecordPrefix evidence,
            PublicationScope scope, PublicationStanding standing, string reason)
        {
            return new PublicationFact(identity, commands, evidence, scope,
                scope == PublicationScope.Local ? Path.Combine(RootPath, "local-" + identity)
                    : "\\\\share\\mega\\" + identity,
                standing, reason, Observed(222345670L));
        }

        internal InputAbsence Absence(string frameId, string completedJobId, Disposition absence, string reason)
        {
            return new InputAbsence(frameId, "frames/" + frameId + ".jpg", completedJobId, absence, reason,
                Observed(192345670L));
        }

        internal ObservationTime Observed(long tick)
        {
            return new ObservationTime("clock-domain-1", true, tick, tick + 5, Disposition.Observed, Moment(21),
                Moment(22), TimeShape.Point, TimeSpan.FromMilliseconds(1));
        }

        internal DateTimeOffset Moment(int hour)
        {
            return new DateTimeOffset(2026, 10, 31, hour, 15, 0, 0, TimeSpan.FromHours(1));
        }

        //◆ Duty:
        //◆   Actor:      The arrangement.
        //◆   Do:         Close every retained reader and course, observe the answers, and remove only the owned root
        //◆               after confirmed cleanup.
        public void Dispose()
        {
            MonotonicCut cut = Cut();
            var failures = new List<string>();
            for (int index = _files.Count - 1; index >= 0; index--)
            {
                try
                {
                    ReaderCloseAnswer answer = _files[index].Close(cut, CancellationToken.None);
                    if (answer.Status == ReaderCloseStatus.Retired) _files.RemoveAt(index);
                    else failures.Add("record file close " + answer.Status + "/" + answer.Fault);
                }
                catch (Exception failure) { failures.Add("record file close failed: " + failure.ToString()); }
            }
            for (int index = _commandReaders.Count - 1; index >= 0; index--)
            {
                try
                {
                    ReaderCloseAnswer answer = _commandReaders[index].Close(cut, CancellationToken.None);
                    if (answer.Status == ReaderCloseStatus.Retired) _commandReaders.RemoveAt(index);
                    else failures.Add("command reader close " + answer.Status + "/" + answer.Fault);
                }
                catch (Exception failure) { failures.Add("command reader close failed: " + failure.ToString()); }
            }
            for (int index = _evidenceReaders.Count - 1; index >= 0; index--)
            {
                try
                {
                    ReaderCloseAnswer answer = _evidenceReaders[index].Close(cut, CancellationToken.None);
                    if (answer.Status == ReaderCloseStatus.Retired) _evidenceReaders.RemoveAt(index);
                    else failures.Add("evidence reader close " + answer.Status + "/" + answer.Fault);
                }
                catch (Exception failure) { failures.Add("evidence reader close failed: " + failure.ToString()); }
            }
            for (int index = _courses.Count - 1; index >= 0; index--)
            {
                try
                {
                    RecordCloseAnswer answer = _courses[index].Close(cut, CancellationToken.None);
                    if (answer.CommandsClosed && answer.EvidenceClosed) _courses.RemoveAt(index);
                    else failures.Add("course close commands=" + answer.CommandsClosed + " evidence="
                        + answer.EvidenceClosed + " fault=" + answer.Fault);
                }
                catch (Exception failure) { failures.Add("course close failed: " + failure.ToString()); }
            }
            //◆ Invariant:    Remove the owned root only after confirmed cleanup with no retention request. A failed
            //◆               case keeps the exact Record bytes its framing or durability failure needs.
            if (failures.Count == 0 && !_retainOwnedInputs)
            {
                try { Directory.Delete(_base, true); }
                catch (IOException failure)
                { failures.Add("owned root removal failed, retained at " + _base + ": " + failure.Message); }
                catch (UnauthorizedAccessException failure)
                { failures.Add("owned root removal failed, retained at " + _base + ": " + failure.Message); }
            }
            else if (failures.Count > 0) failures.Add("owned root retained for diagnosis at " + _base);
            if (failures.Count > 0)
                throw new InvalidOperationException("Owned record cleanup was not confirmed: "
                    + string.Join("; ", failures));
        }

        private static string Token() { return Guid.NewGuid().ToString("N"); }
    }
}
