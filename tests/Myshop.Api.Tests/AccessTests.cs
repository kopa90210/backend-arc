using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Myshop.Core.Models;
using Myshop.Infrastructure.Context;
using Xunit;

namespace Myshop.Api.Tests;

public sealed class PortfolioApi : WebApplicationFactory<Program>
{
    private readonly string database = Guid.NewGuid().ToString();
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Jwt:Key", Convert.ToBase64String(RandomNumberGenerator.GetBytes(64)));
        builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=unused.invalid");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(database));
        });
    }

    public HttpClient Client() => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false
    });

    public async Task<(HttpClient Client, string Id)> SignIn(string role)
    {
        using var scope = Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var email = Guid.NewGuid().ToString("N") + "@example.invalid";
        var password = Guid.NewGuid().ToString("N") + "aA!";
        var user = new AppUser { Email = email, UserName = email, EmailConfirmed = true };
        Assert.True((await users.CreateAsync(user, password)).Succeeded);
        Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
        var client = Client();
        using var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", result.GetProperty("token").GetString());
        return (client, user.Id);
    }
}

public sealed class AccessTests(PortfolioApi api) : IClassFixture<PortfolioApi>
{
    [Theory]
    [InlineData("admin/orders")]
    [InlineData("admin/vendors")]
    [InlineData("roles/users")]
    [InlineData("orders/all")]
    public async Task AdministrativeReadsRequireAdmin(string resource)
    {
        using var anonymous = api.Client();
        using var customer = (await api.SignIn("User")).Client;
        using var admin = (await api.SignIn("Admin")).Client;
        var path = "/api/" + resource;
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(path)).StatusCode);
    }

    [Fact]
    public async Task CatalogAccessSeparatesPublicReadsFromAdminWrites()
    {
        using var guest = api.Client();
        using var user = (await api.SignIn("User")).Client;
        Assert.Equal(HttpStatusCode.OK, (await guest.GetAsync("/api/products/meta/categories")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await guest.DeleteAsync("/api/products/1")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await user.DeleteAsync("/api/products/1")).StatusCode);
    }

    [Fact]
    public async Task CartChangesAreScopedToTheOwner()
    {
        var owner = await api.SignIn("User");
        using var client = owner.Client;
        using var other = (await api.SignIn("User")).Client;
        using var scope = api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var item = new CartItem { ProductId = 1, Quantity = 1 };
        db.Carts.Add(new Cart { UserId = owner.Id, Items = { item } });
        await db.SaveChangesAsync();
        var path = "/api/cart/items/" + item.Id;
        var change = new { productId = 1, quantity = 2 };
        Assert.Equal(HttpStatusCode.NotFound, (await other.PutAsJsonAsync(path, change)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.DeleteAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync(path, change)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(path)).StatusCode);
    }
}
