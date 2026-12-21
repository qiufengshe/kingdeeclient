using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Kingdee.CDP.WebApi.SDK;

/// <summary>
/// 替代 App.config 的 JSON 配置读取器，默认读取应用目录下的 appsettings.json。
/// 支持扁平键（如 "X-KDApi-ServerUrl"）与嵌套的 "Kingdee" 节点，键名大小写不敏感。
/// 可通过 <see cref="FilePath"/> 或环境变量 KINGDEE_CONFIG_PATH 指定配置文件路径。
/// </summary>
public static class KingdeeConfig
{
    /// <summary>默认配置文件名。</summary>
    public const string DefaultFileName = "appsettings.json";

    /// <summary>用于指定配置文件路径的环境变量名。</summary>
    public const string PathEnvironmentVariable = "KINGDEE_CONFIG_PATH";

    /// <summary>嵌套配置节点名（可选）。</summary>
    public const string SectionName = "Kingdee";

    private sealed record Snapshot(string Path, DateTime LastWriteTimeUtc, long Length, Dictionary<string, string> Values);

    private static readonly object Sync = new();
    private static readonly JsonDocumentOptions DocumentOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    private static string? _filePath;
    private static Snapshot? _snapshot;

    /// <summary>
    /// 显式指定配置文件路径；为 null 或空时依次使用环境变量、应用目录、当前工作目录下的 appsettings.json。
    /// </summary>
    public static string? FilePath
    {
        get
        {
            lock (Sync)
            {
                return _filePath;
            }
        }
        set
        {
            lock (Sync)
            {
                _filePath = string.IsNullOrWhiteSpace(value) ? null : value;
                _snapshot = null;
            }
        }
    }

    /// <summary>清除已缓存的配置，下次读取时重新加载文件。</summary>
    public static void Reload()
    {
        lock (Sync)
        {
            _snapshot = null;
        }
    }

    /// <summary>读取配置项；不存在时返回 null。</summary>
    public static string? Get(string key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return null;
        }
        lock (Sync)
        {
            Snapshot? snapshot = GetSnapshot();
            if (snapshot is null)
            {
                return null;
            }
            return snapshot.Values.TryGetValue(key, out string? value) ? value : null;
        }
    }

    /// <summary>批量读取配置项，只检查一次配置文件状态，顺序与 keys 一致；不存在时为 null。</summary>
    internal static string?[] GetMany(string[] keys)
    {
        var result = new string?[keys.Length];
        if (keys.Length == 0)
        {
            return result;
        }
        lock (Sync)
        {
            Snapshot? snapshot = GetSnapshot();
            if (snapshot is null)
            {
                return result;
            }
            for (int i = 0; i < keys.Length; i++)
            {
                string key = keys[i];
                if (!string.IsNullOrEmpty(key) && snapshot.Values.TryGetValue(key, out string? value))
                {
                    result[i] = value;
                }
            }
        }
        return result;
    }

    private static Snapshot? GetSnapshot()
    {
        string path = ResolvePath();
        var info = new FileInfo(path);
        if (!info.Exists)
        {
            _snapshot = null;
            return null;
        }

        DateTime lastWrite = info.LastWriteTimeUtc;
        long length = info.Length;
        Snapshot? current = _snapshot;
        if (current is not null
            && string.Equals(current.Path, path, StringComparison.OrdinalIgnoreCase)
            && current.LastWriteTimeUtc == lastWrite
            && current.Length == length)
        {
            return current;
        }

        string json;
        try
        {
            json = File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return current is not null
                && string.Equals(current.Path, path, StringComparison.OrdinalIgnoreCase)
                ? current
                : null;
        }

        // 快照记录读取前的文件元数据：若读取期间文件被修改，下次 Get 会因元数据不一致而重新加载，
        // 避免把旧内容与新时间戳绑定导致永久缓存脏数据。
        var snapshot = new Snapshot(path, lastWrite, length, Parse(json, path));
        _snapshot = snapshot;
        return snapshot;
    }

    private static string ResolvePath()
    {
        if (!string.IsNullOrWhiteSpace(_filePath))
        {
            return _filePath!;
        }
        string? env = Environment.GetEnvironmentVariable(PathEnvironmentVariable);
        if (!string.IsNullOrWhiteSpace(env))
        {
            return env!;
        }
        string baseDirPath = System.IO.Path.Combine(AppContext.BaseDirectory, DefaultFileName);
        if (File.Exists(baseDirPath))
        {
            return baseDirPath;
        }
        string currentDirPath = System.IO.Path.Combine(Directory.GetCurrentDirectory(), DefaultFileName);
        if (File.Exists(currentDirPath))
        {
            return currentDirPath;
        }
        return baseDirPath;
    }

    private static Dictionary<string, string> Parse(string json, string path)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using JsonDocument document = JsonDocument.Parse(json, DocumentOptions);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                return values;
            }
            foreach (JsonProperty property in document.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind == JsonValueKind.Object)
                {
                    if (string.Equals(property.Name, SectionName, StringComparison.OrdinalIgnoreCase))
                    {
                        foreach (JsonProperty nested in property.Value.EnumerateObject())
                        {
                            AddValue(values, nested);
                        }
                    }
                    continue;
                }
                AddValue(values, property);
            }
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException($"配置文件 \"{path}\" 不是有效的 JSON：{ex.Message}", ex);
        }
        return values;
    }

    private static void AddValue(Dictionary<string, string> values, JsonProperty property)
    {
        string? value = property.Value.ValueKind switch
        {
            JsonValueKind.String => property.Value.GetString(),
            JsonValueKind.Number => property.Value.GetRawText(),
            JsonValueKind.True => "true",
            JsonValueKind.False => "false",
            _ => null,
        };
        if (value is null)
        {
            values.Remove(property.Name);
        }
        else
        {
            values[property.Name] = value;
        }
    }
}
