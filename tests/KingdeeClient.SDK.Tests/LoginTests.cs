using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using Xunit;
using static Kingdee.CDP.WebApi.SDK.Tests.TestUtil;

namespace Kingdee.CDP.WebApi.SDK.Tests;

public class LoginTests
{
    [Fact]
    public async Task LoginLogoutValidate_SyncAndAsync()
    {
        var handler = new FakeHandler((req, body, ct) =>
        {
            string path = req.RequestUri!.AbsolutePath;
            if (path.EndsWith("Logout.common.kdsvc")) return Task.FromResult(JsonResponse("true"));
            return Task.FromResult(JsonResponse("{\"LoginResultType\":1}"));
        });
        using var api = new ApiClient(handler, BaseUrl);

        Assert.True(api.Login("db", "user", "pwd", 2052));
        using (var doc = JsonDocument.Parse(handler.Captures[0].Body))
        {
            string psText = doc.RootElement.GetProperty("parameters").GetString()!;
            using var pdoc = JsonDocument.Parse(psText);
            var ps = pdoc.RootElement;
            Assert.Equal(4, ps.GetArrayLength());
            Assert.Equal("db", ps[0].GetString());
            Assert.Equal(EnDecode.Encode("user"), ps[1].GetString());
            Assert.Equal(EnDecode.Encode("pwd"), ps[2].GetString());
            Assert.Equal(2052, ps[3].GetInt32());
        }

        Assert.True(await api.LoginAsync("db", "user", "pwd", 2052));
        Assert.True(api.Logout());
        Assert.True(await api.LogoutAsync());
        Assert.Equal("{\"LoginResultType\":1}", api.ValidateLogin("db", "user", "pwd", 2052));
        Assert.Equal("{\"LoginResultType\":1}", await api.ValidateLoginAsync("db", "user", "pwd", 2052));
    }
}
