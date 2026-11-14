//◆ Scope: Declare owed provider and page-lifecycle cases of an action row's declared request observation.

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Scope:
    //◆   Covers:     Owed, real Chrome against the loopback server: the declared POST answered with the expected
    //◆               status inside the close point passes. A slow request sent before the window opened and
    //◆               answered inside it does not count. Another method, another path and a popup page's request do
    //◆               not count. Two matching requests, and a 200 ms poll of the declared path, settle unknown. A
    //◆               different status fails. An answer held past the close point settles unknown. No match fails
    //◆               as not observed. After each, the next row and a new page see no window carried over.
    //◆   Excludes:   An implemented Fact.

    //◆ Scope:
    //◆   Covers:     Owed, page lifecycle with the provider substitute: an action that did not complete keeps its
    //◆               own result. Each window verdict gives its result kind and stage code, with one detail holding
    //◆               the request identity and one status cell. A declaration on another intent is refused before
    //◆               dispatch. The expected status never reaches the provider.
    //◆   Excludes:   An implemented Fact.

    //◆ Scope:
    //◆   Covers:     Owed mutations that must each turn a case red: pass on the first expected response; select the
    //◆               response by status; pair a response by URL instead of its request; count a request whose event
    //◆               arrived before the window opened; leave the window open after the row.
    //◆   Excludes:   An implemented Fact.
    internal sealed class RequestObservationUnitTest
    {
    }
}
