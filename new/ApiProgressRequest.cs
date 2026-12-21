using System;
using System.Net;
using System.Text;

namespace Kingdee.CDP.WebApi.SDK;

internal sealed class ApiProgressRequest : ApiRequest
{
    private readonly Uri _serviceUri;

    public override Uri ServiceUri => _serviceUri;

    internal ApiProgressRequest(string serverUrl, bool async, Encoding encoder, CookieContainer cookies, string reqId)
        : base(serverUrl, async, encoder, cookies)
    {
        _serviceUri = new Uri(new Uri(serverUrl), (async ? "_prs_.kdsvc?rid=" : "_pr_.kdsvc?rid=") + reqId);
    }

    internal override byte[] GetRequestBodyBytes()
    {
        return JsonConfig.WriteJsonBytes(
            Version,
            static (writer, version) =>
            {
                writer.WriteStartObject();
                writer.WriteNumber("format", 1);
                writer.WriteString("useragent", "ApiClient");
                writer.WriteString("timestamp", DateTime.Now);
                writer.WriteString("v", version);
                writer.WriteEndObject();
            },
            128);
    }
}
