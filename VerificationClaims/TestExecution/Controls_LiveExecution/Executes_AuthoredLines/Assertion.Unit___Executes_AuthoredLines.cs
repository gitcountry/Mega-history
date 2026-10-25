// ◆ Intent only: owed AuthoredLineProtocol cases for Executes_AuthoredLines; CommandSemantics and LineStanding have
//   their own Facts.

namespace Mega.Tests.TestExecution.Controls_LiveExecution.Executes_AuthoredLines
{
    // [Constraint] Owed protocol cases, over contract-valid substitutes of the record, browser and capture offers
    //   and controlled time:
    //   - a malformed typed line is refused before admission, never read from Command;
    //   - accepted set endpoints (100 ms, 90 s) and reset govern later lines only, each line keeping the one budget it
    //     arrived under;
    //   - a set just outside the range is admitted and recorded as a truthful blocking failure, with the old setting
    //     and its source unchanged and no browser call;
    //   - the authored identity and fields reach the record exactly;
    //   - verification and wait polling at the private 20 ms interval, unchanged in PerformRequest.PollInterval:
    //     early satisfaction, expiry once, the wait bounded by the remaining original cut, and cancellation;
    //   - an action is never retried by a polling case;
    //   - result mapping, uncertainty and the capture boundary on every exit.
    //   Blocking continuation through real history waits for the real Pair.
    // [Constraint] Owed SettleOwed cases: the frozen Participant facts, then the result or uncertainty, then the
    //   closing boundary at its frozen endpoint, each resent with identical values; None once all are durable, Owed
    //   while one is not, Refused for a permanent refusal that is kept and reported while the values after it are
    //   still sent. Twin: nothing owed answers None without a call.
    // [Constraint] Owed result mapping by the answer's own EndedByLoss, each with its twin:
    //   - an issued line answering unknown with EndedByLoss n records uncertainty ProviderLost, and without one
    //     CompletionUnobserved; an establish line whose Open or Navigate a loss ended records ProviderLost (twin: a
    //     Failed answer records Failed);
    //   - a read-only verification or a Neutral or verification wait, still Admitted, with EndedByLoss n records
    //     uncertainty ProviderLost with a null attempt and no issuance, never Unobservable, WaitExpired or no fact
    //     (twins: without one, no result; a completed expiry records WaitExpired; a local setting never records
    //     ProviderLost). For a verification line this row is pending Root's decision between ProviderLost and
    //     Completed Unobservable;
    //   - AttributedCommand(n) answers that line's full reference (execution id, admission id and sequence as its
    //     admission answered them) once it returned, and null for another sequence, for 0 and while it is in progress
    //     (twin: an auxiliary exit with EndedByLoss 0 leaves it null).
    internal sealed class Executes_AuthoredLinesUnitTest
    {
    }
}
