// 



using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Myshop.Core.Models;
using Myshop.Infrastructure.Context;
using System.Security.Claims;
using System.Text;
using System.Text.Json;

namespace Myshop.Api.Controllers
{
    [ApiController]
    [Route("api/user-items")]
    [Authorize]
    public class UserItemsController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _env;
        private readonly IConfiguration _config;
        private readonly IHttpClientFactory _httpClientFactory;

        public UserItemsController(
            AppDbContext context,
            IWebHostEnvironment env,
            IConfiguration config,
            IHttpClientFactory httpClientFactory)
        {
            _context = context;
            _env = env;
            _config = config;
            _httpClientFactory = httpClientFactory;
        }

        // ── GET /api/user-items/me ────────────────────────────────────────────
        [HttpGet("me")]
        public async Task<IActionResult> GetMyItems()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
                return Unauthorized();

            var items = await _context.UserItems
                .Where(i => i.UserId == userId)
                .OrderByDescending(i => i.CreatedAt)
                .Select(i => new
                {
                    i.Id,
                    i.UserId,
                    i.Name,
                    i.Category,
                    i.Color,
                    i.Season,
                    i.ImageUrl,
                    i.Brand,
                    i.CreatedAt
                })
                .ToListAsync();

            return Ok(items);
        }

        // ── POST /api/user-items/me ───────────────────────────────────────────
        [HttpPost("me")]
        public async Task<IActionResult> CreateMyItem([FromForm] CreateUserItemDto model)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
                return Unauthorized();

            if (string.IsNullOrWhiteSpace(model.Name)     ||
                string.IsNullOrWhiteSpace(model.Category) ||
                string.IsNullOrWhiteSpace(model.Color)    ||
                string.IsNullOrWhiteSpace(model.Season))
            {
                return BadRequest(new { message = "Name, category, color, and season are required." });
            }

            string? imageUrl = null;
            if (model.Image != null && model.Image.Length > 0)
            {
                var uploadsFolder = Path.Combine(_env.WebRootPath, "uploads", "wardrobe");
                if (!Directory.Exists(uploadsFolder))
                    Directory.CreateDirectory(uploadsFolder);

                var fileName = $"{Guid.NewGuid()}_{model.Image.FileName}";
                var filePath = Path.Combine(uploadsFolder, fileName);

                using (var stream = new FileStream(filePath, FileMode.Create))
                    await model.Image.CopyToAsync(stream);

                imageUrl = $"/uploads/wardrobe/{fileName}";
            }

            var item = new UserItem
            {
                UserId    = userId,
                Name      = model.Name.Trim(),
                Category  = model.Category.Trim(),
                Color     = model.Color.Trim(),
                Season    = model.Season.Trim(),
                Brand     = string.IsNullOrWhiteSpace(model.Brand) ? null : model.Brand.Trim(),
                ImageUrl  = imageUrl,
                CreatedAt = DateTime.UtcNow
            };

            _context.UserItems.Add(item);
            await _context.SaveChangesAsync();

            return Ok(item);
        }

        // ── DELETE /api/user-items/me/{id} ────────────────────────────────────
        [HttpDelete("me/{id:int}")]
        public async Task<IActionResult> DeleteMyItem(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
                return Unauthorized();

            var item = await _context.UserItems
                .FirstOrDefaultAsync(i => i.Id == id && i.UserId == userId);

            if (item == null)
                return NotFound(new { message = "Item not found." });

            // Remove associated outfit items referencing this wardrobe item
            var outfitItems = await _context.OutfitItems
                .Where(oi => oi.ItemType == "UserItem" && oi.ItemId == id)
                .ToListAsync();

            if (outfitItems.Count > 0)
                _context.OutfitItems.RemoveRange(outfitItems);

            // Delete image file if it exists on disk
            if (!string.IsNullOrWhiteSpace(item.ImageUrl))
            {
                var physicalPath = Path.Combine(_env.WebRootPath, item.ImageUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
                if (System.IO.File.Exists(physicalPath))
                    System.IO.File.Delete(physicalPath);
            }

            _context.UserItems.Remove(item);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        // ── POST /api/user-items/style-suggestions ────────────────────────────
        // Calls the Anthropic API to generate outfit suggestions from the user's
        // wardrobe. Falls back to a rule-based engine if the API key is missing.
        [HttpPost("style-suggestions")]
        public async Task<IActionResult> GetStyleSuggestions([FromBody] StyleSuggestionRequestDto request)
        {
            if (request?.Items == null || request.Items.Count == 0)
                return BadRequest(new { message = "No wardrobe items provided." });

            var apiKey = _config["Anthropic:ApiKey"];

            if (string.IsNullOrWhiteSpace(apiKey))
            {
                // Fallback: rule-based suggestions when no API key is configured
                var fallback = BuildRuleBasedSuggestions(request.Items);
                return Ok(new { suggestions = fallback });
            }

            try
            {
                var suggestions = await CallAnthropicForSuggestions(apiKey, request.Items);
                return Ok(new { suggestions });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Anthropic API error: {ex.Message}");
                var fallback = BuildRuleBasedSuggestions(request.Items);
                return Ok(new { suggestions = fallback });
            }
        }

        // ─── Private helpers ──────────────────────────────────────────────────

        private async Task<List<StyleSuggestionDto>> CallAnthropicForSuggestions(
            string apiKey,
            List<WardrobeItemSummaryDto> items)
        {
            var itemsList = string.Join("\n", items.Select(i =>
                $"- {i.Name} ({i.Category}, {i.Color}, {i.Season})"));

            var prompt = $$"""
                You are a professional fashion stylist. Given this wardrobe inventory, 
                suggest 3 complete outfit combinations. Each suggestion must use only 
                pieces from the inventory below. 

                Wardrobe:
                {{itemsList}}

                Respond with ONLY valid JSON — no explanation, no markdown. 
                Format:
                [
                  {
                    "name": "Outfit name (2-4 words)",
                    "description": "One sentence describing the look and occasion (max 20 words)",
                    "items": ["Item name 1", "Item name 2", "Item name 3"]
                  }
                ]
                """;

            var client = _httpClientFactory.CreateClient();
            client.DefaultRequestHeaders.Add("x-api-key", apiKey);
            client.DefaultRequestHeaders.Add("anthropic-version", "2023-06-01");

            var payload = new
            {
                model = "claude-haiku-4-5-20251001",
                max_tokens = 600,
                messages = new[]
                {
                    new { role = "user", content = prompt }
                }
            };

            var json     = JsonSerializer.Serialize(payload);
            var content  = new StringContent(json, Encoding.UTF8, "application/json");
            var response = await client.PostAsync("https://api.anthropic.com/v1/messages", content);

            response.EnsureSuccessStatusCode();

            var responseBody = await response.Content.ReadAsStringAsync();
            using var doc    = JsonDocument.Parse(responseBody);

            // Extract text from content[0].text
            var text = doc.RootElement
                .GetProperty("content")[0]
                .GetProperty("text")
                .GetString() ?? "[]";

            // Strip any accidental markdown code fences
            text = text.Trim();
            if (text.StartsWith("```")) text = text[(text.IndexOf('\n') + 1)..];
            if (text.EndsWith("```"))   text = text[..text.LastIndexOf("```")];

            var suggestions = JsonSerializer.Deserialize<List<StyleSuggestionDto>>(
                text.Trim(),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }
            );

            return suggestions ?? new List<StyleSuggestionDto>();
        }

        private static List<StyleSuggestionDto> BuildRuleBasedSuggestions(
            List<WardrobeItemSummaryDto> items)
        {
            var byCategory = items
                .GroupBy(i => i.Category, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);

            var suggestions = new List<StyleSuggestionDto>();

            // Casual look: Shirt + Jeans + Shoes
            if (byCategory.TryGetValue("Shirt", out var shirts) &&
                byCategory.TryGetValue("Jeans", out var jeans))
            {
                var shirt = shirts[0];
                var jean  = jeans[0];
                var shoe  = byCategory.TryGetValue("Shoes", out var shoes) ? (WardrobeItemSummaryDto?)shoes[0] : null;

                suggestions.Add(new StyleSuggestionDto
                {
                    Name        = "Casual Day Look",
                    Description = $"Pair your {shirt.Color.ToLower()} {shirt.Name} with {jean.Name} for relaxed, effortless style.",
                    Items       = new List<string> { shirt.Name, jean.Name }
                                    .Concat(shoe != null ? new[] { shoe.Value.Name } : Array.Empty<string>())
                                    .ToList()
                });
            }

            // Layered look: Jacket + anything
            if (byCategory.TryGetValue("Jacket", out var jackets))
            {
                var jacket = jackets[0];
                var base1  = byCategory.TryGetValue("Dress", out var dresses)  ? (WardrobeItemSummaryDto?)dresses[0]
                           : byCategory.TryGetValue("Shirt", out var shirts2)  ? (WardrobeItemSummaryDto?)shirts2[0]
                           : (WardrobeItemSummaryDto?)null;

                if (base1 != null)
                {
                    suggestions.Add(new StyleSuggestionDto
                    {
                        Name        = "Structured Editorial",
                        Description = $"Layer the {jacket.Name} over {base1.Value.Name} for a sharp, put-together silhouette.",
                        Items       = new List<string> { jacket.Name, base1.Value.Name }
                    });
                }
            }

            // Dress look
            if (byCategory.TryGetValue("Dress", out var dresses2))
            {
                var dress = dresses2[0];
                var acc   = byCategory.TryGetValue("Accessories", out var accs) ? (WardrobeItemSummaryDto?)accs[0] : null;

                suggestions.Add(new StyleSuggestionDto
                {
                    Name        = "Effortless Evening",
                    Description = $"Let the {dress.Color.ToLower()} {dress.Name} do the talking with minimal accessories.",
                    Items       = new List<string> { dress.Name }
                                    .Concat(acc != null ? new[] { acc.Value.Name } : Array.Empty<string>())
                                    .ToList()
                });
            }

            // Fallback: pick first 3 items
            if (suggestions.Count == 0 && items.Count >= 3)
            {
                suggestions.Add(new StyleSuggestionDto
                {
                    Name        = "Your Signature Mix",
                    Description = "Combine your wardrobe staples for a look that feels uniquely yours.",
                    Items       = items.Take(3).Select(i => i.Name).ToList()
                });
            }

            return suggestions;
        }
    }

    // ── DTOs ─────────────────────────────────────────────────────────────────

    public class CreateUserItemDto
    {
        public string  Name     { get; set; } = string.Empty;
        public string  Category { get; set; } = string.Empty;
        public string  Color    { get; set; } = string.Empty;
        public string  Season   { get; set; } = string.Empty;
        public string? Brand    { get; set; }
        public IFormFile? Image { get; set; }
    }

    public class StyleSuggestionRequestDto
    {
        public List<WardrobeItemSummaryDto> Items { get; set; } = new();
    }

    public struct WardrobeItemSummaryDto
    {
        public string Name     { get; set; }
        public string Category { get; set; }
        public string Color    { get; set; }
        public string Season   { get; set; }
    }

    public class StyleSuggestionDto
    {
        public string       Name        { get; set; } = string.Empty;
        public string       Description { get; set; } = string.Empty;
        public List<string> Items       { get; set; } = new();
    }
}
