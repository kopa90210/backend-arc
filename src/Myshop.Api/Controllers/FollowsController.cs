using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Myshop.Core.Models;
using Myshop.Infrastructure.Context;
using System.Security.Claims;

namespace Myshop.Api.Controllers
{
    [ApiController]
    [Route("api/follows")]
    [Authorize]
    public class FollowsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public FollowsController(AppDbContext context)
        {
            _context = context;
        }

        [HttpPost("{userId}/toggle")]
        public async Task<IActionResult> ToggleFollow(string userId)
        {
            var followerId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(followerId))
            {
                return Unauthorized();
            }

            if (string.IsNullOrWhiteSpace(userId))
            {
                return BadRequest(new { message = "User id is required." });
            }

            if (string.Equals(userId, followerId, StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new { message = "You cannot follow yourself." });
            }

            var userExists = await _context.AppUsers.AnyAsync(u => u.Id == userId);
            if (!userExists)
            {
                return NotFound(new { message = "User not found." });
            }

            var existing = await _context.UserFollows
                .FirstOrDefaultAsync(f => f.FollowerId == followerId && f.FollowingId == userId);

            var following = false;
            if (existing != null)
            {
                _context.UserFollows.Remove(existing);
            }
            else
            {
                _context.UserFollows.Add(new UserFollow
                {
                    FollowerId = followerId,
                    FollowingId = userId,
                    CreatedAt = DateTime.UtcNow
                });
                following = true;
            }

            await _context.SaveChangesAsync();

            var followerCount = await _context.UserFollows.CountAsync(f => f.FollowingId == userId);
            return Ok(new { following, followerCount });
        }
    }
}
