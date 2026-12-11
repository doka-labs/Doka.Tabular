namespace Doka.Tabular.Benchmarks;

/// <summary>A wide row of sixteen embedded standard records.</summary>
public sealed record WideRow(
    ProfileRow P0,
    ProfileRow P1,
    ProfileRow P2,
    ProfileRow P3,
    ProfileRow P4,
    ProfileRow P5,
    ProfileRow P6,
    ProfileRow P7,
    ProfileRow P8,
    ProfileRow P9,
    ProfileRow P10,
    ProfileRow P11,
    ProfileRow P12,
    ProfileRow P13,
    ProfileRow P14,
    ProfileRow P15
)
{
    public const int Parts = 16;

    public static WideRow Of(
        IReadOnlyList<ProfileRow> parts
    ) => new(
        parts[0],
        parts[1],
        parts[2],
        parts[3],
        parts[4],
        parts[5],
        parts[6],
        parts[7],
        parts[8],
        parts[9],
        parts[10],
        parts[11],
        parts[12],
        parts[13],
        parts[14],
        parts[15]);
}
