//◆ Scope: Construct one execution record course with independently owned Commands and Evidence operations.
using System;

namespace Mega.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts
{
    public static class UnitFactory
    {
        public static IRecordCourseFactory CreateCourseFactory(TimeProvider time, long maximumRowBytes)
        { return new RecordCourseFactory(time, maximumRowBytes); }
        //◆ Invariant:    Construction is inert. The legal row limit includes the whole frame head and chain digest.
        public static void Create(TimeProvider time, long maximumRowBytes, out IRecordControl control,
            out IRecordCommands commands, out IRecordCapture capture, out IRecordWork work, out IRecordRead read)
        {
            var course = new ExecutionFactRecord(new RecordFiles(time), new RecordRetirement(),
                new RecordCourseState(), time, maximumRowBytes);
            control = course;
            commands = course;
            capture = course;
            work = course;
            read = course;
        }
    }
}
