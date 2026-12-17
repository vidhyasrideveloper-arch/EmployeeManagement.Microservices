
using Employee.API.Models;
using Microsoft.EntityFrameworkCore;

namespace Employee.API.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
        {
            
        }


        public DbSet<EmployeeEntity> Employees { get; set; }
        public DbSet<JwtUser> JwtUsers { get; set; }
    }
}
