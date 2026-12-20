using System;
using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Threading;

namespace Kingdee.CDP.WebApi.SDK;

internal class HeaderContainer
{
    private string? cachedAppKey;
    private string? cachedAppData;
    private string? cachedAppSignature;
    private string? _sid;

    public string? XApiAuthVersion { get; set; }

    public string? XApiClientID { get; set; }

    public string? XApiSec { get; set; }

    public string? XApiSignHeaders { get; set; }

    public string? XKDAppKey { get; set; }

    public string? XKDAppSec { get; set; }

    public string? XKDAcctID { get; set; }

    public string? XKDLCID { get; set; }

    public string? XKDUserName { get; set; }

    public string? XKDOrgNum { get; set; }

    public string? SID
    {
        get => Volatile.Read(ref _sid);
        set => Volatile.Write(ref _sid, value);
    }

    public HeaderContainer()
    {
        XApiAuthVersion = "V2.0";
        XApiSignHeaders = "x-api-timestamp,x-api-nonce";
    }

    /// <summary>预计算所有请求都相同的 X-Kd-* 头（Appdata / Signature），避免每次请求重复计算。</summary>
    internal void PrepareStaticHeaders()
    {
        string appKey = XKDAppKey ?? string.Empty;
        string appData = $"{XKDAcctID},{XKDUserName},{XKDLCID},{XKDOrgNum}";
        cachedAppKey = appKey;
        cachedAppData = Convert.ToBase64String(Encoding.UTF8.GetBytes(appData));
        cachedAppSignature = EnDecode.HmacSHA256(appKey + appData, XKDAppSec ?? string.Empty, Encoding.UTF8, isHex: true);
    }

    internal void ApplyHeaders(HttpRequestMessage message, Uri uri)
    {
        if (!string.IsNullOrWhiteSpace(XApiClientID))
        {
            string nonce = Guid.NewGuid().ToString("N");
            string timestampText = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
            message.Headers.TryAddWithoutValidation(ConstDefine.X_Api_ClientID, XApiClientID);
            message.Headers.TryAddWithoutValidation(ConstDefine.X_Api_Auth_Version, "2.0");
            message.Headers.TryAddWithoutValidation(ConstDefine.X_Api_Signheaders, XApiSignHeaders ?? string.Empty);
            message.Headers.TryAddWithoutValidation(ConstDefine.X_Api_Nonce, nonce);
            message.Headers.TryAddWithoutValidation(ConstDefine.X_Api_Timestamp, timestampText);
            string signMessage = $"POST\n{EnDecode.UrlEncodeWithUpperCode(uri.PathAndQuery, Encoding.ASCII)}\n\nx-api-nonce:{nonce}\nx-api-timestamp:{timestampText}\n";
            message.Headers.TryAddWithoutValidation(
                ConstDefine.X_Api_Signature,
                EnDecode.HmacSHA256(signMessage, XApiSec ?? string.Empty, Encoding.ASCII, isHex: true));
        }

        string appKeyValue = XKDAppKey ?? string.Empty;
        string appDataBase64;
        string signature;
        if (cachedAppData is not null && cachedAppSignature is not null && cachedAppKey == appKeyValue)
        {
            appDataBase64 = cachedAppData;
            signature = cachedAppSignature;
        }
        else
        {
            string appData = $"{XKDAcctID},{XKDUserName},{XKDLCID},{XKDOrgNum}";
            appDataBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(appData));
            signature = EnDecode.HmacSHA256(appKeyValue + appData, XKDAppSec ?? string.Empty, Encoding.UTF8, isHex: true);
        }

        if (appKeyValue.Length != 0)
        {
            message.Headers.TryAddWithoutValidation(ConstDefine.X_KD_AppKey, appKeyValue);
        }
        message.Headers.TryAddWithoutValidation(ConstDefine.X_KD_AppData, appDataBase64);
        message.Headers.TryAddWithoutValidation(ConstDefine.X_KD_Signature, signature);
        if (!string.IsNullOrWhiteSpace(SID))
        {
            message.Headers.TryAddWithoutValidation(ConstDefine.KDSERVICE_SESSIONID, SID);
        }
    }
}
