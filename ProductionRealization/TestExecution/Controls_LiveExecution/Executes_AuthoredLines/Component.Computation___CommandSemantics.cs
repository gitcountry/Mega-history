// ◆ Authored vocabulary to provider-neutral intent and protected meaning; operation-timeout set and reset.
using System;
using Mega.TestExecution.Maintains_ExecutionRecord;

namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    internal static class CommandSemantics
    {
        // [Constraint] ProtectedInputDigest is ValueDigest.Of the line's value inputs
        //   (SharedPrimitives/Computes_ValueDigests), the same
        //   function the browser applies to the values it receives, so a substituted value is detectable without the
        //   record keeping it.
        internal static ProtectedCommandMeaning Meaning(Mega.TestExecution.Controls_LiveExecution.AuthoredLine line, string sessionId, TimeSpan effectiveTimeout, string timeoutSource) { throw new NotImplementedException(); }
        internal static bool IsTimeoutSetting(Mega.TestExecution.Controls_LiveExecution.AuthoredLine line, out TimeSpan timeout, out bool reset) { throw new NotImplementedException(); }
    }
}
