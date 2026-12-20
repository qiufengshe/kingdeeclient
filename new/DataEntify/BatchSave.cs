using System.Collections.Generic;

namespace Kingdee.CDP.WebApi.SDK.DataEntify;

public class BatchSave<T> : SaveParamBase
{
    public List<T>? Model { get; set; }

    public BatchSave(List<T> model)
    {
        Model = model;
    }
}
