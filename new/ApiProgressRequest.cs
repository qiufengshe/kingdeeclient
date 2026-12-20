using System;
using System.Net;
using System.Text;

namespace Kingdee.CDP.WebApi.SDK;

internal class ApiProgressRequest : ApiRequest
{
    private readonly Uri _serviceUri;

    public override Uri ServiceUri => _serviceUri;

    internal ApiProgressRequest(string serverUrl, bool async, Encoding encoder, CookieContainer cookies, string reqId)
        : base(serverUrl, async, encoder, cookies)
    {
        _serviceUri = new Uri(new Uri(serverUrl), (async ? "_prs_.kdsvc?rid=" : "_pr_.kdsvc?rid=") + reqId);
    }
}
