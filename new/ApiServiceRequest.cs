using System;
using System.Collections.Generic;
using System.Net;
using System.Text;
using System.Text.Json;

namespace Kingdee.CDP.WebApi.SDK;

public class ApiServiceRequest : ApiRequest
{
    private readonly Uri _serviceUri;

    public string ServiceName { get; private set; }

    public List<object> Parameters { get; private set; }

    public override Uri ServiceUri => _serviceUri;

    public ApiServiceRequest(string serverUrl, bool async, Encoding encoder, CookieContainer cookies, string servicename, object[]? parameters)
        : this(serverUrl, async, encoder, cookies, servicename, parameters,
               new Uri(new Uri(serverUrl), async ? $"a\\{servicename}.common.kdsvc" : $"{servicename}.common.kdsvc"))
    {
    }

    internal ApiServiceRequest(string serverUrl, bool async, Encoding encoder, CookieContainer cookies,
                               string servicename, object[]? parameters, Uri serviceUri)
        : base(serverUrl, async, encoder, cookies)
    {
        ServiceName = servicename;
        Parameters = parameters is null ? [] : [with(capacity: parameters.Length), .. parameters];
        _serviceUri = serviceUri;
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

    protected virtual byte[] BuildJsonBytes()
    {
        // 直接序列化为 UTF-8 字节并写入 JSON 字符串，避免 parameters 的 UTF-16 中转分配。
        byte[] parameters = JsonSerializer.SerializeToUtf8Bytes(Parameters, JsonConfig.Options);
        return JsonConfig.WriteJsonBytes(
            (RequestId, Version, parameters),
            static (writer, state) =>
            {
                writer.WriteStartObject();
                writer.WriteNumber("format", 1);
                writer.WriteString("useragent", "ApiClient");
                writer.WriteString("rid", state.RequestId);
                writer.WriteString("parameters", state.parameters);
                writer.WriteString("timestamp", DateTime.Now);
                writer.WriteString("v", state.Version);
                writer.WriteEndObject();
            },
            parameters.Length + 256);
    }
}
