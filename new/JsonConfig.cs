using System;
using System.Buffers;
using System.Collections.Generic;
using System.Text;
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

    /// <summary>使用 Utf8JsonWriter 构建紧凑 JSON（一次分配，避免 JObject 中间对象）。</summary>
    internal static string WriteJson(Action<Utf8JsonWriter> write, int initialCapacity = 256)
    {
        return Encoding.UTF8.GetString(WriteJsonBytes(write, initialCapacity));
    }

    internal static byte[] WriteJsonBytes(Action<Utf8JsonWriter> write, int initialCapacity = 256)
    {
        var buffer = new ArrayBufferWriter<byte>(initialCapacity);
        using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
        {
            write(writer);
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
