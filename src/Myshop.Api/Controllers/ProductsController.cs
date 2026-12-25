
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Myshop.Core.Models;
using Myshop.Infrastructure.Context;
using Myshop.Application.Interfaces;
using Myshop.Application.Services;

namespace Myshop.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ProductsController : ControllerBase
    {
        private readonly IProductService _service;
        private readonly AppDbContext _context;
        private readonly IWebHostEnvironment _env;
   
        public ProductsController( IProductService service, AppDbContext context, IWebHostEnvironment env)
        {
            _service = service;
            _context = context;
            _env = env;
                    }

      

        // ✅ 2. Get product by ID
        [HttpGet("{id}")]
        [AllowAnonymous]
        public IActionResult GetProductById(int id)
        {
            var product = _context.Products.Find(id);
            if (product == null)
                return NotFound(new { message = "❌ Product not found" });

            return Ok(product);
        }





    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] ProductQuery q)
{
    var query = _context.Products.AsQueryable();

    if (!string.IsNullOrWhiteSpace(q.Ids))
    {
        var ids = q.Ids
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(id => int.TryParse(id, out var parsed) ? parsed : (int?)null)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        if (ids.Count > 0)
        {
            query = query.Where(p => ids.Contains(p.Id));
        }
    }

    // 🔍 Search
    if (!string.IsNullOrWhiteSpace(q.Search))
    {
        string term = q.Search.ToLower();
        query = query.Where(p =>
            p.Name.ToLower().Contains(term) ||
            (p.Description != null && p.Description.ToLower().Contains(term))
        );
    }

    // 📁 Category (supports comma-separated multi-select: category=Tops,Dresses)
    if (!string.IsNullOrWhiteSpace(q.Category))
    {
        var cats = q.Category.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(c => c.Trim())
            .ToList();
        query = query.Where(p => cats.Contains(p.Category));
    }

    // 🏷 Brand (supports comma-separated multi-select)
    if (!string.IsNullOrWhiteSpace(q.Brand))
    {
        var brands = q.Brand.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(b => b.Trim())
            .ToList();
        query = query.Where(p => brands.Contains(p.Brand));
    }

    // 💰 Price
    if (q.Min.HasValue)
        query = query.Where(p => p.Price >= q.Min.Value);

    if (q.Max.HasValue)
        query = query.Where(p => p.Price <= q.Max.Value);

    // ↕ Sort
    query = q.Sort switch
    {
        "priceAsc" => query.OrderBy(p => p.Price),
        "priceDesc" => query.OrderByDescending(p => p.Price),
        "popular" => query.OrderByDescending(p => p.RatingCount ?? 0),
        _ => query.OrderByDescending(p => p.Id) // newest
    };

    // 📄 Pagination
    int total = await query.CountAsync();
    var items = await query
        .Skip((q.Page - 1) * q.PageSize)
        .Take(q.PageSize)
        .Select(p => new {
            p.Id,
            p.Name,
            p.Price,
            p.ImageUrl,
            p.Stock,
            p.Description,
            p.Category,
            p.Brand,
            p.CreatedAt,
            p.Rating,
            p.RatingCount,
            p.SalePrice,
            p.IsNew
        })
        .ToListAsync();

    return Ok(new { total, items, page = q.Page, pageSize = q.PageSize });
}



      // Autocomplete: returns top N string suggestions (name)
    [HttpGet("autocomplete")]
    public async Task<IActionResult> Autocomplete([FromQuery] string q, int limit = 8)
    {
        if (string.IsNullOrWhiteSpace(q)) return Ok(new string[0]);

        var term = q.Trim().ToLower();
        var results = await _context.Products
            .Where(p => EF.Functions.Like(p.Name.ToLower(), $"%{term}%"))
            .OrderBy(p => p.Name)
            .Select(p => new { p.Id, p.Name })
            .Take(limit)
            .ToListAsync();

        return Ok(results);
    }

  [HttpGet("meta/categories")]
public async Task<IActionResult> Categories()
{
    var cats = await _context.Products
        .Select(p => p.Category)
        .Where(c => !string.IsNullOrEmpty(c))
        .Distinct()
        .ToListAsync();

    return Ok(cats);
}

[HttpGet("meta/brands")]
public async Task<IActionResult> Brands()
{
    var brands = await _context.Products
        .Select(p => p.Brand)
        .Where(b => !string.IsNullOrEmpty(b))
        .Distinct()
        .ToListAsync();
    return Ok(brands);
}


//   [HttpGet]
//     public async Task<IActionResult> GetAll()
//         => Ok(await _service.GetAllAsync());
    
    // ✅ 3. Create product (Admin only)
        [HttpPost]
        [Authorize(Roles = "Admin,ADMIN")]
        public async Task<IActionResult> CreateProduct([FromForm] ProductCreateDto model)
            {
                // Debug: log incoming form data
                System.Console.WriteLine($"🔍 DEBUG CreateProduct: ImageUrl={model.ImageUrl}, ImageUrl type={model.ImageUrl?.GetType().Name}");
                System.Console.WriteLine($"🔍 DEBUG: ModelState.IsValid={ModelState.IsValid}");
                if (!ModelState.IsValid)
                {
                    var errors = ModelState.Values.SelectMany(v => v.Errors);
                    foreach (var err in errors)
                        System.Console.WriteLine($"🔍 ModelState Error: {err.ErrorMessage}");
                    return BadRequest(ModelState);
                }

                string? imageUrl = null;

                // ✅ Handle image upload
            if (model.ImageUrl != null && model.ImageUrl.Length > 0)
                {
                    var uploadsFolder = Path.Combine(_env.WebRootPath, "product-images");
                    if (!Directory.Exists(uploadsFolder))
                        Directory.CreateDirectory(uploadsFolder);

                var fileName = $"{Guid.NewGuid()}_{model.ImageUrl.FileName}";
                    var filePath = Path.Combine(uploadsFolder, fileName);

                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                    await model.ImageUrl.CopyToAsync(stream);
                    }

                    imageUrl = $"/product-images/{fileName}";
                }

                var product = new Product
                {
                    Name = model.Name ?? string.Empty,
                    Price = model.Price,
                    Stock = model.Stock,
                    Description = model.Description ?? string.Empty,
                    Category = model.Category ?? string.Empty,
                    Brand = model.Brand ?? string.Empty,
                    ImageUrl = imageUrl,
                    Rating = model.Rating,
                    RatingCount = model.RatingCount,
                    SalePrice = model.SalePrice,
                    IsNew = model.IsNew
                };

                _context.Products.Add(product);
                await _context.SaveChangesAsync();

                return CreatedAtAction(nameof(GetProductById), new { id = product.Id }, product);
            }

        // ✅ 4. Update product (Admin only)
        [HttpPut("{id}")]
            [Authorize(Roles = "Admin,ADMIN")]
        public async Task<IActionResult> UpdateProduct(int id, [FromForm] ProductCreateDto model)
            {
                // Debug: log incoming form data
                System.Console.WriteLine($"🔍 DEBUG UpdateProduct (id={id}): ImageUrl={model.ImageUrl}, ImageUrl type={model.ImageUrl?.GetType().Name}");
                
                var product = await _context.Products.FindAsync(id);
                if (product == null)
                    return NotFound(new { message = "❌ Product not found" });

                // تحديث البيانات الأساسية
                product.Name = model.Name ?? product.Name;
                product.Price = model.Price != 0 ? model.Price : product.Price;
                product.Stock = model.Stock != 0 ? model.Stock : product.Stock;
                product.Description = model.Description ?? product.Description;
                product.Category = model.Category ?? product.Category;
                product.Brand = model.Brand ?? product.Brand;
                product.Rating = model.Rating ?? product.Rating;
                product.RatingCount = model.RatingCount ?? product.RatingCount;
                product.SalePrice = model.SalePrice ?? product.SalePrice;
                product.IsNew = model.IsNew;

                // ✅ تحديث الصورة إن وُجدت
            if (model.ImageUrl != null && model.ImageUrl.Length > 0)
                {
                    var uploadsFolder = Path.Combine(_env.WebRootPath, "product-images");
                    if (!Directory.Exists(uploadsFolder))
                        Directory.CreateDirectory(uploadsFolder);

                var fileName = $"{Guid.NewGuid()}_{model.ImageUrl.FileName}";
                    var filePath = Path.Combine(uploadsFolder, fileName);

                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                    await model.ImageUrl.CopyToAsync(stream);
                    }

                    product.ImageUrl = $"/product-images/{fileName}";
                }

                await _context.SaveChangesAsync();
                return Ok(new { message = "✅ Product updated successfully", product });
        }

        // ✅ 5. Delete product (Admin only)
        [HttpDelete("{id}")]
        [Authorize(Roles = "Admin,ADMIN")]
        public async Task<IActionResult> DeleteProduct(int id)
        {
            var product = await _context.Products.FindAsync(id);
            if (product == null)
                return NotFound(new { message = "❌ Product not found" });

            _context.Products.Remove(product);
            await _context.SaveChangesAsync();

            return Ok(new { message = "🗑️ Product deleted successfully" });
        }
    }

    // ✅ DTO for product create/update
    public class ProductCreateDto
    {
        public string? Name { get; set; }
        public decimal Price { get; set; }
        public string? Category { get; set; }
        public string? Brand { get; set; }
        public int Stock { get; set; }
        public string? Description { get; set; }
        public IFormFile? ImageUrl { get; set; }
        // ✨ New fields
        public decimal? Rating { get; set; }
        public int? RatingCount { get; set; }
        public decimal? SalePrice { get; set; }
        public bool IsNew { get; set; } = false;
    }

    // ✅ DTO for advanced search and filtering
    public class ProductQuery
    {
        public string? Search { get; set; }
        public string? Category { get; set; }
        public string? Brand { get; set; }
        public string? Ids { get; set; }
        public decimal? Min { get; set; }
        public decimal? Max { get; set; }
        public string? Sort { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 10;
    }
}

