//◆ Controlled source and assessment ports that count the byte and page work one rows read actually asks for.
//◆ Best-known arts: counting test double; forward-only reader protocol.
//◇ Minimal sufficiency: these are managed source-bound ports; actual native file custody is proved at its own scope.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.TestExecution.Keeps_ExecutionFacts;
using Mega.TestExecutionReview.Serves_ReviewReads;

namespace Mega.Tests.TestExecutionReview.Serves_ReviewReads.Reads_ReviewSlices
{
    //◆ A fixed Commands/Evidence pair served through forward-only readers, following the producer's own protocol:
    //◆ a page stops at the asked fact count or the asked byte budget, refuses when the first fact alone exceeds that
    //◆ budget, and reports the actual next sequence rather than a served count. It records what was asked and
    //◆ refuses a stacked open, so unbounded or overlapping reads cannot pass unnoticed.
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

        //◆ factBytes is the legal recorded extent assigned to every fact here, independent of anything the read
        //◆ computes. owedCommandCloses is how many times the Commands reader answers Owed before its modelled tail
        //◆ has ended; a managed stand-in for a close that has not joined, not evidence about a real file handle.
        //◆ commandExpiries is how many times a Commands page that has already served facts answers Expired, so a
        //◆ transient cut end over an established prefix can be exercised and then retried. oversizedSequence names
        //◆ the one fact whose recorded extent no small source page can fit; negative means none.
        //◆ finalized/finalizedCommands state a source the reader must select THROUGH its finalized boundary, which
        //◆  is the only selection a publication report can belong to. Both null is a live pair, exactly as before.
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

        //◆ When Evidence is unreadable the producer may still hand back a live handle with the failing status; the
        //◆ read must keep that handle's custody either way.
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
        //◆ The legal recorded extent of one fact. The named sequence is deliberately far larger than any source page
        //◆ these scenarios configure, which is how the producer's first-fact byte refusal is reached.
        private long Extent(long sequence)
        {
            return sequence == this.oversizedSequence ? this.factBytes * 1024 : this.factBytes;
        }
        //◆ Consumed once per expiry so a later read over the same prefix proceeds: a cut end is transient, and the
        //◆ resume position a bound page handed back must still be usable on a fresh budget.
        private bool TakeExpiry()
        {
            if (this.commandExpiries <= 0) return false;
            this.commandExpiries = this.commandExpiries - 1;
            return true;
        }
        //◆ The reader's own close answer: Owed until its modelled tail has ended, Retired from then on. The handle
        //◆ stays usable, so a later retry is answered by the same reader.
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
                //◆ An expiry only after facts were served, so the page it ends is one with folded rows.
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
            //◆ The actual next sequence after the last served fact, as the producer reports it, never a served count.
            private long Next()
            {
                return this.served == 0 ? 0 : this.facts[this.served - 1].Sequence + 1;
            }
            //◆ How many facts fit this asked page by their own recorded extents; none when the first alone exceeds
            //◆ the asked bytes, which is the producer's own capacity refusal.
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

    //◆ The sibling unit's pure assessments are not this unit's responsibility: a rows read must never consult them,
    //◆ so being asked at all is a failure.
    internal sealed class UnconsultedAssessments : IEvidenceCompleteness, IReadinessRules
    {
        public CompletenessAssessment Assess(CompletenessFacts facts)
        { throw new NotSupportedException("a rows read assesses no completeness"); }
        public Readiness Derive(ReadinessFacts facts)
        { throw new NotSupportedException("a rows read derives no readiness"); }
    }

    //◆ An overview read must consult the sibling unit's pure assessments, so this port retains exactly the facts it
    //◆ was handed and answers a recognizable value. What the fold supplied is then this unit's own claim, while how
    //◆ those facts classify stays the claim of the unit that owns the classification.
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

        //◆ Established echoes the caller's own sources-complete answer rather than inventing one, so a read that left
        //◆ it unknown cannot come back established.
        public CompletenessAssessment Assess(CompletenessFacts facts)
        {
            this.assessed = facts;
            this.assessments = this.assessments + 1;
            return new CompletenessAssessment(EvidenceCompleteness.Owed,
                ImmutableArray.Create<CoverageItem>(), facts == null ? null : facts.SourcesComplete);
        }

        //◆ The pending jobs are echoed back, so the caller's own latest-standing projection is observable in the
        //◆ answer it publishes instead of being hidden inside a classification this port does not own.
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
