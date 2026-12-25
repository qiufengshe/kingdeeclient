using System;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Kingdee.CDP.WebApi.SDK;

public class ApiQueryServiceRequest : ApiServiceRequest
{
    public ApiQueryServiceRequest(string serverUrl, bool async, Encoding encoder, CookieContainer cookies, string servicename, object[]? parameters)
        : base(serverUrl, async, encoder, cookies, servicename, parameters)
    {
    }

    internal ApiQueryServiceRequest(string serverUrl, bool async, Encoding encoder, CookieContainer cookies,
                                    string servicename, object[]? parameters, Uri serviceUri)
        : base(serverUrl, async, encoder, cookies, servicename, parameters, serviceUri)
    {
    }

    protected override byte[] BuildJsonBytes()
    {
        return JsonConfig.WriteJsonBytes(
            Parameters,
            static (writer, parameters) =>
            {
                writer.WriteStartObject();
                writer.WritePropertyName("parameters");
                JsonSerializer.Serialize(writer, parameters, JsonConfig.Options);
                writer.WriteString("beginmethod", ConstDefine.BEGINMETHOD_Method);
                writer.WriteString("querymethod", ConstDefine.QUERYMETHOD_Method);
                writer.WriteEndObject();
            },
            512);
    }
}
