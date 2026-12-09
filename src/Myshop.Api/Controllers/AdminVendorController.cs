using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
// AdminVendorController.cs
using Myshop.Application.Interfaces;   
using Myshop.Application.Services; 
// VendorContext.cs
using Myshop.Core.Interfaces;  
namespace Myshop.Api.Controllers
{
    [ApiController]
    [Route("api/admin/vendors")]
    [Authorize(Roles = "Admin,ADMIN")]
    public class AdminVendorController : ControllerBase
    {
        private readonly IVendorService _vendorService;
        public AdminVendorController(IVendorService vendorService) { _vendorService = vendorService; }

        [HttpGet]
        public async Task<IActionResult> GetAll() => Ok(await _vendorService.GetAllAsync());
    }
}
