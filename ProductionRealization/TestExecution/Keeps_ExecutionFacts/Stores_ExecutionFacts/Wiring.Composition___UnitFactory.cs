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
        public static void Create(TimeProvider time, long maximumRowBytes, out IRecordControl control,
            out IRecordCommands commands, out IRecordCapture capture, out IRecordWork work, out IRecordRead read)
        { throw new System.NotImplementedException(); }
    }
}
