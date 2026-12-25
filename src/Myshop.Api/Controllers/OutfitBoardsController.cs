using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Myshop.Core.Models;
using Myshop.Infrastructure.Context;
using System.Security.Claims;

namespace Myshop.Api.Controllers
{
    [ApiController]
    [Route("api/outfit-boards")]
    [Authorize]
    public class OutfitBoardsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public OutfitBoardsController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet("me")]
        public async Task<IActionResult> GetMyBoards()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized();
            }

            var boards = await _context.OutfitBoards
                .Where(b => b.UserId == userId)
                .OrderByDescending(b => b.IsDefault)
                .ThenByDescending(b => b.CreatedAt)
                .Select(b => new
                {
                    b.Id,
                    b.Name,
                    b.IsDefault,
                    b.CreatedAt,
                    ItemCount = b.Items.Count
                })
                .ToListAsync();

            return Ok(boards);
        }

        [HttpPost("me")]
        public async Task<IActionResult> CreateBoard([FromBody] CreateOutfitBoardDto model)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized();
            }

            if (string.IsNullOrWhiteSpace(model.Name))
            {
                return BadRequest(new { message = "Board name is required." });
            }

            var normalizedName = model.Name.Trim();
            var exists = await _context.OutfitBoards
                .AnyAsync(b => b.UserId == userId && b.Name == normalizedName);

            if (exists)
            {
                return BadRequest(new { message = "Board name already exists." });
            }

            var board = new OutfitBoard
            {
                UserId = userId,
                Name = normalizedName,
                IsDefault = false,
                CreatedAt = DateTime.UtcNow
            };

            _context.OutfitBoards.Add(board);
            await _context.SaveChangesAsync();

            return Ok(new { board.Id, board.Name, board.IsDefault, board.CreatedAt });
        }

        [HttpPost("{boardId:int}/outfits/{outfitId:int}")]
        public async Task<IActionResult> AddToBoard(int boardId, int outfitId)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized();
            }

            var board = await _context.OutfitBoards
                .Include(b => b.Items)
                .FirstOrDefaultAsync(b => b.Id == boardId && b.UserId == userId);

            if (board == null)
            {
                return NotFound(new { message = "Board not found." });
            }

            var outfit = await _context.Outfits.FirstOrDefaultAsync(o => o.Id == outfitId);
            if (outfit == null)
            {
                return NotFound(new { message = "Outfit not found." });
            }

            if (!outfit.IsPublic && outfit.UserId != userId)
            {
                return Forbid();
            }

            var exists = await _context.OutfitBoardItems
                .AnyAsync(i => i.OutfitBoardId == boardId && i.OutfitId == outfitId);

            if (exists)
            {
                return Ok(new { message = "Already saved." });
            }

            _context.OutfitBoardItems.Add(new OutfitBoardItem
            {
                OutfitBoardId = boardId,
                OutfitId = outfitId,
                CreatedAt = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            return Ok(new { message = "Saved." });
        }

        [HttpDelete("{boardId:int}/outfits/{outfitId:int}")]
        public async Task<IActionResult> RemoveFromBoard(int boardId, int outfitId)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized();
            }

            var board = await _context.OutfitBoards
                .FirstOrDefaultAsync(b => b.Id == boardId && b.UserId == userId);

            if (board == null)
            {
                return NotFound(new { message = "Board not found." });
            }

            var item = await _context.OutfitBoardItems
                .FirstOrDefaultAsync(i => i.OutfitBoardId == boardId && i.OutfitId == outfitId);

            if (item == null)
            {
                return NotFound(new { message = "Saved outfit not found." });
            }

            _context.OutfitBoardItems.Remove(item);
            await _context.SaveChangesAsync();
            return Ok(new { message = "Removed." });
        }
    }

    public class CreateOutfitBoardDto
    {
        public string Name { get; set; } = string.Empty;
    }
}
