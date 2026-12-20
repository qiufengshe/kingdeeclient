using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Kingdee.CDP.WebApi.SDK.DataEntify;
using Xunit;
using static Kingdee.CDP.WebApi.SDK.Tests.TestUtil;

namespace Kingdee.CDP.WebApi.SDK.Tests;

public class JsonAndEntityTests
{
    [Fact]
    public void JsonObject_GetSetEnumerate_AndMissingProperty()
    {
        var jo = JsonObject.Parse("{\"a\":1,\"b\":\"x\"}");
        Assert.Equal(1, jo.GetValue<int>("a"));
        Assert.Equal("x", jo.GetValue<string>("b"));
        jo.SetValue("c", 2.5);
        jo.SetValue("d", "v");
        using (var doc = JsonDocument.Parse(jo.ToString()))
        {
            Assert.Equal(1, doc.RootElement.GetProperty("a").GetInt32());
            Assert.Equal(2.5, doc.RootElement.GetProperty("c").GetDouble());
            Assert.Equal("v", doc.RootElement.GetProperty("d").GetString());
        }
        var dict = jo.ToDictionary(kv => kv.Key, kv => kv.Value);
        Assert.Equal("x", dict["b"]);
        var ex = Assert.Throws<ServiceException>(() => jo.GetValue<int>("missing"));
        Assert.Contains("missing", ex.Message);
    }

    [Fact]
    public void JsonArray_ConvertToAndEnumeration()
    {
        var ja = JsonArray.Parse("[{\"Percentage\":10,\"Message\":\"m\"}]");
        var items = ja.ConvertTo<ProgressInfo>().ToList();
        Assert.Single(items);
        Assert.Equal(10, items[0].Percentage);
        Assert.Equal("m", items[0].Message);
        Assert.Single(JsonArray.Parse(ja.ToString()));

        var indexed = JsonArray.Parse("[{\"a\":1},{\"a\":2}]").ToList();
        Assert.Equal(2, indexed.Count);
        Assert.Equal(1, indexed[0].GetValue<int>("a"));
        Assert.Equal(2, indexed[1].GetValue<int>("a"));
    }

    [Fact]
    public void JsonObjectDeserialize_GenericAndSimplePaths()
    {
        var rows = JsonObject.Deserialize<List<List<object>>>("[[\"A\",1]]");
        Assert.Single(rows);
        Assert.Equal("A", rows[0][0]);
        Assert.Equal(1L, rows[0][1]);
        Assert.Equal("abc", JsonObject.Deserialize<string>("abc"));
        Assert.Equal("", JsonObject.Deserialize<string>(""));
        Assert.Equal(0, JsonObject.Deserialize<int>(""));
    }

    [Fact]
    public void ApiRequest_BaseJsonObjectSerialization_IsLazyInitialized()
    {
        var raw = new ApiRequest(BaseUrl, false, Encoding.UTF8, new CookieContainer());
        raw.SetValue("k", "v");
        Assert.Equal("v", raw.GetValue<string>("k"));
        Assert.Contains("\"k\":\"v\"", raw.ToJsonString());
    }

    [Fact]
    public async Task ExecuteBillQuery_ConvertsPrimitiveTypes()
    {
        var handler = new FakeHandler((req, body, ct) =>
            Task.FromResult(JsonResponse("[[\"a\",1,1.5,true,null]]")));
        using var api = new K3CloudApi(handler, BaseUrl);

        var rows = api.ExecuteBillQuery("{\"FormId\":\"BD_X\"}");
        Assert.NotNull(rows);
        Assert.Single(rows!);
        Assert.Equal(5, rows![0].Count);
        var row = rows![0];
        Assert.IsType<string>(row[0]);
        Assert.Equal("a", row[0]);
        Assert.Equal(1L, row[1]);
        Assert.Equal(1.5, row[2]);
        Assert.Equal(true, row[3]);
        Assert.Null(row[4]);

        var asyncRows = await api.ExecuteBillQueryAsync("{}");
        Assert.NotNull(asyncRows);
        Assert.IsType<string>(asyncRows![0][0]);
    }

    [Fact]
    public void Entities_SerializeAndParse()
    {
        var reqBody = new RequestBodyObject(new object[] { "x", 1 }).ToJson();
        using (var doc = JsonDocument.Parse(reqBody))
        {
            var root = doc.RootElement;
            Assert.Equal(2, root.GetProperty("parameters").GetArrayLength());
            Assert.Equal("BeginQueryImpl", root.GetProperty("beginmethod").GetString());
            Assert.Equal("QueryAsyncResult", root.GetProperty("querymethod").GetString());
        }

        var qp = new QueryParam { FormId = "BD_X", FieldKeys = "FID", StartRow = 10, Limit = 20 };
        using (var doc = JsonDocument.Parse(qp.ToJson()))
        {
            Assert.Equal("BD_X", doc.RootElement.GetProperty("FormId").GetString());
            Assert.Equal(10, doc.RootElement.GetProperty("StartRow").GetInt32());
            Assert.Equal(20, doc.RootElement.GetProperty("Limit").GetInt32());
        }

        var saveResult = SaveResult.Parse<SaveResult>("{\"result\":{\"id\":\"1\",\"responseStatus\":{\"isSuccess\":true}}}");
        Assert.Equal("1", saveResult.Result?.Id);
        Assert.True(saveResult.Result?.ResponseStatus?.IsSuccess);

        var sp = new SaveParam<QueryParam>(qp) { IsAutoSubmitAndAudit = true };
        using (var doc = JsonDocument.Parse(sp.ToJson()))
        {
            Assert.True(doc.RootElement.TryGetProperty("Model", out var model));
            Assert.Equal("BD_X", model.GetProperty("FormId").GetString());
            Assert.True(doc.RootElement.GetProperty("IsAutoSubmitAndAudit").GetBoolean());
        }
    }
}
