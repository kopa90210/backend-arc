using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Myshop.Core.Models;
using Myshop.Infrastructure.Context;
using System.Security.Claims;

namespace Myshop.Api.Controllers
{
    [ApiController]
    [Route("api/outfits")]
    [Authorize]
    public class OutfitsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public OutfitsController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet("public")]
        [AllowAnonymous]
        public async Task<IActionResult> GetPublicOutfits()
        {
            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var outfits = await _context.Outfits
                .Include(o => o.Items)
                .Include(o => o.User)
                .Where(o => o.IsPublic)
                .OrderByDescending(o => o.CreatedAt)
                .ToListAsync();

            var socialLookup = await BuildSocialLookupAsync(outfits, currentUserId);
            var results = new List<OutfitResponseDto>();
            foreach (var outfit in outfits)
            {
                var mapped = await MapOutfitAsync(outfit);
                ApplySocial(mapped, outfit, socialLookup);
                mapped.CreatedByName = !string.IsNullOrWhiteSpace(outfit.User?.FullName)
                    ? outfit.User.FullName
                    : (outfit.User?.Email ?? "User");
                results.Add(mapped);
            }

        return Ok(results);
        }

        [HttpGet("creator/{userId}")]
        [AllowAnonymous]
        public async Task<IActionResult> GetCreatorOutfits(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return BadRequest(new { message = "Creator id is required." });
            }

            var normalizedUserId = userId.Trim();
            var user = await _context.AppUsers
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == normalizedUserId);

            if (user == null)
            {
                return NotFound(new { message = "Creator not found." });
            }

            var outfits = await _context.Outfits
                .Include(o => o.Items)
                .Where(o => o.IsPublic && o.UserId == normalizedUserId)
                .OrderByDescending(o => o.CreatedAt)
                .ToListAsync();

            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var socialLookup = await BuildSocialLookupAsync(outfits, currentUserId);
            var results = new List<OutfitResponseDto>();
            foreach (var outfit in outfits)
            {
                var mapped = await MapOutfitAsync(outfit);
                ApplySocial(mapped, outfit, socialLookup);
                mapped.CreatedByName = !string.IsNullOrWhiteSpace(user.FullName)
                    ? user.FullName
                    : (user.Email ?? "Creator");
                results.Add(mapped);
            }

            var followerCount  = await _context.UserFollows.CountAsync(f => f.FollowingId == normalizedUserId);
            var followingCount = await _context.UserFollows.CountAsync(f => f.FollowerId  == normalizedUserId);
            var postsCount     = await _context.Selfies.CountAsync(s => s.IsPublic && s.UserId == normalizedUserId);

            var isFollowing = false;
            if (!string.IsNullOrWhiteSpace(currentUserId))
            {
                isFollowing = await _context.UserFollows.AnyAsync(f =>
                    f.FollowerId == currentUserId && f.FollowingId == normalizedUserId);
            }

            // Mutual followers: users who follow both the viewer and this creator
            List<object> mutualFollowers = new();
            if (!string.IsNullOrWhiteSpace(currentUserId) && currentUserId != normalizedUserId)
            {
                var viewerFollowing  = await _context.UserFollows
                    .Where(f => f.FollowerId == currentUserId)
                    .Select(f => f.FollowingId)
                    .ToListAsync();

                var mutuals = await _context.UserFollows
                    .Where(f => f.FollowingId == normalizedUserId && viewerFollowing.Contains(f.FollowerId))
                    .Select(f => f.Follower)
                    .Take(3)
                    .ToListAsync();

                mutualFollowers = mutuals
                    .Where(u => u != null)
                    .Select(u => (object)new { u!.Id, u.ProfileImage, u.FullName })
                    .ToList();
            }

            // Parse JSON fields safely
            List<string> styleTags = new();
            if (!string.IsNullOrWhiteSpace(user.StyleTagsJson))
            {
                try { styleTags = System.Text.Json.JsonSerializer.Deserialize<List<string>>(user.StyleTagsJson) ?? new(); }
                catch { /* ignore malformed JSON */ }
            }

            object socialLinks = new { };
            if (!string.IsNullOrWhiteSpace(user.SocialLinksJson))
            {
                try { socialLinks = System.Text.Json.JsonSerializer.Deserialize<object>(user.SocialLinksJson) ?? new { }; }
                catch { /* ignore */ }
            }

            var creatorProfile = new
            {
                Id              = user.Id,
                FullName        = !string.IsNullOrWhiteSpace(user.FullName) ? user.FullName : (user.Email ?? "Creator"),
                Handle          = user.UserName ?? user.Email ?? "",
                user.ProfileImage,
                user.CoverImage,
                user.Bio,
                user.Location,
                StyleTags       = styleTags,
                SocialLinks     = socialLinks,
                Followers       = followerCount,
                Following       = followingCount,
                IsFollowing     = isFollowing,
                OutfitsShared   = outfits.Count,
                PostsCount      = postsCount,
                MutualFollowers = mutualFollowers,
                Joined          = user.CreatedAt,
            };

            return Ok(new { Creator = creatorProfile, Outfits = results });
        }

        [HttpGet("me")]
        public async Task<IActionResult> GetMyOutfits()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized();
            }

            var outfits = await _context.Outfits
                .Include(o => o.Items)
                .Where(o => o.UserId == userId)
                .OrderByDescending(o => o.CreatedAt)
                .ToListAsync();

            var socialLookup = await BuildSocialLookupAsync(outfits, userId);
            var results = new List<OutfitResponseDto>();
            foreach (var outfit in outfits)
            {
                var mapped = await MapOutfitAsync(outfit);
                ApplySocial(mapped, outfit, socialLookup);
                results.Add(mapped);
            }

            return Ok(results);
        }

        [HttpGet("me/{id:int}")]
        public async Task<IActionResult> GetMyOutfit(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized();
            }

            var outfit = await _context.Outfits
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.Id == id && o.UserId == userId);

            if (outfit == null)
            {
                return NotFound(new { message = "Outfit not found." });
            }

            var mapped = await MapOutfitAsync(outfit);
            var socialLookup = await BuildSocialLookupAsync(new List<Outfit> { outfit }, userId);
            ApplySocial(mapped, outfit, socialLookup);
            return Ok(mapped);
        }

        [HttpPost("me")]
        public async Task<IActionResult> CreateMyOutfit([FromBody] SaveOutfitDto model)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized();
            }

            var validationError = await ValidateItemsAsync(userId, model.Items);
            if (validationError != null)
            {
                return BadRequest(new { message = validationError });
            }

            var outfit = new Outfit
            {
                UserId = userId,
                Name = model.Name.Trim(),
                Description = model.Description?.Trim(),
                Tags = NormalizeTags(model.Tags),
                IsPublic = model.IsPublic,
                CreatedAt = DateTime.UtcNow
            };

            outfit.Items = model.Items.Select(i => new OutfitItem
            {
                ItemType = i.ItemType,
                ItemId = i.ItemId,
                PositionX = i.PositionX,
                PositionY = i.PositionY,
                LayerOrder = i.LayerOrder
            }).ToList();

            _context.Outfits.Add(outfit);
            await _context.SaveChangesAsync();

            outfit = await _context.Outfits
                .Include(o => o.Items)
                .FirstAsync(o => o.Id == outfit.Id);

            var mapped = await MapOutfitAsync(outfit);
            var socialLookup = await BuildSocialLookupAsync(new List<Outfit> { outfit }, userId);
            ApplySocial(mapped, outfit, socialLookup);
            return Ok(mapped);
        }

        [HttpPut("me/{id:int}")]
        public async Task<IActionResult> UpdateMyOutfit(int id, [FromBody] SaveOutfitDto model)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized();
            }

            var outfit = await _context.Outfits
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.Id == id && o.UserId == userId);

            if (outfit == null)
            {
                return NotFound(new { message = "Outfit not found." });
            }

            var validationError = await ValidateItemsAsync(userId, model.Items);
            if (validationError != null)
            {
                return BadRequest(new { message = validationError });
            }

            outfit.Name = model.Name.Trim();
            outfit.Description = model.Description?.Trim();
            outfit.Tags = NormalizeTags(model.Tags);
            outfit.IsPublic = model.IsPublic;

            _context.OutfitItems.RemoveRange(outfit.Items);
            outfit.Items = model.Items.Select(i => new OutfitItem
            {
                ItemType = i.ItemType,
                ItemId = i.ItemId,
                PositionX = i.PositionX,
                PositionY = i.PositionY,
                LayerOrder = i.LayerOrder
            }).ToList();

            await _context.SaveChangesAsync();

            outfit = await _context.Outfits
                .Include(o => o.Items)
                .FirstAsync(o => o.Id == id);

            var mapped = await MapOutfitAsync(outfit);
            var socialLookup = await BuildSocialLookupAsync(new List<Outfit> { outfit }, userId);
            ApplySocial(mapped, outfit, socialLookup);
            return Ok(mapped);
        }

        [HttpDelete("me/{id:int}")]
        public async Task<IActionResult> DeleteMyOutfit(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized();
            }

            var outfit = await _context.Outfits
                .FirstOrDefaultAsync(o => o.Id == id && o.UserId == userId);

            if (outfit == null)
            {
                return NotFound(new { message = "Outfit not found." });
            }

            _context.Outfits.Remove(outfit);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpGet("edit-products")]
        [AllowAnonymous]
        public async Task<IActionResult> GetEditProducts()
        {
            var outfits = await _context.Outfits
                .Where(o => o.IsPublic)
                .Select(o => new { o.Id, o.CreatedAt })
                .ToListAsync();

            if (outfits.Count == 0)
            {
                return Ok(new { productIds = new List<int>() });
            }

            var outfitIds = outfits.Select(o => o.Id).ToList();

            var likeCounts = await _context.OutfitLikes
                .Where(l => outfitIds.Contains(l.OutfitId))
                .GroupBy(l => l.OutfitId)
                .Select(g => new { OutfitId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.OutfitId, x => x.Count);

            var commentCounts = await _context.OutfitComments
                .Where(c => outfitIds.Contains(c.OutfitId))
                .GroupBy(c => c.OutfitId)
                .Select(g => new { OutfitId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.OutfitId, x => x.Count);

            var saveCounts = await _context.OutfitBoardItems
                .Where(s => outfitIds.Contains(s.OutfitId))
                .GroupBy(s => s.OutfitId)
                .Select(g => new { OutfitId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.OutfitId, x => x.Count);

            var rankedOutfits = outfits
                .Select(o =>
                {
                    likeCounts.TryGetValue(o.Id, out var likes);
                    commentCounts.TryGetValue(o.Id, out var comments);
                    saveCounts.TryGetValue(o.Id, out var saves);
                    var score = (likes * 1.0) + (comments * 3.0) + (saves * 2.0);
                    return new { o.Id, o.CreatedAt, Score = score };
                })
                .OrderByDescending(o => o.Score)
                .ThenByDescending(o => o.CreatedAt)
                .Take(6)
                .Select(o => o.Id)
                .ToList();

            var productIds = await _context.OutfitItems
                .Where(oi => rankedOutfits.Contains(oi.OutfitId) &&
                             oi.ItemType.ToUpper() == "PRODUCT")
                .Select(oi => oi.ItemId)
                .Distinct()
                .OrderBy(id => id)
                .Take(12)
                .ToListAsync();

            if (productIds.Count == 0)
            {
                productIds = await _context.Products
                    .OrderByDescending(p => p.CreatedAt)
                    .Take(12)
                    .Select(p => p.Id)
                    .ToListAsync();
            }

            return Ok(new { productIds });
        }

        [HttpPost("{id:int}/likes/toggle")]
        public async Task<IActionResult> ToggleLike(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized();
            }

            var outfit = await _context.Outfits.FirstOrDefaultAsync(o => o.Id == id);
            if (outfit == null)
            {
                return NotFound(new { message = "Outfit not found." });
            }

            if (!outfit.IsPublic && outfit.UserId != userId)
            {
                return Forbid();
            }

            var existing = await _context.OutfitLikes
                .FirstOrDefaultAsync(l => l.OutfitId == id && l.UserId == userId);

            var liked = false;
            if (existing != null)
            {
                _context.OutfitLikes.Remove(existing);
            }
            else
            {
                _context.OutfitLikes.Add(new OutfitLike
                {
                    OutfitId = id,
                    UserId = userId,
                    CreatedAt = DateTime.UtcNow
                });
                liked = true;
            }

            await _context.SaveChangesAsync();

            var likeCount = await _context.OutfitLikes.CountAsync(l => l.OutfitId == id);
            return Ok(new { liked, likeCount });
        }

        [HttpPost("{id:int}/save")]
        public async Task<IActionResult> ToggleSave(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized();
            }

            var outfit = await _context.Outfits.FirstOrDefaultAsync(o => o.Id == id);
            if (outfit == null)
            {
                return NotFound(new { message = "Outfit not found." });
            }

            if (!outfit.IsPublic && outfit.UserId != userId)
            {
                return Forbid();
            }

            var board = await EnsureDefaultBoardAsync(userId);
            var existing = await _context.OutfitBoardItems
                .FirstOrDefaultAsync(s => s.OutfitBoardId == board.Id && s.OutfitId == id);

            var saved = false;
            if (existing != null)
            {
                _context.OutfitBoardItems.Remove(existing);
            }
            else
            {
                _context.OutfitBoardItems.Add(new OutfitBoardItem
                {
                    OutfitBoardId = board.Id,
                    OutfitId = id,
                    CreatedAt = DateTime.UtcNow
                });
                saved = true;
            }

            await _context.SaveChangesAsync();

            var saveCount = await _context.OutfitBoardItems.CountAsync(s => s.OutfitId == id);
            return Ok(new { saved, saveCount, boardId = board.Id });
        }

        [HttpGet("{id:int}/comments")]
        [AllowAnonymous]
        public async Task<IActionResult> GetComments(int id)
        {
            var outfit = await _context.Outfits
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == id);

            if (outfit == null)
            {
                return NotFound(new { message = "Outfit not found." });
            }

            if (!outfit.IsPublic)
            {
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrWhiteSpace(userId) || outfit.UserId != userId)
                {
                    return Forbid();
                }
            }

            var comments = await _context.OutfitComments
                .Where(c => c.OutfitId == id)
                .OrderBy(c => c.CreatedAt)
                .Select(c => new OutfitCommentResponseDto
                {
                    Id = c.Id,
                    UserId = c.UserId,
                    UserName = c.User!.FullName ?? c.User.Email ?? "User",
                    UserAvatar = c.User.ProfileImage,
                    Text = c.Text,
                    CreatedAt = c.CreatedAt
                })
                .ToListAsync();

            return Ok(comments);
        }

        [HttpPost("{id:int}/comments")]
        public async Task<IActionResult> AddComment(int id, [FromBody] CreateOutfitCommentDto model)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized();
            }

            var outfit = await _context.Outfits.FirstOrDefaultAsync(o => o.Id == id);
            if (outfit == null)
            {
                return NotFound(new { message = "Outfit not found." });
            }

            if (!outfit.IsPublic && outfit.UserId != userId)
            {
                return Forbid();
            }

            if (string.IsNullOrWhiteSpace(model.Text))
            {
                return BadRequest(new { message = "Comment text is required." });
            }

            var comment = new OutfitComment
            {
                OutfitId = id,
                UserId = userId,
                Text = model.Text.Trim(),
                CreatedAt = DateTime.UtcNow
            };

            _context.OutfitComments.Add(comment);
            await _context.SaveChangesAsync();

            var user = await _context.AppUsers
                .Where(u => u.Id == userId)
                .Select(u => new { u.FullName, u.Email, u.ProfileImage })
                .FirstOrDefaultAsync();

            var response = new OutfitCommentResponseDto
            {
                Id = comment.Id,
                UserId = userId,
                UserName = user?.FullName ?? user?.Email ?? "You",
                UserAvatar = user?.ProfileImage,
                Text = comment.Text,
                CreatedAt = comment.CreatedAt
            };

            var commentCount = await _context.OutfitComments.CountAsync(c => c.OutfitId == id);
            return Ok(new { comment = response, commentCount });
        }


        // GetCreatorOutfits is implemented above at [HttpGet("creator/{userId}")]

        private async Task<OutfitBoard> EnsureDefaultBoardAsync(string userId)
        {
            var board = await _context.OutfitBoards
                .FirstOrDefaultAsync(b => b.UserId == userId && b.IsDefault);

            if (board != null)
            {
                return board;
            }

            board = new OutfitBoard
            {
                UserId = userId,
                Name = "Saved outfits",
                IsDefault = true,
                CreatedAt = DateTime.UtcNow
            };

            _context.OutfitBoards.Add(board);
            await _context.SaveChangesAsync();
            return board;
        }

        private async Task<OutfitSocialLookup> BuildSocialLookupAsync(List<Outfit> outfits, string? currentUserId)
        {
            var lookup = new OutfitSocialLookup();
            if (outfits == null || outfits.Count == 0)
            {
                return lookup;
            }

            var outfitIds = outfits.Select(o => o.Id).Distinct().ToList();
            var creatorIds = outfits.Select(o => o.UserId).Distinct().ToList();

            lookup.LikeCounts = await _context.OutfitLikes
                .Where(l => outfitIds.Contains(l.OutfitId))
                .GroupBy(l => l.OutfitId)
                .Select(g => new { OutfitId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.OutfitId, x => x.Count);

            lookup.CommentCounts = await _context.OutfitComments
                .Where(c => outfitIds.Contains(c.OutfitId))
                .GroupBy(c => c.OutfitId)
                .Select(g => new { OutfitId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.OutfitId, x => x.Count);

            lookup.SaveCounts = await _context.OutfitBoardItems
                .Where(s => outfitIds.Contains(s.OutfitId))
                .GroupBy(s => s.OutfitId)
                .Select(g => new { OutfitId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.OutfitId, x => x.Count);

            if (creatorIds.Count > 0)
            {
                lookup.CreatorFollowers = await _context.UserFollows
                    .Where(f => creatorIds.Contains(f.FollowingId))
                    .GroupBy(f => f.FollowingId)
                    .Select(g => new { UserId = g.Key, Count = g.Count() })
                    .ToDictionaryAsync(x => x.UserId, x => x.Count);
            }

            if (!string.IsNullOrWhiteSpace(currentUserId))
            {
                lookup.LikedOutfits = (await _context.OutfitLikes
                        .Where(l => l.UserId == currentUserId && outfitIds.Contains(l.OutfitId))
                        .Select(l => l.OutfitId)
                        .ToListAsync())
                    .ToHashSet();

                lookup.SavedOutfits = (await _context.OutfitBoardItems
                        .Where(s => outfitIds.Contains(s.OutfitId) && s.OutfitBoard!.UserId == currentUserId)
                        .Select(s => s.OutfitId)
                        .Distinct()
                        .ToListAsync())
                    .ToHashSet();

                lookup.FollowedCreators = (await _context.UserFollows
                        .Where(f => f.FollowerId == currentUserId && creatorIds.Contains(f.FollowingId))
                        .Select(f => f.FollowingId)
                        .ToListAsync())
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
            }

            return lookup;
        }

        private void ApplySocial(OutfitResponseDto mapped, Outfit outfit, OutfitSocialLookup lookup)
        {
            mapped.Tags = ParseTags(outfit.Tags);

            if (lookup.LikeCounts.TryGetValue(outfit.Id, out var likeCount))
            {
                mapped.LikeCount = likeCount;
            }

            if (lookup.CommentCounts.TryGetValue(outfit.Id, out var commentCount))
            {
                mapped.CommentCount = commentCount;
            }

            if (lookup.SaveCounts.TryGetValue(outfit.Id, out var saveCount))
            {
                mapped.SaveCount = saveCount;
            }

            mapped.IsLikedByMe = lookup.LikedOutfits.Contains(outfit.Id);
            mapped.IsSavedByMe = lookup.SavedOutfits.Contains(outfit.Id);
            mapped.IsFollowingCreator = lookup.FollowedCreators.Contains(outfit.UserId);

            if (lookup.CreatorFollowers.TryGetValue(outfit.UserId, out var followerCount))
            {
                mapped.CreatorFollowers = followerCount;
            }
        }

        private static string? NormalizeTags(List<string> tags)
        {
            if (tags == null || tags.Count == 0)
            {
                return null;
            }

            var cleaned = tags
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Select(t => t.Trim())
                .Where(t => t.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(12)
                .ToList();

            return cleaned.Count == 0 ? null : string.Join(",", cleaned);
        }

        private static List<string> ParseTags(string? tagString)
        {
            if (string.IsNullOrWhiteSpace(tagString))
            {
                return new List<string>();
            }

            return tagString
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(t => t.Trim())
                .Where(t => t.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private async Task<string?> ValidateItemsAsync(string userId, List<SaveOutfitItemDto> items)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return "Unauthorized.";
            }

            if (items == null || items.Count == 0)
            {
                return "Outfit must contain at least one item.";
            }

            if (items.Any(i => i.ItemId <= 0 || string.IsNullOrWhiteSpace(i.ItemType)))
            {
                return "Each outfit item must have a valid item type and item id.";
            }

            var userItemIds = items
                .Where(i => i.ItemType.Equals("UserItem", StringComparison.OrdinalIgnoreCase))
                .Select(i => i.ItemId)
                .Distinct()
                .ToList();

            var productIds = items
                .Where(i => i.ItemType.Equals("Product", StringComparison.OrdinalIgnoreCase))
                .Select(i => i.ItemId)
                .Distinct()
                .ToList();

            var hasInvalidType = items.Any(i =>
                !i.ItemType.Equals("UserItem", StringComparison.OrdinalIgnoreCase) &&
                !i.ItemType.Equals("Product", StringComparison.OrdinalIgnoreCase));
            if (hasInvalidType)
            {
                return "ItemType must be either 'UserItem' or 'Product'.";
            }

            if (userItemIds.Count > 0)
            {
                var existingUserItemIds = await _context.UserItems
                    .Where(ui => ui.UserId == userId && userItemIds.Contains(ui.Id))
                    .Select(ui => ui.Id)
                    .ToListAsync();

                if (existingUserItemIds.Count != userItemIds.Count)
                {
                    return "One or more wardrobe items are invalid.";
                }
            }

            if (productIds.Count > 0)
            {
                var existingProductIds = await _context.Products
                    .Where(p => productIds.Contains(p.Id))
                    .Select(p => p.Id)
                    .ToListAsync();

                if (existingProductIds.Count != productIds.Count)
                {
                    return "One or more product items are invalid.";
                }
            }

            return null;
        }

        private async Task<OutfitResponseDto> MapOutfitAsync(Outfit outfit)
        {
            var itemIdsByType = outfit.Items
                .GroupBy(i => i.ItemType, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Select(x => x.ItemId).Distinct().ToList(), StringComparer.OrdinalIgnoreCase);

            var userItemMap = new Dictionary<int, UserItem>();
            if (itemIdsByType.TryGetValue("UserItem", out var userItemIds) && userItemIds.Count > 0)
            {
                userItemMap = await _context.UserItems
                    .Where(ui => userItemIds.Contains(ui.Id))
                    .ToDictionaryAsync(ui => ui.Id);
            }

            var productMap = new Dictionary<int, Product>();
            if (itemIdsByType.TryGetValue("Product", out var productIds) && productIds.Count > 0)
            {
                productMap = await _context.Products
                    .Where(p => productIds.Contains(p.Id))
                    .ToDictionaryAsync(p => p.Id);
            }

            var mappedItems = outfit.Items
                .OrderBy(i => i.LayerOrder)
                .Select(i =>
                {
                    string? displayName = null;
                    string? imageUrl = null;

                    if (i.ItemType.Equals("UserItem", StringComparison.OrdinalIgnoreCase) && userItemMap.TryGetValue(i.ItemId, out var userItem))
                    {
                        displayName = userItem.Name;
                        imageUrl = userItem.ImageUrl;
                    }
                    else if (i.ItemType.Equals("Product", StringComparison.OrdinalIgnoreCase) && productMap.TryGetValue(i.ItemId, out var product))
                    {
                        displayName = product.Name;
                        imageUrl = product.ImageUrl;
                    }

                    return new OutfitItemResponseDto
                    {
                        Id = i.Id,
                        OutfitId = i.OutfitId,
                        ItemType = i.ItemType,
                        ItemId = i.ItemId,
                        PositionX = i.PositionX,
                        PositionY = i.PositionY,
                        LayerOrder = i.LayerOrder,
                        DisplayName = displayName,
                        ImageUrl = imageUrl
                    };
                })
                .ToList();

            return new OutfitResponseDto
            {
                Id = outfit.Id,
                UserId = outfit.UserId,
                Name = outfit.Name,
                Description = outfit.Description,
                IsPublic = outfit.IsPublic,
                CreatedAt = outfit.CreatedAt,
                CreatorImage = outfit.User?.ProfileImage,
                Items = mappedItems
            };
        }

        private sealed class OutfitSocialLookup
        {
            public Dictionary<int, int> LikeCounts { get; set; } = new();
            public Dictionary<int, int> CommentCounts { get; set; } = new();
            public Dictionary<int, int> SaveCounts { get; set; } = new();
            public Dictionary<string, int> CreatorFollowers { get; set; } = new(StringComparer.OrdinalIgnoreCase);
            public HashSet<int> LikedOutfits { get; set; } = new();
            public HashSet<int> SavedOutfits { get; set; } = new();
            public HashSet<string> FollowedCreators { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        }

        [HttpPost("price-check")]
        [AllowAnonymous]
        public async Task<IActionResult> PriceCheck([FromBody] PriceCheckRequestDto request)
        {
            if (request?.ProductIds == null || request.ProductIds.Count == 0)
                return BadRequest(new { message = "No product IDs provided." });

            // Deduplicate to avoid N+1 when the same product is added twice
            var uniqueIds = request.ProductIds.Distinct().ToList();

            var products = await _context.Products
                .Where(p => uniqueIds.Contains(p.Id))
                .Select(p => new PriceCheckItemDto
                {
                    Id        = p.Id,
                    Name      = p.Name,
                    Price     = p.Price,
                    Stock     = p.Stock,
                    Brand     = p.Brand,
                    Category  = p.Category,
                    ImageUrl  = p.ImageUrl,
                    InStock   = p.Stock > 0,
                })
                .ToListAsync();

            // Preserve the original request order (important for UI list ordering)
            var ordered = request.ProductIds
                .Select(id => products.FirstOrDefault(p => p.Id == id))
                .Where(p => p != null)
                .ToList();

            var totalShoppable = ordered
                .Where(p => p!.InStock)
                .Sum(p => p!.Price);

            return Ok(new
            {
                items = ordered,
                totalShoppable,
                currency = "EGP",
            });
        }

        // ── POST /api/outfits/similar-items ───────────────────────────────────
        // Given a list of productIds on the canvas, return up to 6 in-stock
        // products from the same categories that are NOT already on the canvas.
        // Uses a simple scored similarity: same category = higher rank,
        // then sorted by stock descending so items likely to sell first surface.
        [HttpPost("similar-items")]
        [AllowAnonymous]
        public async Task<IActionResult> SimilarItems([FromBody] SimilarItemsRequestDto request)
        {
            if (request?.ProductIds == null || request.ProductIds.Count == 0)
                return Ok(new { items = new List<object>() });

            var uniqueIds = request.ProductIds.Distinct().ToList();

            // Fetch the canvas products to know their categories and price range
            var canvasProducts = await _context.Products
                .Where(p => uniqueIds.Contains(p.Id))
                .Select(p => new { p.Id, p.Category, p.Price, p.Brand })
                .ToListAsync();

            if (!canvasProducts.Any())
                return Ok(new { items = new List<object>() });

            var categories  = canvasProducts.Select(p => p.Category).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct().ToList();
            var minPrice    = canvasProducts.Min(p => p.Price) * 0.4m;   // ±60% price window
            var maxPrice    = canvasProducts.Max(p => p.Price) * 2.5m;

            // Find similar products: same category, not already on canvas, in stock
            var candidates = await _context.Products
                .Where(p =>
                    !uniqueIds.Contains(p.Id) &&         // not already on canvas
                    p.Stock > 0 &&                        // in stock
                    categories.Contains(p.Category) &&   // matching category
                    p.Price >= minPrice &&                 // rough price band
                    p.Price <= maxPrice
                )
                .OrderByDescending(p => p.Stock)          // surface well-stocked items
                .Take(18)                                  // over-fetch so we can score
                .Select(p => new SimilarItemDto
                {
                    Id        = p.Id,
                    Name      = p.Name,
                    Price     = p.Price,
                    Stock     = p.Stock,
                    Brand     = p.Brand,
                    Category  = p.Category,
                    ImageUrl  = p.ImageUrl,
                })
                .ToListAsync();

            // Score: exact category match gets higher priority,
            // then same brand as anything on canvas scores a small bonus.
            var canvasBrands = canvasProducts.Select(p => p.Brand).Where(b => !string.IsNullOrWhiteSpace(b)).ToHashSet(StringComparer.OrdinalIgnoreCase);

            var scored = candidates
                .Select(c => new
                {
                    item  = c,
                    score = (c.Category != null && categories.Contains(c.Category) ? 10 : 0)
                          + (canvasBrands.Contains(c.Brand ?? "") ? 3 : 0)
                          + (double)c.Stock * 0.1,
                })
                .OrderByDescending(x => x.score)
                .Take(6)
                .Select(x => x.item)
                .ToList();

            return Ok(new { items = scored });
        }
    } // end OutfitsController

  public class PriceCheckRequestDto
    {
        public List<int> ProductIds { get; set; } = new();
    }

    public class PriceCheckItemDto
    {
        public int     Id       { get; set; }
        public string  Name     { get; set; } = string.Empty;
        public decimal Price    { get; set; }
        public int     Stock    { get; set; }
        public string? Brand    { get; set; }
        public string? Category { get; set; }
        public string? ImageUrl { get; set; }
        public bool    InStock  { get; set; }
    }

    public class SimilarItemsRequestDto
    {
        public List<int> ProductIds { get; set; } = new();
    }

    public class SimilarItemDto
    {
        public int     Id       { get; set; }
        public string  Name     { get; set; } = string.Empty;
        public decimal Price    { get; set; }
        public int     Stock    { get; set; }
        public string? Brand    { get; set; }
        public string? Category { get; set; }
        public string? ImageUrl { get; set; }
    }


    public class SaveOutfitDto
    {
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public List<string> Tags { get; set; } = new();
        public bool IsPublic { get; set; }
        public List<SaveOutfitItemDto> Items { get; set; } = new();
    }

    public class SaveOutfitItemDto
    {
        public string ItemType { get; set; } = string.Empty;
        public int ItemId { get; set; }
        public double PositionX { get; set; }
        public double PositionY { get; set; }
        public int LayerOrder { get; set; }
    }

    public class OutfitResponseDto
    {
        public int Id { get; set; }
        public string UserId { get; set; } = string.Empty;
        public string? CreatedByName { get; set; }
        /// <summary>Creator's profile image URL – maps to creatorImage on the frontend.</summary>
        public string? CreatorImage { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public List<string> Tags { get; set; } = new();
        public bool IsPublic { get; set; }
        public DateTime CreatedAt { get; set; }
        public int LikeCount { get; set; }
        public int CommentCount { get; set; }
        public int SaveCount { get; set; }
        public bool IsLikedByMe { get; set; }
        public bool IsSavedByMe { get; set; }
        public bool IsFollowingCreator { get; set; }
        public int CreatorFollowers { get; set; }
        public List<OutfitItemResponseDto> Items { get; set; } = new();
    }

    public class CreateOutfitCommentDto
    {
        public string Text { get; set; } = string.Empty;
    }

    public class OutfitCommentResponseDto
    {
        public int Id { get; set; }
        public string UserId { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public string? UserAvatar { get; set; }
        public string Text { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public class OutfitItemResponseDto
    {
        public int Id { get; set; }
        public int OutfitId { get; set; }
        public string ItemType { get; set; } = string.Empty;
        public int ItemId { get; set; }
        public double PositionX { get; set; }
        public double PositionY { get; set; }
        public int LayerOrder { get; set; }
        public string? DisplayName { get; set; }
        public string? ImageUrl { get; set; }
    }
}
