namespace Kingdee.CDP.WebApi.SDK.DataEntify;

public class SaveParam<T> : SaveParamBase
{
    public T? Model { get; set; }

    public SaveParam(T model)
    {
        Model = model;
    }
}
