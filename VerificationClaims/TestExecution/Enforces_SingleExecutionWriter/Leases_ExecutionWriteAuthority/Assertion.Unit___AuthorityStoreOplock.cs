// ◆ Owed real-effects own-unit progress and exclusive native-use claims. The watchdog bounds the fixture, never
//   simulates the product cut.
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Mega.SharedPrimitives.Calculates_MonotonicCuts;
using Mega.TestExecution.Enforces_SingleExecutionWriter;
using Mega.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority;
using Xunit;

namespace Mega.Tests.TestExecution.Enforces_SingleExecutionWriter.Leases_ExecutionWriteAuthority
{
    // [Constraint] Discover the one fixture-owned file through the actual store; no private lock filename or encoded
    //   layout is asserted.
    public sealed class AuthorityStoreOplockUnitTest : IDisposable
    {
        public AuthorityStoreOplockUnitTest() { throw new global::System.NotImplementedException("owed"); }
        [Fact]
        public void Take_DifferentExecutionProgresses_BeforeTheOtherNativeOpenReturns() { throw new global::System.NotImplementedException("owed"); }
        [Fact]
        public void Release_DifferentExecutionProgresses_BeforeTheOtherNativeOpenReturns() { throw new global::System.NotImplementedException("owed"); }
        [Fact]
        public void SameExecutionPending_IsUnavailableOrReleaseUnknown_ThenSettlesNormally() { throw new global::System.NotImplementedException("owed"); }
        // [Constraint] A real native sharing denial reached after the original cut lapsed (a controlled late-denial
        //   schedule): another store really holds the file; the contender's controlled clock advances 11 s on every
        //   read, so the claim reads 0, the pre-open check 11, and the final classification 22 against a 20 s cut.
        //   Elapsed-first: Expired, never Busy.
        [Fact]
        public void Take_LateNativeSharingDenial_AnswersExpired_NotBusy() { throw new global::System.NotImplementedException("owed"); }

        public void Dispose() { throw new global::System.NotImplementedException("owed"); }
    }
}
