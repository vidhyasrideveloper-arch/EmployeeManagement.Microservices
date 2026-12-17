
using Asp.Versioning;
using Employee.API.Data;
using Employee.API.DTOs;
using Employee.API.Models;
using Employee.API.Services.Interfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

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

        public AuthController(
            ApplicationDbContext context,
            IPasswordHasher<JwtUser> passwordHasher,
            IJwtTokenService jwtTokenService)
        {
            _context = context;
            _passwordHasher = passwordHasher;
            _jwtTokenService = jwtTokenService;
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

            var email = request.Email.Trim().ToLowerInvariant();
            var username = request.UserName.Trim();

            var exists = await _context.JwtUsers
                .AnyAsync(x => x.Email == email ||
                               x.UserName == username);

            if (exists)
            {
                return Conflict(new
                {
                    message = "Email or username already exists."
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

            return Ok(new
            {
                message = "Registration successful.",
                userId = user.UserId,
                user.UserName,
                user.Email,
                user.Role
            });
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
    }
}
