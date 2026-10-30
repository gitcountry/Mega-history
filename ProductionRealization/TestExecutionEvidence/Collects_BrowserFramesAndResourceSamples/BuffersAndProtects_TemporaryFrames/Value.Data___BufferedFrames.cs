// ◆ Protections, windows, buffered frames with their producer binding, and occupancy.
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.BuffersAndProtects_TemporaryFrames
{
    // [Constraint] the exact execution this buffer serves and the frozen terms that bound it. It exists only when the
    //   frozen terms request a frame-consuming source (a FailureVideo or VerificationStills obligation); each
    //   protection carries its own priority (FrameProtectionRequest.Requirement).
    public sealed class CaptureScope
    {
        public CaptureScope(ExecutionBinding execution, CaptureTerms terms, WriterGrant grant) { Execution = execution; Terms = terms; Grant = grant; }
        public ExecutionBinding Execution { get; }
        // [Constraint] the live grant; each temporary file operation begins an Enforces_SingleExecutionWriter write
        //   tail with them, so temporary I/O is part of the live tenure Release waits for.
        public WriterGrant Grant { get; }
        public CaptureTerms Terms { get; }
    }

    public enum BufferBeginStatus { Begun, Existing, OtherExecution, Unavailable }

    public sealed class BufferBegin
    {
        internal BufferBegin(BufferBeginStatus status) { Status = status; }
        public BufferBeginStatus Status { get; }
    }

    public sealed class FrameProtectionRequest
    {
        public FrameProtectionRequest(CommandReference command, ObservationTime from, TimeSpan cap, EvidenceRequirement requirement) { Command = command; From = from; Cap = cap; Requirement = requirement; }
        // [Constraint] the line's conservative pre-outcome REQ-045 priority: the strongest requirement among the frame
        //   uses that can still apply to this line (any class's FailureVideo, since the outcome is unknown, and for a
        //   verification line its applicable VerificationStills). It governs buffering only; an accepted use takes the
        //   owner's frozen requirement of its own class, never this priority, and it retains nothing after a verified
        //   video.
        public CommandReference Command { get; }
        public ObservationTime From { get; }
        public TimeSpan Cap { get; }
        public EvidenceRequirement Requirement { get; }
    }

    // [Constraint] The handle of one protection; its standing is ProtectedFrameBuffer's state, not this value's.
    //   Constructing a value registers nothing and confers no authority: the buffer finds its own protection only as
    //   the very object it issued (ReferenceEquals), so an equal Identity, Command, From and Cap is not that
    //   protection and is answered as one this buffer never issued.
    public sealed class FrameProtection
    {
        public FrameProtection(long identity, CommandReference command, ObservationTime from, TimeSpan cap) { Identity = identity; Command = command; From = from; Cap = cap; }
        public long Identity { get; }
        public CommandReference Command { get; }
        public ObservationTime From { get; }
        public TimeSpan Cap { get; }
    }

    // [Constraint] the immutable window CaptureLifecycle formed from FailureWindowBounds.OnEnd's WindowDecision for one
    //   protection: its execution-unique identity, exact From and To, and Clamped, true when the frozen bounds
    //   shortened it from the requested span (operation start minus the lead-in through the observed failure). It is
    //   narrowed once and passed unchanged to its submission and every retry.
    public sealed class FrameWindow
    {
        public FrameWindow(string windowId, ObservationTime from, ObservationTime to, bool clamped) { WindowId = windowId; From = from; To = to; Clamped = clamped; }
        public string WindowId { get; }
        public ObservationTime From { get; }
        public ObservationTime To { get; }
        public bool Clamped { get; }
    }

    // [Constraint] OverBound: a frozen capacity or priority bound refused it, so nothing is protected and the window
    //   becomes a gap. AlreadyEnded: a protection this buffer issued that has ended. Refused: not admitted, claiming
    //   neither a bound nor an ending: before Begin, after Finish, malformed or foreign input, an unsupported
    //   requirement, or a protection this buffer never issued; it is no capacity gap.
    public enum ProtectionStatus { Open, Windowed, OverBound, AlreadyEnded, Refused }

    public sealed class ProtectionAnswer
    {
        internal ProtectionAnswer(ProtectionStatus status, FrameProtection protection, ImmutableArray<FrameProtection> displaced) { Status = status; Protection = protection; Displaced = displaced; }
        public ProtectionStatus Status { get; }
        public FrameProtection Protection { get; }
        // [Constraint] Optional protections this Required one displaced; each is already ended Abandoned and owes a
        //   gap.
        public ImmutableArray<FrameProtection> Displaced { get; }
    }

    // [Constraint] Unresolved: delivery outcome unknown when the producer retired; Maintains_EvidenceInventory's record
    //   is the truth, this end claims neither acceptance nor refusal.
    public enum ProtectionEnd { Released, Transferred, Abandoned, Unresolved }

    public sealed class ProtectionEndAnswer
    {
        internal ProtectionEndAnswer(bool ended, int deletionsOwed) { Ended = ended; DeletionsOwed = deletionsOwed; }
        public bool Ended { get; }
        public int DeletionsOwed { get; }
    }

    public enum BufferFinishStatus { Removed, FailedDeferred, Unfinished, Unavailable, Expired }

    public sealed class BufferFinish
    {
        internal BufferFinish(BufferFinishStatus status, int remainingFiles, int stillActing) { Status = status; RemainingFiles = remainingFiles; StillActing = stillActing; }
        public BufferFinishStatus Status { get; }
        public int RemainingFiles { get; }
        public int StillActing { get; }
    }

    public sealed class BufferedFrame
    {
        internal BufferedFrame(string frameId, ObservedSession session, ImmutableArray<byte> jpeg, ContentBinding binding, ObservationTime source, bool held, long sequence) { FrameId = frameId; Session = session; Jpeg = jpeg; Binding = binding; Source = source; Held = held; Sequence = sequence; }
        // [Constraint] the original admitted JPEG sequence from FrameOffer, retained by the buffer through
        //   storage/read. A finite boundary mark excludes greater sequences even when a later delivered held image has
        //   an older source time.
        public long Sequence { get; }
        // [Constraint] assigned by the buffer on arrival, unique within the execution and increasing in arrival order
        //   across every session (never reset when a new session begins); it is the frame's OccurrenceId.
        public string FrameId { get; }
        // [Constraint] the session the frame came from, mapped at the sink from the FrameOffer's SessionRef (its id and
        //   occurrence), so a lead-in or pre-authentication frame keeps its known session link.
        public ObservedSession Session { get; }
        public ImmutableArray<byte> Jpeg { get; }
        public ContentBinding Binding { get; }
        // [Constraint] unchanged FrameOffer.Source tuple: original image provenance plus actual local sampled
        //   occurrence. Use its represented sample point for membership/still/cutoff and TemporaryStorage loss; never
        //   re-time it.
        public ObservationTime Source { get; }
        public bool Held { get; }
    }

    public enum FramesReadStatus { Read, PartiallyMissing, Pending, Unavailable, Expired, Cancelled }

    public sealed class FramesRead
    {
        internal FramesRead(FramesReadStatus status, ImmutableArray<BufferedFrame> frames, ImmutableArray<FrameWindow> missing) { Status = status; Frames = frames; Missing = missing; }
        public FramesReadStatus Status { get; }
        public ImmutableArray<BufferedFrame> Frames { get; }
        public ImmutableArray<FrameWindow> Missing { get; }
    }

    public sealed class BufferOccupancy
    {
        internal BufferOccupancy(long bytes, int frames, long reservedBytes, int openProtections) { Bytes = bytes; Frames = frames; ReservedBytes = reservedBytes; OpenProtections = openProtections; }
        public long Bytes { get; }
        public int Frames { get; }
        public long ReservedBytes { get; }
        public int OpenProtections { get; }
    }
}
