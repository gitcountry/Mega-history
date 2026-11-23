//◆ Scope: Carry captured schema identity and fixed verdicts without native handles or response contents.
using System;
using System.Collections.Immutable;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal sealed class AnswerSchemaCapture
    {
        internal AnswerSchemaCapture(ImmutableArray<byte> bytes, string sha256)
        { Bytes = bytes; Sha256 = sha256; }
        internal ImmutableArray<byte> Bytes { get; }
        internal string Sha256 { get; }
    }

    internal enum AnswerSchemaStatus
    {
        ContractUnavailable, InvalidContract, BodyUnavailable, BodyTooLarge, InvalidJson, EvaluationUnavailable,
        Evaluated
    }

    [Flags]
    internal enum AnswerSchemaViolation { None = 0, Required = 1, Type = 2, Enum = 4, Additional = 8, Other = 16 }

    internal sealed class AnswerSchemaVerdict
    {
        internal AnswerSchemaVerdict(AnswerSchemaStatus status, string sha256,
            AnswerSchemaViolation violations = AnswerSchemaViolation.None)
        { Status = status; Sha256 = sha256; Violations = violations; }
        internal AnswerSchemaStatus Status { get; }
        internal string Sha256 { get; }
        internal AnswerSchemaViolation Violations { get; }
    }
}
