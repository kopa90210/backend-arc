using Microsoft.AspNetCore.SignalR;
using Myshop.Application.Dtos;
using Myshop.Application.Interfaces;

namespace Myshop.Api.Hubs
{
    public class SignalROrderNotifier : IOrderNotifier
    {
        private readonly IHubContext<OrderHub> _hub;

        public SignalROrderNotifier(IHubContext<OrderHub> hub)
        {
            _hub = hub;
        }

        public async Task NotifyVendorNewOrder(string vendorId, OrderNotificationDto dto)
        {
            await _hub.Clients
                .Group($"vendor-{vendorId}")
                .SendAsync("newOrder", dto);
        }

        public async Task NotifyCustomerOrderUpdate(string userId, OrderNotificationDto dto)
        {
            await _hub.Clients
                .Group($"customer-{userId}")
                .SendAsync("orderUpdated", dto);
        }
    }
}