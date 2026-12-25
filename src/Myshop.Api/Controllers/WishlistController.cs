using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Myshop.Core.Models;
using Myshop.Infrastructure.Context;

namespace Myshop.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class WishlistController : ControllerBase
    {
        private readonly AppDbContext _context;

        public WishlistController(AppDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Get user's wishlist items
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetWishlist()
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new { message = "❌ User not authenticated" });

            var items = await _context.Wishlists
                .Where(w => w.UserId == userId)
                .Include(w => w.Product)
                .Select(w => new {
                    w.Id,
                    w.ProductId,
                    w.AddedAt,
                    Product = new {
                        w.Product!.Id,
                        w.Product.Name,
                        w.Product.Price,
                        w.Product.ImageUrl,
                        w.Product.Brand,
                        w.Product.Category,
                        w.Product.Stock,
                        w.Product.Rating,
                        w.Product.RatingCount,
                        w.Product.SalePrice,
                        w.Product.IsNew
                    }
                })
                .ToListAsync();

            return Ok(items);
        }

        /// <summary>
        /// Add product to wishlist
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> AddToWishlist([FromBody] AddToWishlistDto dto)
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new { message = "❌ User not authenticated" });

            if (dto.ProductId <= 0)
                return BadRequest(new { message = "❌ Invalid product ID" });

            // Check if product exists
            var product = await _context.Products.FindAsync(dto.ProductId);
            if (product == null)
                return NotFound(new { message = "❌ Product not found" });

            // Check if already in wishlist
            var existing = await _context.Wishlists
                .FirstOrDefaultAsync(w => w.UserId == userId && w.ProductId == dto.ProductId);
            if (existing != null)
                return BadRequest(new { message = "⚠️ Product already in wishlist" });

            var wishlistItem = new Wishlist
            {
                UserId = userId,
                ProductId = dto.ProductId,
                AddedAt = DateTime.UtcNow
            };

            _context.Wishlists.Add(wishlistItem);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetWishlist), new { id = wishlistItem.Id }, new { message = "✅ Added to wishlist" });
        }

        /// <summary>
        /// Remove product from wishlist
        /// </summary>
        [HttpDelete("{productId}")]
        public async Task<IActionResult> RemoveFromWishlist(int productId)
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new { message = "❌ User not authenticated" });

            var wishlistItem = await _context.Wishlists
                .FirstOrDefaultAsync(w => w.UserId == userId && w.ProductId == productId);

            if (wishlistItem == null)
                return NotFound(new { message = "❌ Item not in wishlist" });

            _context.Wishlists.Remove(wishlistItem);
            await _context.SaveChangesAsync();

            return Ok(new { message = "✅ Removed from wishlist" });
        }

        /// <summary>
        /// Check if product is in wishlist
        /// </summary>
        [HttpGet("check/{productId}")]
        public async Task<IActionResult> CheckWishlist(int productId)
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new { message = "❌ User not authenticated" });

            var inWishlist = await _context.Wishlists
                .AnyAsync(w => w.UserId == userId && w.ProductId == productId);

            return Ok(new { inWishlist });
        }
    }

    public class AddToWishlistDto
    {
        public int ProductId { get; set; }
    }
}
