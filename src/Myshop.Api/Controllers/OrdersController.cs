

// using Microsoft.AspNetCore.Mvc;
// using Microsoft.AspNetCore.Identity;
// using Microsoft.AspNetCore.Authorization;
// using Myshop.Infrastructure.Context;
// using Myshop.Core.Models;
// using Microsoft.EntityFrameworkCore;
// using System.Security.Claims;
// using Myshop.Application.Interfaces;
// using Myshop.Application.Dtos;
// using Myshop.Api.Services;
// using 

// namespace Myshop.Api.Controllers
// {
//     [ApiController]
//     [Route("api/[controller]")]
//     public class OrdersController : ControllerBase
//     {
//         private readonly AppDbContext   _context;
//         private readonly UserManager<AppUser> _userManager;
//         private readonly IOrderNotifier _notifier;
//         // private readonly IOrderEmailService _emailService;

//         // ─── OrdersController owns: customer checkout, payment, admin view ───
//         // ─── Vendor fulfillment lives in VendorOrdersController             ───

//         public OrdersController(
//             AppDbContext context,
//             UserManager<AppUser> userManager,
//             IOrderNotifier notifier,
//             // IOrderEmailService emailService)
//         {
//             _context = context;
//             _userManager = userManager;
//             _notifier = notifier;
//             // _emailService = emailService;
//         }

//         // ── STEP 2: Customer checkout ─────────────────────────────────────────
//         [HttpPost("checkout")]
//         [Authorize]
//         public async Task<IActionResult> Checkout([FromBody] CheckoutOrderDto model)
//         {
//             if (model.Items == null || model.Items.Count == 0)
//                 return BadRequest("Order must contain at least one item.");

//             var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
//             if (userId == null) return Unauthorized();

//             var order = new Order
//             {
//                 UserId = userId,
//                 CustomerId = model.CustomerId,
//                 Total = 0,
//                 Shipping = new OrderShipping
//                 {
//                     RecipientName = model.Shipping?.RecipientName,
//                     Phone = model.Shipping?.Phone,
//                     AddressLine1 = model.Shipping?.AddressLine1,
//                     AddressLine2 = model.Shipping?.AddressLine2,
//                     City = model.Shipping?.City,
//                     State = model.Shipping?.State,
//                     PostalCode = model.Shipping?.PostalCode,
//                     Country = model.Shipping?.Country
//                 },
//                 Payment = new OrderPayment
//                 {
//                     Provider = model.PaymentMethod,
//                     Status = "Pending",
//                     Currency = string.IsNullOrWhiteSpace(model.Currency) ? "EGP" : model.Currency
//                 }
//             };

//             foreach (var item in model.Items)
//             {
//                 var product = await _context.Products.FindAsync(item.ProductId);
//                 if (product == null)
//                     return BadRequest($"Product with ID {item.ProductId} not found.");

//                 order.Items.Add(new OrderItem
//                 {
//                     ProductId = item.ProductId,
//                     Quantity = item.Quantity,
//                     PriceAtPurchase = product.Price,
//                     VendorId = product.VendorId
//                 });

//                 order.Total += product.Price * item.Quantity;
//             }

//             if (order.Payment != null)
//                 order.Payment.Amount = order.Total;

//             order.TransitionTo(OrderStatus.PendingPayment);

//             _context.Orders.Add(order);
//             await _context.SaveChangesAsync();

//             return Ok(new
//             {
//                 message = "Checkout created. Awaiting payment.",
//                 order.Id,
//                 order.Total,
//                 order.Status
//             });
//         }

//         // ── STEP 3+4: Payment success → Paid + reduce stock ──────────────────
//         [HttpPost("{id}/payment-success")]
//         [Authorize]
//         public async Task<IActionResult> MarkPaymentSuccess(int id, [FromBody] PaymentSuccessDto model)
//         {
//             var order = await _context.Orders
//                 .Include(o => o.Items).ThenInclude(i => i.Product)
//                 .Include(o => o.Payment)
//                 .FirstOrDefaultAsync(o => o.Id == id);

//             if (order == null) return NotFound();

//             if (order.Status != OrderStatus.PendingPayment)
//                 return BadRequest($"Order status must be PendingPayment. Current: {order.Status}");

//             await using var tx = await _context.Database.BeginTransactionAsync();

//             // Check stock first
//             foreach (var item in order.Items)
//             {
//                 if (item.Product == null)
//                     return BadRequest($"Product {item.ProductId} not found.");

//                 if (item.Product.Stock < item.Quantity)
//                 {
//                     order.TransitionTo(OrderStatus.Refunded);
//                     if (order.Payment == null)
//                         order.Payment = new OrderPayment { Provider = model.Provider, Currency = "EGP" };

//                     order.Payment.Amount = order.Total;
//                     order.Payment.Status = "Refunded";
//                     order.Payment.TransactionId = model.TransactionId;
//                     order.Payment.PaidAt = DateTime.UtcNow;

//                     await _context.SaveChangesAsync();
//                     await tx.CommitAsync();
//                     return Conflict("Insufficient stock. Order refunded.");
//                 }
//             }

//             // Reduce stock
//             foreach (var item in order.Items)
//                 item.Product!.Stock -= item.Quantity;

//             order.TransitionTo(OrderStatus.Paid);

//             if (order.Payment == null)
//                 order.Payment = new OrderPayment { Currency = "EGP" };

//             order.Payment.Provider = string.IsNullOrWhiteSpace(model.Provider)
//                 ? order.Payment.Provider : model.Provider;
//             order.Payment.TransactionId = model.TransactionId;
//             order.Payment.Amount = order.Total;
//             order.Payment.Status = "Paid";
//             order.Payment.PaidAt = DateTime.UtcNow;

//             await _context.SaveChangesAsync();
//             await tx.CommitAsync();

//             // Notify each vendor whose items are in this order and send confirmation email
//             var vendorGroups = order.Items
//                 .Where(i => i.VendorId != null)
//                 .GroupBy(i => i.VendorId!);

//             foreach (var group in vendorGroups)
//             {
//                 var vendorId = group.Key;

//                 // Real-time notification
//                 await _notifier.NotifyVendorNewOrder(vendorId, new OrderNotificationDto
//                 {
//                     OrderId = order.Id,
//                     Total = order.Total,
//                     ItemCount = group.Count(),
//                     Status = order.Status.ToString(),
//                     CreatedAt = DateTime.UtcNow
//                 });

//                 // Email notification
//                 // var vendorUser = await _userManager.FindByIdAsync(vendorId);
//                 // if (vendorUser?.Email != null)
//                 // {
//                 //     await _emailService.SendNewOrderEmailAsync(new OrderEmailDto
//                 //     {
//                 //         ToEmail = vendorUser.Email,
//                 //         VendorName = vendorUser.UserName ?? vendorUser.Email,
//                 //         OrderId = order.Id,
//                 //         Total = group.Sum(i => i.PriceAtPurchase * i.Quantity),
//                 //         ItemCount = group.Count(),
//                 //         CreatedAt = DateTime.UtcNow,
//                 //         Items = group.Select(i => new OrderEmailItemDto
//                 //         {
//                 //             ProductName = i.Product?.Name ?? $"Product #{i.ProductId}",
//                 //             Quantity = i.Quantity,
//                 //             Price = i.PriceAtPurchase
//                 //         }).ToList()
//                     });
//                 }
//             }

//             return Ok(new { message = "Payment confirmed. Stock reduced.", order.Id, order.Status });
//         }

// //             _context.Notifications.Add(notification);
// // await _context.SaveChangesAsync();

// // 🔥 real-time send
// // await _notifier.User(vendorId)
// //     .SendAsync("ReceiveNotification", notification);

           
        

//         // ── STEP 3: Payment failed → Cancelled ───────────────────────────────
//         [HttpPost("{id}/payment-failed")]
//         [Authorize]
//         public async Task<IActionResult> MarkPaymentFailed(int id, [FromBody] PaymentFailedDto model)
//         {
//             var order = await _context.Orders
//                 .Include(o => o.Payment)
//                 .FirstOrDefaultAsync(o => o.Id == id);

//             if (order == null) return NotFound();

//             if (order.Status != OrderStatus.PendingPayment)
//                 return BadRequest($"Order status must be PendingPayment. Current: {order.Status}");

//             order.TransitionTo(OrderStatus.Cancelled);

//             if (order.Payment == null)
//                 order.Payment = new OrderPayment { Currency = "USD" };

//             order.Payment.Provider = string.IsNullOrWhiteSpace(model.Provider)
//                 ? order.Payment.Provider : model.Provider;
//             order.Payment.TransactionId = model.TransactionId;
//             order.Payment.Amount = order.Total;
//             order.Payment.Status = "Failed";

//             await _context.SaveChangesAsync();

//             return Ok(new { message = "Payment failed. Order cancelled.", order.Id, order.Status });
//         }

//         // ── Customer: view own orders ─────────────────────────────────────────
//         [HttpGet("my-orders")]
//         [Authorize]
//         public async Task<IActionResult> GetMyOrders()
//         {
//             var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
//             if (userId == null) return Unauthorized();

//             var orders = await _context.Orders
//                 .Include(o => o.Items).ThenInclude(i => i.Product)
//                 .Include(o => o.Payment)
//                 .Include(o => o.Shipping)
//                 .Where(o => o.UserId == userId)
//                 .OrderByDescending(o => o.CreatedAt)
//                 .ToListAsync();

//             return Ok(orders);
//         }

//         // ── Admin: view all orders ────────────────────────────────────────────
//         [HttpGet("all")]
//         [Authorize(Roles = "ADMIN")]
//         public async Task<IActionResult> GetAllOrders()
//         {
//             var orders = await _context.Orders
//                 .Include(o => o.AppUser)
//                 .Include(o => o.Items).ThenInclude(i => i.Product)
//                 .Include(o => o.Payment)
//                 .Include(o => o.Shipping)
//                 .OrderByDescending(o => o.CreatedAt)
//                 .ToListAsync();

//             return Ok(orders);
//         }
//     }

//     // ── DTOs ──────────────────────────────────────────────────────────────────
//     public class CheckoutOrderDto
//     {
//         public int? CustomerId { get; set; }
//         public string? PaymentMethod { get; set; }
//         public string? Currency { get; set; }
//         public ShippingDto? Shipping { get; set; }
//         public List<CheckoutOrderItemDto> Items { get; set; } = new();
//     }

//     public class CheckoutOrderItemDto
//     {
//         public int ProductId { get; set; }
//         public int Quantity { get; set; }
//     }

//     public class ShippingDto
//     {
//         public string? RecipientName { get; set; }
//         public string? Phone { get; set; }
//         public string? AddressLine1 { get; set; }
//         public string? AddressLine2 { get; set; }
//         public string? City { get; set; }
//         public string? State { get; set; }
//         public string? PostalCode { get; set; }
//         public string? Country { get; set; }
//     }

//     public class PaymentSuccessDto
//     {
//         public string? Provider { get; set; }
//         public string? TransactionId { get; set; }
//     }

//     public class PaymentFailedDto
//     {
//         public string? Provider { get; set; }
//         public string? TransactionId { get; set; }
//     }

//     // public class ShipOrderDto
//     // {
//     //     public string? TrackingNumber { get; set; }
//     //     public string? Carrier { get; set; }
//     // }
// }



using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Myshop.Core.Dtos;
using Myshop.Core.Interfaces;
using Myshop.Application.Interfaces;
 
namespace Myshop.Api.Controllers
{
    [ApiController]
    [Route("api/orders")]
    [Authorize]
    public class OrdersController : ControllerBase
    {
        private readonly IOrderService _orders;
        public OrdersController(IOrderService orders) => _orders = orders;
 
        // POST /api/orders/checkout
        [HttpPost("checkout")]
        public async Task<IActionResult> Checkout([FromBody] CheckoutOrderDto dto)
        {
            if (dto.Items == null || dto.Items.Count == 0)
                return BadRequest("Order must contain at least one item.");
 
            return await Execute(() => _orders.CheckoutAsync(dto, User));
        }
 
        // POST /api/orders/{id}/payment-success
        [HttpPost("{id:int}/payment-success")]
        public Task<IActionResult> PaymentSuccess(int id, [FromBody] PaymentSuccessDto dto)
            => Execute(() => _orders.PaymentSuccessAsync(id, dto, User));
 
        // POST /api/orders/{id}/payment-failed
        [HttpPost("{id:int}/payment-failed")]
        public Task<IActionResult> PaymentFailed(int id, [FromBody] PaymentFailedDto dto)
            => Execute(() => _orders.PaymentFailedAsync(id, dto, User));
 
        // GET /api/orders/my-orders
        [HttpGet("my-orders")]
        public async Task<IActionResult> GetMyOrders()
            => Ok(await _orders.GetMyOrdersAsync(User));
 
        // GET /api/orders/all  (admin only)
        [HttpGet("all")]
        [Authorize(Roles = "Admin,ADMIN")]
        public async Task<IActionResult> GetAllOrders()
            => Ok(await _orders.GetAllOrdersAsync());
 
        // ── Shared error handling ─────────────────────────────────────────────
        // Maps domain exceptions to HTTP status codes in ONE place.
        // No try/catch duplication across 5 action methods.
        private async Task<IActionResult> Execute(Func<Task<object>> action)
        {
            try   { return Ok(await action()); }
            catch (KeyNotFoundException ex)       { return NotFound(ex.Message); }
            catch (InvalidOperationException ex)  { return BadRequest(ex.Message); }
            catch (UnauthorizedAccessException ex){ return Unauthorized(ex.Message); }
        }
 
        // Overload for typed service results
        private async Task<IActionResult> Execute<T>(Func<Task<T>> action)
        {
            try   { return Ok(await action()); }
            catch (KeyNotFoundException ex)       { return NotFound(ex.Message); }
            catch (InvalidOperationException ex)  { return BadRequest(ex.Message); }
            catch (UnauthorizedAccessException ex){ return Unauthorized(ex.Message); }
        }
    }
}
 