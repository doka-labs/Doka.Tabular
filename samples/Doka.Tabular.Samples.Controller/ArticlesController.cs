using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Doka.Tabular.Samples.Controller;

/// <summary>Controller variant: the common entry point with call options that carry an inner CSV part.</summary>
[ApiController]
[Route("articles")]
public sealed class ArticlesController : ControllerBase
{
    private static readonly TabularMap<Article> s_map = TabularMap
        .For<Article>()
        .Column(x => x.Number, index: 0, key: ColumnKey.Create("number"), configure: c => c.Header("Article"))
        .Column(
            x => x.Stock,
            index: 1,
            key: ColumnKey.Create("stock"),
            configure: c => c
                .Header("Stock")
                .Validate(stock => stock >= 0))
        .Build();

    private static readonly List<Article> s_articles = [new("A-01", 12), new("A-03", 0)];

    private readonly TabularExport _export;
    private readonly TabularImport _import;

    public ArticlesController(
        TabularExport export,
        TabularImport import
    )
    {
        _export = export;
        _import = import;
    }

    [HttpPost("export")]
    public async Task<IActionResult> ExportAsync(
        ArticleExportRequest request,
        CancellationToken cancellationToken
    )
    {
        var (report, file) = await _export.ExportAsync(
            s_articles,
            s_map,
            request.Type,
            Options(request),
            cancellationToken);

        // File(...) disposes the stream after sending.
        return file is null
            ? UnprocessableEntity(
                new
                {
                    report.Status,
                    Errors = report.Errors.Select(error => error.Code.Value),
                })
            : File(file, request.Type.ContentType, $"articles{request.Type.FileExtension}");
    }

    [HttpPost("export/stream")]
    public async Task ExportStreamingAsync(
        ArticleExportRequest request,
        CancellationToken cancellationToken
    )
    {
        Response.ContentType = request.Type.ContentType;
        Response.Headers.ContentDisposition = $"attachment; filename=\"articles{request.Type.FileExtension}\"";

        var report = await _export.ExportAsync(
            s_articles,
            s_map,
            Response.Body,
            request.Type,
            Options(request),
            cancellationToken);

        if (report.Status == ReportStatus.Succeeded)
        {
            return;
        }

        // After the first byte the status code is fixed; a late failure can only abort the download.
        if (Response.HasStarted)
        {
            HttpContext.Abort();

            return;
        }

        Response.Clear();
        await UnprocessableEntity(
                new
                {
                    report.Status,
                    Errors = report.Errors.Select(error => error.Code.Value),
                })
            .ExecuteResultAsync(ControllerContext);
    }

    [HttpPost("import")]
    public async Task<IActionResult> ImportAsync(
        IFormFile file,
        [FromForm] TabularType type,
        CancellationToken cancellationToken
    )
    {
        await using var source = file.OpenReadStream();
        var report = await _import.ImportAsync(
            source,
            type,
            s_map,
            new TabularImportOptions { Strategy = ImportStrategy.Partial },
            cancellationToken);

        return Ok(
            new
            {
                report.Status,
                report.Items,
                Errors = report.Errors.Select(error => new
                {
                    error.Code.Value,
                    error.Location.RecordNumber,
                }),
            });
    }

    /// <summary>Settings of the inner CSV part apply only when the call exports CSV; Excel ignores them.</summary>
    private static TabularExportOptions Options(
        ArticleExportRequest request
    ) => new()
    {
        WriteHeader = true,
        ColumnKeys = request
            .Columns
            ?.Select(ColumnKey.Create)
            .ToArray(),
        Csv = new CsvExportOptions { Delimiter = request.CsvDelimiter },
    };
}
