// using System.Security.Claims;
// using Microsoft.AspNetCore.Http;
// using Myshop.Infrastructure.Context;
// using Myshop.Core.Interfaces;

using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Myshop.Application.Interfaces;
using Myshop.Core.Models;
using Myshop.Infrastructure.Context;
using Myshop.Core.Interfaces;

namespace Myshop.Api.Security
{
public class VendorContext : IVendorContext
{
    private readonly IHttpContextAccessor _http;
    private readonly AppDbContext _db;

    public VendorContext(IHttpContextAccessor http, AppDbContext db)
    {
        _http = http;
        _db = db;
    }

    public string UserId =>
        _http.HttpContext!.User.FindFirst(ClaimTypes.NameIdentifier)!.Value;

    public int VendorId =>
        _db.VendorProfiles.First(x => x.UserId == UserId).Id;


        //  public string UserId =>
        //     _http.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier)
        //     ?? string.Empty;

        // public int VendorId => 0; // extend later if needed

        public DbSet<   VendorProfile> VendorProfiles => _db.VendorProfiles;  // ✅ was missing

        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)  // ✅ was missing
            => _db.SaveChangesAsync(cancellationToken);
}
}
