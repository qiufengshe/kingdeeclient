using System;
using System.Collections.Generic;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kingdee.CDP.WebApi.SDK;

/// <summary>
/// 集中管理 System.Text.Json 配置，行为尽量与官方 SDK 使用的 Newtonsoft.Json 保持一致。
/// </summary>
internal static class JsonConfig
{
    internal static readonly JsonSerializerOptions Options = CreateOptions();

    internal static readonly JsonWriterOptions WriterOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            NumberHandling = JsonNumberHandling.AllowReadingFromString,
            AllowTrailingCommas = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            WriteIndented = false,
        };
        options.Converters.Add(ObjectPrimitiveConverter.Instance);
        return options;
    }

    /// <summary>使用 Utf8JsonWriter 构建紧凑 JSON（池化缓冲区 + 一次结果拷贝，避免中间对象）。</summary>
    internal static byte[] WriteJsonBytes<TState>(TState state, Action<Utf8JsonWriter, TState> write, int initialCapacity = 256)
    {
        using var buffer = new PooledBufferWriter(initialCapacity);
        using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
        {
            write(writer, state);
            writer.Flush();
        }
        return buffer.WrittenSpan.ToArray();
    }
}

/// <summary>
/// 反序列化到 object 时输出 .NET 基元类型（与 Newtonsoft.Json 行为一致），
/// 而不是 System.Text.Json 默认的 JsonElement。
/// </summary>
internal sealed class ObjectPrimitiveConverter : JsonConverter<object>
{
    internal static readonly ObjectPrimitiveConverter Instance = new();

    public override object? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => ReadValue(ref reader);

    private static object? ReadValue(ref Utf8JsonReader reader)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.Number:
                if (reader.TryGetInt64(out var l)) return l;
                return reader.GetDouble();

            case JsonTokenType.String:
                return reader.GetString();

            case JsonTokenType.True:
                return true;

            case JsonTokenType.False:
                return false;

            case JsonTokenType.Null:
                return null;

            case JsonTokenType.StartArray:
            {
                var list = new List<object?>();
                while (true)
                {
                    if (!reader.Read()) throw new JsonException("Unexpected end of JSON array.");
                    if (reader.TokenType == JsonTokenType.EndArray) break;
                    list.Add(ReadValue(ref reader));
                }
                return list;
            }

            case JsonTokenType.StartObject:
            {
                var dict = new Dictionary<string, object?>();
                while (true)
                {
                    if (!reader.Read()) throw new JsonException("Unexpected end of JSON object.");
                    if (reader.TokenType == JsonTokenType.EndObject) break;
                    if (reader.TokenType != JsonTokenType.PropertyName) throw new JsonException("Expected JSON property name.");
                    string name = reader.GetString()!;
                    if (!reader.Read()) throw new JsonException("Unexpected end of JSON object.");
                    dict[name] = ReadValue(ref reader);
                }
                return dict;
            }

            default:
                throw new JsonException($"Unexpected JSON token {reader.TokenType}.");
        }
    }

    public override void Write(Utf8JsonWriter writer, object value, JsonSerializerOptions options)
    {
        switch (value)
        {
            case string s:
                writer.WriteStringValue(s);
                return;
            case int i:
                writer.WriteNumberValue(i);
                return;
            case long l:
                writer.WriteNumberValue(l);
                return;
            case bool b:
                writer.WriteBooleanValue(b);
                return;
            case double d:
                writer.WriteNumberValue(d);
                return;
            case decimal m:
                writer.WriteNumberValue(m);
                return;
            case float f:
                writer.WriteNumberValue(f);
                return;
            case short sh:
                writer.WriteNumberValue(sh);
                return;
            case byte by:
                writer.WriteNumberValue(by);
                return;
            case DateTime dt:
                writer.WriteStringValue(dt);
                return;
            case DateTimeOffset dto:
                writer.WriteStringValue(dto);
                return;
            case JsonElement element:
                element.WriteTo(writer);
                return;
        }
        var type = value.GetType();
        if (type == typeof(object))
        {
            writer.WriteStartObject();
            writer.WriteEndObject();
            return;
        }
        JsonSerializer.Serialize(writer, value, type, options);
    }
}
