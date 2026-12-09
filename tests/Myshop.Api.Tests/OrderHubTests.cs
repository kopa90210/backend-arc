using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;
using Moq;
using Myshop.Api.Hubs;
using Xunit;

namespace Myshop.Api.Tests;

public class OrderHubTests
{
    private static OrderHub CreateHubWithUser(ClaimsPrincipal user, Mock<IGroupManager> groupsMock, string connectionId = "conn-1")
    {
        var contextMock = new Mock<HubCallerContext>();
        contextMock.Setup(c => c.User).Returns(user);
        contextMock.Setup(c => c.ConnectionId).Returns(connectionId);

        return new OrderHub
        {
            Context = contextMock.Object,
            Groups = groupsMock.Object
        };
    }

    [Fact]
    public async Task JoinVendorGroup_AllowsMatchingVendorOwner()
    {
        var groupsMock = new Mock<IGroupManager>();
        var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.Role, "VENDOR"),
            new Claim("vendorId", "42")
        }, "Bearer"));

        var hub = CreateHubWithUser(user, groupsMock);

        await hub.JoinVendorGroup("42");

        groupsMock.Verify(g => g.AddToGroupAsync("conn-1", "vendor-42", default), Times.Once);
    }

    [Fact]
    public async Task JoinVendorGroup_BlocksIdorAttemptForDifferentVendor()
    {
        var groupsMock = new Mock<IGroupManager>();
        var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.Role, "VENDOR"),
            new Claim("vendorId", "42")
        }, "Bearer"));

        var hub = CreateHubWithUser(user, groupsMock);

        await Assert.ThrowsAsync<HubException>(() => hub.JoinVendorGroup("99"));
        groupsMock.Verify(g => g.AddToGroupAsync(It.IsAny<string>(), It.IsAny<string>(), default), Times.Never);
    }

    [Fact]
    public async Task JoinVendorGroup_BlocksNonVendorUser()
    {
        var groupsMock = new Mock<IGroupManager>();
        var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.Role, "User"),
            new Claim("vendorId", "42")
        }, "Bearer"));

        var hub = CreateHubWithUser(user, groupsMock);

        await Assert.ThrowsAsync<HubException>(() => hub.JoinVendorGroup("42"));
    }
}
