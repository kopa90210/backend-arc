// using Microsoft.AspNetCore.Mvc;
// using Microsoft.AspNetCore.Identity;
// using Myshop.Core.Models;
// using Myshop.Api.Services;

// namespace Myshop.Api.Controllers
// {
//     [ApiController]
//     [Route("api/vendor/onboard")]
//     public class VendorOnboardController : ControllerBase
//     {
//         private readonly UserManager<AppUser> _userManager;
//         private readonly IVendorService _vendorService;

//         public VendorOnboardController(UserManager<AppUser> userManager, IVendorService vendorService)
//         {
//             _userManager = userManager;
//             _vendorService = vendorService;
//         }

//         [HttpPost("register")]
//         public async Task<IActionResult> RegisterVendor([FromBody] RegisterVendorDto dto)
//         {
//             var user = new AppUser { UserName = dto.Email, Email = dto.Email, FullName = dto.FullName };
//             var r = await _userManager.CreateAsync(user, dto.Password);
//             if (!r.Succeeded) return BadRequest(r.Errors);

//             await _userManager.AddToRoleAsync(user, "VENDOR");

//             var profile = new VendorProfile
//             {
//                 UserId = user.Id,
//                 StoreName = dto.StoreName ?? dto.FullName,
//                 StoreDescription = dto.StoreDescription ?? ""
//             };

//             await _vendorService.CreateOrUpdateAsync(user.Id, profile);

//             return Ok(new { message = "Vendor account created" });
//         }
//     }

//     public class RegisterVendorDto
//     {
//         public string FullName { get; set; } = "";
//         public string Email { get; set; } = "";
//         public string Password { get; set; } = "";
//         public string? StoreName { get; set; }
//         public string? StoreDescription { get; set; }
//         public string? Address { get; set; }  

//     }
// }
