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
        //◆ The record ports and the pure outcome rule come from their own units' factories; this box adds no
        //◆  behaviour of its own and opens no file.
        public static ExecutionFactsOffer Create(TimeProvider time, long maximumRowBytes)
        {
            IRecordControl control;
            IRecordCommands commands;
            IRecordCapture capture;
            IRecordWork work;
            IRecordRead read;
            Stores_ExecutionFacts.UnitFactory.Create(time, maximumRowBytes, out control, out commands, out capture,
                out work, out read);
            return new ExecutionFactsOffer(control, commands, capture, work, read,
                Decides_ExecutionOutcome.UnitFactory.Create(),
                Stores_ExecutionFacts.UnitFactory.CreateCourseFactory(time, maximumRowBytes));
        }
    }
}
