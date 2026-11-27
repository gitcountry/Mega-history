//◆ Scope: Supply counted Record readers and controlled assessment answers for review cases.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    internal sealed class CountedPayloadFiles : IQualifiedPayloadFiles
    {
        internal int Reads;
        public PayloadRead Read(StorageRoot root, ExecutionBinding binding, string path, ContentBinding expected,
            long offset, long maximumBytes, MonotonicCut cut, CancellationToken cancellation)
        {
            Reads++;
            return new PayloadRead(PayloadReadStatus.Read, new byte[] { 7 }, expected, true);
        }
        public ReaderCloseAnswer Retire(MonotonicCut cut, CancellationToken cancellation)
        { return new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None); }
    }

    //◆ Scope:        Serve a fixed prefix pair through counted forward-only readers. Bound each page by facts and bytes
    //◆               and refuse stacked opens.
    internal sealed class CountedRecordSource : IRecordRead
    {
        private readonly RecordPrefix commands;
        private readonly RecordPrefix evidence;
        private readonly ImmutableArray<RecordedCommand> commandFacts;
        private readonly ImmutableArray<RecordedEvidence> evidenceFacts;
        private readonly long factBytes;
        private readonly int owedCommandCloses;
        private readonly RecordReadStatus sourceStatus;
        private readonly RecordFault sourceFault;
        private readonly bool evidenceReadable;
        private readonly long oversizedSequence;
        private readonly FinalizedFact finalized;
        private readonly RecordPrefix finalizedCommands;
        private bool evidenceCloseOwed;
        private int commandExpiries;
        private int open;

        //◆ Scope:
        //◆   Covers:     Assign independent recorded byte extents and model Owed close, transient expiry and configured
        //◆               source no-fit. Supply an explicit finalized pair when the case needs publication.
        //◆   Excludes:   Native handle custody.
        internal CountedRecordSource(RecordPrefix commands, RecordPrefix evidence,
            ImmutableArray<RecordedCommand> commandFacts, ImmutableArray<RecordedEvidence> evidenceFacts,
            long factBytes, int owedCommandCloses, RecordReadStatus sourceStatus, RecordFault sourceFault,
            bool evidenceReadable, int commandExpiries, long oversizedSequence,
            FinalizedFact finalized = null, RecordPrefix finalizedCommands = null, bool evidenceCloseOwed = false)
        {
            this.finalized = finalized;
            this.finalizedCommands = finalizedCommands;
            this.commandExpiries = commandExpiries;
            this.oversizedSequence = oversizedSequence;
            this.commands = commands;
            this.evidence = evidence;
            this.commandFacts = commandFacts;
            this.evidenceFacts = evidenceFacts;
            this.factBytes = factBytes;
            this.owedCommandCloses = owedCommandCloses;
            this.sourceStatus = sourceStatus;
            this.sourceFault = sourceFault;
            this.evidenceReadable = evidenceReadable;
            this.evidenceCloseOwed = evidenceCloseOwed;
        }

        internal static CountedRecordSource Healthy(RecordPrefix commands, RecordPrefix evidence,
            ImmutableArray<RecordedCommand> commandFacts, ImmutableArray<RecordedEvidence> evidenceFacts, long factBytes)
        {
            return new CountedRecordSource(commands, evidence, commandFacts, evidenceFacts, factBytes, 0,
                RecordReadStatus.Read, RecordFault.None, true, 0, -1);
        }

        internal int CommandOpens { get; private set; }
        internal int EvidenceOpens { get; private set; }
        internal int Closes { get; private set; }
        internal int CommandCloseAttempts { get; private set; }
        internal int SourceReads { get; private set; }
        internal bool Stacked { get; private set; }
        internal long TotalBytesAsked { get; private set; }
        internal long LargestBytesAsked { get; private set; }
        internal int LargestFactsAsked { get; private set; }

        public string ExecutionFolderKey(string executionId)
        { throw new NotSupportedException("a rows read never names an execution folder"); }

        public ActivationRead DiscoverFirstActivation(StorageRoot root, string executionId, MonotonicCut cut,
            CancellationToken cancellation)
        { throw new System.NotSupportedException("this arrangement does not dispatch recovery"); }

        public ActivationRead DiscoverActivation(StorageRoot root, string executionId, MonotonicCut cut, CancellationToken cancellation)
        { throw new NotSupportedException("a rows read never discovers an activation"); }

        public ActivationRead ReadActivation(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        { throw new NotSupportedException("a rows read never reads the activation header"); }

        public SourceRead ReadSources(StorageRoot readRoot, ExecutionBinding binding, MonotonicCut cut, CancellationToken cancellation)
        {
            this.SourceReads = this.SourceReads + 1;
            return new SourceRead(this.sourceStatus, this.sourceFault, this.commands, this.evidence,
                this.finalized, this.finalizedCommands);
        }

        public ReleaseRead ReadReleasedHandoff(ExecutionBinding binding, RecordPrefix commands, MonotonicCut cut, CancellationToken cancellation)
        { throw new NotSupportedException("a copied read root never validates live writer release"); }

        public RecordReadStatus OpenCommands(StorageRoot readRoot, RecordPrefix prefix, out ICommandFactReader reader, MonotonicCut cut, CancellationToken cancellation)
        {
            this.CommandOpens = this.CommandOpens + 1;
            if (this.open > 0) this.Stacked = true;
            this.open = this.open + 1;
            reader = new CommandReader(this, this.commands, this.commandFacts);
            return RecordReadStatus.Read;
        }

        //◆ Invariant:    A failing Evidence open may still return a handle whose custody the caller must retain.
        public RecordReadStatus OpenEvidence(StorageRoot readRoot, RecordPrefix prefix, out IEvidenceFactReader reader, out RecordFault fault, out ReaderCloseAnswer close, MonotonicCut cut, CancellationToken cancellation)
        {
            fault = RecordFault.None;
            close = null;
            this.EvidenceOpens = this.EvidenceOpens + 1;
            if (this.open > 0) this.Stacked = true;
            this.open = this.open + 1;
            reader = new EvidenceReader(this, this.evidence, this.evidenceFacts);
            return this.evidenceReadable ? RecordReadStatus.Read : RecordReadStatus.Unavailable;
        }

        private void NoteAsked(int facts, long bytes)
        {
            this.TotalBytesAsked = this.TotalBytesAsked + bytes;
            if (bytes > this.LargestBytesAsked) this.LargestBytesAsked = bytes;
            if (facts > this.LargestFactsAsked) this.LargestFactsAsked = facts;
        }
        private void NoteClosed()
        {
            this.Closes = this.Closes + 1;
            if (this.open > 0) this.open = this.open - 1;
        }
        //◆ BoundInference:
        //◆   From:       The named oversized sequence.
        //◆   Warrants:   Its recorded extent cannot fit the case's small source page.
        private long Extent(long sequence)
        {
            return sequence == this.oversizedSequence ? this.factBytes * 1024 : this.factBytes;
        }
        //◆ Invariant:    Consume one scripted expiry so a retry over the same prefix can proceed.
        private bool TakeExpiry()
        {
            if (this.commandExpiries <= 0) return false;
            this.commandExpiries = this.commandExpiries - 1;
            return true;
        }
        //◆ BoundInference:
        //◆   From:       Owed from the close substitute.
        //◆   Warrants:   The model keeps this handle for a later close attempt until it answers Retired.
        private ReaderCloseAnswer AnswerCommandClose()
        {
            this.CommandCloseAttempts = this.CommandCloseAttempts + 1;
            if (this.CommandCloseAttempts <= this.owedCommandCloses)
                return new ReaderCloseAnswer(ReaderCloseStatus.Owed, RecordFault.None);
            return new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None);
        }

        private sealed class CommandReader : ICommandFactReader
        {
            private readonly CountedRecordSource owner;
            private readonly RecordPrefix prefix;
            private readonly ImmutableArray<RecordedCommand> facts;
            private int served;

            internal CommandReader(CountedRecordSource owner, RecordPrefix prefix, ImmutableArray<RecordedCommand> facts)
            { this.owner = owner; this.prefix = prefix; this.facts = facts; }

            public CommandPage ReadNext(int maximumFacts, long maximumBytes, MonotonicCut cut, CancellationToken cancellation)
            {
                this.owner.NoteAsked(maximumFacts, maximumBytes);
                //◆ Invariant:    The scripted expiry occurs only after facts were served.
                if (this.served > 0 && this.owner.TakeExpiry())
                    return new CommandPage(RecordReadStatus.Expired, RecordFault.None, this.prefix, this.Next(), ImmutableArray.Create<RecordedCommand>());
                if (this.served >= this.facts.Length)
                    return new CommandPage(RecordReadStatus.End, RecordFault.None, this.prefix, this.Next(), ImmutableArray.Create<RecordedCommand>());
                int take = this.Fitting(maximumFacts, maximumBytes);
                if (take == 0)
                    return new CommandPage(RecordReadStatus.Refused, RecordFault.Capacity, this.prefix, this.Next(), ImmutableArray.Create<RecordedCommand>());
                List<RecordedCommand> page = new List<RecordedCommand>();
                while (take > 0)
                {
                    page.Add(this.facts[this.served]);
                    this.served = this.served + 1;
                    take = take - 1;
                }
                return new CommandPage(RecordReadStatus.Read, RecordFault.None, this.prefix, this.Next(), ImmutableArray.Create(page.ToArray()));
            }
            private long Next()
            {
                return this.served == 0 ? 0 : this.facts[this.served - 1].Sequence + 1;
            }
            private int Fitting(int maximumFacts, long maximumBytes)
            {
                int taken = 0;
                long held = 0;
                while (this.served + taken < this.facts.Length && taken < maximumFacts)
                {
                    long extent = this.owner.Extent(this.facts[this.served + taken].Sequence);
                    if (held + extent > maximumBytes) break;
                    held = held + extent;
                    taken = taken + 1;
                }
                return taken;
            }
            public ReaderCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
            {
                this.owner.NoteClosed();
                return this.owner.AnswerCommandClose();
            }
        }

        private sealed class EvidenceReader : IEvidenceFactReader
        {
            private readonly CountedRecordSource owner;
            private readonly RecordPrefix prefix;
            private readonly ImmutableArray<RecordedEvidence> facts;
            private int served;

            internal EvidenceReader(CountedRecordSource owner, RecordPrefix prefix, ImmutableArray<RecordedEvidence> facts)
            { this.owner = owner; this.prefix = prefix; this.facts = facts; }

            public EvidencePage ReadNext(int maximumFacts, long maximumBytes, MonotonicCut cut, CancellationToken cancellation)
            {
                this.owner.NoteAsked(maximumFacts, maximumBytes);
                if (this.served >= this.facts.Length)
                    return new EvidencePage(RecordReadStatus.End, RecordFault.None, this.prefix, this.Next(), ImmutableArray.Create<RecordedEvidence>());
                int take = this.Fitting(maximumFacts, maximumBytes);
                if (take == 0)
                    return new EvidencePage(RecordReadStatus.Refused, RecordFault.Capacity, this.prefix, this.Next(), ImmutableArray.Create<RecordedEvidence>());
                List<RecordedEvidence> page = new List<RecordedEvidence>();
                while (take > 0)
                {
                    page.Add(this.facts[this.served]);
                    this.served = this.served + 1;
                    take = take - 1;
                }
                return new EvidencePage(RecordReadStatus.Read, RecordFault.None, this.prefix, this.Next(), ImmutableArray.Create(page.ToArray()));
            }
            private long Next()
            {
                return this.served == 0 ? 0 : this.facts[this.served - 1].Sequence + 1;
            }
            private int Fitting(int maximumFacts, long maximumBytes)
            {
                int taken = 0;
                long held = 0;
                while (this.served + taken < this.facts.Length && taken < maximumFacts)
                {
                    long extent = this.owner.Extent(this.facts[this.served + taken].Sequence);
                    if (held + extent > maximumBytes) break;
                    held = held + extent;
                    taken = taken + 1;
                }
                return taken;
            }
            public ReaderCloseAnswer Close(MonotonicCut cut, CancellationToken cancellation)
            {
                if (this.owner.evidenceCloseOwed)
                {
                    this.owner.evidenceCloseOwed = false;
                    return new ReaderCloseAnswer(ReaderCloseStatus.Owed, RecordFault.None);
                }
                this.owner.NoteClosed();
                return new ReaderCloseAnswer(ReaderCloseStatus.Retired, RecordFault.None);
            }
        }
    }

    //◆ Invariant:    A rows read reaching either assessment port fails the case.
    internal sealed class UnconsultedAssessments : IEvidenceCompleteness, IReadinessRules
    {
        public CompletenessAssessment Assess(CompletenessFacts facts)
        { throw new NotSupportedException("a rows read assesses no completeness"); }
        public Readiness Derive(ReadinessFacts facts)
        { throw new NotSupportedException("a rows read derives no readiness"); }
    }

    //◆ Scope:
    //◆   Covers:     Capture the actual inputs from the overview fold and return recognizable values.
    //◆   Excludes:   Classification owned by the assessment unit.
    internal sealed class RecordedAssessments : IEvidenceCompleteness, IReadinessRules
    {
        private CompletenessFacts assessed;
        private ReadinessFacts derived;
        private int assessments;
        private int derivations;

        public CompletenessFacts Assessed { get { return this.assessed; } }
        public ReadinessFacts Derived { get { return this.derived; } }
        public int Assessments { get { return this.assessments; } }
        public int Derivations { get { return this.derivations; } }

        //◆ Invariant:    Echo the supplied source completeness so an unknown does not appear established.
        public CompletenessAssessment Assess(CompletenessFacts facts)
        {
            this.assessed = facts;
            this.assessments = this.assessments + 1;
            return new CompletenessAssessment(EvidenceCompleteness.Owed,
                ImmutableArray.Create<CoverageItem>(), facts == null ? null : facts.SourcesComplete);
        }

        //◆ Invariant:    Echo pending jobs to make the fold's latest-standing projection visible.
        public Readiness Derive(ReadinessFacts facts)
        {
            this.derived = facts;
            this.derivations = this.derivations + 1;
            return new Readiness(ReadinessKind.Running, ImmutableArray.Create<PendingWorkReason>(),
                facts == null ? ImmutableArray.Create<PendingJob>() : facts.PendingJobs,
                ReadinessUnavailable.None, "recorded readiness",
                facts == null ? null : facts.Completeness);
        }
    }
}
