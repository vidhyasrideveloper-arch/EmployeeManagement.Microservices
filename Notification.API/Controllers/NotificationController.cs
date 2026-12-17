
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Notification.API.Interfaces;
using Notification.API.Models;

namespace Notification.API.Controllers
{
    [ApiController]
    [Authorize]
    [ApiVersion("1.0")]
    [Route("api/v{version:apiVersion}/[controller]/[action]")]
    public class NotificationController : ControllerBase
    {
        private readonly IEmailService _emailService;
        private readonly ILogger<NotificationController> _logger;

        public NotificationController(
            IEmailService emailService,
            ILogger<NotificationController> logger)
        {
            _emailService = emailService;
            _logger = logger;
        }

        // SEND NOTIFICATION
        [HttpPost]
        public async Task<IActionResult> Send(
            [FromBody] NotificationMessage request)
        {
            try
            {
                _logger.LogInformation("Send Notification started");

                if (request == null ||
                    string.IsNullOrWhiteSpace(request.Email) ||
                    string.IsNullOrWhiteSpace(request.Subject) ||
                    string.IsNullOrWhiteSpace(request.Message))
                {
                    return BadRequest(new
                    {
                        Success = false,
                        Message = "Email, Subject and Message are required."
                    });
                }

                await _emailService.SendEmailAsync(
                    request.Email,
                    request.Subject,
                    request.Message);

                _logger.LogInformation(
                    "Notification sent successfully to {Email}",
                    request.Email);

                return Ok(new
                {
                    Success = true,
                    Message = "Notification sent successfully.",
                    EmployeeId = request.EmployeeId
                });
            }
            catch (Exception ex)
            {
                _logger.LogError("{Exception}", ex);
                throw;
            }
        }

        // HEALTH CHECK
        [AllowAnonymous]
        [HttpGet]
        public IActionResult Health()
        {
            try
            {
                _logger.LogInformation(
                    "Notification Health Check started");

                return Ok(new
                {
                    Success = true,
                    Service = "Notification.API",
                    Status = "Running"
                });
            }
            catch (Exception ex)
            {
                _logger.LogError("{Exception}", ex);
                throw;
            }
        }
    }
}
