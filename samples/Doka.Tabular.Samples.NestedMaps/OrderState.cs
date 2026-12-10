using System.Text.Json.Serialization;

namespace Doka.Tabular.Samples.NestedMaps;

public enum OrderState
{
    [JsonStringEnumMemberName("open")]
    Open = 1,

    [JsonStringEnumMemberName("shipped")]
    Shipped = 2,
}
