// // 
// using Microsoft.AspNetCore.Authorization;
// using Microsoft.AspNetCore.Mvc;
// using Myshop.Data.Context;
// using Myshop.Core.Models;
// using System.Security.Claims;
// using Microsoft.EntityFrameworkCore;

// [ApiController]
// [Route("api/[controller]")]
// // [Authorize]
// public class CartController : ControllerBase
// {
//     private readonly AppDbContext _context;
//     public CartController(AppDbContext context) { _context = context; }

 
// private string GetUserId()
// {
//     var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
//     if (!string.IsNullOrEmpty(userId))
//         return userId;

//     // Guest (no login)
//     if (!HttpContext.Session.Keys.Contains("GuestId"))
//         HttpContext.Session.SetString("GuestId", Guid.NewGuid().ToString());

//     return HttpContext.Session.GetString("GuestId")!;
// }
//     [HttpPost("items")]
//     public IActionResult AddItem([FromBody] CartItemDto dto)
//     {
//         var userId = GetUserId();
//         var cart = _context.Carts.FirstOrDefault(c => c.UserId == userId);
//         if (cart == null)
//         {
//             cart = new Cart { UserId = userId, Items = new List<CartItem>() };
//             _context.Carts.Add(cart);
//         }

//         var item = cart.Items.FirstOrDefault(i => i.ProductId == dto.ProductId);
//         if (item == null)
//         {
//             item = new CartItem { ProductId = dto.ProductId, Quantity = dto.Quantity };
//             cart.Items.Add(item);
//         }
//         else item.Quantity += dto.Quantity;

//         _context.SaveChanges();
//         return Ok(cart.Items);
//     }

//     [HttpPut("items/{id}")]
//     public IActionResult UpdateItem(int id, [FromBody] CartItemDto dto)
//     {
//         var item = _context.CartItems.Find(id);
//         if (item == null) return NotFound();
//         item.Quantity = dto.Quantity;
//         _context.SaveChanges();
//         return Ok(item);
//     }

//     [HttpDelete("items/{id}")]
//     public IActionResult DeleteItem(int id)
//     {
//         var item = _context.CartItems.Find(id);
//         if (item == null) return NotFound();
//         _context.CartItems.Remove(item);
//         _context.SaveChanges();
//         return NoContent();
//     }

//     [HttpPost("merge")]
// public IActionResult MergeGuestCart()
// {
//     var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
//     if (string.IsNullOrEmpty(userId))
//         return Unauthorized("User not logged in");

//     var guestId = HttpContext.Session.GetString("GuestId");
//     if (string.IsNullOrEmpty(guestId))
//         return Ok("No guest cart found");

//     var guestCart = _context.Carts
//         .Include(c => c.Items)
//         .FirstOrDefault(c => c.UserId == guestId);

//     if (guestCart == null)
//     {
//         HttpContext.Session.Remove("GuestId");
//         return Ok("Guest cart empty");
//     }

//     var userCart = _context.Carts
//         .Include(c => c.Items)
//         .FirstOrDefault(c => c.UserId == userId);

//     if (userCart == null)
//     {
//         guestCart.UserId = userId;  // نقل السلة بالكامل
//     }
//     else
//     {
//         foreach (var item in guestCart.Items)
//         {
//             var exist = userCart.Items
//                 .FirstOrDefault(i => i.ProductId == item.ProductId);

//             if (exist == null)
//             {
//                 userCart.Items.Add(new CartItem
//                 {
//                     ProductId = item.ProductId,
//                     Quantity = item.Quantity
//                 });
//             }
//             else
//             {
//                 exist.Quantity += item.Quantity;
//             }
//         }

//         _context.Carts.Remove(guestCart);
//     }

//     HttpContext.Session.Remove("GuestId");
//     _context.SaveChanges();

//     return Ok("Cart merged successfully");
// }

// }



// public class CartItemDto { public int ProductId { get; set; } public int Quantity { get; set; } }

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Myshop.Infrastructure.Context;
using Myshop.Core.Models;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

[ApiController]
[Route("api/[controller]")]
public class CartController : ControllerBase
{
    private readonly AppDbContext _context;
    public CartController(AppDbContext context) { _context = context; }

    // Return current cart items (for user or guest)
    [HttpGet]
    public IActionResult GetCart()
    {
        try
        {
            var userId = GetUserId();
            // get the cart with items and product included
            var cart = _context.Carts
                .Include(c => c.Items)
                    .ThenInclude(i => i.Product)
                .FirstOrDefault(c => c.UserId == userId);

            if (cart == null) return Ok(new List<CartItem>());

            // map items as needed (return minimal structure)
            var items = cart.Items.Select(i => new {
                id = i.Id,
                productId = i.ProductId,
                product = new {
                    id = i.Product?.Id,
                    name = i.Product?.Name,
                    price = i.Product?.Price,
                    imageUrl = i.Product?.ImageUrl
                },
                quantity = i.Quantity
            });

            return Ok(items);
        }
        catch (Exception ex)
        {
            // dev: return error detail (change in production)
            return StatusCode(500, "Server error: " + ex.Message);
        }
    }

    [HttpPost("items")]
    public IActionResult AddItem([FromBody] CartItemDto dto)
    {
        try
        {
            // basic validation
            if (dto == null || dto.ProductId <= 0 || dto.Quantity <= 0)
                return BadRequest("Invalid product or quantity");

            // ensure product exists
            var product = _context.Products.Find(dto.ProductId);
            if (product == null)
                return NotFound("Product not found");

            var userId = GetUserId();

            // load cart including items
            var cart = _context.Carts
                .Include(c => c.Items)
                .FirstOrDefault(c => c.UserId == userId);

            if (cart == null)
            {
                cart = new Cart { UserId = userId, Items = new List<CartItem>() };
                _context.Carts.Add(cart);
            }

            var item = cart.Items.FirstOrDefault(i => i.ProductId == dto.ProductId);
            if (item == null)
            {
                item = new CartItem { ProductId = dto.ProductId, Quantity = dto.Quantity };
                cart.Items.Add(item);
            }
            else
            {
                item.Quantity += dto.Quantity;
            }

            _context.SaveChanges();

            // return the cart items (or item)
            return Ok(cart.Items.Select(i => new { i.Id, i.ProductId, i.Quantity }));
        }
        catch (DbUpdateException dbEx)
        {
            // dev: include details to help debug, but do not leak in production
            return StatusCode(500, "Db update error: " + dbEx.InnerException?.Message ?? dbEx.Message);
        }
        catch (Exception ex)
        {
            return StatusCode(500, "Server error: " + ex.Message);
        }
    }

    [HttpPut("items/{id}")]
    public IActionResult UpdateItem(int id, [FromBody] CartItemDto dto)
    {
        var item = FindOwnedItem(id);
        if (item == null) return NotFound();
        item.Quantity = dto.Quantity;
        _context.SaveChanges();
        return Ok(item);
    }

    [HttpDelete("items/{id}")]
    public IActionResult DeleteItem(int id)
    {
        var item = FindOwnedItem(id);
        if (item == null) return NotFound();
        _context.CartItems.Remove(item);
        _context.SaveChanges();
        return NoContent();
    }

    [HttpPost("merge")]
    public IActionResult MergeGuestCart()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
            return Unauthorized("User not logged in");

        var guestId = HttpContext.Session.GetString("GuestId");
        if (string.IsNullOrEmpty(guestId))
            return Ok("No guest cart found");

        var guestCart = _context.Carts
            .Include(c => c.Items)
            .FirstOrDefault(c => c.UserId == guestId);

        if (guestCart == null)
        {
            HttpContext.Session.Remove("GuestId");
            return Ok("Guest cart empty");
        }

        var userCart = _context.Carts
            .Include(c => c.Items)
            .FirstOrDefault(c => c.UserId == userId);

        if (userCart == null)
        {
            guestCart.UserId = userId;  // move entire cart
        }
        else
        {
            foreach (var item in guestCart.Items)
            {
                var exist = userCart.Items
                    .FirstOrDefault(i => i.ProductId == item.ProductId);

                if (exist == null)
                {
                    userCart.Items.Add(new CartItem
                    {
                        ProductId = item.ProductId,
                        Quantity = item.Quantity
                    });
                }
                else
                {
                    exist.Quantity += item.Quantity;
                }
            }

            _context.Carts.Remove(guestCart);
        }

        HttpContext.Session.Remove("GuestId");
        _context.SaveChanges();

        return Ok("Cart merged successfully");
    }

    private CartItem? FindOwnedItem(int id)
    {
        var owner = GetUserId();
        return _context.CartItems.FirstOrDefault(item => item.Id == id && item.Cart!.UserId == owner);
    }

    // helper
    private string GetUserId()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!string.IsNullOrEmpty(userId))
            return userId;

        // Guest (no login)
        if (!HttpContext.Session.Keys.Contains("GuestId"))
            HttpContext.Session.SetString("GuestId", Guid.NewGuid().ToString());

        // we return GUID string, nullable FK allowed
        return HttpContext.Session.GetString("GuestId")!;
    }
}

public class CartItemDto { public int ProductId { get; set; } public int Quantity { get; set; } }
