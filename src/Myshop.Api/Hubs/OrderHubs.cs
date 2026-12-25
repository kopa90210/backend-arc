using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using System.Security.Claims;

namespace Myshop.Api.Hubs;

[Authorize]
public class OrderHub : Hub
{
    public async Task JoinVendorGroup(string vendorId)
    {
        if (string.IsNullOrWhiteSpace(vendorId))
        {
            throw new HubException("Vendor ID is required.");
        }

        var userVendorId = Context.User?.FindFirst("vendorId")?.Value
            ?? Context.User?.FindFirst("VendorId")?.Value;

        var isVendor = Context.User?.IsInRole("VENDOR") == true
            || Context.User?.IsInRole("Vendor") == true
            || Context.User?.IsInRole("Admin") == true;

        if (!isVendor || (!Context.User!.IsInRole("Admin") && !string.Equals(userVendorId, vendorId, StringComparison.Ordinal)))
        {
            throw new HubException("Unauthorized: cannot subscribe to another vendor's order stream.");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, $"vendor-{vendorId}");
    }

    public async Task LeaveVendorGroup(string vendorId)
    {
        if (!string.IsNullOrWhiteSpace(vendorId))
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"vendor-{vendorId}");
        }
    }
}
