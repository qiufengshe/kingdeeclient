using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using StjJsonObject = System.Text.Json.Nodes.JsonObject;

namespace Kingdee.CDP.WebApi.SDK;

public class JsonObject : IEnumerable<KeyValuePair<string, string>>
{
    private StjJsonObject? _object;

    private StjJsonObject Object => _object ??= new StjJsonObject();

    private JsonObject(string json)
    {
        if (JsonNode.Parse(json) is not StjJsonObject obj)
        {
            throw new JsonException("JSON 字符串不是对象。");
        }
        _object = obj;
    }

    internal JsonObject(StjJsonObject obj)
    {
        _object = obj;
    }

    protected JsonObject()
    {
    }

    public static JsonObject Parse(string json) => new(json);

    public static T Deserialize<T>(string json)
    {
        if (string.IsNullOrEmpty(json))
        {
            if (typeof(T) == typeof(string))
            {
                return (T)(object)json!;
            }
            return default!;
        }
        if (typeof(T) == typeof(string)) return (T)(object)json;
        if (typeof(T).IsEnum) return (T)Enum.Parse(typeof(T), json, ignoreCase: true);
        if (typeof(T) == typeof(int)) return (T)(object)int.Parse(json, CultureInfo.InvariantCulture);
        if (typeof(T) == typeof(byte)) return (T)(object)byte.Parse(json, CultureInfo.InvariantCulture);
        if (typeof(T) == typeof(long)) return (T)(object)long.Parse(json, CultureInfo.InvariantCulture);
        if (typeof(T) == typeof(DateTime)) return (T)(object)DateTime.Parse(json, CultureInfo.InvariantCulture);
        if (typeof(T) == typeof(decimal)) return (T)(object)decimal.Parse(json, CultureInfo.InvariantCulture);
        if (typeof(T) == typeof(bool)) return (T)(object)bool.Parse(json);
        return JsonSerializer.Deserialize<T>(json, JsonConfig.Options)!;
    }

    public void SetValue(string prop, object? v)
    {
        JsonNode? node;
        if (v is null)
        {
            node = null;
        }
        else if (v.GetType().IsSimpleType())
        {
            node = v switch
            {
                string s => JsonValue.Create(s),
                int i => JsonValue.Create(i),
                long l => JsonValue.Create(l),
                short sh => JsonValue.Create(sh),
                byte b => JsonValue.Create(b),
                bool bo => JsonValue.Create(bo),
                double d => JsonValue.Create(d),
                float f => JsonValue.Create(f),
                decimal m => JsonValue.Create(m),
                DateTime dt => JsonValue.Create(dt),
                DateTimeOffset dto => JsonValue.Create(dto),
                char c => JsonValue.Create(c.ToString()),
                _ => JsonValue.Create(v.ToString()),
            };
        }
        else
        {
            node = JsonSerializer.SerializeToNode(v, v.GetType(), JsonConfig.Options);
        }
        Object[prop] = node;
    }

    public T GetValue<T>(string prop)
    {
        if (_object is not null && _object.TryGetPropertyValue(prop, out var node))
        {
            if (node is null) return default!;
            try
            {
                return node.GetValue<T>();
            }
            catch (Exception ex) when (ex is InvalidOperationException or FormatException)
            {
                return node.Deserialize<T>(JsonConfig.Options)!;
            }
        }
        throw new ServiceException("对象不包括属性" + prop);
    }

    public IEnumerator<KeyValuePair<string, string>> GetEnumerator()
    {
        if (_object is null)
        {
            yield break;
        }
        foreach (var item in _object)
        {
            yield return new KeyValuePair<string, string>(item.Key, item.Value?.ToString() ?? string.Empty);
        }
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public override string ToString()
    {
        return _object?.ToJsonString(JsonConfig.Options) ?? "{}";
    }

    internal T Deserialize<T>()
    {
        return Deserialize<T>(ToString());
    }
}
