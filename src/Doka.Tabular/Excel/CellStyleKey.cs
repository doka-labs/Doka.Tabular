// WHY: These writers write into the XmlWriter buffer of a ZIP entry whose output lands in the workbook's drain
// buffer first (AsyncDrainStream); element writes never reach the caller's stream synchronously, and the flushes
// that move data on are asynchronous.
// ReSharper disable MethodHasAsyncOverload

namespace Doka.Tabular.Excel;

internal readonly record struct CellStyleKey(
    int NumberFormatId,
    int FontId,
    int FillId,
    ExcelHorizontalAlignment? Horizontal,
    ExcelVerticalAlignment? Vertical
);
