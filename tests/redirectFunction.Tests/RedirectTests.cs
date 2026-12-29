using Azure;
using Azure.Data.Tables;
using AzUrlShorter.Redirect.Model;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace AzUrlShorter.Redirect.Tests;

public class RedirectTests
{
    private readonly Mock<TableClient> _table = new();
    private readonly Main _function = new(NullLogger<Main>.Instance);
    private string? _filter;

    private void SetupResults(params ShortUrl[] results) =>
        _table.Setup(t => t.QueryAsync<ShortUrl>(It.IsAny<string>(), null, null, default))
            .Callback((string f, int? _, IEnumerable<string> _, CancellationToken _) => _filter = f)
            .Returns(AsyncPageable<ShortUrl>.FromPages(
                [Page<ShortUrl>.FromValues(results, null, Mock.Of<Response>())]));

    private async Task<RedirectResult> Invoke(string? shortUrl, params (string Name, string Value)[] headers)
    {
        var request = new DefaultHttpContext().Request;

        foreach (var (name, value) in headers)
        {
            request.Headers[name] = value;
        }

        return Assert.IsType<RedirectResult>(await _function.Redirect(request, shortUrl!, _table.Object));
    }

    [Fact]
    public async Task KnownKey_RedirectsPermanentlyToTarget()
    {
        SetupResults(new ShortUrl { Url = "https://target.test/" });

        var result = await Invoke("docs", ("host", "example.com:7071"));

        Assert.Equal("https://target.test/", result.Url);
        Assert.True(result.Permanent);
        Assert.Equal("PartitionKey eq 'docs' and RowKey eq 'example.com'", _filter);
    }

    [Fact]
    public async Task CdnOriginHeader_TakesPrecedenceOverHost()
    {
        SetupResults();

        await Invoke("docs", ("host", "internal.azurewebsites.net"), ("cdn-origin", "go.example.com"));

        Assert.Equal("PartitionKey eq 'docs' and RowKey eq 'go.example.com'", _filter);
    }

    [Fact]
    public async Task UnknownKey_RedirectsToNotFoundPage()
    {
        SetupResults();

        var result = await Invoke("missing", ("host", "example.com"));

        Assert.Equal("https://hueppauff.com/notfound", result.Url);
    }

    [Fact]
    public async Task NullKey_RedirectsToNotFoundWithoutQuerying()
    {
        var result = await Invoke(null);

        Assert.Equal("https://hueppauff.com/notfound", result.Url);
        _table.VerifyNoOtherCalls();
    }
}
