
using Core.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Service;

namespace Core
{
    public class AppDbUserContext(DbContextOptions<AppDbUserContext> options) : IdentityDbContext<ApplicationUser>(options)
    {
        public DbSet<ApplicationUser> Users => Set<ApplicationUser>();

        
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {

            //Data Source=localhost,32768;Initial Catalog=dms;Persist Security Info=True;
            //User ID=sa;Password=***********;Encrypt=True;Trust Server Certificate=True
            optionsBuilder.UseSqlServer(
                @"Server=localhost,32768;Database=dms;Persist Security Info=True; User ID=admin;Password=admin;Encrypt=True;Trust Server Certificate=True");

        }
    }
}
