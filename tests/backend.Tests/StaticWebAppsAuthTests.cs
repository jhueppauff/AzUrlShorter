using System.Security.Claims;

namespace Shorter.Backend.Tests;

public class StaticWebAppsAuthTests
{
    [Fact]
    public void Parse_WithoutHeader_ReturnsNull()
    {
        Assert.Null(StaticWebAppsAuth.Parse(TestRequests.Create(userName: null)));
    }

    [Fact]
    public void Parse_AnonymousRoleOnly_ReturnsPrincipalWithoutIdentity()
    {
        var principal = StaticWebAppsAuth.Parse(TestRequests.Create(roles: ["Anonymous"]));

        Assert.Null(principal.Identity);
    }

    [Fact]
    public void Parse_SignedInUser_MapsClaimsAndDropsAnonymousRole()
    {
        var principal = StaticWebAppsAuth.Parse(TestRequests.Create("alice"));

        Assert.True(principal.Identity!.IsAuthenticated);
        Assert.Equal("alice", principal.Identity.Name);
        Assert.Equal("id-1", principal.FindFirst(ClaimTypes.NameIdentifier)!.Value);
        Assert.Equal(["authenticated"], principal.FindAll(ClaimTypes.Role).Select(c => c.Value));
    }
}
