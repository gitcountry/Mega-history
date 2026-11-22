//◆ Scope: Give authored rules and native request events one paired canonical HTTP(S) address and host spelling.
using System;

namespace Mega.BrowserAutomation.Operates_BrowserSessions.Conducts_PageLifecycle
{
    internal sealed class ResponseProfileAddresses : IResponseProfileAddresses
    {
        public ResponseProfileAddress Parse(string value)
        {
            Uri uri;
            if (string.IsNullOrEmpty(value) || !Uri.TryCreate(value, UriKind.Absolute, out uri)
                || uri.Scheme != "http" && uri.Scheme != "https") return null;
            try
            {
                var normalized = new UriBuilder(uri) { Host = uri.IdnHost.ToLowerInvariant() };
                return new ResponseProfileAddress(normalized.Uri.AbsoluteUri, normalized.Uri.IdnHost.ToLowerInvariant(),
                    uri.UserInfo.Length != 0, uri.Fragment.Length != 0);
            }
            catch (ArgumentException) { return null; }
            catch (UriFormatException) { return null; }
        }
    }
}
