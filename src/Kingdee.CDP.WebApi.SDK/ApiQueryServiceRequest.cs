using System.Net;
using System.Text;
using Kingdee.CDP.WebApi.SDK.DataEntify;

namespace Kingdee.CDP.WebApi.SDK;

public class ApiQueryServiceRequest : ApiServiceRequest
{
	public ApiQueryServiceRequest(string serverUrl, bool async, Encoding encoder, CookieContainer cookies, string servicename, object[] parameters)
		: base(serverUrl, async, encoder, cookies, servicename, parameters)
	{
	}

	public override string ToJsonString()
	{
		return new RequestBodyObject(base.Parameters.ToArray()).ToJson();
	}
}
