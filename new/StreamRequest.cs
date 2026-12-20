using System;
using System.Net;
using System.Text;

namespace Kingdee.CDP.WebApi.SDK;

internal class StreamRequest : ApiRequest
{
    public override Uri ServiceUri => new(new Uri(ServerUrl), "stream.kdsvc");

    public StreamRequest(string serverUrl, Encoding encoder, CookieContainer cookies)
        : base(serverUrl, async: true, encoder, cookies)
    {
    }
}
