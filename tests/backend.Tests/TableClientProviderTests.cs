using Microsoft.Extensions.Configuration;

namespace Shorter.Backend.Tests;

public class TableClientProviderTests
{
    private static TableClientProvider Create(params (string Key, string Value)[] settings) =>
        new(new ConfigurationBuilder()
            .AddInMemoryCollection(settings.ToDictionary(s => s.Key, s => (string?)s.Value))
            .Build());

    [Fact]
    public void WithoutConnectionString_IsNotConfiguredAndThrows()
    {
        var provider = Create(("AzureStorageConnection", " "));

        Assert.False(provider.IsConfigured);
        Assert.Throws<InvalidOperationException>(() => provider.GetTableClient("shorturls"));
    }

    [Theory]
    [InlineData("AzureStorageConnection")]
    [InlineData("Values:AzureStorageConnection")]
    [InlineData("AzureWebJobsStorage")]
    public void AcceptsEachSupportedSettingAndCachesClients(string key)
    {
        var provider = Create((key, "UseDevelopmentStorage=true"));

        Assert.True(provider.IsConfigured);
        Assert.Same(provider.GetTableClient("shorturls"), provider.GetTableClient("shorturls"));
    }
}
