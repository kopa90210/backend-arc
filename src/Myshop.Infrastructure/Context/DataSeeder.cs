using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Myshop.Core.Models;
using System.Text.Json;

namespace Myshop.Infrastructure.Context
{
    public static class DataSeeder
    {
        public static async Task SeedAsync(AppDbContext context, UserManager<AppUser> userManager, RoleManager<IdentityRole> roleManager)
        {
            // 1. Ensure Roles
            string[] roles = { "Admin", "Vendor", "Creator", "User" };
            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                }
            }

            
        }
    }
}
