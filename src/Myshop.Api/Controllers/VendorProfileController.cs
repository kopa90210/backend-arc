using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using Myshop.Application.Services;
using Myshop.Application.Dtos;
using Myshop.Core.Models;
using Myshop.Infrastructure.Context;

namespace Myshop.Api.Controllers
{
    [ApiController]
    [Route("api/vendors/profile")]
    [Authorize(Roles = "VENDOR")]
    public class VendorProfileController : ControllerBase
    {
        private readonly IVendorService  _service;
        private readonly AppDbContext    _db;
        private readonly IWebHostEnvironment _env;

        public VendorProfileController(IVendorService service, AppDbContext db, IWebHostEnvironment env)
        {
            _service = service;
            _db      = db;
            _env     = env;
        }

        private string VendorId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        // ── GET /api/vendors/profile  ─────────────────────────────────────────
        // Returns profile + computed stats for the storefront dashboard
        [HttpGet]
        public async Task<IActionResult> Get()
        {
            var profile = await _service.GetMyProfileAsync();
            if (profile == null)
                return NotFound(new { message = "Vendor profile not created yet." });

            var vendorId = VendorId;

            // Computed stats
            var productsCount  = await _db.Products.CountAsync(p => p.VendorId == vendorId);
            var followerCount  = await _db.UserFollows.CountAsync(f => f.FollowingId == vendorId);
            var salesCount     = await _db.Orders
                .Where(o => o.Items.Any(i => i.VendorId == vendorId)
                         && o.Status == OrderStatus.Delivered)
                .CountAsync();
            var memberSince    = await _db.AppUsers
                .Where(u => u.Id == vendorId)
                .Select(u => u.CreatedAt)
                .FirstOrDefaultAsync();

            // Average rating from product reviews (graceful if no reviews table yet)
            double avgRating = 0;
            int    reviewCount = 0;

            return Ok(new
            {
                // Profile fields
                profile.Id,
                profile.StoreName,
                profile.StoreLogo,
                profile.CoverImage,
                profile.Tagline,
                profile.StoreDescription,
                profile.Address,
                profile.IsVerified,
                profile.Balance,
                profile.TotalSales,

                // Computed
                ProductsCount = productsCount,
                Followers     = followerCount,
                SalesCount    = salesCount,
                AvgRating     = avgRating,
                ReviewCount   = reviewCount,
                MemberSince   = memberSince,
            });
        }

        // ── POST /api/vendors/profile  ────────────────────────────────────────
        // Create or update vendor profile
        [HttpPost]
        public async Task<IActionResult> Save([FromBody] VendorProfileDto dto)
        {
            var vendorProfile = new VendorProfile
            {
                StoreName        = dto.StoreName,
                StoreLogo        = dto.StoreLogo,
                CoverImage       = dto.CoverImage,
                Tagline          = dto.Tagline,
                StoreDescription = dto.StoreDescription,
                Address          = dto.Address,
            };

            var vendor = await _service.CreateOrUpdateAsync(vendorProfile);
            if (vendor == null)
                return NotFound("Vendor not found");

            return Ok(vendor);
        }

        // ── POST /api/vendors/profile/cover  ──────────────────────────────────
        // Upload a cover image (multipart/form-data)
        [HttpPost("cover")]
        public async Task<IActionResult> UploadCover([FromForm] IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest(new { message = "No file provided." });

            var allowed = new[] { ".jpg", ".jpeg", ".png", ".webp" };
            var ext     = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!allowed.Contains(ext))
                return BadRequest(new { message = "Unsupported file type." });

            var uploadsDir = Path.Combine(_env.WebRootPath, "uploads", "covers");
            Directory.CreateDirectory(uploadsDir);

            var fileName = $"cover_{VendorId}_{Guid.NewGuid():N}{ext}";
            var filePath = Path.Combine(uploadsDir, fileName);

            await using (var stream = System.IO.File.Create(filePath))
                await file.CopyToAsync(stream);

            var relativeUrl = $"/uploads/covers/{fileName}";

            // Persist to profile
            var profile = await _service.GetMyProfileAsync();
            if (profile != null)
            {
                profile.CoverImage = relativeUrl;
                await _service.CreateOrUpdateAsync(profile);
            }

            return Ok(new { coverImage = relativeUrl });
        }

        // ── GET /api/vendors/profile/all  ─────────────────────────────────────
        [HttpGet("all")]
        public async Task<IActionResult> GetAllVendors()
        {
            var all = await _service.GetAllAsync();
            return Ok(all);
        }
    }
}
