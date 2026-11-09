//◆ Scope:        Construct independent inert execution courses while preserving each actual unfinished native owner.
//◆ Best-known arts: composition root; linear resource ownership; independent consistency boundaries.
//◇ Minimal sufficiency: independent inert courses, without a lease service or live-course registry.
namespace Mega.TestExecution.Keeps_ExecutionFacts
{
    public interface IRecordCourseFactory
    {
        //◆ Invariant:    Construction is inert. The course's own Open acquires Commands, the first actual Evidence
        //◆               operation acquires Evidence, and Close retires actual custody.
        void Create(out IRecordControl control, out IRecordCommands commands, out IRecordCapture capture,
            out IRecordWork work);
    }
}
