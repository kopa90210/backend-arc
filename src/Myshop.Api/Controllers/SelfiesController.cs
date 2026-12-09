using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Myshop.Core.Models;
using Myshop.Infrastructure.Context;
using System.Security.Claims;

namespace Myshop.Api.Controllers
{
    [ApiController]
    [Route("api/selfies")]
    [Authorize]
    public class SelfiesController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _env;

        public SelfiesController(AppDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        [HttpGet("public")]
        [AllowAnonymous]
        public async Task<IActionResult> GetPublicSelfies([FromQuery] string? userId = null, [FromQuery] int limit = 200)
        {
            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var query = _context.Selfies
                .Include(s => s.User)
                .Where(s => s.IsPublic);

            if (!string.IsNullOrWhiteSpace(userId))
                query = query.Where(s => s.UserId == userId);

            var selfies = await query
                .OrderByDescending(s => s.CreatedAt)
                .Take(limit)
                .ToListAsync();

            var socialLookup = await BuildSocialLookupAsync(selfies, currentUserId);
            var results = new List<SelfieResponseDto>();
            foreach (var selfie in selfies)
            {
                var mapped = MapSelfie(selfie);
                ApplySocial(mapped, selfie, socialLookup);
                mapped.UserName = !string.IsNullOrWhiteSpace(selfie.User?.FullName)
                    ? selfie.User.FullName
                    : (selfie.User?.Email ?? "User");
                mapped.UserProfileImage = selfie.User?.ProfileImage;
                results.Add(mapped);
            }

            return Ok(results);
        }

        [HttpGet("me")]
        public async Task<IActionResult> GetMySelfies()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized();
            }

            var selfies = await _context.Selfies
                .Where(s => s.UserId == userId)
                .OrderByDescending(s => s.CreatedAt)
                .ToListAsync();

            var socialLookup = await BuildSocialLookupAsync(selfies, userId);
            var results = new List<SelfieResponseDto>();
            foreach (var selfie in selfies)
            {
                var mapped = MapSelfie(selfie);
                ApplySocial(mapped, selfie, socialLookup);
                results.Add(mapped);
            }

            return Ok(results);
        }

        [HttpPost("me")]
        public async Task<IActionResult> CreateMySelfie([FromForm] CreateSelfieDto model)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized();
            }

            var imageUrl = await SaveSelfieImageAsync(model.Image);
            if (string.IsNullOrWhiteSpace(imageUrl) && string.IsNullOrWhiteSpace(model.ImageUrl))
            {
                return BadRequest(new { message = "Selfie image is required." });
            }

            var selfie = new Selfie
            {
                UserId = userId,
                Caption = string.IsNullOrWhiteSpace(model.Caption) ? null : model.Caption.Trim(),
                ImageUrl = string.IsNullOrWhiteSpace(imageUrl) ? model.ImageUrl?.Trim() : imageUrl,
                IsPublic = model.IsPublic,
                CreatedAt = DateTime.UtcNow
            };

            _context.Selfies.Add(selfie);
            await _context.SaveChangesAsync();

            var response = MapSelfie(selfie);
            var socialLookup = await BuildSocialLookupAsync(new List<Selfie> { selfie }, userId);
            ApplySocial(response, selfie, socialLookup);
            return Ok(response);
        }

        [HttpPut("me/{id:int}")]
        public async Task<IActionResult> UpdateMySelfie(int id, [FromForm] UpdateSelfieDto model)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized();
            }

            var selfie = await _context.Selfies.FirstOrDefaultAsync(s => s.Id == id && s.UserId == userId);
            if (selfie == null)
            {
                return NotFound(new { message = "Selfie not found." });
            }

            if (model.Caption != null)
            {
                selfie.Caption = string.IsNullOrWhiteSpace(model.Caption) ? null : model.Caption.Trim();
            }

            if (model.IsPublic.HasValue)
            {
                selfie.IsPublic = model.IsPublic.Value;
            }

            if (model.Image != null && model.Image.Length > 0)
            {
                var imageUrl = await SaveSelfieImageAsync(model.Image);
                if (!string.IsNullOrWhiteSpace(imageUrl))
                {
                    selfie.ImageUrl = imageUrl;
                }
            }

            await _context.SaveChangesAsync();

            var response = MapSelfie(selfie);
            var socialLookup = await BuildSocialLookupAsync(new List<Selfie> { selfie }, userId);
            ApplySocial(response, selfie, socialLookup);
            return Ok(response);
        }

        [HttpDelete("me/{id:int}")]
        public async Task<IActionResult> DeleteMySelfie(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized();
            }

            var selfie = await _context.Selfies.FirstOrDefaultAsync(s => s.Id == id && s.UserId == userId);
            if (selfie == null)
            {
                return NotFound(new { message = "Selfie not found." });
            }

            _context.Selfies.Remove(selfie);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpPost("{id:int}/likes/toggle")]
        public async Task<IActionResult> ToggleLike(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized();
            }

            var selfie = await _context.Selfies.FirstOrDefaultAsync(s => s.Id == id);
            if (selfie == null)
            {
                return NotFound(new { message = "Selfie not found." });
            }

            if (!selfie.IsPublic && selfie.UserId != userId)
            {
                return Forbid();
            }

            var existing = await _context.SelfieLikes
                .FirstOrDefaultAsync(l => l.SelfieId == id && l.UserId == userId);

            var liked = false;
            if (existing != null)
            {
                _context.SelfieLikes.Remove(existing);
            }
            else
            {
                _context.SelfieLikes.Add(new SelfieLike
                {
                    SelfieId = id,
                    UserId = userId,
                    CreatedAt = DateTime.UtcNow
                });
                liked = true;
            }

            await _context.SaveChangesAsync();

            var likeCount = await _context.SelfieLikes.CountAsync(l => l.SelfieId == id);
            return Ok(new { liked, likeCount });
        }

        [HttpGet("{id:int}/comments")]
        [AllowAnonymous]
        public async Task<IActionResult> GetComments(int id)
        {
            var selfie = await _context.Selfies
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == id);

            if (selfie == null)
            {
                return NotFound(new { message = "Selfie not found." });
            }

            if (!selfie.IsPublic)
            {
                var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (string.IsNullOrWhiteSpace(userId) || selfie.UserId != userId)
                {
                    return Forbid();
                }
            }

            var comments = await _context.SelfieComments
                .Where(c => c.SelfieId == id)
                .OrderBy(c => c.CreatedAt)
                .Select(c => new SelfieCommentResponseDto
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
        public async Task<IActionResult> AddComment(int id, [FromBody] CreateSelfieCommentDto model)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized();
            }

            var selfie = await _context.Selfies.FirstOrDefaultAsync(s => s.Id == id);
            if (selfie == null)
            {
                return NotFound(new { message = "Selfie not found." });
            }

            if (!selfie.IsPublic && selfie.UserId != userId)
            {
                return Forbid();
            }

            if (string.IsNullOrWhiteSpace(model.Text))
            {
                return BadRequest(new { message = "Comment text is required." });
            }

            var comment = new SelfieComment
            {
                SelfieId = id,
                UserId = userId,
                Text = model.Text.Trim(),
                CreatedAt = DateTime.UtcNow
            };

            _context.SelfieComments.Add(comment);
            await _context.SaveChangesAsync();

            var user = await _context.AppUsers
                .Where(u => u.Id == userId)
                .Select(u => new { u.FullName, u.Email, u.ProfileImage })
                .FirstOrDefaultAsync();

            var response = new SelfieCommentResponseDto
            {
                Id = comment.Id,
                UserId = userId,
                UserName = user?.FullName ?? user?.Email ?? "You",
                UserAvatar = user?.ProfileImage,
                Text = comment.Text,
                CreatedAt = comment.CreatedAt
            };

            var commentCount = await _context.SelfieComments.CountAsync(c => c.SelfieId == id);
            return Ok(new { comment = response, commentCount });
        }

        private async Task<string?> SaveSelfieImageAsync(IFormFile? image)
        {
            if (image == null || image.Length == 0)
            {
                return null;
            }

            var uploadsFolder = Path.Combine(_env.WebRootPath, "uploads", "selfies");
            if (!Directory.Exists(uploadsFolder))
            {
                Directory.CreateDirectory(uploadsFolder);
            }

            var fileName = $"{Guid.NewGuid()}_{image.FileName}";
            var filePath = Path.Combine(uploadsFolder, fileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await image.CopyToAsync(stream);
            }

            return $"/uploads/selfies/{fileName}";
        }

        private async Task<SelfieSocialLookup> BuildSocialLookupAsync(List<Selfie> selfies, string? currentUserId)
        {
            var lookup = new SelfieSocialLookup();
            if (selfies == null || selfies.Count == 0)
            {
                return lookup;
            }

            var selfieIds = selfies.Select(s => s.Id).Distinct().ToList();
            var creatorIds = selfies.Select(s => s.UserId).Distinct().ToList();

            lookup.LikeCounts = await _context.SelfieLikes
                .Where(l => selfieIds.Contains(l.SelfieId))
                .GroupBy(l => l.SelfieId)
                .Select(g => new { SelfieId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.SelfieId, x => x.Count);

            lookup.CommentCounts = await _context.SelfieComments
                .Where(c => selfieIds.Contains(c.SelfieId))
                .GroupBy(c => c.SelfieId)
                .Select(g => new { SelfieId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.SelfieId, x => x.Count);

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
                lookup.LikedSelfies = (await _context.SelfieLikes
                        .Where(l => l.UserId == currentUserId && selfieIds.Contains(l.SelfieId))
                        .Select(l => l.SelfieId)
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

        private static SelfieResponseDto MapSelfie(Selfie selfie)
        {
            return new SelfieResponseDto
            {
                Id = selfie.Id,
                UserId = selfie.UserId,
                Caption = selfie.Caption,
                ImageUrl = selfie.ImageUrl,
                IsPublic = selfie.IsPublic,
                CreatedAt = selfie.CreatedAt
            };
        }

        private void ApplySocial(SelfieResponseDto mapped, Selfie selfie, SelfieSocialLookup lookup)
        {
            if (lookup.LikeCounts.TryGetValue(selfie.Id, out var likeCount))
            {
                mapped.LikeCount = likeCount;
            }

            if (lookup.CommentCounts.TryGetValue(selfie.Id, out var commentCount))
            {
                mapped.CommentCount = commentCount;
            }

            if (lookup.CreatorFollowers.TryGetValue(selfie.UserId, out var followerCount))
            {
                mapped.CreatorFollowers = followerCount;
            }

            mapped.IsLikedByMe = lookup.LikedSelfies.Contains(selfie.Id);
            mapped.IsFollowingCreator = lookup.FollowedCreators.Contains(selfie.UserId);
        }

        private sealed class SelfieSocialLookup
        {
            public Dictionary<int, int> LikeCounts { get; set; } = new();
            public Dictionary<int, int> CommentCounts { get; set; } = new();
            public Dictionary<string, int> CreatorFollowers { get; set; } = new(StringComparer.OrdinalIgnoreCase);
            public HashSet<int> LikedSelfies { get; set; } = new();
            public HashSet<string> FollowedCreators { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        }
    }

    public class CreateSelfieDto
    {
        public string? Caption { get; set; }
        public bool IsPublic { get; set; } = true;
        public IFormFile? Image { get; set; }
        public string? ImageUrl { get; set; }
    }

    public class UpdateSelfieDto
    {
        public string? Caption { get; set; }
        public bool? IsPublic { get; set; }
        public IFormFile? Image { get; set; }
    }

    public class SelfieResponseDto
    {
        public int Id { get; set; }
        public string UserId { get; set; } = string.Empty;
        public string? UserName { get; set; }
        public string? UserProfileImage { get; set; }
        public string? Caption { get; set; }
        public string? ImageUrl { get; set; }
        public bool IsPublic { get; set; }
        public DateTime CreatedAt { get; set; }
        public int LikeCount { get; set; }
        public int CommentCount { get; set; }
        public bool IsLikedByMe { get; set; }
        public bool IsFollowingCreator { get; set; }
        public int CreatorFollowers { get; set; }
    }

    public class CreateSelfieCommentDto
    {
        public string Text { get; set; } = string.Empty;
    }

    public class SelfieCommentResponseDto
    {
        public int Id { get; set; }
        public string UserId { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public string? UserAvatar { get; set; }
        public string Text { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }
}
