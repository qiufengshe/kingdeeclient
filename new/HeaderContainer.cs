using System;
using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Threading;

namespace Kingdee.CDP.WebApi.SDK;

internal sealed class HeaderContainer
{
    private const string ApiAuthVersion = "2.0";
    private const string SignHeaders = "x-api-timestamp,x-api-nonce";

    private readonly string? _xApiClientID;
    private readonly string? _xApiSec;
    private readonly string _appKey;
    private readonly string _appDataBase64;
    private readonly string _appSignature;
    private string? _sid;

    public string? SID
    {
        get => Volatile.Read(ref _sid);
        set => Volatile.Write(ref _sid, value);
    }

    public HeaderContainer(string acctID, string appID, string appSec, string userName, int lcid, string? orgNum)
    {
        if (appID.IndexOf('_') is int underscore and > -1)
        {
            _xApiClientID = appID[..underscore];
            _xApiSec = EnDecode.DecryptAppSecret(appID[(underscore + 1)..]);
        }
        else
        {
            _xApiClientID = string.Empty;
            _xApiSec = string.Empty;
        }

        _appKey = appID;
        string appData = $"{acctID},{userName},{lcid.ToString(CultureInfo.InvariantCulture)},{orgNum}";
        _appDataBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(appData));
        _appSignature = EnDecode.HmacSHA256(appID + appData, appSec, Encoding.UTF8, isHex: true);
    }

    internal void ApplyHeaders(HttpRequestMessage message, Uri uri)
    {
        if (!string.IsNullOrWhiteSpace(_xApiClientID))
        {
            string nonce = Guid.NewGuid().ToString("N");
            string timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
            message.Headers.TryAddWithoutValidation(ConstDefine.X_Api_ClientID, _xApiClientID);
            message.Headers.TryAddWithoutValidation(ConstDefine.X_Api_Auth_Version, ApiAuthVersion);
            message.Headers.TryAddWithoutValidation(ConstDefine.X_Api_Signheaders, SignHeaders);
            message.Headers.TryAddWithoutValidation(ConstDefine.X_Api_Nonce, nonce);
            message.Headers.TryAddWithoutValidation(ConstDefine.X_Api_Timestamp, timestamp);
            string signMessage = $"POST\n{EnDecode.UrlEncodeWithUpperCode(uri.PathAndQuery, Encoding.ASCII)}\n\nx-api-nonce:{nonce}\nx-api-timestamp:{timestamp}\n";
            message.Headers.TryAddWithoutValidation(
                ConstDefine.X_Api_Signature,
                EnDecode.HmacSHA256(signMessage, _xApiSec ?? string.Empty, Encoding.ASCII, isHex: true));
        }

        if (_appKey.Length != 0)
        {
            message.Headers.TryAddWithoutValidation(ConstDefine.X_KD_AppKey, _appKey);
        }
        message.Headers.TryAddWithoutValidation(ConstDefine.X_KD_AppData, _appDataBase64);
        message.Headers.TryAddWithoutValidation(ConstDefine.X_KD_Signature, _appSignature);
        string? sid = SID;
        if (!string.IsNullOrWhiteSpace(sid))
        {
            message.Headers.TryAddWithoutValidation(ConstDefine.KDSERVICE_SESSIONID, sid);
        }
    }
}
