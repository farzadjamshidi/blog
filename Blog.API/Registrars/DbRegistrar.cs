using Blog.DAL;
using Blog.Domain.Aggregates.UserProfileAggregate;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Blog.API.Registrars;

public class DbRegistrar: IWebApplicationBuilderRegistrar
{
    public void RegisterServices(WebApplicationBuilder builder)
    {
        builder.Services.AddDbContext<DataContext>(options =>
        {
            // options.UseNpgsql(builder.Configuration.GetConnectionString("Postgre"));
            options.UseSqlServer(builder.Configuration.GetConnectionString("AzureSql"));
        });
        
        // No password sign-in anymore (K7): UserManager is kept for JIT provisioning; roles for permissions.
        builder.Services.AddIdentityCore<IdentityUser>()
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<DataContext>();
    }
}