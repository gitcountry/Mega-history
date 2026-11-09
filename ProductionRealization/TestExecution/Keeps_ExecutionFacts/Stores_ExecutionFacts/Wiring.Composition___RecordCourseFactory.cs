//◆ Scope:        Construct independent unopened record courses over the same frozen clock and legal row bound.
//◆ Best-known arts: construction-only composition; linear ownership; explicit open and close.
//◇ Minimal sufficiency: no active-course registry, discovery, lease, epoch or I/O occurs in this factory.
using System;

namespace Mega.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts
{
    internal sealed class RecordCourseFactory : IRecordCourseFactory
    {
        private readonly TimeProvider _time;
        private readonly long _maximumRowBytes;
        internal RecordCourseFactory(TimeProvider time, long maximumRowBytes)
        { _time = time; _maximumRowBytes = maximumRowBytes; }
        public void Create(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
            out IRecordWork work)
        {
            var files = new RecordFiles(_time);
            var retirement = new RecordRetirement();
            var state = new RecordCourseState();
            var course = new ExecutionFactRecord(files, retirement, state, _time, _maximumRowBytes);
            control = course; commands = course; capture = course; work = course;
        }
    }
}
