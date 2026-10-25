// ◆ Supported FitSharp outward vocabulary to typed authored lines; translation only at this boundary. Unknown or
//   duplicate fields, including any classification override, are refused before crossing.
using System;
using Mega.TestExecution.Controls_LiveExecution;

namespace Mega.TestRunnerIntegration.Connects_FitSharpToRuntime.Serves_FitSharpFixture
{
    // [Constraint] Computation: Translate is the only place an outward command spelling or field syntax is read. It
    //   maps each supported outward command and its fields to one typed AuthoredLine: its CommandIntent and WaitIntent
    //   (WaitCondition Neutral or Verification, every other intent NotAWait); for a SetOperationTimeout line the
    //   setting normalized from its milliseconds field to whole milliseconds (OperationTimeout, null for every other
    //   intent) with an empty ProtectedValue and no ExpectedValues; otherwise the consumed values in order. Command
    //   and OriginalFields keep the row's command and fields exactly as written (REQ-022), independent of any
    //   normalization. An unsupported spelling; an unknown, missing, duplicate or malformed field; a negative,
    //   fractional or unrepresentable number; or any classification override is refused before crossing. A
    //   representable setting outside 100 ms to 90 s is not malformed and crosses unchanged (LE admits and fails it).
    //   The supported spellings, fields and units are this component's commissioned outward grammar; adding one is a
    //   reviewed vocabulary change, never a runtime alias.
    internal static class FitSharpVocabulary
    {
        internal static AuthoredLine Translate(ScriptRowRequest row) { throw new NotImplementedException(); }
        internal static ScriptRowAnswer Answer(LineAnswer answer) { throw new NotImplementedException(); }
    }
}
