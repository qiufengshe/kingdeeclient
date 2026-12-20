using System;
using System.Net;
using System.Text;

namespace Kingdee.CDP.WebApi.SDK;

internal class ApiProgressRequest : ApiRequest
{
	private string reqId;

	public override Uri ServiceUri
	{
		get
		{
			if (base.IsAsync)
			{
				return new Uri(new Uri(base.ServerUrl), "_prs_.kdsvc?rid=" + reqId);
			}
			return new Uri(new Uri(base.ServerUrl), "_pr_.kdsvc?rid=" + reqId);
		}
	}

	internal ApiProgressRequest(string serverUrl, bool async, Encoding encoder, CookieContainer cookies, string reqId)
		: base(serverUrl, async, encoder, cookies)
	{
		this.reqId = reqId;
	}
}
