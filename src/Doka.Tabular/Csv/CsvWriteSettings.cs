using System.Text;

namespace Doka.Tabular.Csv;

internal sealed record CsvWriteSettings(
    char Delimiter,
    Encoding Encoding,
    bool WriteBom,
    bool NeutralizeFormulas
);
