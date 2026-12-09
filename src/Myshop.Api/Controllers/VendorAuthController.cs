// using Microsoft.AspNetCore.Mvc;
// using Microsoft.AspNetCore.Identity;
// using Myshop.Core.Models;
// using Myshop.Infrastructure.Context;
// using System.Collections.Generic;
// using System.Threading.Tasks;
// using System;
// using Microsoft.EntityFrameworkCore;

// using Microsoft.Extensions.Configuration;

// using System.IdentityModel.Tokens.Jwt;
// using System.Security.Claims;
// using Microsoft.IdentityModel.Tokens;
// using System.Text;


// namespace Myshop.Api.Controllers
// {
//     [ApiController]
//     [Route("api/vendors")]
//     public class VendorAuthController : ControllerBase
//     {
//         private readonly UserManager<AppUser> _userManager;
//         private readonly AppDbContext _context;
//         private readonly IConfiguration _config;

//         public VendorAuthController(UserManager<AppUser> userManager, AppDbContext context, IConfiguration config)
//         {
//             _userManager = userManager;
//             _context = context;
//             _config = config;
//         }

//         // -----------------------------
//         //   Vendor Registration
//         // -----------------------------
//         [HttpPost("register")]
//         public async Task<IActionResult> RegisterVendor([FromBody] VendorRegisterDto model)
//         {
//             if (!ModelState.IsValid)
//                 return BadRequest(ModelState);

//             // Create Identity User
//             var user = new AppUser
//             {
//                 UserName = model.Email,
//                 Email = model.Email,
//                 FullName = model.FullName
//             };

//             var result = await _userManager.CreateAsync(user, model.Password);

//             if (!result.Succeeded)
//                 return BadRequest(result.Errors);

//             // Assign Vendor role
//             await _userManager.AddToRoleAsync(user, "VENDOR");

//             // Create Vendor Profile
//           var profile = new VendorProfile
// {
//     UserId = user.Id,
//     StoreName = model.StoreName,
   
//     Address = model.Address
// };

// _context.VendorProfiles.Add(profile);
// await _context.SaveChangesAsync();

//             return Ok(new
//             {
//                 message = "Vendor registered successfully",
//                 vendorId = profile.Id
//             });
//         }

//         // -----------------------------
//         // Vendor Login
//         // -----------------------------
//         [HttpPost("login")]
//         public async Task<IActionResult> Login([FromBody] VendorLoginDto model)
//         {
//             var user = await _userManager.FindByEmailAsync(model.Email);

//             if (user == null)
//                 return Unauthorized();

//             if (!await _userManager.CheckPasswordAsync(user, model.Password))
//                 return Unauthorized();


//                 var profile = await _context.VendorProfiles
//     .FirstOrDefaultAsync(v => v.UserId == user.Id);

// if (profile == null)
// {
//     _context.VendorProfiles.Add(new VendorProfile
//     {
//         UserId = user.Id,
//         StoreName = "My Store"
//     });
//     await _context.SaveChangesAsync();
// }

//             // Check role: only vendors are allowed
//             var roles = await _userManager.GetRolesAsync(user);
//             if (!roles.Contains("VENDOR"))
//                 return Unauthorized("Not a vendor account");

//             if (profile == null)
//                 return BadRequest("Vendor profile not found");

//             // Generate JWT token
//             var token = GenerateJwtToken(user, roles);

//             return Ok(new { VendorId = profile.Id, token });
//         }
//             // Helper method to generate JWT token
//         private string GenerateJwtToken(AppUser user, IList<string> roles)
// {
//     var claims = new List<Claim>
//     {
//         new Claim(ClaimTypes.NameIdentifier, user.Id),
//         new Claim(ClaimTypes.Email, user.Email!)
//     };

//     foreach (var role in roles)
//         claims.Add(new Claim(ClaimTypes.Role, role));

//     var key = new SymmetricSecurityKey(
//         Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));

//     var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

//     var VendorToken = new JwtSecurityToken(
//         issuer: _config["Jwt:Issuer"],
//         audience: _config["Jwt:Audience"],
//         claims: claims,
//         expires: DateTime.UtcNow.AddDays(7),
//         signingCredentials: creds
//     );

//     return new JwtSecurityTokenHandler().WriteToken(VendorToken);
// }

//         }
//     }

//     // ============= DTOs =============
//     public class VendorRegisterDto
//     {
//         public string FullName { get; set; } = "";
//         public string StoreName { get; set; } = "";
//         public string Phone { get; set; } = "";
//         public string Address { get; set; } = "";
//         public string Email { get; set; } = "";
//         public string Password { get; set; } = "";
//     }

// public class VendorLoginDto
// {
//     public string Email { get; set; } = "";
//     public string Password { get; set; } = "";
// }


using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Myshop.Core.Models;
using Myshop.Infrastructure.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;
using System.Text;

namespace Myshop.Api.Controllers
{
    [ApiController]
    [Route("api/vendors")]
    public class VendorAuthController : ControllerBase
    {
        private readonly UserManager<AppUser> _userManager;
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;

        public VendorAuthController(
            UserManager<AppUser> userManager,
            AppDbContext context,
            IConfiguration config)
        {
            _userManager = userManager;
            _context = context;
            _config = config;
        }

        // ── Vendor register ───────────────────────────────────────────────────
        [HttpPost("register")]
        public async Task<IActionResult> RegisterVendor([FromBody] VendorRegisterDto model)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var user = new AppUser
            {
                UserName = model.Email,
                Email = model.Email,
                FullName = model.FullName
            };

            var result = await _userManager.CreateAsync(user, model.Password);
            if (!result.Succeeded)
                return BadRequest(result.Errors);

            await _userManager.AddToRoleAsync(user, "VENDOR");

            var profile = new VendorProfile
            {
                UserId = user.Id,
                StoreName = model.StoreName,
                Address = model.Address
            };

            _context.VendorProfiles.Add(profile);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Vendor registered successfully.", vendorId = profile.Id });
        }

        // ── Vendor login ──────────────────────────────────────────────────────
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] VendorLoginDto model)
        {
            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user == null)
                return Unauthorized("Account not found.");

            if (!await _userManager.CheckPasswordAsync(user, model.Password))
                return Unauthorized("Invalid password.");

            var roles = await _userManager.GetRolesAsync(user);
            if (!roles.Contains("VENDOR"))
                return Unauthorized("Not a vendor account.");

            // Auto-create profile if missing (safety net)
            var profile = await _context.VendorProfiles
                .FirstOrDefaultAsync(v => v.UserId == user.Id);

            if (profile == null)
            {
                profile = new VendorProfile { UserId = user.Id, StoreName = "My Store" };
                _context.VendorProfiles.Add(profile);
                await _context.SaveChangesAsync();
            }

            var token = GenerateJwtToken(user, roles);

            // Return role so frontend can route to vendor dashboard immediately
            return Ok(new
            {
                token,
                role = "VENDOR",
                vendorId = profile.Id,
                userId = user.Id,
                email = user.Email,
                storeName = profile.StoreName
            });
        }

        // ── JWT generator — uses ClaimTypes.NameIdentifier (same as AuthController) ──
        private string GenerateJwtToken(AppUser user, IList<string> roles)
        {
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id),   // ← consistent
                new Claim(ClaimTypes.Email, user.Email ?? "")
            };

            foreach (var role in roles)
                claims.Add(new Claim(ClaimTypes.Role, role));

            var key = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));

            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var token = new JwtSecurityToken(
                issuer: _config["Jwt:Issuer"],
                audience: _config["Jwt:Audience"],
                claims: claims,
                expires: DateTime.UtcNow.AddDays(7),
                signingCredentials: creds
            );

            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }

    public class VendorRegisterDto
    {
        public string FullName { get; set; } = "";
        public string StoreName { get; set; } = "";
        public string Phone { get; set; } = "";
        public string Address { get; set; } = "";
        public string Email { get; set; } = "";
        public string Password { get; set; } = "";
    }

    public class VendorLoginDto
    {
        public string Email { get; set; } = "";
        public string Password { get; set; } = "";
    }
}
