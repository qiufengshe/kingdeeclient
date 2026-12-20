using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using StjJsonArray = System.Text.Json.Nodes.JsonArray;
using StjJsonObject = System.Text.Json.Nodes.JsonObject;

namespace Kingdee.CDP.WebApi.SDK;

public class JsonArray : IEnumerable<JsonObject>
{
    private readonly StjJsonArray _array;

    private JsonArray(string json)
    {
        if (JsonNode.Parse(json) is not StjJsonArray array)
        {
            throw new JsonException("JSON 字符串不是数组。");
        }
        _array = array;
    }

    protected JsonArray()
    {
        _array = new StjJsonArray();
    }

    public static JsonArray Parse(string json) => new(json);

    public IEnumerable<T> ConvertTo<T>()
    {
        foreach (var item in _array)
        {
            if (item is null)
            {
                yield return default!;
            }
            else
            {
                yield return item.Deserialize<T>(JsonConfig.Options)!;
            }
        }
    }

    public IEnumerator<JsonObject> GetEnumerator()
    {
        foreach (var item in _array)
        {
            if (item is null)
            {
                yield return new JsonObject(new StjJsonObject());
            }
            else if (item is StjJsonObject obj)
            {
                yield return new JsonObject(obj);
            }
            else
            {
                throw new JsonException("JSON 字符串不是对象。");
            }
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public override string ToString()
    {
        return _array.ToJsonString(JsonConfig.Options);
    }
}
