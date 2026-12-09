// using Microsoft.AspNetCore.Authorization;
// using Microsoft.AspNetCore.Mvc;
// using System.Security.Claims;
// using Myshop.Application.Services;
// using Myshop.Core.Models;
// using Myshop.Application.Interfaces;


// namespace Myshop.Api.Controllers
// {
//     [ApiController]
//     [Route("api/vendors/orders")]
//     [Authorize(Roles = "VENDOR")]
//     public class VendorOrdersController : ControllerBase
//     {
//         private readonly IOrderService _service;

//         public VendorOrdersController(IOrderService service)
//         {
//             _service = service;
//         }

//         private string? UserId =>
//             User.FindFirstValue(ClaimTypes.NameIdentifier);

//         [HttpGet]
//         public async Task<IActionResult> Get()
//         {
//             try
//             {
//                 if (string.IsNullOrWhiteSpace(UserId))
//                     return Unauthorized(new { message = "Missing user id in token" });

//                 var orders = await _service.GetMyOrdersAsync(UserId);
//                 System.Console.WriteLine($"DEBUG: Vendor {UserId} has {orders?.Count ?? 0} orders");
//                 return Ok(orders ?? new List<Order>());
//             }
//             catch (Exception ex)
//             {
//                 System.Console.WriteLine($"ERROR in VendorOrdersController.Get: {ex.Message}");
//                 return StatusCode(500, new { message = "Error fetching orders", error = ex.Message });
//             }
//         }
//     }
// }




using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using System.Text;
using Myshop.Application.Services;
using Myshop.Core.Models;
using Myshop.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;


// namespace Myshop.Api.Controllers
// {
//     // ── All routes: api/vendors/orders ────────────────────────────────────────
//     // ── This controller owns everything a vendor does to orders              ──
//     // ── Customer checkout lives in OrdersController                          ──

//     [ApiController]
//     [Route("api/vendors/orders")]
//     [Authorize(Roles = "VENDOR")]
//     public class VendorOrdersController : ControllerBase
//     {
//         private readonly IOrderService _service;
//         private readonly AppDbContext _context;

//         public VendorOrdersController(IOrderService service, AppDbContext context)
//         {
//             _service = service;
//             _context = context;
//         }

//         private string? VendorId => User.FindFirstValue(ClaimTypes.NameIdentifier);

//         // ── GET api/vendors/orders ────────────────────────────────────────────
//         // Returns all orders that contain this vendor's products
//         [HttpGet]
//         public async Task<IActionResult> Get()
//         {
//             if (string.IsNullOrWhiteSpace(VendorId))
//                 return Unauthorized(new { message = "Missing vendor id in token" });

//             try
//             {
//                 var orders = await _service.GetMyOrdersAsync(VendorId);
//                 return Ok(orders ?? new List<Order>());
//             }
//             catch (Exception ex)
//             {
//                 return StatusCode(500, new { message = "Error fetching orders", error = ex.Message });
//             }
//         }

//         // ── POST api/vendors/orders/{id}/processing ───────────────────────────
//         // Vendor accepts the order and starts preparing it
//         [HttpPost("{id}/processing")]
//         public async Task<IActionResult> MarkProcessing(int id)
//         {
//             var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == id);
//             if (order == null) return NotFound();

//             if (!await VendorOwnsOrder(id))
//                 return Forbid();

//             if (order.Status != OrderStatus.Paid)
//                 return BadRequest($"Order must be Paid to start processing. Current: {order.Status}");

//             order.TransitionTo(OrderStatus.Processing);
//             await _context.SaveChangesAsync();

//             return Ok(new { message = "Order is now processing.", order.Id, order.Status });
//         }

//         // ── POST api/vendors/orders/{id}/ship ─────────────────────────────────
//         // Vendor ships the order and provides tracking info
//         [HttpPost("{id}/ship")]
//         public async Task<IActionResult> MarkShipped(int id, [FromBody] ShipOrderDto model)
//         {
//             var order = await _context.Orders
//                 .Include(o => o.Shipping)
//                 .FirstOrDefaultAsync(o => o.Id == id);

//             if (order == null) return NotFound();

//             if (!await VendorOwnsOrder(id))
//                 return Forbid();

//             if (order.Status != OrderStatus.Processing)
//                 return BadRequest($"Order must be Processing to ship. Current: {order.Status}");

//             if (order.Shipping == null)
//                 order.Shipping = new OrderShipping();

//             order.Shipping.TrackingNumber = model.TrackingNumber;
//             order.Shipping.Carrier = model.Carrier;
//             order.Shipping.ShippedAt = DateTime.UtcNow;

//             order.TransitionTo(OrderStatus.Shipped);
//             await _context.SaveChangesAsync();

//             return Ok(new { message = "Order shipped.", order.Id, order.Status });
//         }

//         // ── POST api/vendors/orders/{id}/deliver ──────────────────────────────
//         // Vendor confirms delivery
//         [HttpPost("{id}/deliver")]
//         public async Task<IActionResult> MarkDelivered(int id)
//         {
//             var order = await _context.Orders
//                 .Include(o => o.Shipping)
//                 .FirstOrDefaultAsync(o => o.Id == id);

//             if (order == null) return NotFound();

//             if (!await VendorOwnsOrder(id))
//                 return Forbid();

//             if (order.Status != OrderStatus.Shipped)
//                 return BadRequest($"Order must be Shipped to deliver. Current: {order.Status}");

//             if (order.Shipping == null)
//                 order.Shipping = new OrderShipping();

//             order.Shipping.DeliveredAt = DateTime.UtcNow;
//             order.TransitionTo(OrderStatus.Delivered);
//             await _context.SaveChangesAsync();

//             return Ok(new { message = "Order delivered.", order.Id, order.Status });
//         }

//         // ── Safety check: vendor can only act on their own orders ─────────────
//         private async Task<bool> VendorOwnsOrder(int orderId)
//         {
//             return await _context.OrderItems
//                 .AnyAsync(oi => oi.OrderId == orderId && oi.VendorId == VendorId);
//         }
//     }

//     public class ShipOrderDto
//     {
//         public string? TrackingNumber { get; set; }
//         public string? Carrier { get; set; }
//     }
// }



// / Api/Controllers/VendorOrdersController.cs
// Vendor fulfillment — separate controller, same service, no code duplication.
// ─────────────────────────────────────────────────────────────────────────────
//    using System.Security.Claims;
using Myshop.Application.Interfaces;
using Myshop.Core.Dtos;

namespace Myshop.Api.Controllers
{
 
 
    [ApiController]
    [Route("api/vendors/orders")]
    [Authorize(Roles = "VENDOR")]
    public class VendorOrdersController : ControllerBase
    {
        private readonly IOrderService _orders;
        private readonly AppDbContext  _context;

        public VendorOrdersController(IOrderService orders, AppDbContext context)
        {
            _orders  = orders;
            _context = context;
        }

        private string VendorId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
 
        // GET /api/vendor/orders
        [HttpGet]
        public async Task<IActionResult> GetMyOrders()
        {
            var vendorId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (vendorId is null) return Unauthorized();
            return Ok(await _orders.GetVendorOrdersAsync(vendorId));
        }
 
        // POST /api/vendors/orders/{id}/processing
        [HttpPost("{id:int}/processing")]
        public async Task<IActionResult> MarkProcessing(int id)
        {
            try   { return Ok(await _orders.ProcessOrderAsync(id, User)); }
            catch (KeyNotFoundException ex)      { return NotFound(ex.Message); }
            catch (InvalidOperationException ex) { return BadRequest(ex.Message); }
        }

        // POST /api/vendors/orders/{id}/ship
        [HttpPost("{id:int}/ship")]
        public async Task<IActionResult> Ship(int id, [FromBody] ShipOrderDto dto)
        {
            try   { return Ok(await _orders.ShipOrderAsync(id, dto, User)); }
            catch (KeyNotFoundException ex)      { return NotFound(ex.Message); }
            catch (InvalidOperationException ex) { return BadRequest(ex.Message); }
        }

        // POST /api/vendors/orders/{id}/deliver
        [HttpPost("{id:int}/deliver")]
        public async Task<IActionResult> MarkDelivered(int id)
        {
            try   { return Ok(await _orders.DeliverOrderAsync(id, User)); }
            catch (KeyNotFoundException ex)      { return NotFound(ex.Message); }
            catch (InvalidOperationException ex) { return BadRequest(ex.Message); }
        }

          [HttpGet("orders")]
    public async Task<IActionResult> GetRecentOrders([FromQuery] int limit = 5)
    {
        var vendorId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result   = await _orders.GetVendorOrdersAsync(vendorId, limit);
        return Ok(result);
    }

    [HttpGet("analytics/revenue")]
    public async Task<IActionResult> GetRevenueChart([FromQuery] string range = "This Week")
    {
        var vendorId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result   = await _orders.GetRevenueChartAsync(vendorId, range);
        return Ok(result);
    }

    [HttpGet("products/top-selling")]
    public async Task<IActionResult> GetTopSelling([FromQuery] int top = 3)
    {
        var vendorId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var result   = await _orders.GetTopSellingAsync(vendorId, top);
        return Ok(result);
    }

    [HttpGet("reviews/latest")]
    public IActionResult GetLatestReview()
    {
        // Reviews feature not yet implemented — return 204 so dashboard handles gracefully
        return NoContent();
    }

[HttpPost("bulk-process")]
        public async Task<IActionResult> BulkProcess([FromBody] BulkOrderActionDto dto)
        {
            if (dto?.OrderIds == null || dto.OrderIds.Count == 0)
                return BadRequest(new { message = "No order IDs provided." });

            var vendorId = VendorId;
            if (string.IsNullOrWhiteSpace(vendorId))
                return Unauthorized();

            // Only act on orders the vendor owns AND that are in Paid status
            var orders = await _context.Orders
                .Where(o =>
                    dto.OrderIds.Contains(o.Id) &&
                    o.Status == OrderStatus.Paid &&
                    o.Items.Any(i => i.VendorId == vendorId))
                .ToListAsync();

            foreach (var order in orders)
                order.TransitionTo(OrderStatus.Processing);

            await _context.SaveChangesAsync();

            return Ok(new
            {
                updated  = orders.Count,
                skipped  = dto.OrderIds.Count - orders.Count,
                message  = $"{orders.Count} order(s) moved to Processing."
            });
        }


 // Moves all Processing orders in the list to Shipped.
        // Applies the same tracking number and carrier to all (common for batch labels).
        [HttpPost("bulk-ship")]
        public async Task<IActionResult> BulkShip([FromBody] BulkShipDto dto)
        {
            if (dto?.OrderIds == null || dto.OrderIds.Count == 0)
                return BadRequest(new { message = "No order IDs provided." });

            var vendorId = VendorId;
            if (string.IsNullOrWhiteSpace(vendorId))
                return Unauthorized();

            var orders = await _context.Orders
                .Include(o => o.Shipping)
                .Where(o =>
                    dto.OrderIds.Contains(o.Id) &&
                    o.Status == OrderStatus.Processing &&
                    o.Items.Any(i => i.VendorId == vendorId))
                .ToListAsync();

            foreach (var order in orders)
            {
                order.Shipping ??= new OrderShipping();
                order.Shipping.TrackingNumber = dto.TrackingNumber;
                order.Shipping.Carrier        = dto.Carrier;
                order.Shipping.ShippedAt      = DateTime.UtcNow;
                order.TransitionTo(OrderStatus.Shipped);
            }

            await _context.SaveChangesAsync();

            return Ok(new
            {
                updated = orders.Count,
                skipped = dto.OrderIds.Count - orders.Count,
                message = $"{orders.Count} order(s) marked as Shipped."
            });
        }


         // Returns a CSV file of the vendor's orders, optionally filtered by
        // status and date range. The frontend triggers this as a download.
        [HttpGet("export")]
        public async Task<IActionResult> Export(
            [FromQuery] string?   status = null,
            [FromQuery] DateTime? from   = null,
            [FromQuery] DateTime? to     = null)
        {
            var vendorId = VendorId;
            if (string.IsNullOrWhiteSpace(vendorId))
                return Unauthorized();

            var query = _context.Orders
                .Include(o => o.Items).ThenInclude(i => i.Product)
                .Include(o => o.AppUser)
                .Include(o => o.Shipping)
                .Include(o => o.Payment)
                .Where(o => o.Items.Any(i => i.VendorId == vendorId))
                .AsQueryable();

            // Status filter (tab label → enum)
            if (!string.IsNullOrWhiteSpace(status) && status != "All")
            {
                var statuses = StatusLabelToEnums(status);
                if (statuses.Count > 0)
                    query = query.Where(o => statuses.Contains(o.Status));
            }

            // Date range filter
            if (from.HasValue)
                query = query.Where(o => o.CreatedAt >= from.Value);
            if (to.HasValue)
                query = query.Where(o => o.CreatedAt <= to.Value.AddDays(1));

            var orders = await query
                .OrderByDescending(o => o.CreatedAt)
                .ToListAsync();

            var csv = BuildCsv(orders, vendorId);
            var bytes = Encoding.UTF8.GetBytes(csv);
            var fileName = $"orders-{DateTime.UtcNow:yyyy-MM-dd}.csv";

            return File(bytes, "text/csv", fileName);
        }


           // ─── Private helpers ──────────────────────────────────────────────────

        private static VendorOrderDto MapOrderToDto(Order o, string vendorId)
        {
            // Only show this vendor's items (not other vendors' items in the same order)
            var vendorItems = o.Items
                .Where(i => i.VendorId == vendorId || string.IsNullOrWhiteSpace(i.VendorId))
                .Select(i => new VendorOrderItemDto
                {
                    Id              = i.Id,
                    ProductId       = i.ProductId,
                    Quantity        = i.Quantity,
                    PriceAtPurchase = i.PriceAtPurchase,
                    Product = i.Product == null ? null : new VendorOrderProductDto
                    {
                        Id       = i.Product.Id,
                        Name     = i.Product.Name,
                        ImageUrl = i.Product.ImageUrl,
                        Brand    = i.Product.Brand,
                        Category = i.Product.Category,
                    }
                })
                .ToList();

            return new VendorOrderDto
            {
                Id        = o.Id,
                Total     = o.Total,
                Status    = o.Status.ToString(),
                CreatedAt = o.CreatedAt,
                Items     = vendorItems,

                Customer = o.AppUser == null ? null : new VendorOrderCustomerDto
                {
                    Id           = o.AppUser.Id,
                    FullName     = o.AppUser.FullName,
                    Email        = o.AppUser.Email ?? "",
                    ProfileImage = o.AppUser.ProfileImage,
                },

                Shipping = o.Shipping == null ? null : new VendorOrderShippingDto
                {
                    RecipientName  = o.Shipping.RecipientName,
                    Phone          = o.Shipping.Phone,
                    AddressLine1   = o.Shipping.AddressLine1,
                    AddressLine2   = o.Shipping.AddressLine2,
                    City           = o.Shipping.City,
                    State          = o.Shipping.State,
                    PostalCode     = o.Shipping.PostalCode,
                    Country        = o.Shipping.Country,
                    TrackingNumber = o.Shipping.TrackingNumber,
                    Carrier        = o.Shipping.Carrier,
                    ShippedAt      = o.Shipping.ShippedAt,
                    DeliveredAt    = o.Shipping.DeliveredAt,
                },

                Payment = o.Payment == null ? null : new VendorOrderPaymentDto
                {
                    Provider      = o.Payment.Provider,
                    Status        = o.Payment.Status,
                    Amount        = o.Payment.Amount,
                    Currency      = o.Payment.Currency,
                    TransactionId = o.Payment.TransactionId,
                    PaidAt        = o.Payment.PaidAt,
                },
            };
        }

        private static List<OrderStatus> StatusLabelToEnums(string label) =>
            label switch
            {
                "Pending"    => new() { OrderStatus.PendingPayment, OrderStatus.Paid },
                "Processing" => new() { OrderStatus.Processing },
                "Shipped"    => new() { OrderStatus.Shipped },
                "Delivered"  => new() { OrderStatus.Delivered },
                "Cancelled"  => new() { OrderStatus.Cancelled, OrderStatus.Refunded },
                _            => new()
            };

        private static string BuildCsv(List<Order> orders, string vendorId)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Order ID,Date,Customer,Email,Status,Total (EGP),Items,Shipping Recipient,City,Country,Tracking,Carrier,Payment Method,Payment Status");

            foreach (var o in orders)
            {
                var vendorItems = o.Items.Where(i => i.VendorId == vendorId || string.IsNullOrWhiteSpace(i.VendorId)).ToList();
                var itemsSummary = string.Join("; ", vendorItems.Select(i =>
                    $"{i.Product?.Name ?? $"Product#{i.ProductId}"} x{i.Quantity}"));

                sb.AppendLine(string.Join(",",
                    Csv(o.Id.ToString()),
                    Csv(o.CreatedAt.ToString("yyyy-MM-dd HH:mm")),
                    Csv(o.AppUser?.FullName ?? ""),
                    Csv(o.AppUser?.Email ?? ""),
                    Csv(o.Status.ToString()),
                    Csv(o.Total.ToString("F2")),
                    Csv(itemsSummary),
                    Csv(o.Shipping?.RecipientName ?? ""),
                    Csv(o.Shipping?.City ?? ""),
                    Csv(o.Shipping?.Country ?? ""),
                    Csv(o.Shipping?.TrackingNumber ?? ""),
                    Csv(o.Shipping?.Carrier ?? ""),
                    Csv(o.Payment?.Provider ?? ""),
                    Csv(o.Payment?.Status ?? "")
                ));
            }

            return sb.ToString();
        }

        // Wrap a CSV field, escaping double-quotes
        private static string Csv(string value) =>
            $"\"{(value ?? "").Replace("\"", "\"\"")}\"";
    }

    // ── Request DTOs ─────────────────────────────────────────────────────────

    public class BulkOrderActionDto
    {
        public List<int> OrderIds { get; set; } = new();
    }

    public class BulkShipDto
    {
        public List<int> OrderIds       { get; set; } = new();
        public string?   TrackingNumber { get; set; }
        public string?   Carrier        { get; set; }
    }

    // ── Response DTOs ─────────────────────────────────────────────────────────
    // These give the frontend a stable, clean contract regardless of EF model shape.

    public class VendorOrderDto
    {
        public int                       Id        { get; set; }
        public decimal                   Total     { get; set; }
        public string                    Status    { get; set; } = string.Empty;
        public DateTime                  CreatedAt { get; set; }
        public VendorOrderCustomerDto?   Customer  { get; set; }
        public List<VendorOrderItemDto>  Items     { get; set; } = new();
        public VendorOrderShippingDto?   Shipping  { get; set; }
        public VendorOrderPaymentDto?    Payment   { get; set; }
    }

    public class VendorOrderCustomerDto
    {
        public string  Id           { get; set; } = string.Empty;
        public string? FullName     { get; set; }
        public string  Email        { get; set; } = string.Empty;
        public string? ProfileImage { get; set; }
    }

    public class VendorOrderItemDto
    {
        public int                    Id              { get; set; }
        public int                    ProductId       { get; set; }
        public int                    Quantity        { get; set; }
        public decimal                PriceAtPurchase { get; set; }
        public VendorOrderProductDto? Product         { get; set; }
    }

    public class VendorOrderProductDto
    {
        public int     Id       { get; set; }
        public string  Name     { get; set; } = string.Empty;
        public string? ImageUrl { get; set; }
        public string? Brand    { get; set; }
        public string? Category { get; set; }
    }

    public class VendorOrderShippingDto
    {
        public string?   RecipientName  { get; set; }
        public string?   Phone          { get; set; }
        public string?   AddressLine1   { get; set; }
        public string?   AddressLine2   { get; set; }
        public string?   City           { get; set; }
        public string?   State          { get; set; }
        public string?   PostalCode     { get; set; }
        public string?   Country        { get; set; }
        public string?   TrackingNumber { get; set; }
        public string?   Carrier        { get; set; }
        public DateTime? ShippedAt      { get; set; }
        public DateTime? DeliveredAt    { get; set; }
    }

    public class VendorOrderPaymentDto
    {
        public string?   Provider      { get; set; }
        public string?   Status        { get; set; }
        public decimal?  Amount        { get; set; }
        public string?   Currency      { get; set; }
        public string?   TransactionId { get; set; }
        public DateTime? PaidAt        { get; set; }
    }
}




    
