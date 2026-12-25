using System;
using System.Security.Cryptography;
using System.Text;
using System.Web;

namespace Kingdee.CDP.WebApi.SDK;

public static class EnDecode
{
    private static readonly byte[] DesKey = Encoding.ASCII.GetBytes("KingdeeK");
    private static readonly byte[] DefaultAppSecretPwd = Encoding.UTF8.GetBytes("0054f397c6234378b09ca7d3e5debce7");
    private static readonly string?[] AsciiUrlEncoded = CreateAsciiUrlTable();

    private const int HmacStackKeyLimit = 256;
    private const int HmacStackMessageLimit = 1024;

    private static string?[] CreateAsciiUrlTable()
    {
        var table = new string?[128];
        for (int i = 0; i < 128; i++)
        {
            char c = (char)i;
            if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
            {
                continue;
            }
            string encoded = HttpUtility.UrlEncode(c.ToString(), Encoding.ASCII);
            if (encoded.Length > 1)
            {
                table[i] = encoded.ToUpperInvariant();
            }
        }
        return table;
    }

    public static string Encode(object data)
    {
        try
        {
            using var des = DES.Create();
            des.Key = DesKey;
            des.IV = DesKey;

            byte[] input = Encoding.UTF8.GetBytes(data?.ToString() ?? string.Empty);
            using ICryptoTransform encryptor = des.CreateEncryptor();
            byte[] output = encryptor.TransformFinalBlock(input, 0, input.Length);
            return Convert.ToBase64String(output);
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }

    public static string HmacSHA256(string message, string secret, Encoding encoding, bool isHex = false)
    {
        secret ??= string.Empty;
        Span<byte> hash = stackalloc byte[32];
        Span<byte> keyBuffer = stackalloc byte[HmacStackKeyLimit];
        Span<byte> messageBuffer = stackalloc byte[HmacStackMessageLimit];
        if (encoding.TryGetBytes(secret.AsSpan(), keyBuffer, out int keyCount)
            && encoding.TryGetBytes(message.AsSpan(), messageBuffer, out int messageCount))
        {
            HMACSHA256.HashData(keyBuffer[..keyCount], messageBuffer[..messageCount], hash);
        }
        else
        {
            byte[] keyBytes = encoding.GetBytes(secret);
            byte[] messageBytes = encoding.GetBytes(message);
            HMACSHA256.HashData(keyBytes, messageBytes, hash);
        }

        if (isHex)
        {
            if (encoding.CodePage is 65001 or 20127)
            {
                Span<byte> hex = stackalloc byte[64];
                Convert.TryToHexStringLower(hash, hex, out _);
                return Convert.ToBase64String(hex);
            }
            return Convert.ToBase64String(encoding.GetBytes(Convert.ToHexStringLower(hash)));
        }
        return Convert.ToBase64String(hash);
    }

    public static string ByteToHexStr(byte[] bytes)
    {
        if (bytes is null) return string.Empty;
        return Convert.ToHexString(bytes);
    }

    internal static string DecryptAppSecret(string appSecret)
    {
        if (appSecret.Length == 32)
        {
            return Convert.ToBase64String(XOREncode(Convert.FromBase64String(appSecret)));
        }
        return ROT13Encode(appSecret);
    }

    private static byte[] XOREncode(byte[] input)
    {
        string? configured = KingdeeConfig.Get("AppSecretPwd");
        byte[] keyBytes;
        if (!string.IsNullOrWhiteSpace(configured))
        {
            keyBytes = Encoding.UTF8.GetBytes(configured.Length < 24 ? configured.PadRight(24, '8') : configured);
        }
        else
        {
            keyBytes = DefaultAppSecretPwd;
        }

        byte[] output = new byte[input.Length];
        for (int i = 0; i < input.Length; i++)
        {
            output[i] = (byte)(input[i] ^ keyBytes[i]);
        }
        return output;
    }

    private static string ROT13Encode(string inputText)
    {
        var builder = new StringBuilder(inputText.Length);
        for (int i = 0; i < inputText.Length; i++)
        {
            char c = inputText[i];
            if (c >= 'a' && c <= 'm') c = (char)(c + 13);
            else if (c >= 'n' && c <= 'z') c = (char)(c - 13);
            else if (c >= 'A' && c <= 'M') c = (char)(c + 13);
            else if (c >= 'N' && c <= 'Z') c = (char)(c - 13);
            builder.Append(c);
        }
        return builder.ToString();
    }

    public static string UrlEncodeWithUpperCode(string str, Encoding encoding)
    {
        if (str.Length == 0)
        {
            return string.Empty;
        }
        if (encoding.CodePage is 65001 or 20127)
        {
            const int StackBufferLength = 512;
            Span<char> buffer = stackalloc char[StackBufferLength];
            string?[] table = AsciiUrlEncoded;
            int pos = 0;
            for (int i = 0; i < str.Length; i++)
            {
                char value = str[i];
                if (value >= 128)
                {
                    return EncodeSlow(str, encoding);
                }
                string? mapped = table[value];
                int length = mapped is null ? 1 : mapped.Length;
                if ((uint)(pos + length) > StackBufferLength)
                {
                    return EncodeSlow(str, encoding);
                }
                if (mapped is null)
                {
                    buffer[pos++] = value;
                }
                else
                {
                    mapped.AsSpan().CopyTo(buffer.Slice(pos));
                    pos += length;
                }
            }
            return new string(buffer.Slice(0, pos));
        }
        return EncodeSlow(str, encoding);
    }

    private static string EncodeSlow(string str, Encoding encoding)
    {
        var builder = new StringBuilder(str.Length + 16);
        if (encoding.CodePage is 65001 or 20127)
        {
            // ASCII / UTF-8 路径：查表输出，避免逐字符 HttpUtility 调用与临时字符串分配。
            for (int i = 0; i < str.Length; i++)
            {
                char value = str[i];
                if (value < 128)
                {
                    string? encoded = AsciiUrlEncoded[value];
                    if (encoded is null)
                    {
                        builder.Append(value);
                    }
                    else
                    {
                        builder.Append(encoded);
                    }
                }
                else
                {
                    AppendEncodedNonAscii(builder, value, encoding);
                }
            }
            return builder.ToString();
        }

        for (int i = 0; i < str.Length; i++)
        {
            char value = str[i];
            if ((value >= 'a' && value <= 'z') || (value >= 'A' && value <= 'Z') || (value >= '0' && value <= '9'))
            {
                builder.Append(value);
                continue;
            }
            if (value >= 128)
            {
                AppendEncodedNonAscii(builder, value, encoding);
                continue;
            }
            string single = value.ToString();
            string encoded = HttpUtility.UrlEncode(single, encoding);
            if (encoded.Length > 1)
            {
                builder.Append(encoded.ToUpperInvariant());
            }
            else
            {
                builder.Append(value);
            }
        }
        return builder.ToString();
    }

    private static void AppendEncodedNonAscii(StringBuilder builder, char value, Encoding encoding)
    {
        string single = value.ToString();
        // 按原 SDK 逻辑处理非 ASCII 字符
        string probe = HttpUtility.UrlEncode(single);
        if (probe.Length > 1)
        {
            builder.Append(HttpUtility.UrlEncode(single, encoding).ToUpperInvariant());
        }
        else
        {
            builder.Append(value);
        }
    }
}
