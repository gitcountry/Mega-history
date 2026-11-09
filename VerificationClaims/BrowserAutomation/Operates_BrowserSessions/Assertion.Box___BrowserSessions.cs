//◆ Scope:        Declare owed public BrowserSessions cases.
//◆ Best-known arts: public-interface testing; explicit incomplete coverage.
//◇ Minimal sufficiency: Names record intent without a fabricated passing assertion.

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions
{
    //◆ Scope:
    //◆   Owns:       Owed: establish, end, establish again. ReadBoundary keeps earlier and current session exits and
    //◆               disconnects with exact identity, without inferring expectedness. Loss order survives retirement,
    //◆               including events during it. Test retirement before terminal and concurrent re-asks: first close
    //◆               and stop, independent progress, current answers.
    //◆   Excludes:   An implemented Fact.

    //◆ Scope:
    //◆   Owns:       Owed EndedByLoss: disconnect during Open or Navigate names the session assigned at establishment
    //◆               start. EndSession’s own closure and healthy establish/end leave zero. Report page close/crash once
    //◆               with its session and Close/Retire context. Suppress only the provider’s own Close completion. Loss
    //◆               sequences start at one.
    //◆   Excludes:   An implemented Fact.
    internal sealed class BrowserSessionsBoxTest
    {
    }
}
