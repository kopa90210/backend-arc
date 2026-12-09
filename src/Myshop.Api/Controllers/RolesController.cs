using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Myshop.Core.Models;

namespace Myshop.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "Admin,ADMIN")]
    public class RolesController : ControllerBase
    {
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly UserManager<AppUser> _userManager;

        public RolesController(RoleManager<IdentityRole> roleManager, UserManager<AppUser> userManager)
        {
            _roleManager = roleManager;
            _userManager = userManager;
        }

        // ✅ 1. إنشاء الأدوار الأساسية (Admin, User)
        [HttpPost("init")]
        public async Task<IActionResult> InitializeRoles()
        {
            if (!await _roleManager.RoleExistsAsync("Admin"))
                await _roleManager.CreateAsync(new IdentityRole("Admin"));

            if (!await _roleManager.RoleExistsAsync("User"))
                await _roleManager.CreateAsync(new IdentityRole("User"));

if(!await _roleManager.RoleExistsAsync("VENDOR"))
                await _roleManager.CreateAsync(new IdentityRole("VENDOR"));

            return Ok(new { message = "Roles initialized successfully ✅" });
        }

        // ✅ 2. ترقية مستخدم إلى Admin
        [HttpPost("make-admin/{email}")]
        public async Task<IActionResult> MakeAdmin(string email)
        {
            var user = await _userManager.FindByEmailAsync(email);
            if (user == null)
                return NotFound("User not found");

            var result = await _userManager.AddToRoleAsync(user, "Admin");
            if (!result.Succeeded)
                return BadRequest(result.Errors);

            return Ok(new { message = $"{user.Email} is now an Admin ✅" });
        }

        // ✅ 3. عرض جميع المستخدمين + أدوارهم
        [HttpGet("users")]
        public IActionResult GetAllUsers()
        {
            var users = _userManager.Users.Select(u => new
            {
                u.Id,
                u.Email,
                u.FullName
            });

            return Ok(users);
        }
    }
}
