//◆ Answer the runner timeout without waiting for blocked dispatch or record I/O.
//◆ Best-known arts: first-answer-wins delivery; separation of control and persistence.
//◇ Minimal sufficiency: one runner response carries known terminal durability; no notification service.
using System;
using System.Collections.Immutable;
using System.Threading;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.SharedPrimitives.Derives_ObservationTiming;
using Mega.SharedPrimitives.Identifies_ExecutionSources;
using Mega.SharedPrimitives.Binds_ContentBytes;
using Mega.TestExecution.Keeps_ExecutionFacts;


namespace Mega.TestExecution.Controls_LiveExecution
{
    public interface IScriptStop
    {
        ScriptStopAnswer AnswerTimeout(ScriptStopRequest request);
    }
}
