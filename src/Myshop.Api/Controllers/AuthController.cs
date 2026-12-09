using System;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Myshop.Core.Models;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;
using System.Text;

namespace Myshop.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly UserManager<AppUser> _userManager;
        private readonly SignInManager<AppUser> _signInManager;
        private readonly IConfiguration _configuration;


// private static string GetGuestId(HttpContext context)
// {
//     if (!context.Session.Keys.Contains("GuestId"))
//         context.Session.SetString("GuestId", Guid.NewGuid().ToString());

//     return context.Session.GetString("GuestId")!;
// }
        public AuthController(UserManager<AppUser> userManager, SignInManager<AppUser> signInManager, IConfiguration configuration)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _configuration = configuration;
        }




        // ✅ Register (customer )
        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterDto model)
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

            // 🔹 افتراضيًا، المستخدم الجديد بياخد Role "User"
            await _userManager.AddToRoleAsync(user, "User");

            //2/12
            // await userManager.AddToRoleAsync(user, "VENDOR");
// await _userManager.AddToRoleAsync(adminUser, "Admin");
            return Ok(new { message = "✅ User registered successfully!" });
        }

        // ✅ Login
     // ── Login (customer / admin) ──────────────────────────────────────────
        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginDto model)
        {
            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user == null)
                return Unauthorized("Invalid credentials.");
 
            var result = await _signInManager.CheckPasswordSignInAsync(user, model.Password, false);
            if (!result.Succeeded)
                return Unauthorized("Invalid credentials.");
 
            var roles = await _userManager.GetRolesAsync(user);
            var role = roles.FirstOrDefault() ?? "User";
 
 
            var token = GenerateJwtToken(user, roles);
 
            // Return token AND role so frontend can route immediately
            return Ok(new
            {
                token,
                role,
                userId = user.Id,
                email = user.Email,
                fullName = user.FullName
            });
        }
 
        // ── Shared JWT generator ──────────────────────────────────────────────
        // Uses ClaimTypes.NameIdentifier for userId — SAME as VendorAuthController
        // so all controllers can extract userId the same way
        internal string GenerateJwtToken(AppUser user, IList<string> roles)
        {
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id),   // ← consistent
                new Claim(ClaimTypes.Email, user.Email ?? ""),
                new Claim(ClaimTypes.Name, user.UserName ?? "")
            };
 
            foreach (var role in roles)
                claims.Add(new Claim(ClaimTypes.Role, role));
 
            var jwtKey = _configuration["Jwt:Key"]
                ?? throw new InvalidOperationException("Jwt:Key is not configured");
 
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
 
            var token = new JwtSecurityToken(
                issuer: _configuration["Jwt:Issuer"],
                audience: _configuration["Jwt:Audience"],
                claims: claims,
                expires: DateTime.UtcNow.AddDays(1),
                signingCredentials: creds
            );
 
            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }
 








    // DTOs


    public class RegisterDto
    {
        public string FullName { get; set; } = string.Empty;
        public required string Email { get; set; }
        public required string Password { get; set; }
    }

    public class LoginDto
    {
        public required string Email { get; set; }
        public required string Password { get; set; }
    }
}





 

