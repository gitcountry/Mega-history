//◆ Scope: Require one shared native URI spelling for authored response rules and browser or API requests.
namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal interface IResponseProfileAddresses
    {
        //◆ Invariant:    Stateless managed parsing grants no network permission and owns no IO, cut or retirement.
        ResponseProfileAddress Parse(string value);
    }
}
