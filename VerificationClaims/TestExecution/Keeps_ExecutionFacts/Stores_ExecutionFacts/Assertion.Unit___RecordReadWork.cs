//◆ Declares owed forward-read work bounds at the record's actual received file port.
//◆ Best-known arts: counted-work testing; dependency inversion; independent cost oracle.
//◇ Minimal sufficiency: count actual ReadAt work without a public counter, wall-clock limit or benchmark framework.
using Xunit;

namespace Mega.Tests.TestExecution.Keeps_ExecutionFacts.Stores_ExecutionFacts
{
    public sealed class RecordReadWorkTest
    {
        //◆ Count actual IRecordFile.ReadAt bytes/calls through the real Protocol across many facts/windows.
        //◆ A page/request count cannot detect internal rescans. Physical cost remains a separate selected course.
        [Fact]
        public void ReadNext_UsesLinearForwardFileWorkAcrossManyFactsAndWindows()
        { throw new System.NotImplementedException(); }
    }
}
