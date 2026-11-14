//◆ Scope: Declare owed provider and page-lifecycle cases of the read-only same-origin HTTP status check.

namespace Mega.Tests.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    //◆ Scope:
    //◆   Covers:     Owed, real Chrome against the loopback server: 200 and 404 are each observed from exactly one
    //◆               logged GET. A held answer fails at the operation budget. A 302 to a second loopback origin is
    //◆               observed as 302 and that origin's log stays empty. The browser's cookie is absent from the
    //◆               check, and the check's Set-Cookie is absent from the next browser request. A page on a file or
    //◆               data URL is refused before any request. A path starting with two slashes never leaves the
    //◆               page's origin.
    //◆   Excludes:   An implemented Fact.

    //◆ Scope:
    //◆   Covers:     Owed, page lifecycle with the provider substitute: the check is issued once and never replayed
    //◆               on re-drive. An equal status succeeds; a different status fails and the course continues.
    //◆   Excludes:   An implemented Fact.

    //◆ Scope:
    //◆   Covers:     Owed mutations that must each turn a case red: keep the default 20 redirects; send through the
    //◆               browser context's request context; send a second time on a retry.
    //◆   Excludes:   An implemented Fact.
    internal sealed class HttpStatusCheckUnitTest
    {
    }
}
