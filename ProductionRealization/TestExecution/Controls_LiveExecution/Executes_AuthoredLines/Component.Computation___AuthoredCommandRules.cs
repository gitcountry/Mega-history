//◆ Resolve authored intent, classification and timeout meaning before command admission.
//◆ Best-known arts: functional core; parse once; semantic identity rather than textual replay.
//◇ Minimal sufficiency: command preparation only; outcome policy has one shared owner.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;


namespace Mega.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    internal static class AuthoredCommandRules
    {
        internal static CommandPreparation Prepare(AuthoredLine line, string currentSessionId,
            TimeSpan currentTimeout, string timeoutSource)
        { throw new System.NotImplementedException(); }
        internal static bool SameRequest(ProtectedCommandMeaning accepted, ProtectedCommandMeaning proposed)
        { throw new System.NotImplementedException(); }
    }
}
