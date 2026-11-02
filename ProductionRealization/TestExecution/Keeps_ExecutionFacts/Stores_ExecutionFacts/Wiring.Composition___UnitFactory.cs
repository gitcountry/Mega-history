//◆ Construct one execution record course with independently owned Commands and Evidence operations.
//◆ Best-known arts: composition root; explicit bounded resource ownership.
//◇ Minimal sufficiency: one record instance exposes narrow ports without forwarding wrappers or registries.
using System;

namespace Mega.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts
{
    public static class UnitFactory
    {
        public static IRecordCourseFactory CreateCourseFactory(TimeProvider time, long maximumRowBytes)
        { return new RecordCourseFactory(time, maximumRowBytes); }
        //◆ Construction opens no file: the returned control's own Open acquires this course's Commands stream, the
        //◆  first actual Evidence operation acquires Evidence under its own slot, and only Close retires whichever
        //◆  were acquired. maximumRowBytes bounds one whole framed row, head and chain digest included.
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
