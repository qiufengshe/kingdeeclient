using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web;
using Xunit;
using static Kingdee.CDP.WebApi.SDK.Tests.TestUtil;

namespace Kingdee.CDP.WebApi.SDK.Tests;

public class EnDecodeTests
{
    private static string ReferenceUrlEncode(string str, Encoding encoding)
    {
        var builder = new StringBuilder(str.Length + 16);
        for (int i = 0; i < str.Length; i++)
        {
            char value = str[i];
            if ((value >= 'a' && value <= 'z') || (value >= 'A' && value <= 'Z') || (value >= '0' && value <= '9'))
            {
                builder.Append(value);
                continue;
            }
            string single = value.ToString();
            if (single.Length == 1 && value >= 128)
            {
                string probe = HttpUtility.UrlEncode(single);
                if (probe.Length > 1)
                {
                    builder.Append(HttpUtility.UrlEncode(single, encoding).ToUpperInvariant());
                }
                else
                {
                    builder.Append(value);
                }
                continue;
            }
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

    private static string ReferenceHmac(string message, string secret, Encoding encoding, bool isHex)
    {
        byte[] hash = HMACSHA256.HashData(encoding.GetBytes(secret), encoding.GetBytes(message));
        return isHex
            ? Convert.ToBase64String(encoding.GetBytes(Convert.ToHexStringLower(hash)))
            : Convert.ToBase64String(hash);
    }

    [Fact]
    public void Encode_DesRoundtrip()
    {
        string enc = EnDecode.Encode("admin123中文");
        Assert.False(string.IsNullOrEmpty(enc));
        Assert.Equal("admin123中文", DesDecrypt(enc));
        Assert.Equal("中文abc123", DesDecrypt(EnDecode.Encode("中文abc123")));
    }

    [Fact]
    public void ByteToHexStr_Works()
    {
        Assert.Equal("0AFF", EnDecode.ByteToHexStr(new byte[] { 0x0a, 0xff }));
    }

    [Fact]
    public void HmacSHA256_Base64AndNullSecret()
    {
        string expected = Convert.ToBase64String(HMACSHA256.HashData(
            Encoding.UTF8.GetBytes("key"), Encoding.UTF8.GetBytes("abc")));
        Assert.Equal(expected, EnDecode.HmacSHA256("abc", "key", Encoding.UTF8));
        Assert.Equal(ReferenceHmac("abc", "", Encoding.UTF8, true), EnDecode.HmacSHA256("abc", null!, Encoding.UTF8, isHex: true));
    }

    [Fact]
    public void HmacSHA256_MatchesReferenceAcrossPaths()
    {
        Assert.Equal(ReferenceHmac("msg", "secret", Encoding.UTF8, true), EnDecode.HmacSHA256("msg", "secret", Encoding.UTF8, isHex: true));
        Assert.Equal(ReferenceHmac("msg", "secret", Encoding.ASCII, false), EnDecode.HmacSHA256("msg", "secret", Encoding.ASCII, isHex: false));
        string longMessage = new string('x', 3000);
        Assert.Equal(ReferenceHmac(longMessage, "secret", Encoding.UTF8, true), EnDecode.HmacSHA256(longMessage, "secret", Encoding.UTF8, isHex: true));
        Assert.Equal(ReferenceHmac("msg", "secret", Encoding.Unicode, true), EnDecode.HmacSHA256("msg", "secret", Encoding.Unicode, isHex: true));
    }

    [Theory]
    [InlineData("utf-8")]
    [InlineData("us-ascii")]
    [InlineData("utf-16")]
    public void UrlEncodeWithUpperCode_MatchesReference(string encodingName)
    {
        Encoding encoding = Encoding.GetEncoding(encodingName);
        string input = new string(Enumerable.Range(0, 128).Select(i => (char)i).ToArray()) + "中文😀 ";
        Assert.Equal(ReferenceUrlEncode(input, encoding), EnDecode.UrlEncodeWithUpperCode(input, encoding));
    }

    [Fact]
    public void UrlEncodeWithUpperCode_TypicalPath()
    {
        const string path = "/k3cloud/Kingdee.BOS.Service.common.kdsvc?a=1&b=x y";
        Assert.Equal(ReferenceUrlEncode(path, Encoding.ASCII), EnDecode.UrlEncodeWithUpperCode(path, Encoding.ASCII));
    }
}
