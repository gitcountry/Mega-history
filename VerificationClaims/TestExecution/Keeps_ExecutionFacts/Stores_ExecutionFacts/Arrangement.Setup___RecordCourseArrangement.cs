//◆ Owns one isolated record storage root, the courses and readers opened on it, and their confirmed cleanup.
//◆ Best-known arts: per-case resource isolation; owner-driven cleanup; product-aware value arrangement.
//◇ Minimal sufficiency: one owned base directory plus plain value builders replace a shared fixture or byte donor.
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
using Mega.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.Tests.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts
{
    //◆ Each instance owns a private base directory beneath the process temporary root and a fresh execution identity,
    //◆  so concurrent cases never share a base directory, a file or an execution. Copied read roots live inside that
    //◆  same base directory, so one removal cleans the whole case.
    internal sealed class RecordCourseArrangement : IDisposable
    {
        private readonly List<IRecordControl> _courses = new List<IRecordControl>();
        private readonly List<ICommandFactReader> _commandReaders = new List<ICommandFactReader>();
        private readonly List<IEvidenceFactReader> _evidenceReaders = new List<IEvidenceFactReader>();
        private readonly string _base;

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
        //◆ Large enough for the whole activation and result rows this arrangement authors, and small enough that a
        //◆  declared length beyond it is refused before allocation.
        internal long MaximumRowBytes { get { return 256 * 1024; } }
        internal TimeProvider Clock { get { return TimeProvider.System; } }

        internal string CommandsPath { get { return Path.Combine(RootPath, ExecutionId, "commands.mrf"); } }
        internal string EvidencePath { get { return Path.Combine(RootPath, ExecutionId, "evidence.mrf"); } }

        //◆ A live operation cut with ample room; a case that needs a lapsed cut uses Lapsed instead.
        internal MonotonicCut Cut() { return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.FromMinutes(2)); }

        //◆ A zero bound is lapsed from its first reading, which establishes the elapsed-first boundary positively
        //◆  rather than by waiting on a clock.
        internal MonotonicCut Lapsed() { return new MonotonicCut(Clock.GetTimestamp(), TimeSpan.Zero); }

        //◆ One independent course over the same root, composed exactly as this unit's own factory composes it.
        internal void Course(out IRecordControl control, out IRecordCommands commands, out IRecordRead read)
        {
            IRecordCapture capture;
            Course(out control, out commands, out capture, out read);
        }

        //◆ The same course with its capture port, for a case that records Evidence facts.
        internal void Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
            out IRecordRead read)
        {
            IRecordWork work;
            Course(out control, out commands, out capture, out work, out read);
        }

        //◆ The same course with its work port, for a case that records background observations.
        internal void Course(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
            out IRecordWork work, out IRecordRead read)
        {
            UnitFactory.Create(Clock, MaximumRowBytes, out control, out commands, out capture, out work, out read);
            _courses.Add(control);
        }

        //◆ The same course with the supplied ports in the position this unit's own composition gives RecordFiles, by
        //◆  ordinary constructor composition through the unit's own generated test friendship.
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

        //◆ The same instrumented course with its work port, for a case that stages a source copy.
        internal void InstrumentedCourse(RecordFilePorts ports, out IRecordControl control,
            out IRecordCommands commands, out IRecordCapture capture, out IRecordWork work, out IRecordRead read)
        {
            var course = new ExecutionFactRecord(ports, new RecordRetirement(), new RecordCourseState(), Clock,
                MaximumRowBytes);
            control = course;
            commands = course;
            capture = course;
            work = course;
            read = course;
            _courses.Add(control);
        }

        //◆ Every reader a case opens is retained so cleanup can close it and observe that answer, even when the case
        //◆  failed before closing it itself.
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

        //◆ A fresh isolated physical read root holding a copy of this execution's accepted files. The copy keeps the
        //◆  original binding, so reading it exercises a copied source, and omitting or damaging one stream there never
        //◆  touches the origin.
        //◇ A copy establishes nothing about the original host's release; only the origin location can witness that.
        internal StorageRoot CopiedRoot(string label, bool includeEvidence)
        {
            string copy = Path.Combine(_base, "copy-" + label);
            string folder = Path.Combine(copy, ExecutionId);
            Directory.CreateDirectory(folder);
            File.Copy(CommandsPath, Path.Combine(folder, "commands.mrf"));
            if (includeEvidence) File.Copy(EvidencePath, Path.Combine(folder, "evidence.mrf"));
            return new StorageRoot(copy);
        }

        //◆ A caller-owned stage root inside this case's own base directory, deliberately NOT created here: a copy
        //◆  must make this binding's own folder and stream files itself, and nothing may be adopted from a root
        //◆  that was lying around.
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

        //◆ The same execution and root with a different activation identity, so an existing stream's own head frame
        //◆  disagrees with the binding a caller supplies.
        internal ExecutionBinding ForeignActivationBinding()
        {
            return new ExecutionBinding(Root, ExecutionId, "activation-" + Token());
        }

        //◆ A fresh isolated root where this execution's folder name is already taken by an ordinary file, so creating
        //◆  that folder fails as a genuine I/O failure and nothing about the supplied request is wrong.
        internal ExecutionBinding BlockedFolderBinding(string label)
        {
            string root = Path.Combine(_base, "blocked-" + label);
            Directory.CreateDirectory(root);
            File.WriteAllBytes(Path.Combine(root, ExecutionId.ToLowerInvariant()), new byte[] { 1 });
            return new ExecutionBinding(new StorageRoot(root), ExecutionId, Binding.ActivationId);
        }

        //◆ Take this execution's own Evidence file name with a directory, inside the execution folder both streams
        //◆  share. Only the Evidence path is affected: the Commands file beside it is untouched, so the stimulus can
        //◆  distinguish an Evidence fault from a fault of the whole execution. Blocking the shared parent instead
        //◆  would break both streams and would establish nothing about their independence.
        //◇ This is a real filesystem obstruction at a real path, not a controlled port answer.
        internal void BlockThisExecutionsEvidenceFilePath()
        {
            Directory.CreateDirectory(EvidencePath);
        }

        //◆ A second, different execution beneath the same root and in this same process, so a case can show one
        //◆  execution's Evidence fault leaves another execution's Evidence progress healthy.
        internal ExecutionBinding SiblingBinding()
        {
            return new ExecutionBinding(Root, "exec-" + Token(), "activation-" + Token());
        }

        internal ActivationSnapshot Activation(string meaningDigest)
        {
            var obligations = ImmutableArray.Create(
                new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null),
                new EvidenceObligation(EvidenceSourceKind.FailureVideo, EvidenceRequirement.Optional,
                    TriggerClass.BlockingFailure));
            var terms = new PolicyTerms(EvidenceSettingsSchema.Current, obligations,
                new CaptureTerms(TimeSpan.FromMilliseconds(250), 1280, 720, 70, 400000L, TimeSpan.FromSeconds(10),
                    TimeSpan.FromSeconds(90), 400, 50, 9000, 4000000000L, 0L, TimeSpan.FromSeconds(5), 64),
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

        internal CommandAdmission Admission(string admissionId, long sequence, string target)
        {
            var meaning = new ProtectedCommandMeaning("authored-" + admissionId, 14, CommandIntent.EnterText,
                "enter text", target, "group-A", "session-1", "input-digest-9", WaitIntent.NotAWait, "LoginPage",
                ImmutableArray.Create("field-one", null, ""), null, TimeSpan.FromSeconds(30), "authored",
                new BrowserReadSelection(BrowserReadKind.TableRow, "Id", "row-3",
                    ImmutableArray.Create("Id", "Name")));
            return new CommandAdmission(new CommandReference(ExecutionId, admissionId, sequence), meaning,
                EffectiveClassification.Blocking, Observed(22345678L), 4L);
        }

        //◆ One admitted pure read: the observing intent, the attribute kind with its own named attribute, and the
        //◆ frozen single-observation rule. Every field this admission carries beyond the one above is a field the
        //◆ current record format holds and no retained format does.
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

        //◆ One admitted property verification carrying all three verification inputs at nondefault values: the
        //◆ frozen single-observation rule, the named attribute it reads and the comparison and polarity that
        //◆ decide it. These are the fields only the current record format holds.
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

        //◆ One admitted property verification whose single expected value is a pattern. Its raw authored cells
        //◆ are the FIVE a real scalar row carries -- command, target, property, rule and the expected value --
        //◆ while the pattern vector has exactly ONE entry, because there is exactly one expected value. The two
        //◆ counts differ on purpose: a row whose raw cells happened to number the same as its expected values
        //◆ could not tell a vector sized from the wrong one apart.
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

        //◆ One admitted text probe: the probe kind and both of its sides, which only the current record format
        //◆ holds. The two sides differ from each other, and one carries an apostrophe and the other a
        //◆ non-breaking space, so a row that swapped, dropped, trimmed or folded either side could not read back
        //◆ as this one. It states no comparison of its own: a probe's expected result is not an authored value.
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

        //◆ A definite local failure decided before any provider was reached: no provider code, nothing observed and
        //◆  no polls, which is what a pre-dispatch refusal or a rejected authored setting truthfully looks like.
        internal ObjectiveResult LocallyFailed(string message)
        {
            var diagnostics = ImmutableArray.Create(new ResultDiagnostic("validation", message, 0,
                Observed(42345670L)));
            var observations = new CommandObservations(null, ImmutableArray.Create(new CommandDetail[0]), diagnostics,
                DiagnosticsCollection.NotApplicable, ImmutableArray.Create(new ResultPoll[0]), null, null, false,
                false, null, Observed(42345671L));
            return new ObjectiveResult(ObjectiveResultKind.Failed, observations);
        }

        //◆ A successful read-only verification: real provider reads and polls actually happened, and no
        //◆  state-changing effect was issued, so the work is observed while the attempt stays absent.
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

        //◆ Observations of work whose completion was never seen: the provider was reached and polled, and nothing
        //◆  says it finished, so CompletionObserved stays false and the elapsed span is absent.
        internal CommandObservations LostObservations(string providerCode)
        {
            var polls = ImmutableArray.Create(new ResultPoll(0, false, Observed(62345670L)));
            return new CommandObservations(providerCode, ImmutableArray.Create(new CommandDetail[0]),
                ImmutableArray.Create(new ResultDiagnostic("transport", "no reply observed", 0, Observed(62345671L))),
                DiagnosticsCollection.Interrupted, polls, new ObservedSession("session-1", 2), Observed(62345669L),
                true, false, null, Observed(62345672L));
        }

        //◆ A lifecycle fact with its typed process birth, session and own-closure context; an unknown part stays
        //◆  unknown rather than being filled in.
        internal LifecycleFact Lifecycle(string identity, LifecycleFactKind kind, CommandReference command)
        {
            return new LifecycleFact(identity, kind, BoundaryKind.RuntimeHost,
                BoundaryObservationKind.ProcessExitObserved, ObservedEffect.Observed,
                TerminalDeliveryStanding.Delivered, "participant-3", new ParticipantIdentity(7731, Moment(9),
                    "runtime-host"), command, Observed(72345670L), Observed(72345669L), Observed(72345668L),
                OwnClosureScope.Execution, new ObservedSession("session-1", 2), new ObservedSession("session-1", 2),
                6L);
        }

        //◆ A genuine, deliberately nonzero execution-wide coverage reading -- 57 received, 3 dropped, 1536
        //◆  bytes dropped, counted exactly, 2 callbacks still acting -- reused by every case that does not
        //◆  itself exercise these five fields. Never a disguised zero.
        internal UnassignedDiagnostics Unassigned(string identity, string message)
        {
            return Unassigned(identity, message, 57L, 3L, 1536L, true, 2);
        }

        //◆ The same batch with its own explicit observer-wide coverage reading, for a case that exercises
        //◆  these five fields directly.
        internal UnassignedDiagnostics Unassigned(string identity, string message, long received, long dropped,
            long droppedBytes, bool countsExact, int callbacksActing)
        {
            return new UnassignedDiagnostics(identity, new ObservedSession("session-1", 3),
                ImmutableArray.Create(new ResultDiagnostic("console", message, 42, Observed(82345670L))),
                DiagnosticsCollection.Observed, received, dropped, droppedBytes, countsExact, callbacksActing,
                Observed(82345671L));
        }

        //◆ A zero-event reading: the observer stayed attached and collecting (Observed), with no new console
        //◆  line and no recorded session this time, while its own coverage still reports real, durable totals.
        //◆  An empty batch is not an empty reading.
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
            return new HandoffFact(identity, new TerminalBasis(BasisKind.Command, "adm-30"), ObservedEffect.Observed,
                TerminalDeliveryStanding.Delivered, capture, evidence, evidenceFault,
                new ParticipantIdentity(7731, Moment(9), "runtime-host"), Observed(92345670L));
        }

        //◆ One observed resource tick with the whole disposition range present, and deliberately non-zero numbers
        //◆  beside the dispositions that say the reading is absent or unavailable. A reader that quietly zeroed an
        //◆  unknown quantity, or that derived the percentage from the busy and capacity spans, would be caught: all
        //◆  three are supplied independently here and all three must come back exactly as given.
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

        //◆ An observed degradation of the required resource series, with its own missing extent and the obligation it
        //◆  bears against. The command it names is supplied by the caller exactly as a producer would supply it,
        //◆  including a null one for activity nobody could attribute.
        //◆ origin defaults to the source this producer observes; a caller states another value, or an explicitly
        //◆  unestablished one, exactly as a producer that did not establish its source would.
        internal GapFact Gap(string identity, GapKind kind, string reason, CommandReference command,
            EvidenceSourceKind? origin = EvidenceSourceKind.ResourceSeries)
        {
            return new GapFact(identity, "ResourceSeries", origin, kind, reason,
                command, "window-3",
                new MissingExtent(Observed(112345670L), Observed(112345680L), "the sampler did not run"),
                new EvidenceObligation(EvidenceSourceKind.ResourceSeries, EvidenceRequirement.Required, null),
                Observed(112345690L));
        }

        //◆ A content digest of a realistic length, derived from the frame's own identity so each frame differs and a
        //◆  measured frame costs what a real one costs. Record never reads the bytes this binds, so the value only
        //◆  has to be exact through the roundtrip.
        internal string FrameDigest(string identity)
        {
            return identity + "-0123456789abcdef0123456789abcdef0123456789abcdef";
        }

        //◆ One promised frame whose every field differs per sequence, including an alternating representation, so a
        //◆  field dropped or shared between frames on the way through would be caught.
        internal FrameReference Frame(string identity, long sequence)
        {
            return new FrameReference(identity, "frames/" + identity + ".jpg",
                new ContentBinding(40960L + sequence, FrameDigest(identity)),
                new ObservedSession("session-1", 2), Observed(122345670L + sequence),
                Observed(122345600L + sequence),
                sequence % 2 == 0 ? FrameRepresentation.Observed : FrameRepresentation.Held, sequence);
        }

        //◆ A window promise with the given number of frames in the producer's own order, a clamped span, a mark and
        //◆  two declared missing extents. The frame set is exactly what the caller supplies: this arrangement forms
        //◆  no union and removes no duplicate, because Record must not either.
        internal WindowFact Window(string windowId, CommandReference command, int frameCount)
        {
            return Window(windowId, command, frameCount, null);
        }

        //◆ The same window promise with a lifecycle cause reference, for a boundary window that names no command.
        //◆  A case supplies either, both or neither: omitting one must never read as a match.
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

        //◆ A capture closure binding exactly the sets the case supplies, so a case decides membership and Record
        //◆  only preserves it.
        internal CaptureClosure Closure(string identity, ImmutableArray<string> windowIds,
            ImmutableArray<string> stillIds, ImmutableArray<string> gapIds)
        {
            return new CaptureClosure(identity, 9L, Observed(152345670L), CaptureClosureReason.Ended, windowIds,
                stillIds, gapIds);
        }

        //◆ One canonical job definition as the pure window-union rule would hand it over: the caller supplies the
        //◆  identity, the window set and the tick extent, so a case decides every one of the six fields and Record
        //◆  only has to preserve them.
        internal VideoJob Job(string jobId, ImmutableArray<string> windowIds, long firstTick, long lastTick)
        {
            return new VideoJob(jobId, "profile-digest-7", "clock-domain-1", firstTick, lastTick, windowIds);
        }

        //◆ One reported observation of a job's work. Every observation this arrangement builds shares one fixed
        //◆  observation time, so a case that needs two distinct observations must differ elsewhere and no case can
        //◆  pass by accidental clock uniqueness.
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

        //◆ One finalization as its producer would hand it over: the case decides the identity, the terminal basis it
        //◆  names, the Evidence boundary it binds and the completeness it claims, because those four are exactly
        //◆  what Record judges. The remaining cleanup and the observation time are fixed, so two finalizations that
        //◆  differ do so only in a field the case chose.
        internal FinalizedFact Finalized(string identity, TerminalBasis terminal, RecordPrefix evidence,
            EvidenceCompleteness completeness)
        {
            return new FinalizedFact(identity, terminal, evidence, completeness, ObservedEffect.Observed,
                Observed(212345670L));
        }

        //◆ One publication report. The destination is derived from the identity so each report names its own place,
        //◆  and the scope, standing and raw reason are the case's, because keeping local readiness and a configured
        //◆  copy's outcome apart is exactly what is under proof.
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

        //◆ Close every reader and course this arrangement handed out, observe each actual close answer, then remove
        //◆  the owned base directory. A reader or course that does not report its custody ended, or a removal that
        //◆  does not succeed, fails the case: cleanup is confirmed here, never assumed from a removal that happened
        //◆  to find no open handle.
        public void Dispose()
        {
            MonotonicCut cut = Cut();
            var failures = new List<string>();
            foreach (ICommandFactReader reader in _commandReaders)
            {
                ReaderCloseAnswer answer = reader.Close(cut, CancellationToken.None);
                if (answer.Status != ReaderCloseStatus.Retired)
                    failures.Add("command reader close " + answer.Status + "/" + answer.Fault);
            }
            foreach (IEvidenceFactReader reader in _evidenceReaders)
            {
                ReaderCloseAnswer answer = reader.Close(cut, CancellationToken.None);
                if (answer.Status != ReaderCloseStatus.Retired)
                    failures.Add("evidence reader close " + answer.Status + "/" + answer.Fault);
            }
            foreach (IRecordControl course in _courses)
            {
                RecordCloseAnswer answer = course.Close(cut, CancellationToken.None);
                if (!answer.CommandsClosed || !answer.EvidenceClosed)
                    failures.Add("course close commands=" + answer.CommandsClosed + " evidence="
                        + answer.EvidenceClosed + " fault=" + answer.Fault);
            }
            _commandReaders.Clear();
            _evidenceReaders.Clear();
            _courses.Clear();
            try { Directory.Delete(_base, true); }
            catch (IOException failure) { failures.Add("owned root removal failed: " + failure.Message); }
            catch (UnauthorizedAccessException failure)
            { failures.Add("owned root removal failed: " + failure.Message); }
            if (failures.Count > 0)
                throw new InvalidOperationException("Owned record cleanup was not confirmed: "
                    + string.Join("; ", failures));
        }

        private static string Token() { return Guid.NewGuid().ToString("N"); }
    }
}
