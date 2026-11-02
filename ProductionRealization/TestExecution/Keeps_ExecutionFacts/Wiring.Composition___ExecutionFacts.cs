//◆ Compose the execution record ports and the shared pure outcome rule.
//◆ Best-known arts: composition root; capability segregation; single writer per append stream.
//◇ Minimal sufficiency: two append files and one pure rule replace four retired storage and publication platforms.
using System;

namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public sealed class ExecutionFactsOffer
    {
        public ExecutionFactsOffer(IRecordControl control, IRecordCommands commands, IRecordCapture capture,
            IRecordWork work, IRecordRead read, IExecutionOutcomeRules outcome, IRecordCourseFactory courses)
        { Control = control; Commands = commands; Capture = capture; Work = work;
          Read = read; Outcome = outcome; Courses = courses; }
        public IRecordControl Control { get; }
        public IRecordCommands Commands { get; }
        public IRecordCapture Capture { get; }
        public IRecordWork Work { get; }
        public IRecordRead Read { get; }
        public IExecutionOutcomeRules Outcome { get; }
        public IRecordCourseFactory Courses { get; }
    }

    public static class ExecutionFactsBox
    {
        //◆ The row bound is derived from frozen legal fact fields, including diagnostics, never just window frame
        //◆ count.
        public static ExecutionFactsOffer Create(TimeProvider time, long maximumRowBytes)
        { throw new System.NotImplementedException(); }
    }
}
