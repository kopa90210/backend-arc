using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Myshop.Application.Dtos;
using Myshop.Core.Models;
using Myshop.Infrastructure.Context;
using System.Security.Claims;
using System.Text.Json;

namespace Myshop.Api.Controllers
{
    [ApiController]
    [Route("api/creators")]
    public class CreatorController : ControllerBase
    {
        private readonly AppDbContext _db;
        private readonly UserManager<AppUser> _users;

        public CreatorController(AppDbContext db, UserManager<AppUser> users)
        {
            _db    = db;
            _users = users;
        }

        // ── GET /api/creators/{id}/collections ───────────────────────────────
        [HttpGet("{id}/collections")]
        public async Task<IActionResult> GetCollections(string id)
        {
            var cols = await _db.OutfitCollections
                .Where(c => c.UserId == id && c.IsPublic)
                .Include(c => c.Items.OrderBy(i => i.SortOrder))
                    .ThenInclude(i => i.Outfit)
                        .ThenInclude(o => o!.Items)
                .OrderByDescending(c => c.CreatedAt)
                .ToListAsync();

            var result = cols.Select(c =>
            {
                var previews = c.Items
                    .Take(4)
                    .Select(_ => (string?)null)   // OutfitItem has no ImageUrl; previews need a separate join
                    .Where(url => url != null)
                    .ToList();

                return new
                {
                    c.Id,
                    c.Name,
                    outfitCount   = c.Items.Count,
                    previewImages = previews,
                };
            });

            return Ok(result);
        }

        // ── GET /api/creators/me/collections ─────────────────────────────────
        [HttpGet("me/collections")]
        [Authorize]
        public async Task<IActionResult> GetMyCollections()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            return await GetCollections(userId);
        }

        // ── POST /api/creators/me/collections ────────────────────────────────
        [HttpPost("me/collections")]
        [Authorize]
        public async Task<IActionResult> CreateCollection([FromBody] CreateCollectionDto dto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var col = new OutfitCollection
            {
                UserId   = userId,
                Name     = dto.Name.Trim(),
                IsPublic = dto.IsPublic,
            };
            _db.OutfitCollections.Add(col);
            await _db.SaveChangesAsync();
            return Ok(col);
        }

        // ── POST /api/creators/me/collections/{colId}/outfits/{outfitId} ─────
        [HttpPost("me/collections/{colId}/outfits/{outfitId}")]
        [Authorize]
        public async Task<IActionResult> AddToCollection(int colId, int outfitId)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var col = await _db.OutfitCollections
                .FirstOrDefaultAsync(c => c.Id == colId && c.UserId == userId);
            if (col == null) return NotFound();

            var alreadyAdded = await _db.CollectionItems
                .AnyAsync(i => i.CollectionId == colId && i.OutfitId == outfitId);
            if (alreadyAdded) return Ok(new { message = "Already in collection." });

            var item = new CollectionItem
            {
                CollectionId = colId,
                OutfitId     = outfitId,
                SortOrder    = await _db.CollectionItems.CountAsync(i => i.CollectionId == colId),
            };
            _db.CollectionItems.Add(item);
            await _db.SaveChangesAsync();
            return Ok(item);
        }

        // ── PATCH /api/creators/me/pinned-outfit ─────────────────────────────
        [HttpPatch("me/pinned-outfit")]
        [Authorize]
        public async Task<IActionResult> SetPinnedOutfit([FromBody] PinOutfitDto dto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var user   = await _users.FindByIdAsync(userId);
            if (user == null) return NotFound();

            if (dto.OutfitId.HasValue)
            {
                var outfit = await _db.Outfits
                    .FirstOrDefaultAsync(o => o.Id == dto.OutfitId.Value && o.UserId == userId);
                if (outfit == null) return BadRequest("Outfit not found or doesn't belong to you.");
            }

            user.PinnedOutfitId = dto.OutfitId;
            await _users.UpdateAsync(user);
            return Ok(new { pinnedOutfitId = user.PinnedOutfitId });
        }

        // ── PATCH /api/creators/me/social-links ──────────────────────────────
        [HttpPatch("me/social-links")]
        [Authorize]
        public async Task<IActionResult> UpdateSocialLinks([FromBody] SocialLinksDto dto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var user   = await _users.FindByIdAsync(userId);
            if (user == null) return NotFound();

            user.SocialLinksJson = JsonSerializer.Serialize(dto);
            await _users.UpdateAsync(user);
            return Ok(dto);
        }

        // ── PATCH /api/creators/me/profile ───────────────────────────────────
        [HttpPatch("me/profile")]
        [Authorize]
        public async Task<IActionResult> UpdateCreatorProfile([FromBody] UpdateCreatorProfileDto dto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var user   = await _users.FindByIdAsync(userId);
            if (user == null) return NotFound();

            if (dto.Bio       != null) user.Bio          = dto.Bio.Trim();
            if (dto.Location  != null) user.Location     = dto.Location.Trim();
            if (dto.StyleTags != null) user.StyleTagsJson = JsonSerializer.Serialize(dto.StyleTags);
            if (dto.CoverImage != null) user.CoverImage  = dto.CoverImage;

            await _users.UpdateAsync(user);
            return Ok(new { bio = user.Bio, location = user.Location });
        }
    }
}