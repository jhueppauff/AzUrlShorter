using Azure;
using Azure.Data.Tables;
using backend.Model;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Shorter.Backend.Tests;

public class UrlFunctionsTests
{
    private const string ValidBody = """{"partitionKey":"docs","rowKey":"example.com","url":"https://target.test/"}""";

    private readonly Mock<TableClient> _table = new();
    private readonly UrlFunctions _functions;

    public UrlFunctionsTests()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new("AzureStorageConnection", "UseDevelopmentStorage=true")])
            .Build();
        var provider = new Mock<TableClientProvider>(configuration);
        provider.Setup(p => p.GetTableClient("shorturls")).Returns(_table.Object);
        _functions = new UrlFunctions(NullLogger<UrlFunctions>.Instance, provider.Object);
    }

    [Fact]
    public async Task MissingStorageSetting_Returns500()
    {
        var functions = new UrlFunctions(
            NullLogger<UrlFunctions>.Instance,
            new TableClientProvider(new ConfigurationBuilder().Build()));

        var result = Assert.IsType<ObjectResult>(await functions.GetUserLinks(TestRequests.Create()));

        Assert.Equal(500, result.StatusCode);
    }

    [Fact]
    public async Task UserEndpoints_WithoutPrincipal_ReturnUnauthorized()
    {
        var request = TestRequests.Create(userName: null, body: ValidBody);

        Assert.IsType<UnauthorizedResult>(await _functions.GetUserLinks(request));
        Assert.IsType<UnauthorizedResult>(await _functions.IngestShortLink(request));
        Assert.IsType<UnauthorizedResult>(await _functions.DeleteLink(request, "docs", "example.com"));
        _table.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetUserLinks_EscapesUserNameInFilter()
    {
        string? filter = null;
        _table.Setup(t => t.QueryAsync<ShortUrl>(It.IsAny<string>(), null, null, default))
            .Callback((string f, int? _, IEnumerable<string> _, CancellationToken _) => filter = f)
            .Returns(AsyncPageable<ShortUrl>.FromPages([]));

        await _functions.GetUserLinks(TestRequests.Create("o'brien"));

        Assert.Equal("UserPrincipleName eq 'o''brien'", filter);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("""{"rowKey":"example.com","url":"https://target.test/"}""")]
    [InlineData("""{"partitionKey":"docs","url":"https://target.test/"}""")]
    [InlineData("""{"partitionKey":"docs","rowKey":"example.com","url":"javascript:alert(1)"}""")]
    [InlineData("""{"partitionKey":"docs","rowKey":"example.com","url":"/relative"}""")]
    public async Task IngestShortLink_InvalidPayload_ReturnsBadRequest(string body)
    {
        var result = await _functions.IngestShortLink(TestRequests.Create(body: body));

        Assert.IsType<BadRequestObjectResult>(result);
        _table.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task IngestShortLink_StoresSignedInUserAsOwner()
    {
        const string body = """{"partitionKey":"docs","rowKey":"example.com","url":"https://target.test/","userPrincipleName":"mallory"}""";
        ShortUrl? stored = null;
        _table.Setup(t => t.AddEntityAsync(It.IsAny<ShortUrl>(), default))
            .Callback((ShortUrl entity, CancellationToken _) => stored = entity)
            .ReturnsAsync(Mock.Of<Response>());

        var result = await _functions.IngestShortLink(TestRequests.Create("alice", body));

        Assert.IsType<OkResult>(result);
        Assert.Equal("alice", stored!.UserPrincipleName);
    }

    [Fact]
    public async Task IngestShortLink_TakenKey_ReturnsConflict()
    {
        _table.Setup(t => t.AddEntityAsync(It.IsAny<ShortUrl>(), default))
            .ThrowsAsync(new RequestFailedException(409, "exists"));

        var result = await _functions.IngestShortLink(TestRequests.Create(body: ValidBody));

        Assert.IsType<ConflictObjectResult>(result);
    }

    [Fact]
    public async Task DeleteLink_Owner_DeletesWithETag()
    {
        var etag = new ETag("v1");
        SetupExisting("alice", etag);

        var result = await _functions.DeleteLink(TestRequests.Create("alice"), "docs", "example.com");

        Assert.IsType<OkResult>(result);
        _table.Verify(t => t.DeleteEntityAsync("docs", "example.com", etag, default), Times.Once);
    }

    [Fact]
    public async Task DeleteLink_OtherUsersLink_ReturnsNotFoundWithoutDeleting()
    {
        SetupExisting("bob", new ETag("v1"));

        var result = await _functions.DeleteLink(TestRequests.Create("alice"), "docs", "example.com");

        Assert.IsType<NotFoundResult>(result);
        _table.Verify(
            t => t.DeleteEntityAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<ETag>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task DeleteLink_MissingLink_ReturnsNotFound()
    {
        _table.Setup(t => t.GetEntityAsync<ShortUrl>("docs", "example.com", null, default))
            .ThrowsAsync(new RequestFailedException(404, "missing"));

        var result = await _functions.DeleteLink(TestRequests.Create(), "docs", "example.com");

        Assert.IsType<NotFoundResult>(result);
    }

    private void SetupExisting(string owner, ETag etag) =>
        _table.Setup(t => t.GetEntityAsync<ShortUrl>("docs", "example.com", null, default))
            .ReturnsAsync(Response.FromValue(
                new ShortUrl { UserPrincipleName = owner, ETag = etag },
                Mock.Of<Response>()));
}
