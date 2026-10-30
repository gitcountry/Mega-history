// ◆ The facts the first readable activation fixed for one capture's life (grant, owned scope, frozen terms, producer
//   identities) and a command whose frames no protection holds.
using Mega.TestExecution.Controls_OwnedProcesses;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Maintains_ExecutionRecord;
using Mega.TestExecutionEvidence.Maintains_EvidenceInventory;
using Mega.TestExecutionEvidence.Resolves_EvidenceSettings;

namespace Mega.TestExecutionEvidence.Collects_BrowserFramesAndResourceSamples.Conducts_CaptureLifecycle
{
    // [Constraint] fixed once and never replaced by a retry. Terms null: the frozen resolution is not Resolved, so no
    //   producer, frame stream or series is derived or started. ResourceProducer: (execution id, "capture",
    //   ResourceSeries, the grant's epoch) whenever terms exist; FrameProducer: (execution id, "capture",
    //   BrowserFrames, the grant's epoch) only when the terms hold a frame-consuming obligation, else null. Samples:
    //   the resource-series obligation's requirement, Required when the terms carry none (O75).
    internal sealed class CaptureFacts
    {
        internal CaptureFacts(WriterGrant grant, OwnedScope scope, PolicyTerms terms, ProducerRef frameProducer, ProducerRef resourceProducer, EvidenceRequirement samples)
        { Grant = grant; Scope = scope; Terms = terms; FrameProducer = frameProducer; ResourceProducer = resourceProducer; Samples = samples; }
        internal WriterGrant Grant { get; }
        internal OwnedScope Scope { get; }
        internal PolicyTerms Terms { get; }
        internal ProducerRef FrameProducer { get; }
        internal ProducerRef ResourceProducer { get; }
        internal EvidenceRequirement Samples { get; }
    }

    // [Constraint] an admitted Start whose frames no protection holds: OverBound (Kind CaptureMissing, stage
    //   over-bound), a Refused protection while the media start was owed (Kind Degraded, stage protection-refused), or
    //   an open protection the buffer displaced (Kind CaptureMissing, stage displaced). Its use's gap is recorded when
    //   an ending boundary or an established terminal decides which use applies; with neither, no use was ever
    //   established and none is.
    internal sealed class UnprotectedCommand
    {
        internal UnprotectedCommand(CommandReference command, GapKind kind, string stage, bool displaced) { Command = command; Kind = kind; Stage = stage; Displaced = displaced; }
        internal CommandReference Command { get; }
        internal GapKind Kind { get; }
        internal string Stage { get; }
        // [Constraint] its open protection was displaced by the buffer (already ended), not refused at its Start.
        internal bool Displaced { get; }
    }
}
