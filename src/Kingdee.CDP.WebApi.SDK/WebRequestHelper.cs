using System;
using System.Configuration;
using System.Net;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;

namespace Kingdee.CDP.WebApi.SDK;

public class WebRequestHelper
{
	[Flags]
	public enum SecurityProtocolTypeEnum
	{
		Ssl3 = 0x30,
		Tls = 0xC0,
		Tls11 = 0x300,
		Tls12 = 0xC00
	}

	private static void SetSecurityProtocol(Uri uri)
	{
		if (uri.Scheme.Equals("https", StringComparison.CurrentCultureIgnoreCase))
		{
			ServicePointManager.SecurityProtocol = SecurityProtocolType.Ssl3 | SecurityProtocolType.Tls | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls12;
		}
		ServicePointManager.ServerCertificateValidationCallback = (ServicePointManager.ServerCertificateValidationCallback = (object _003Cp0_003E, X509Certificate _003Cp1_003E, X509Chain _003Cp2_003E, SslPolicyErrors _003Cp3_003E) => true);
	}

	public static HttpWebRequest Create(string uri)
	{
		return Create(new Uri(uri));
	}

	public static HttpWebRequest Create(Uri uri, bool hasSetSecurityProtocol)
	{
		return Create(uri);
	}

	public static HttpWebRequest Create(Uri uri)
	{
		SetSecurityProtocol(uri);
		HttpWebRequest httpWebRequest = (HttpWebRequest)WebRequest.Create(uri);
		httpWebRequest.UserAgent = $"Mozilla/5.0 (compatible; MSIE 9.0; Windows NT 6.123; WOW64; Trident/5.0; .NET4.0E; Kingdee/{typeof(WebRequestHelper).Assembly.FullName} MANM)";
		string text = ConfigurationManager.AppSettings.Get("ProxyHost");
		Uri result = null;
		if (text != null && Uri.TryCreate(text, UriKind.RelativeOrAbsolute, out result))
		{
			httpWebRequest.Proxy = new WebProxy(result);
		}
		if (uri.Scheme.Equals("https", StringComparison.CurrentCultureIgnoreCase))
		{
			X509Store x509Store = new X509Store(StoreName.My);
			if (x509Store.Certificates.Count == 1)
			{
				httpWebRequest.ClientCertificates.Add(x509Store.Certificates[0]);
			}
			else if (x509Store.Certificates.Count > 0)
			{
				X509Certificate2Collection x509Certificate2Collection = x509Store.Certificates.Find(X509FindType.FindBySubjectName, Environment.MachineName, validOnly: true);
				if (x509Certificate2Collection.Count > 0)
				{
					httpWebRequest.ClientCertificates.Add(x509Certificate2Collection[0]);
				}
				httpWebRequest.ClientCertificates.Add(x509Store.Certificates[0]);
			}
		}
		return httpWebRequest;
	}
}
