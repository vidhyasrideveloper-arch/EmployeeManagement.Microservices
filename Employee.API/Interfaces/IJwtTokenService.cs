
using Employee.API.Models;

namespace Employee.API.Services.Interfaces
{
    public interface IJwtTokenService
    {
        string GenerateToken(JwtUser user);
    }
}
