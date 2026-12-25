using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Myshop.Application.Services;
using Myshop.Application.Dtos;
using Myshop.Application.Interfaces;
using Myshop.Core.Models;

using Myshop.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;

namespace Myshop.Api.Controllers
{
    [ApiController]
    [Route("api/vendors/products")]
    [Authorize(Roles = "VENDOR")]
    public class VendorProductsController : ControllerBase
    {
        //   private readonly AppDbContext _db;
        private readonly IProductService _service;
public VendorProductsController( IProductService service)
    {
        // _db = db;
        _service = service;
    }
       

        private string UserId =>
        User.FindFirst(ClaimTypes.NameIdentifier)!.Value;

        // [HttpGet]
        // public async Task<IActionResult> MyProducts()
        // {
        //     var vendorId = GetUserId();
        //     var list = await _productService.GetByVendorAsync(vendorId);
        //     return Ok(list);
        // }
         
     [HttpGet]
    public async Task<IActionResult> GetMyProducts()
    {
        
       var list = await _service.GetByVendorUserIdAsync(UserId);
        return Ok(list);
    }

    [HttpPost]
public async Task<IActionResult> Create([FromForm] ProductCreateDtoV dto)
{
    if (!ModelState.IsValid)
        return BadRequest(ModelState);
    
        // Get current user's vendor profile
        var vendorProfile = await _service.GetVendorProfileAsync(UserId);
        
        if (vendorProfile == null)
            return Unauthorized("Vendor profile not found");
        
        // Handle image upload
        string? imageUrl = null;
        if (dto.ImageUrl != null && dto.ImageUrl.Length > 0)
        {
            var uploadsFolder = Path.Combine("wwwroot", "uploads", "products");
            if (!Directory.Exists(uploadsFolder))
                Directory.CreateDirectory(uploadsFolder);
            
            var fileName = $"{Guid.NewGuid()}_{dto.ImageUrl.FileName}";
            var filePath = Path.Combine(uploadsFolder, fileName);
            
            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await dto.ImageUrl.CopyToAsync(stream);
            }
            
            imageUrl = $"/uploads/products/{fileName}";
        }
        
        // Create product
        var product = new Product
        {
            Name = dto.Name ?? string.Empty,
            Description = dto.Description ?? string.Empty,
            Price = dto.Price,
            Category = dto.Category ?? string.Empty,
            Brand = dto.Brand ?? string.Empty,
            Stock = dto.Stock,
        ImageUrl = imageUrl  ,
        VendorId = UserId, // Set the vendor ID
            CreatedAt = DateTime.UtcNow
        };
        
        await _service.CreateAsync(UserId, product);
        return Ok(product);
}


        // [HttpPost]
        // public async Task<IActionResult> CreateProduct([FromForm] ProductCreateDtoV dto)
        // {
        //     var vendorId = GetUserId();
        //     var product = new Product
        //     {
        //         Name = dto.Name ?? string.Empty,
        //         Price = dto.Price,
        //         Stock = dto.Stock,
        //         Description = dto.Description ?? string.Empty,
        //         Category = dto.Category ?? string.Empty,
        //         Brand = dto.Brand ?? string.Empty
        //     };

        //     var result = await _productService.CreateProductAsVendorAsync(vendorId, product, dto.Image);
        //     return CreatedAtAction(nameof(MyProducts), new { id = result.Id }, result);
        // }
[HttpPut("{id}")]
public async Task<IActionResult> Update(int id, [FromForm] ProductCreateDtoV dto)
    {
        // Find product belonging to current vendor
        var product = await _service.Products
            .FirstOrDefaultAsync(p => p.Id == id && p.VendorId == UserId);
        
        if (product == null)
            return NotFound("Product not found or you don't have permission");
        
        // Update fields
        product.Name = dto.Name ?? product.Name;
        product.Description = dto.Description ?? product.Description;
        product.Price = dto.Price != 0 ? dto.Price : product.Price;
        product.Category = dto.Category ?? product.Category;
        product.Brand = dto.Brand ?? product.Brand;
        product.Stock = dto.Stock != 0 ? dto.Stock : product.Stock;
        
        // Handle image upload if provided
        if (dto.ImageUrl != null && dto.ImageUrl.Length > 0)
        {
            var uploadsFolder = Path.Combine("wwwroot", "uploads", "products");
            if (!Directory.Exists(uploadsFolder))
                Directory.CreateDirectory(uploadsFolder);
            
            var fileName = $"{Guid.NewGuid()}_{dto.ImageUrl.FileName}";
            var filePath = Path.Combine(uploadsFolder, fileName);
            
            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await dto.ImageUrl.CopyToAsync(stream);
            }
            
            // Delete old image if exists
            if (!string.IsNullOrEmpty(product.ImageUrl))
            {
                var oldPath = Path.Combine("wwwroot", product.ImageUrl.TrimStart('/'));
                if (System.IO.File.Exists(oldPath))
                    System.IO.File.Delete(oldPath);
            }
            
            product.ImageUrl = $"/uploads/products/{fileName}";
        }
        
        await _service.SaveChangesAsync();
        return Ok(product);
}
        //     {
        //         Name = dto.Name ?? string.Empty,
        //         Price = dto.Price,
        //         Stock = dto.Stock,
        //         Description = dto.Description ?? string.Empty,
        //         Category = dto.Category ?? string.Empty,
        //         Brand = dto.Brand ?? string.Empty
        //     };

        //     var updated = await _productService.UpdateProductAsync(vendorId, id, p, dto.Image);
        //     if (updated == null) return NotFound();
        //     return Ok(updated);
        // }
 [HttpDelete("{id}")]
   
      public async Task<IActionResult> Delete(int id)
    {
        await _service.DeleteAsync(UserId, id);
        return NoContent();
    }

 // ── NEW: Duplicate a product ──────────────────────────────────────────
    // POST /vendors/products/{id}/duplicate
    [HttpPost("{id}/duplicate")]
    public async Task<IActionResult> Duplicate(int id)
    {
        var vendorId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var source   = await _service.Products
            .FirstOrDefaultAsync(p => p.Id == id && p.VendorId == vendorId);

        if (source == null) return NotFound();

        var copy = new Product
        {
            Name        = $"{source.Name} (copy)",
            Price       = source.Price,
            Stock       = source.Stock,
            Category    = source.Category,
            Brand       = source.Brand,
            Description = source.Description,
            ImageUrl    = source.ImageUrl,   // reuse same image
            VendorId    = vendorId,
            Status      = "Draft",           // always draft so vendor can review before publishing
            CreatedAt   = DateTime.UtcNow,
        };

        await _service.CreateAsync(vendorId, copy);
        return Ok(copy);
    }


    // ── NEW: Bulk status update ───────────────────────────────────────────
    // PATCH /vendors/products/bulk-status
    // Body: { ids: [1,2,3], status: "Active" | "Draft" }
    [HttpPatch("bulk-status")]
    public async Task<IActionResult> BulkStatus([FromBody] BulkStatusDto dto)
    {
        var vendorId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var products = await _service.Products
            .Where(p => dto.Ids.Contains(p.Id) && p.VendorId == vendorId)
            .ToListAsync();

        foreach (var p in products)
            p.Status = dto.Status;

        await _service.SaveChangesAsync();
        return Ok(new { updated = products.Count });
    }


    // ── NEW: Bulk price update ────────────────────────────────────────────
    // PATCH /vendors/products/bulk-price
    // Body: { ids: [1,2,3], mode: "set"|"increase"|"decrease", value: 15.0 }
    [HttpPatch("bulk-price")]
    public async Task<IActionResult> BulkPrice([FromBody] BulkPriceDto dto)
    {
        var vendorId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var products = await _service.Products
            .Where(p => dto.Ids.Contains(p.Id) && p.VendorId == vendorId)
            .ToListAsync();

        foreach (var p in products)
        {
            p.Price = dto.Mode switch
            {
                "set"      => dto.Value,
                "increase" => Math.Round(p.Price * (1 + dto.Value / 100m), 2),
                "decrease" => Math.Round(p.Price * (1 - dto.Value / 100m), 2),
                _          => p.Price,
            };
            // Never go below 0
            if (p.Price < 0) p.Price = 0;
        }

        await _service.SaveChangesAsync();
        return Ok(new { updated = products.Count });
    }
    } // closes VendorProductsController

    public class ProductCreateDtoV
    {
        public string?    Name        { get; set; }
        public decimal    Price       { get; set; }
        public int        Stock       { get; set; }
        public string?    Description { get; set; }
        public string?    Category    { get; set; }
        public string?    Brand       { get; set; }
        public IFormFile? ImageUrl    { get; set; }
    }

    public class BulkStatusDto
    {
        public List<int> Ids    { get; set; } = new();
        public string    Status { get; set; } = "Active";
    }

    public class BulkPriceDto
    {
        public List<int> Ids   { get; set; } = new();
        public string    Mode  { get; set; } = "set";
        public decimal   Value { get; set; } = 0m;
    }
} // closes namespace

