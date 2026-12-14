using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MyTown.Domain.Entities;
using MyTown.Infrastructure.Persistence.Data;

namespace MyTown.Infrastructure.SeedData
{
    public class AdminSeed
    {
        public static async Task SeedAdminAsync(MyTownDbContext context, AdminSeedSettings settings, ILogger logger)
        {
        
            var existingAdmin = await context.Users
                .FirstOrDefaultAsync(u => u.Email == settings.Email);

            if (existingAdmin != null)
                return;

     
            var adminRole = await context.Roles
                .FirstOrDefaultAsync(r => r.Name == "Admin");

            if (adminRole == null)
                throw new Exception("Admin role nuk ekziston!");


            if (string.IsNullOrWhiteSpace(settings.Password))
            {
                logger.LogWarning(
                    "No administrator account was seeded. Set AdminSeed:Password (DEFAULT_ADMIN_PASSWORD) to create {AdminEmail}.",
                    settings.Email);
                return;
            }

            var adminPassword = settings.Password;
            var admin = new User
            {
                FirstName = "Administrator",
                LastName = "Krasniqi",
                Email = settings.Email,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(adminPassword)
            };
            await context.Users.AddAsync(admin);
            await context.SaveChangesAsync(); 

           
            var userRole = new UserRole
            {
                UserId = admin.Id,
                RoleId = adminRole.Id
            };

            await context.UserRoles.AddAsync(userRole);
            await context.SaveChangesAsync();
        }
    }
}