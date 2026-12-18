
using Asp.Versioning;
using Common.Middleware.Exceptions;
using Employee.API.Data;
using Employee.API.DTOs;
using Employee.API.Models;
using Employee.API.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging.Abstractions;

namespace Employee.API.Controllers
{
    [ApiController]
    [ApiVersion("1.0")]
    [Route("api/v{version:apiVersion}/[controller]/[action]")]
    public class AuthController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly IPasswordHasher<JwtUser> _passwordHasher;
        private readonly IJwtTokenService _jwtTokenService;
        private readonly ILogger<AuthController> _logger;

        public AuthController(
            ApplicationDbContext context,
            IPasswordHasher<JwtUser> passwordHasher,
            IJwtTokenService jwtTokenService,
            ILogger<AuthController>? logger = null)
        {
            _context = context;
            _passwordHasher = passwordHasher;
            _jwtTokenService = jwtTokenService;
            _logger = logger ?? NullLogger<AuthController>.Instance;
        }

        // REGISTER
        [HttpPost("Register")]
        public async Task<IActionResult> Register(
            [FromBody] RegisterRequestDto request)
        {
            if (request == null ||
                string.IsNullOrWhiteSpace(request.Email) ||
                string.IsNullOrWhiteSpace(request.UserName) ||
                string.IsNullOrWhiteSpace(request.Password))
            {
                return BadRequest(new
                {
                    message = "Username, email and password are required."
                });
            }

            // Public registration only allows User role.
            if (!string.IsNullOrWhiteSpace(request.Role) &&
                !string.Equals(
                    request.Role.Trim(),
                    "User",
                    StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new
                {
                    message = "Public registration only supports User role."
                });
            }

            var email = request.Email.Trim().ToLowerInvariant();
            var username = request.UserName.Trim();
            var normalizedUsername = username.ToLowerInvariant();

            try
            {
                var exists = await _context.JwtUsers
                    .AnyAsync(x => x.Email == email ||
                                   x.UserName.ToLower() == normalizedUsername);

                if (exists)
                {
                    return Conflict(new
                    {
                        message = "Email or username already exists."
                    });
                }

                var user = new JwtUser
                {
                    UserName = username,
                    Email = email,
                    Role = "User",
                    IsActive = true
                };

                user.PasswordHash = _passwordHasher.HashPassword(
                    user,
                    request.Password);

                _context.JwtUsers.Add(user);

                await _context.SaveChangesAsync();

                _logger.LogInformation(
                    "User registered successfully. UserId: {UserId}, TraceId: {TraceId}",
                    user.UserId,
                    HttpContext?.TraceIdentifier);

                return Ok(new
                {
                    message = "Registration successful.",
                    userId = user.UserId,
                    user.UserName,
                    user.Email,
                    user.Role
                });
            }
            catch (DbUpdateException ex)
                when (ex.InnerException is SqlException sqlEx &&
                      (sqlEx.Number == 2601 || sqlEx.Number == 2627))
            {
                _logger.LogWarning(
                    ex,
                    "Duplicate registration rejected by database constraint. TraceId: {TraceId}",
                    HttpContext?.TraceIdentifier);

                return Conflict(new
                {
                    message = "Email or username already exists."
                });
            }
            catch (Exception ex) when (ex is RetryLimitExceededException || ex is SqlException)
            {
                throw CreateDatabaseUnavailableException(ex, "user registration");
            }
        }

        // LOGIN
        [HttpPost("Login")]
        public async Task<IActionResult> Login(
            [FromBody] LoginRequestDto request)
        {
            if (request == null ||
                string.IsNullOrWhiteSpace(request.Email) ||
                string.IsNullOrWhiteSpace(request.Password))
            {
                return BadRequest(new
                {
                    message = "Email and password are required."
                });
            }

            var email = request.Email.Trim().ToLowerInvariant();

            try
            {
                var user = await _context.JwtUsers
                    .FirstOrDefaultAsync(x => x.Email == email);

                if (user == null || !user.IsActive)
                {
                    return Unauthorized(new
                    {
                        message = "Invalid email or password."
                    });
                }

                var result = _passwordHasher.VerifyHashedPassword(
                    user,
                    user.PasswordHash,
                    request.Password);

                if (result == PasswordVerificationResult.Failed)
                {
                    return Unauthorized(new
                    {
                        message = "Invalid email or password."
                    });
                }

                // Rehash password if the hasher indicates it is needed.
                if (result == PasswordVerificationResult.SuccessRehashNeeded)
                {
                    user.PasswordHash = _passwordHasher.HashPassword(
                        user,
                        request.Password);

                    await _context.SaveChangesAsync();
                }

                var token = _jwtTokenService.GenerateToken(user);

                return Ok(new
                {
                    message = "Login successful.",
                    accessToken = token,
                    tokenType = "Bearer",
                    userId = user.UserId,
                    user.UserName,
                    user.Email,
                    user.Role
                });
            }
            catch (Exception ex) when (ex is RetryLimitExceededException || ex is SqlException)
            {
                throw CreateDatabaseUnavailableException(ex, "user login");
            }
        }

        private ApiException CreateDatabaseUnavailableException(Exception ex, string operation)
        {
            var sqlEx = FindSqlException(ex);
            var reason = DescribeSqlFailure(sqlEx);

            _logger.LogError(
                ex,
                "Database unavailable during {Operation}. Reason: {FailureReason}, SqlErrorNumber: {SqlErrorNumber}, SqlState: {SqlState}, SqlServer: {SqlServer}, TraceId: {TraceId}, InnerError: {InnerError}",
                operation,
                reason,
                sqlEx?.Number,
                sqlEx?.State,
                sqlEx?.Server,
                HttpContext?.TraceIdentifier,
                sqlEx?.InnerException?.Message ?? ex.InnerException?.Message);

            return new ApiException(
                "Database service is currently unavailable. Please try again later.",
                StatusCodes.Status503ServiceUnavailable,
                "DATABASE_UNAVAILABLE");
        }

        private static SqlException? FindSqlException(Exception ex)
        {
            for (Exception? current = ex; current is not null; current = current.InnerException)
            {
                if (current is SqlException sqlEx)
                {
                    return sqlEx;
                }
            }

            return null;
        }

        private static string DescribeSqlFailure(SqlException? sqlEx)
        {
            if (sqlEx is null)
            {
                return "Transient database execution failure";
            }

            return sqlEx.Number switch
            {
                18456 => "SQL authentication failed (check database username/password)",
                18452 => "Untrusted domain login (Windows auth is not supported in Linux containers)",
                4060 => "Cannot open requested database (check Database name and user permissions)",
                258 or -2 => "TCP connection timed out (check remote public hostname, port 1433, or firewall rules)",
                53 or 64 or 40 => "SQL Server network unreachable or connection dropped by remote firewall",
                _ => $"SQL Server error {sqlEx.Number}"
            };
        }
    }
}
