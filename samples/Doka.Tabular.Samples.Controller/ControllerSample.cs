using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Doka.Tabular.Samples.Controller;

public static class ControllerSample
{
    private static WebApplication Build(
        string[] args
    )
    {
        var builder = WebApplication.CreateBuilder(args);
        builder.Logging.ClearProviders();
        builder
            .Services
            .AddControllers()
            .AddApplicationPart(typeof(ArticlesController).Assembly)
            .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        builder.Services.AddTabular();

        var app = builder.Build();
        app.MapControllers();

        return app;
    }

    /// <summary>Starts the application on a free local port, calls both actions, and stops it again.</summary>
    public static async Task RunAsync(
        TextWriter output,
        CancellationToken cancellationToken
    )
    {
        await using var app = Build([]);
        app.Urls.Add("http://127.0.0.1:0");
        await app.StartAsync(cancellationToken);
        try
        {
            var address = app
                .Services
                .GetRequiredService<IServer>()
                .Features
                .Get<IServerAddressesFeature>()!.Addresses.First();

            using var client = new HttpClient();
            client.BaseAddress = new Uri(address);

            var csv = await client.PostAsJsonAsync(
                "articles/export",
                new ArticleExportRequest(TabularType.Csv, ';'),
                cancellationToken);

            await output.WriteLineAsync($"CSV export: {(int)csv.StatusCode}".AsMemory(), cancellationToken);
            await output.WriteLineAsync(
                (await csv.Content.ReadAsStringAsync(cancellationToken)).AsMemory(),
                cancellationToken);

            var excel = await client.PostAsJsonAsync(
                "articles/export",
                new ArticleExportRequest(TabularType.Excel, ';'),
                cancellationToken);

            await output.WriteLineAsync(
                $"Excel export: {(int)excel.StatusCode} {excel.Content.Headers.ContentType}".AsMemory(),
                cancellationToken);

            var streamed = await client.PostAsJsonAsync(
                "articles/export/stream",
                new ArticleExportRequest(TabularType.Csv, ';'),
                cancellationToken);

            await output.WriteLineAsync(
                $"Streamed CSV export: {(int)streamed.StatusCode} {(await streamed.Content.ReadAsStringAsync(cancellationToken)).ReplaceLineEndings("|")}"
                    .AsMemory(),
                cancellationToken);

            var rejected = await client.PostAsJsonAsync(
                "articles/export/stream",
                new ArticleExportRequest(TabularType.Csv, ';', ["unknown"]),
                cancellationToken);

            await output.WriteLineAsync(
                $"Streamed export with an unknown column: {(int)rejected.StatusCode} {await rejected.Content.ReadAsStringAsync(cancellationToken)}"
                    .AsMemory(),
                cancellationToken);

            using var upload = new MultipartFormDataContent();
            upload.Add(new StringContent("Csv"), "type");
            upload.Add(new StringContent("A-01,12\nA-02,unknown\nA-03,0"), "file", "articles.csv");

            var imported = await client.PostAsync("articles/import", upload, cancellationToken);
            await output.WriteLineAsync(
                $"Import: {(int)imported.StatusCode} {await imported.Content.ReadAsStringAsync(cancellationToken)}"
                    .AsMemory(),
                cancellationToken);
        }
        finally
        {
            await app.StopAsync(CancellationToken.None);
        }
    }
}
