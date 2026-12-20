using System.Text.Json;

namespace Kingdee.CDP.WebApi.SDK.DataEntify;

public class BaseEntify
{
    public virtual string ToJson()
    {
        return JsonSerializer.Serialize(this, GetType(), JsonConfig.Options);
    }

    public static T Parse<T>(string json)
    {
        return JsonSerializer.Deserialize<T>(json, JsonConfig.Options)!;
    }
}
