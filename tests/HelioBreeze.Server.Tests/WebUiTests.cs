using System.Net;
using System.Text.RegularExpressions;
using HelioBreeze.Server.Unit;
using HelioBreeze.UI;
using Microsoft.Extensions.DependencyInjection;

namespace HelioBreeze.Server.Tests;

/// <summary>Tests the web UI pages and the adapter the UI components use inside the server.</summary>
public sealed class WebUiTests : IAsyncDisposable
{
    private readonly ServerFactory _factory = new();

    public async ValueTask DisposeAsync()
    {
        await _factory.DisposeAsync();
        Directory.Delete(_factory.DataDirectory, recursive: true);
    }

    [Theory]
    [InlineData("de-DE,de;q=0.9", "Lüfterstufe", "Wärmetauscher", "unabhängiges Projekt")]
    [InlineData("en-US,en;q=0.9", "Fan level", "Heat exchanger", "independent project")]
    public async Task Dashboard_IsRenderedInTheBrowserLanguage(string language, string fanLevel, string exchanger, string notice)
    {
        await _factory.Services.GetRequiredService<VentilationController>().RefreshAsync(CancellationToken.None);
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);

        var html = WebUtility.HtmlDecode(await client.GetStringAsync("/"));

        Assert.Contains(fanLevel, html);
        Assert.Contains(exchanger, html);
        Assert.Contains("HelioBreeze", html);
        Assert.Contains(notice, html);
        Assert.Contains("_content/HelioBreeze.UI/heliobreeze", html);
        var stylesheet = Regex.Match(html, @"_content/HelioBreeze\.UI/heliobreeze[^""]*\.css").Value;
        Assert.NotEmpty(stylesheet);
        Assert.Contains("airflow", await client.GetStringAsync($"/{stylesheet}"));
    }

    [Fact]
    public async Task LogPage_ShowsCommandsWithTheirDuration()
    {
        var controller = _factory.Services.GetRequiredService<VentilationController>();
        await controller.RefreshAsync(CancellationToken.None);
        await controller.ExecuteAsync(new HelioBreeze.Contracts.SetFanLevel(3), CancellationToken.None);
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd("de-DE");

        var html = WebUtility.HtmlDecode(await client.GetStringAsync("/log"));

        Assert.Contains("<h1>Protokoll</h1>", html);
        Assert.Contains("VentilationController", html);
        Assert.Matches(@"SetFanLevel \{ Level = 3 \} on \S+ confirmed after \d+[.,]\d s", html);
    }

    [Fact]
    public async Task UnknownPage_ShowsNotFoundPage_ButApiKeepsProblemDetails()
    {
        var client = _factory.CreateClient();

        var page = await client.GetAsync("/nothing-here");
        var api = await client.GetAsync("/api/v1/nothing-here");

        Assert.Equal(HttpStatusCode.NotFound, page.StatusCode);
        var body = await page.Content.ReadAsStringAsync();
        Assert.True(body.Contains("<h1>404</h1>", StringComparison.Ordinal), body);
        Assert.Equal(HttpStatusCode.NotFound, api.StatusCode);
        Assert.Equal("application/problem+json", api.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task LocalClient_ReportsErrorsWithTheApiCodes()
    {
        var client = _factory.Services.GetRequiredService<IVentilationClient>();

        var error = await Assert.ThrowsAsync<VentilationClientException>(() => client.ConfigureUnitAsync("192.168.1.50"));

        Assert.Equal("configuration_locked", error.Code);
        Assert.False(client.State!.UnitConfigurable);
    }
}
