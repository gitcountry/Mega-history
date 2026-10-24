// ◆ Why the execution record refused a request: one explanation vocabulary shared by every offered operation.
using System;

namespace Mega.TestExecution.Maintains_ExecutionRecord
{


    public enum RefusalExplanation { None, Invalid, Foreign, Conflict, Closed, IncompatibleFormat, Corrupt, DigestMismatch, UnsupportedLoss, RecordingClosed, OperationMismatch, OriginalTenureEnded }
}
