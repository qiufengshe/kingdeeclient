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

    public override string ToJsonString()
    {
        return Encoding.UTF8.GetString(BuildJsonBytes());
    }

    internal override byte[] GetRequestBodyBytes()
    {
        byte[] utf8 = BuildJsonBytes();
        return Encoder.CodePage == 65001 ? utf8 : Encoder.GetBytes(Encoding.UTF8.GetString(utf8));
    }

    private byte[] BuildJsonBytes()
    {
        return JsonConfig.WriteJsonBytes(writer =>
        {
            writer.WriteStartObject();
            writer.WritePropertyName("parameters");
            JsonSerializer.Serialize(writer, Parameters, JsonConfig.Options);
            writer.WriteString("beginmethod", ConstDefine.BEGINMETHOD_Method);
            writer.WriteString("querymethod", ConstDefine.QUERYMETHOD_Method);
            writer.WriteEndObject();
        }, 512);
    }
}
